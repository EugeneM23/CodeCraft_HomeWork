using System.Collections.Generic;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// The air bomb's smoke as voxel cubes (the cannon's VoxelPuff look), shaped as a small mushroom cloud: a cap that
    /// rises and rolls as a ring (up through its middle, out over the top, down its rim), a stem that is drawn up into
    /// it, and a low skirt that runs out over the ground. The cubes come in lumps, so it reads as a billowing cloud.
    /// Each cube follows its place in that shape plus an offset of its own: shots, blasts and tanks push the offset
    /// through <see cref="VoxelPuffField"/> (a shot leaves a hole), and it heals back slowly.
    ///
    /// One object per blast, from a pool (<see cref="Warm"/>), back in it when its last cube is gone. The cubes' frame
    /// runs in Burst (<see cref="VoxelBlastSmokeStepJob"/>, <see cref="VoxelBlastSmokeDrawJob"/>): in C# an air
    /// strike's clouds took 1.2 ms a frame (perf-check 2026-11-22).
    /// </summary>
    public sealed class VoxelBlastSmoke : MonoBehaviour
    {
        private const int MAX = 900;
        private const int CAP = 320;
        private const int STEM = 160;
        private const float LIFETIME = 6f; // the user: gone twice as fast (was 12)
        private const float CLEARER = 0.75f; // the user: 25 % more see-through
        private const float GRID = 0.1f;

        /// <summary>How fast (1/s) the push of a shot or a tank dies down, and how fast its hole heals.</summary>
        private const float OFFSET_DRAG = 2.5f;
        private const float OFFSET_HEAL = 0.45f;

        private const byte ROLE_CAP = VoxelBlastSmokeStepJob.ROLE_CAP;
        private const byte ROLE_STEM = VoxelBlastSmokeStepJob.ROLE_STEM;
        private const byte ROLE_SKIRT = 2;

        /// <summary>Clouds made at the level's start (CombatPoolPrewarm): an air strike sets six off at once.</summary>
        public const int WARM = 6;

        private static readonly int InstanceColorId = Shader.PropertyToID("_InstColor");
        private static readonly Stack<VoxelBlastSmoke> s_free = new();
        private static Mesh s_mesh;
        private static Material s_material;

        private static readonly float4 Dark = new(0.14f, 0.13f, 0.12f, 1f);
        private static readonly float4 Light = new(0.58f, 0.56f, 0.53f, 1f);
        private static readonly float4 Hot = new float4(1f, 0.5f, 0.15f, 1f) * 3f;

        // The shape: per cube its role and where in the shape it sits (fixed), its lump's scatter; then what moves.
        private NativeArray<byte> _role;
        private NativeArray<float> _phi;   // round the vertical axis
        private NativeArray<float> _theta; // round the cap's tube (rolls), or height in the stem
        private NativeArray<float> _tube;  // distance from the tube's core, 0..1
        private NativeArray<float> _spin;
        private NativeArray<float3> _lump;
        private NativeArray<float3> _position;
        private NativeArray<float3> _offset;
        private NativeArray<float3> _velocity;
        private NativeArray<float3> _anchor;
        private NativeArray<float> _age;
        private NativeArray<float> _life;
        private NativeArray<float> _size;
        private NativeArray<float> _edge;
        private NativeArray<int> _count;
        private NativeArray<Matrix4x4> _drawMatrices;
        private NativeArray<Vector4> _drawColors;

        // What VoxelPuffField pushes (it takes managed arrays) and what DrawMeshInstanced takes.
        private readonly Vector3[] _fieldPosition = new Vector3[MAX];
        private readonly Vector3[] _fieldVelocity = new Vector3[MAX];
        private readonly float[] _fieldEdge = new float[MAX];
        private readonly Matrix4x4[] _matrices = new Matrix4x4[MAX];
        private readonly Vector4[] _colors = new Vector4[MAX];

        private MaterialPropertyBlock _block;
        private Vector3 _origin;
        private float _radius;
        private float _time;
        private Vector2 _drift;

        // Each blast's own cloud: its height, widths, lean and a lopsided outline (two waves round the axis).
        private float _height;
        private float _capWidth;
        private float _stemWidth;
        private float _skirtReach;
        private float _rise;
        private Vector2 _tilt;
        private Vector4 _waves; // cap wave: amplitude, phase; skirt wave: amplitude, phase
        private int _lobes;

        /// <summary>Live cubes (0 once it is back in the pool).</summary>
        public int Count => _count.IsCreated ? _count[0] : 0;

        /// <summary>Clouds waiting in the pool.</summary>
        public static int Pooled
        {
            get
            {
                int n = 0;
                foreach (VoxelBlastSmoke smoke in s_free)
                    if (smoke != null)
                        n++;
                return n;
            }
        }

        /// <summary>Sets the smoke of a blast of <paramref name="radius"/> metres off at <paramref name="point"/>.</summary>
        public static VoxelBlastSmoke Spawn(Vector3 point, float radius)
        {
            // From the pool: a new one is ~170 KB of arrays (garbage a blast before the pool, perf-check 2026-11-22).
            VoxelBlastSmoke smoke = null;
            while (s_free.Count > 0 && smoke == null)
                smoke = s_free.Pop();
            if (smoke == null)
                smoke = Make();
            smoke.transform.position = point;
            smoke.gameObject.SetActive(true);
            smoke.Burst(point, Mathf.Max(1f, radius));
            return smoke;
        }

        /// <summary>Fills the pool up to <see cref="WARM"/> clouds, made and put away at once.</summary>
        public static void Warm()
        {
            for (int i = Pooled; i < WARM; i++)
            {
                VoxelBlastSmoke smoke = Make();
                smoke.gameObject.SetActive(false);
                s_free.Push(smoke);
            }
        }

        private static VoxelBlastSmoke Make()
        {
            var smoke = new GameObject("<VoxelBlastSmoke>").AddComponent<VoxelBlastSmoke>();
            smoke.Allocate();
            return smoke;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => s_free.Clear();

        private void Allocate()
        {
            if (_role.IsCreated)
                return;
            _role = new NativeArray<byte>(MAX, Allocator.Persistent);
            _phi = new NativeArray<float>(MAX, Allocator.Persistent);
            _theta = new NativeArray<float>(MAX, Allocator.Persistent);
            _tube = new NativeArray<float>(MAX, Allocator.Persistent);
            _spin = new NativeArray<float>(MAX, Allocator.Persistent);
            _lump = new NativeArray<float3>(MAX, Allocator.Persistent);
            _position = new NativeArray<float3>(MAX, Allocator.Persistent);
            _offset = new NativeArray<float3>(MAX, Allocator.Persistent);
            _velocity = new NativeArray<float3>(MAX, Allocator.Persistent);
            _anchor = new NativeArray<float3>(MAX, Allocator.Persistent);
            _age = new NativeArray<float>(MAX, Allocator.Persistent);
            _life = new NativeArray<float>(MAX, Allocator.Persistent);
            _size = new NativeArray<float>(MAX, Allocator.Persistent);
            _edge = new NativeArray<float>(MAX, Allocator.Persistent);
            _count = new NativeArray<int>(1, Allocator.Persistent);
            _drawMatrices = new NativeArray<Matrix4x4>(MAX, Allocator.Persistent);
            _drawColors = new NativeArray<Vector4>(MAX, Allocator.Persistent);
        }

        private void OnDestroy()
        {
            if (!_role.IsCreated)
                return;
            _role.Dispose();
            _phi.Dispose();
            _theta.Dispose();
            _tube.Dispose();
            _spin.Dispose();
            _lump.Dispose();
            _position.Dispose();
            _offset.Dispose();
            _velocity.Dispose();
            _anchor.Dispose();
            _age.Dispose();
            _life.Dispose();
            _size.Dispose();
            _edge.Dispose();
            _count.Dispose();
            _drawMatrices.Dispose();
            _drawColors.Dispose();
        }

        private void Burst(Vector3 point, float radius)
        {
            Allocate();
            _time = 0f;
            _origin = point;
            _radius = radius;
            _drift = Random.insideUnitCircle * 0.25f; // a light wind leans the cloud a little
            _height = Random.Range(0.8f, 1.2f);
            _capWidth = Random.Range(0.75f, 1.3f);
            _stemWidth = Random.Range(0.7f, 1.35f);
            _skirtReach = Random.Range(0.8f, 1.2f);
            _rise = Random.Range(0.8f, 1.25f);
            _tilt = Random.insideUnitCircle * Random.Range(0.05f, 0.22f); // the cap sits off the stem's axis
            _lobes = Random.Range(2, 4);
            _waves = new Vector4(Random.Range(0.1f, 0.3f), Random.Range(0f, 6.3f), Random.Range(0.12f, 0.35f), Random.Range(0f, 6.3f));
            _count[0] = MAX;

            // Lumps: cubes share a lump's place and scatter round it, so the cloud is made of billows.
            int i = 0;
            while (i < CAP)
            {
                float phi = Random.Range(0f, Mathf.PI * 2f);
                float theta = Random.Range(0f, Mathf.PI * 2f);
                float tube = Random.Range(0.35f, 1f);
                float spin = Random.Range(0.8f, 1.2f);
                float lump = Random.Range(0.35f, 0.6f) * radius / 3.4f;
                int n = Mathf.Min(Random.Range(8, 16), CAP - i);
                for (int k = 0; k < n; k++, i++)
                    Seed(i, ROLE_CAP, phi, theta, tube, spin, Random.insideUnitSphere * lump);
            }

            while (i < CAP + STEM)
            {
                float phi = Random.Range(0f, Mathf.PI * 2f);
                float height = Random.Range(0.05f, 0.95f);
                float tube = Random.Range(0.2f, 1f);
                float lump = Random.Range(0.25f, 0.45f) * radius / 3.4f;
                int n = Mathf.Min(Random.Range(6, 12), CAP + STEM - i);
                for (int k = 0; k < n; k++, i++)
                    Seed(i, ROLE_STEM, phi, height, tube, Random.Range(0.8f, 1.2f), Random.insideUnitSphere * lump);
            }

            while (i < MAX)
            {
                float phi = Random.Range(0f, Mathf.PI * 2f);
                float reach = Mathf.Sqrt(Random.Range(0.02f, 1f));
                float lump = Random.Range(0.45f, 0.8f) * radius / 3.4f;
                int n = Mathf.Min(Random.Range(6, 12), MAX - i);
                for (int k = 0; k < n; k++, i++)
                    Seed(i, ROLE_SKIRT, phi, Random.Range(0f, 1f), reach, Random.Range(0.8f, 1.2f), Random.insideUnitSphere * lump);
            }

            // Every cube at its place in the shape at the blast's moment.
            Step(0f);
        }

        private void Seed(int i, byte role, float phi, float theta, float tube, float spin, Vector3 lump)
        {
            _role[i] = role;
            _phi[i] = phi + Random.Range(-0.12f, 0.12f);
            _theta[i] = theta;
            _tube[i] = tube;
            _spin[i] = spin;
            _lump[i] = lump;
            _offset[i] = float3.zero;
            _velocity[i] = float3.zero;
            _age[i] = 0f;
            _life[i] = role switch
            {
                ROLE_CAP => LIFETIME * Random.Range(0.75f, 1f),
                ROLE_STEM => LIFETIME * Random.Range(0.6f, 0.9f),
                _ => LIFETIME * Random.Range(0.6f, 0.95f)
            };
            _size[i] = role == ROLE_STEM ? Random.Range(0.25f, 0.45f) : Random.Range(0.35f, 0.6f);
        }

        private void Step(float dt)
        {
            new VoxelBlastSmokeStepJob
            {
                Origin = _origin,
                Radius = _radius,
                Height = _height,
                CapWidth = _capWidth,
                StemWidth = _stemWidth,
                SkirtReach = _skirtReach,
                Rise = _rise,
                Drift = _drift,
                Tilt = _tilt,
                Waves = _waves,
                Lobes = _lobes,
                Time = _time,
                DeltaTime = dt,
                Count = _count,
                Role = _role,
                Phi = _phi,
                Theta = _theta,
                Tube = _tube,
                Spin = _spin,
                Lump = _lump,
                Offset = _offset,
                Velocity = _velocity,
                Anchor = _anchor,
                Position = _position,
                Age = _age,
                Life = _life,
                Size = _size,
                Edge = _edge
            }.RunNow();
        }

        // perf-ok: one per live cloud (a handful at most), pooled; the cubes' work runs in Burst.
        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;
            _time += dt;

            Step(dt);
            int count = _count[0];
            if (count == 0)
            {
                // Back to the pool (a Unity-null entry, from a scene unload, is skipped in Spawn).
                gameObject.SetActive(false);
                s_free.Push(this);
                return;
            }

            // Shots, blasts and tanks push the cubes as they are drawn (their swollen size, so a shot's hole shows).
            _position.Reinterpret<Vector3>().CopyTo(_fieldPosition);
            _velocity.Reinterpret<Vector3>().CopyTo(_fieldVelocity);
            _edge.CopyTo(_fieldEdge);
            VoxelPuffField.Apply(_fieldPosition, _fieldVelocity, _fieldEdge, count, dt, false, true);
            _position.Reinterpret<Vector3>().CopyFrom(_fieldPosition);
            _velocity.Reinterpret<Vector3>().CopyFrom(_fieldVelocity);

            new VoxelBlastSmokeDrawJob
            {
                Origin = _origin,
                Radius = _radius,
                DeltaTime = dt,
                Drag = OFFSET_DRAG,
                Heal = OFFSET_HEAL,
                Grid = GRID,
                Clearer = CLEARER,
                Hot = Hot,
                Dark = Dark,
                Light = Light,
                Count = count,
                Role = _role,
                Anchor = _anchor,
                Age = _age,
                Life = _life,
                Edge = _edge,
                Position = _position,
                Velocity = _velocity,
                Offset = _offset,
                Matrices = _drawMatrices,
                Colors = _drawColors
            }.RunNow();

            Draw(count);
        }

        private void Draw(int count)
        {
            s_mesh ??= TankVoxelMuzzleSmokeBehaviour.BuildCubeMesh();
            s_material ??= TankVoxelMuzzleSmokeBehaviour.LoadMaterial();
            _block ??= new MaterialPropertyBlock();

            NativeArray<Matrix4x4>.Copy(_drawMatrices, _matrices, count);
            NativeArray<Vector4>.Copy(_drawColors, _colors, count);
            _block.SetVectorArray(InstanceColorId, _colors);
            Graphics.DrawMeshInstanced(s_mesh, 0, s_material, _matrices, count, _block, ShadowCastingMode.Off, false);
        }
    }
}
