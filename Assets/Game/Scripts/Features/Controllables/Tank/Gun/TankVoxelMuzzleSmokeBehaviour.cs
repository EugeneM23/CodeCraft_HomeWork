using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// Experiment: the cannon's smoke drawn as see-through voxel cubes (Game/VoxelPuff, instanced). A shot
    /// spits a jet along the barrel: thin at the muzzle, fattening towards the far end, where the
    /// biggest, densest blob sits. Every cube flies from the muzzle to its place in that shape over
    /// ExtendTime, then drifts: settling, creeping apart, thinning away. A thin wisp of small cubes
    /// then keeps leaking from the barrel. Cubes stay in world space; the wisp follows the barrel.
    /// Where the cubes go is <see cref="VoxelMuzzleSmokeUseCase"/>; their frame is VoxelMuzzleSmokeStepJob.
    /// </summary>
    public sealed class TankVoxelMuzzleSmokeBehaviour : IEntityInit, IEntityLateTick, IEntityDispose
    {
        private const int MAX = 4092;
        private const int BATCH = 1023;
        private const string MATERIAL = "Voxels/VoxelPuff";

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");
        private static Mesh s_mesh;
        private static Material s_material;

        private readonly VoxelMuzzleSmokeSettings _settings;

        private readonly Vector3[] _position = new Vector3[MAX];
        private readonly Vector3[] _velocity = new Vector3[MAX];
        private readonly float[] _age = new float[MAX];
        private readonly float[] _life = new float[MAX];
        private readonly float[] _size = new float[MAX];
        // Jet phase: from the muzzle (_start) to its place (_start + _offset) over _extend seconds;
        // _extend is 0 once the cube drifts freely.
        private readonly Vector3[] _start = new Vector3[MAX];
        private readonly Vector3[] _offset = new Vector3[MAX];
        private readonly float[] _extend = new float[MAX];
        // 0...1: how much this cube bursts (weak at the muzzle, full at the far end).
        private readonly float[] _burst = new float[MAX];
        // Which shot made the cube: the latest shot's own shell flies through its smoke without parting it.
        private readonly int[] _shot = new int[MAX];
        // The same cubes for the Burst step (VoxelMuzzleSmokeStepJob), and what it draws.
        private NativeArray<float3> _nPosition;
        private NativeArray<float3> _nVelocity;
        private NativeArray<float> _nAge;
        private NativeArray<float> _nLife;
        private NativeArray<float> _nSize;
        private NativeArray<float3> _nStart;
        private NativeArray<float3> _nOffset;
        private NativeArray<float> _nExtend;
        private NativeArray<float> _nBurst;
        private NativeArray<int> _nShot;
        private NativeArray<int> _nCount;
        private NativeArray<Matrix4x4> _nMatrices;
        private NativeArray<Vector4> _nColors;
        private readonly Matrix4x4[] _batchMatrices = new Matrix4x4[BATCH];
        private readonly Vector4[] _batchColors = new Vector4[BATCH];
        private MaterialPropertyBlock _block;
        private int _count;

        private Transform _firePoint;
        private IEntity _weapon;
        private int _shotNumber;
        private IEvent _fireEvent;
        private float _wispLeft;
        private float _wispCarry;

        public TankVoxelMuzzleSmokeBehaviour(VoxelMuzzleSmokeSettings settings)
        {
            _settings = settings;
        }

        public void Init(IEntity entity)
        {
            if (!entity.TryGetWeapon(out IReactiveVariable<IEntity> weapon) || weapon.Value == null)
                return;

            _weapon = weapon.Value;
            weapon.Value.TryGetFirePoint(out _firePoint);
            if (weapon.Value.TryGetFireEvent(out _fireEvent))
                _fireEvent.Subscribe(OnFire);
        }

        public void Dispose(IEntity entity)
        {
            _fireEvent?.Unsubscribe(OnFire);
            _fireEvent = null;
            _weapon = null;
            _count = 0;
            Release();
        }

        private void OnFire()
        {
            if (!_settings.Voxel || _firePoint == null)
                return;

            Vector3 origin = _firePoint.position;
            Vector3 forward = _firePoint.forward;
            Vector3 right = _firePoint.right;
            Vector3 up = _firePoint.up;
            VoxelMuzzleSmokeSettings s = _settings;
            _shotNumber++;

            float length = VoxelMuzzleSmokeUseCase.JetLength(s);
            float tipRadius = VoxelMuzzleSmokeUseCase.TipRadius(s);
            if (s.ReactToWorld)
                length = VoxelMuzzleSmokeUseCase.ShortenToWall(length, tipRadius,
                    VoxelPuffField.Reach(origin, forward, VoxelMuzzleSmokeUseCase.ReachProbe(length, tipRadius)));
            for (int i = 0; i < s.Cubes; i++)
            {
                VoxelMuzzleSmokeUseCase.JetCube cube = VoxelMuzzleSmokeUseCase.MakeJetCube(s, length, tipRadius, forward, right, up);
                int c = Spawn(origin, cube.Velocity, cube.Life, cube.Size);
                _start[c] = origin;
                _offset[c] = cube.Local;
                _extend[c] = cube.Extend;
                _burst[c] = cube.Burst;
            }

            _wispLeft = s.WispTime;
            _wispCarry = 0f;
        }

        /// <summary>A cube drifting freely from the start (the jet sets its own phase after); its slot.</summary>
        private int Spawn(Vector3 position, Vector3 velocity, float life, float size)
        {
            int i = VfxUseCase.TakeSlot(ref _count, MAX);
            _position[i] = position;
            _velocity[i] = velocity;
            _age[i] = 0f;
            _life[i] = VoxelMuzzleSmokeUseCase.ClampLife(life);
            _size[i] = size;
            _extend[i] = 0f;
            _burst[i] = 0f;
            _shot[i] = _shotNumber; // The wisp after a shot belongs to that shot too.
            return i;
        }

        private static readonly ProfilerMarker LateTickMarker = new("Smoke.Muzzle");

        public void LateTick(IEntity entity, float deltaTime)
        {
            using (LateTickMarker.Auto())
                Step(deltaTime);
        }

        private void Step(float deltaTime)
        {
            VoxelMuzzleSmokeSettings s = _settings;

            if (_wispLeft > 0f && _firePoint != null && s.WispTime > 0f)
            {
                int wisp = TimerUseCase.TakeWhole(ref _wispCarry,
                    VoxelMuzzleSmokeUseCase.WispOwed(_wispLeft, s.WispTime, s.WispRate, deltaTime));
                for (int k = 0; k < wisp; k++)
                {
                    VoxelMuzzleSmokeUseCase.WispCube(s, _firePoint.forward, out Vector3 v, out float life, out float size);
                    Spawn(_firePoint.position, v, life, size);
                }
                _wispLeft -= deltaTime;
            }

            if (_count == 0)
                return;

            if (s.ReactToWorld || s.ReactToTanks)
                VoxelPuffField.Apply(_position, _velocity, _size, _count, deltaTime, s.ReactToWorld, s.ReactToTanks, _extend,
                    _weapon, _shot, _shotNumber);

            // The cubes' frame in Burst (VoxelMuzzleSmokeStepJob): in C# it was 0.6 ms a frame under fire.
            Allocate();
            NativeArray<Vector3>.Copy(_position, _nPosition.Reinterpret<Vector3>(), _count);
            NativeArray<Vector3>.Copy(_velocity, _nVelocity.Reinterpret<Vector3>(), _count);
            NativeArray<float>.Copy(_age, _nAge, _count);
            NativeArray<float>.Copy(_life, _nLife, _count);
            NativeArray<float>.Copy(_size, _nSize, _count);
            NativeArray<Vector3>.Copy(_start, _nStart.Reinterpret<Vector3>(), _count);
            NativeArray<Vector3>.Copy(_offset, _nOffset.Reinterpret<Vector3>(), _count);
            NativeArray<float>.Copy(_extend, _nExtend, _count);
            NativeArray<float>.Copy(_burst, _nBurst, _count);
            NativeArray<int>.Copy(_shot, _nShot, _count);
            _nCount[0] = _count;

            new VoxelMuzzleSmokeStepJob
            {
                DeltaTime = deltaTime,
                Damp = SpringUseCase.Decay(deltaTime, s.Drag),
                Rise = new float3(0f, s.Rise * deltaTime, 0f),
                Grid = s.Grid,
                Creep = s.Creep,
                BurstCreep = s.BurstCreep,
                BurstSwell = s.BurstSwell,
                EjectSharpness = s.EjectSharpness,
                Opacity = s.Opacity,
                FadeStart = s.FadeStart,
                HotTime = s.HotTime,
                HotColor = (Vector4)(s.HotColor * s.HotGlow),
                SmokeColor = (Vector4)s.SmokeColor,
                FadeColor = (Vector4)s.FadeColor,
                Count = _nCount,
                Position = _nPosition,
                Velocity = _nVelocity,
                Age = _nAge,
                Life = _nLife,
                Size = _nSize,
                Start = _nStart,
                Offset = _nOffset,
                Extend = _nExtend,
                Burst = _nBurst,
                Shot = _nShot,
                Matrices = _nMatrices,
                Colors = _nColors
            }.RunNow();

            _count = _nCount[0];
            NativeArray<Vector3>.Copy(_nPosition.Reinterpret<Vector3>(), _position, _count);
            NativeArray<Vector3>.Copy(_nVelocity.Reinterpret<Vector3>(), _velocity, _count);
            NativeArray<float>.Copy(_nAge, _age, _count);
            NativeArray<float>.Copy(_nLife, _life, _count);
            NativeArray<float>.Copy(_nSize, _size, _count);
            NativeArray<Vector3>.Copy(_nStart.Reinterpret<Vector3>(), _start, _count);
            NativeArray<Vector3>.Copy(_nOffset.Reinterpret<Vector3>(), _offset, _count);
            NativeArray<float>.Copy(_nExtend, _extend, _count);
            NativeArray<float>.Copy(_nBurst, _burst, _count);
            NativeArray<int>.Copy(_nShot, _shot, _count);

            if (_count == 0)
                return;

            s_mesh ??= BuildCubeMesh();
            s_material ??= LoadMaterial();
            _block ??= new MaterialPropertyBlock();
            for (int start = 0; start < _count; start += BATCH)
            {
                int n = Mathf.Min(BATCH, _count - start);
                NativeArray<Matrix4x4>.Copy(_nMatrices, start, _batchMatrices, 0, n);
                NativeArray<Vector4>.Copy(_nColors, start, _batchColors, 0, n);
                _block.SetVectorArray(InstanceColorId, _batchColors);
                Graphics.DrawMeshInstanced(s_mesh, 0, s_material, _batchMatrices, n, _block, ShadowCastingMode.Off, false);
            }
        }

        private void Allocate()
        {
            if (_nPosition.IsCreated)
                return;
            _nPosition = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nVelocity = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nAge = new NativeArray<float>(MAX, Allocator.Persistent);
            _nLife = new NativeArray<float>(MAX, Allocator.Persistent);
            _nSize = new NativeArray<float>(MAX, Allocator.Persistent);
            _nStart = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nOffset = new NativeArray<float3>(MAX, Allocator.Persistent);
            _nExtend = new NativeArray<float>(MAX, Allocator.Persistent);
            _nBurst = new NativeArray<float>(MAX, Allocator.Persistent);
            _nShot = new NativeArray<int>(MAX, Allocator.Persistent);
            _nCount = new NativeArray<int>(1, Allocator.Persistent);
            _nMatrices = new NativeArray<Matrix4x4>(MAX, Allocator.Persistent);
            _nColors = new NativeArray<Vector4>(MAX, Allocator.Persistent);
        }

        private void Release()
        {
            if (!_nPosition.IsCreated)
                return;
            _nPosition.Dispose();
            _nVelocity.Dispose();
            _nAge.Dispose();
            _nLife.Dispose();
            _nSize.Dispose();
            _nStart.Dispose();
            _nOffset.Dispose();
            _nExtend.Dispose();
            _nBurst.Dispose();
            _nShot.Dispose();
            _nCount.Dispose();
            _nMatrices.Dispose();
            _nColors.Dispose();
        }

        internal static Material LoadMaterial() => LoadMaterial(out _);

        /// <summary>
        /// The puff material, instanced: the asset, else a material made here (<paramref name="made"/>: a copy the caller
        /// owns and destroys).
        /// </summary>
        internal static Material LoadMaterial(out bool made)
        {
            Material asset = Resources.Load<Material>(MATERIAL);
            Material material = asset != null ? asset : new Material(Shader.Find("Game/VoxelPuff"));
            if (!material.enableInstancing)
                material = new Material(material) { enableInstancing = true };
            made = material != asset;
            return material;
        }

        /// <summary>A unit cube with white vertex colours (the Voxel shader multiplies by them).</summary>
        internal static Mesh BuildCubeMesh()
        {
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var colors = new Color32[24];
            var triangles = new int[36];
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int f = 0; f < 6; f++)
            {
                Vector3 a = n[f];
                Vector3 u = Mathf.Abs(a.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 w = Vector3.Cross(a, u);
                Vector3 c = a * 0.5f;
                int v = f * 4;
                vertices[v] = c - u * 0.5f - w * 0.5f;
                vertices[v + 1] = c + u * 0.5f - w * 0.5f;
                vertices[v + 2] = c + u * 0.5f + w * 0.5f;
                vertices[v + 3] = c - u * 0.5f + w * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    normals[v + k] = a;
                    colors[v + k] = new Color32(255, 255, 255, 255);
                }
                // Winding chosen so the face points along a (clockwise seen from outside).
                int t = f * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = "VoxelMuzzleSmokeCube", vertices = vertices, normals = normals, colors32 = colors, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
