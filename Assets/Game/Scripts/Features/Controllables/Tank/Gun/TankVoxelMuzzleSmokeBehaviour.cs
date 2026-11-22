using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// Experiment: the cannon's smoke drawn as see-through voxel cubes (Game/VoxelPuff, instanced). A shot
    /// spits a jet along the barrel: thin at the muzzle, fattening towards the far end, where the
    /// biggest, densest blob sits. Every cube flies from the muzzle to its place in that shape over
    /// ExtendTime, then drifts: settling, creeping apart, thinning away. A thin wisp of small cubes
    /// then keeps leaking from the barrel. Cubes stay in world space; the wisp follows the barrel.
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

            float length = Mathf.Max(0.1f, s.JetLength);
            float tipRadius = Mathf.Max(0.01f, s.RadiusEnd);
            if (s.ReactToWorld)
            {
                // A wall ahead: the jet ends short of it, the cap bursting against it.
                float reach = VoxelPuffField.Reach(origin, forward, length + tipRadius * 0.6f);
                length = Mathf.Max(0.3f, Mathf.Min(length, reach - tipRadius * 0.6f));
            }
            for (int i = 0; i < s.Cubes; i++)
            {
                float along; // 0 at the muzzle, 1 at the far end.
                Vector3 local;
                Vector3 outward; // Where it bursts to.
                if (Random.value < s.TipShare)
                {
                    // The mushroom's cap: a ball round the far end, flattened along the barrel, its
                    // centre a little short of the end. It bursts out across the axis, the brim
                    // rolling back towards the muzzle.
                    Vector3 ball = Random.insideUnitSphere * tipRadius;
                    float axial = Vector3.Dot(ball, forward);
                    Vector3 across = ball - forward * axial;
                    local = forward * (length - tipRadius * 0.3f + axial * s.CapFlatten) + across;
                    along = 1f;
                    Vector3 side = across.sqrMagnitude > 1e-6f ? across.normalized
                        : (right * Random.Range(-1f, 1f) + up * Random.Range(-1f, 1f)).normalized;
                    // Out at the rim most (the cap's edge rolls), less in the middle.
                    float rim = Mathf.Clamp01(across.magnitude / tipRadius);
                    outward = (side * (1f - s.CapCurl * rim) - forward * (s.CapCurl * rim)).normalized;
                }
                else
                {
                    // The spindle: more cubes further out, its radius swelling late.
                    along = Mathf.Pow(Random.value, 1f / (1f + Mathf.Max(0f, s.DensityToEnd)));
                    float radius = Mathf.Lerp(s.RadiusMuzzle, tipRadius, Mathf.Pow(along, Mathf.Max(0.1f, s.Taper)));
                    Vector2 disc = Random.insideUnitCircle * radius;
                    local = forward * (length * along) + right * disc.x + up * disc.y;
                    Vector3 off = right * disc.x + up * disc.y;
                    outward = off.sqrMagnitude > 1e-6f ? off.normalized : Random.onUnitSphere;
                }

                float size = Mathf.Lerp(s.SizeMuzzle, s.SizeEnd, along) * Random.Range(0.75f, 1.25f);
                // The far end arrives last: the jet stretches out.
                float extend = Mathf.Max(0.02f, s.ExtendTime * Mathf.Lerp(0.25f, 1f, along) * Random.Range(0.85f, 1.15f));
                // What it keeps afterwards: on along the jet, out from its axis.
                Vector3 radial = local - forward * Vector3.Dot(local, forward);
                Vector3 residual = (forward + radial.normalized * 0.6f).normalized * (s.ResidualSpeed * Random.Range(0.5f, 1.5f));

                // The burst: out from the axis (from the blob's centre at the end) and up, strongest at the end.
                float burst = Mathf.Lerp(s.BurstAtMuzzle, 1f, Mathf.Pow(along, Mathf.Max(0f, s.BurstGrowth)));
                Vector3 burstDir = (outward * (1f - s.BurstUp) + Vector3.up * s.BurstUp).normalized;
                residual += burstDir * (s.Burst * burst * Random.Range(0.5f, 1.3f));

                int c = Spawn(origin, residual, s.Lifetime * Random.Range(0.6f, 1f), size);
                _start[c] = origin;
                _offset[c] = local;
                _extend[c] = extend;
                _burst[c] = burst;
            }

            _wispLeft = s.WispTime;
            _wispCarry = 0f;
        }

        /// <summary>A cube drifting freely from the start (the jet sets its own phase after); its slot.</summary>
        private int Spawn(Vector3 position, Vector3 velocity, float life, float size)
        {
            int i;
            if (_count < MAX)
                i = _count++;
            else
                i = Random.Range(0, MAX); // Full: a random old cube makes room.

            _position[i] = position;
            _velocity[i] = velocity;
            _age[i] = 0f;
            _life[i] = Mathf.Max(0.05f, life);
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
                float share = _wispLeft / s.WispTime;
                _wispCarry += s.WispRate * share * deltaTime;
                while (_wispCarry >= 1f)
                {
                    _wispCarry -= 1f;
                    Vector3 v = _firePoint.forward * Random.Range(0.3f, 0.9f) + Vector3.up * Random.Range(0.2f, 0.6f)
                        + Random.insideUnitSphere * 0.15f;
                    Spawn(_firePoint.position, v, s.Lifetime * Random.Range(0.4f, 0.7f),
                        s.WispSize * Random.Range(0.7f, 1.3f));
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
                Damp = Mathf.Exp(-s.Drag * deltaTime),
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

        internal static Material LoadMaterial()
        {
            Material material = Resources.Load<Material>(MATERIAL);
            if (material == null)
                material = new Material(Shader.Find("Game/VoxelPuff"));
            if (!material.enableInstancing)
                material = new Material(material) { enableInstancing = true };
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
