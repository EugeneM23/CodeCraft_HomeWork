using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Game.Voxels
{
    /// <summary>
    /// Prototype: voxel water in a pond. A level rectangle (centred on the transform, its y the still water's level) is
    /// cut into columns one voxel across; the ones over ground lower than the level are water. Their tops move as a height
    /// field (waves spread, bounce off the shore and settle; still when nothing stirs it), drawn as one mesh of cell tops in
    /// steps of a few centimetres and the steps between them, glossy and a little see-through (Game/VoxelWater). Splashes throw voxel drops of its own
    /// that fly, fall back and ring the water where they land.
    ///
    /// What disturbs it: <see cref="Splash"/> (a shell, a bullet: <see cref="Cross"/>; anything that drops in), and the
    /// rigid bodies standing in it (the tank): their hulls push the water aside, the water holds them back a little and
    /// they throw bow spray and wake. Wave, drop and drawing loops are Burst jobs run from here (in Game.Voxels).
    /// Nothing in it is a GameObject per cell; it needs only the ground under it (colliders) when it is built.
    /// </summary>
    public sealed class VoxelWater : MonoBehaviour, IVoxelLateUpdate
    {
        private const int BATCH = 1023;
        private const float STEP = 1f / 60f;
        private const int MAX_DROPS = 6000;

        [Tooltip("Size (m) of the water's rectangle, X and Z, centred on the transform. Its y is the still water's level.")]
        [SerializeField] private Vector2 _size = new(12f, 8f);
        [Tooltip("Edge (m) of a column: the world's voxel.")]
        [SerializeField] private float _cell = 0.1f;
        [Tooltip("The tops are drawn in steps this high (m): blocky like the voxels round it.")]
        [SerializeField] private float _heightStep = 0.025f;
        [Tooltip("A cell is water where the ground lies at least this far (m) under the level.")]
        [SerializeField] private float _minDepth = 0.03f;
        [Tooltip("How far waves run per step: higher is faster (stable under 0.5).")]
        [SerializeField] private float _waveSpeed = 0.35f;
        [Tooltip("Share of a wave's speed kept each step (1/60 s).")]
        [SerializeField] private float _damping = 0.985f;
        [Tooltip("Height (m) of the slow swell that always runs over it: 0, a bog lies still until something stirs it (the user).")]
        [SerializeField] private float _swell = 0f;
        [Tooltip("How hard the water holds back a body fully in it (1/s of its horizontal speed).")]
        [SerializeField] private float _drag = 0.55f;
        [Tooltip("What the ground is: rays down from over the water look for it.")]
        [SerializeField] private LayerMask _groundMask = ~((1 << 2) | (1 << 12) | (1 << 15) | (1 << 16));
        [Tooltip("Build on Start (a water put in a scene by hand); off when a script digs the ground first and calls Build.")]
        [SerializeField] private bool _buildOnStart = true;

        [Header("Look")]
        [SerializeField] private Color _shallow = new(0.27f, 0.2f, 0.11f, 0.97f);
        [SerializeField] private Color _deep = new(0.13f, 0.11f, 0.06f, 0.99f);
        [SerializeField] private Color _foam = new(0.42f, 0.36f, 0.24f, 0.95f);
        [SerializeField] private Color _dropColor = new(0.36f, 0.31f, 0.21f, 0.92f);

        private struct Drop
        {
            public float3 Position;
            public float3 Velocity;
            public float Size;
            public float Life;
        }

        private int _nx, _nz;
        private float3 _origin; // the corner cell's centre, at the level
        private NativeArray<float> _h, _v, _foamAmount, _floor, _depth;
        private NativeArray<byte> _inside;
        private NativeArray<float4> _texels;
        private NativeArray<float> _tops;
        private NativeArray<SurfaceVertex> _vertices;
        private NativeArray<uint> _indices;
        private Mesh _surface;
        private NativeReference<int> _columnCount;
        private NativeList<Drop> _drops;
        private NativeArray<float4x4> _dropMatrices;
        private NativeReference<int> _dropCount;
        private bool _built;
        private float _carry;
        private float _time;
        private float _drizzleDebt;

        private Texture2D _texture;
        private Mesh _mesh;
        private Material _columnMaterial;
        private Material _dropMaterial;

        private readonly Dictionary<Rigidbody, BodyState> _bodies = new();
        private readonly List<Rigidbody> _gone = new();
        private static readonly Collider[] s_overlap = new Collider[512];
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];
        private static readonly List<VoxelWater> s_all = new();

        private sealed class BodyState
        {
            public Bounds Local;
            public bool Seen;
            public float Submerged;
            public float SprayDebt;
            public float WakeDebt;
        }

        /// <summary>Every water that is built.</summary>
        public static IReadOnlyList<VoxelWater> All => s_all;

        /// <summary>The still water's level (m, world).</summary>
        public float Level => transform.position.y;

        public bool IsBuilt => _built;

        /// <summary>Size (m) of the rectangle, X and Z.</summary>
        public Vector2 Size => _size;

        /// <summary>Little rings from rain: drops a second on each square metre (0: none).</summary>
        public float Drizzle { get; set; }

        /// <summary>Sets the rectangle before <see cref="Build"/> (a water made by code).</summary>
        public void Configure(Vector2 size, float cell, bool buildOnStart)
        {
            _size = size;
            _cell = cell;
            _buildOnStart = buildOnStart;
        }

        private System.Collections.IEnumerator Start()
        {
            if (!_buildOnStart)
                yield break;
            // Voxel ground gets its colliders a little after load: wait until a ray finds it.
            for (int i = 0; i < 60 && !_built; i++)
            {
                if (Physics.Raycast(transform.position + Vector3.up * 5f, Vector3.down, 20f, _groundMask, QueryTriggerInteraction.Ignore))
                {
                    Build();
                    yield break;
                }
                yield return new WaitForSeconds(0.25f);
            }
        }

        /// <summary>
        /// Looks at the ground under every column (rays) and starts the water: the columns over ground lower than the
        /// level are water, the rest stay dry. Call again after the ground changed under it.
        /// </summary>
        public void Build()
        {
            Release();
            _nx = Mathf.Max(2, Mathf.RoundToInt(_size.x / _cell));
            _nz = Mathf.Max(2, Mathf.RoundToInt(_size.y / _cell));
            int n = _nx * _nz;
            Vector3 p = transform.position;
            _origin = new float3(p.x - (_nx - 1) * 0.5f * _cell, p.y, p.z - (_nz - 1) * 0.5f * _cell);

            _h = new NativeArray<float>(n, Allocator.Persistent);
            _v = new NativeArray<float>(n, Allocator.Persistent);
            _foamAmount = new NativeArray<float>(n, Allocator.Persistent);
            _floor = new NativeArray<float>(n, Allocator.Persistent);
            _depth = new NativeArray<float>(n, Allocator.Persistent);
            _inside = new NativeArray<byte>(n, Allocator.Persistent);
            _texels = new NativeArray<float4>(n, Allocator.Persistent);
            _tops = new NativeArray<float>(n, Allocator.Persistent);
            _vertices = new NativeArray<SurfaceVertex>(n * 20, Allocator.Persistent);
            _indices = new NativeArray<uint>(n * 30, Allocator.Persistent);
            _columnCount = new NativeReference<int>(Allocator.Persistent);
            _drops = new NativeList<Drop>(MAX_DROPS, Allocator.Persistent);
            _dropMatrices = new NativeArray<float4x4>(MAX_DROPS, Allocator.Persistent);
            _dropCount = new NativeReference<int>(Allocator.Persistent);

            var commands = new NativeArray<RaycastCommand>(n, Allocator.TempJob);
            var hits = new NativeArray<RaycastHit>(n, Allocator.TempJob);
            var query = new QueryParameters(_groundMask, false, QueryTriggerInteraction.Ignore, false);
            for (int z = 0; z < _nz; z++)
            for (int x = 0; x < _nx; x++)
            {
                float3 c = CellCentre(x, z);
                commands[x + _nx * z] = new RaycastCommand(new Vector3(c.x, Level + 4f, c.z), Vector3.down, query, 12f);
            }
            RaycastCommand.ScheduleBatch(commands, hits, 64, 1).Complete();
            int wet = 0;
            for (int i = 0; i < n; i++)
            {
                RaycastHit hit = hits[i];
                bool found = hit.colliderEntityId != EntityId.None;
                float y = found ? hit.point.y : Level - 1f;
                _floor[i] = y;
                bool water = y < Level - _minDepth;
                _inside[i] = (byte)(water ? 1 : 0);
                if (water)
                    wet++;
            }
            commands.Dispose();
            hits.Dispose();

            // The depth the colour goes by, smoothed over half a metre: the bottom's voxel terraces do not band the water.
            const int BLUR = 5;
            for (int z = 0; z < _nz; z++)
            for (int x = 0; x < _nx; x++)
            {
                float sum = 0f;
                int count = 0;
                for (int dz = -BLUR; dz <= BLUR; dz++)
                for (int dx = -BLUR; dx <= BLUR; dx++)
                {
                    int xx = x + dx, zz = z + dz;
                    if (xx < 0 || zz < 0 || xx >= _nx || zz >= _nz)
                        continue;
                    sum += math.max(0f, Level - _floor[xx + _nx * zz]);
                    count++;
                }
                _depth[x + _nx * z] = sum / count;
            }

            CreateLook();
            _built = true;
            if (!s_all.Contains(this))
                s_all.Add(this);
            Debug.Log($"[VoxelWater] {name}: {_nx}x{_nz} cells, {wet} of them water, level {Level:F2}");
        }

        private float3 CellCentre(int x, int z) => _origin + new float3(x * _cell, 0f, z * _cell);

        private bool CellOf(Vector3 p, out int x, out int z)
        {
            x = Mathf.RoundToInt((p.x - _origin.x) / _cell);
            z = Mathf.RoundToInt((p.z - _origin.z) / _cell);
            return x >= 0 && z >= 0 && x < _nx && z < _nz;
        }

        /// <summary>Is <paramref name="p"/> (its x and z) over water?</summary>
        public bool IsWater(Vector3 p) => _built && CellOf(p, out int x, out int z) && _inside[x + _nx * z] != 0;

        /// <summary>The water's top over <paramref name="p"/> (m, world), the waves in; the level where there is none.</summary>
        public float SurfaceY(Vector3 p) =>
            _built && CellOf(p, out int x, out int z) && _inside[x + _nx * z] != 0 ? Level + _h[x + _nx * z] : Level;

        // ---------- Disturbing it ----------

        /// <summary>
        /// Something went down through the surface of any water on its way from <paramref name="from"/> to
        /// <paramref name="to"/> (a shell, a bullet): it splashes there with <paramref name="power"/> (1 a tank shell).
        /// </summary>
        /// <returns>Whether it went into water.</returns>
        public static bool Cross(Vector3 from, Vector3 to, float power)
        {
            for (int i = 0; i < s_all.Count; i++)
            {
                VoxelWater w = s_all[i];
                float a = from.y - w.Level;
                float b = to.y - w.Level;
                if (a < 0f || b >= 0f)
                    continue;
                Vector3 p = Vector3.Lerp(from, to, a / (a - b));
                if (!w.IsWater(p))
                    continue;
                p.y = w.Level;
                w.Splash(p, power, to - from);
                return true;
            }
            return false;
        }

        /// <summary>
        /// A splash at <paramref name="at"/>: a dent in the water that runs out in rings, foam, a column of drops thrown up
        /// and a crown of them out to the sides. <paramref name="power"/> 1 is a tank shell's (a column some 4 m high),
        /// 0.1 a bullet's.
        /// </summary>
        /// <param name="way">Which way what fell in was going: the drops lean a little along it.</param>
        public void Splash(Vector3 at, float power, Vector3 way = default)
        {
            if (!_built || power <= 0f)
                return;
            float root = Mathf.Sqrt(power);
            Push(at, 0.2f + 0.55f * root, -0.35f * root, 0.9f);

            Vector3 lean = new Vector3(way.x, 0f, way.z);
            lean = lean.sqrMagnitude > 1e-4f ? lean.normalized : Vector3.zero;
            float g = -Physics.gravity.y;
            float height = 0.35f + 4f * power;
            float up = Mathf.Sqrt(2f * g * height);
            float size = Mathf.Lerp(0.05f, 0.1f, Mathf.Clamp01(power));

            // The column: drops thrown up, fast to slow, so it stands a moment and falls in on itself.
            int column = 6 + Mathf.RoundToInt(260f * power);
            for (int i = 0; i < column; i++)
            {
                Vector2 disc = Random.insideUnitCircle * (0.08f + 0.3f * root);
                float k = Mathf.Pow(Random.value, 0.6f);
                Vector3 v = Vector3.up * (up * Mathf.Lerp(0.3f, 1f, k)) + new Vector3(disc.x, 0f, disc.y) * 2.2f + lean * (0.6f * root);
                AddDrop(at + new Vector3(disc.x, 0.02f, disc.y), v, size * Random.Range(0.7f, 1.3f), 4f);
            }

            // The crown: a ring of drops out and up.
            int crown = 4 + Mathf.RoundToInt(160f * power);
            for (int i = 0; i < crown; i++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                var out_ = new Vector3(dir.x, 0f, dir.y);
                Vector3 v = out_ * (Random.Range(1.2f, 3.2f) * root) + Vector3.up * (Random.Range(1.5f, 3.8f) * root) + lean * root;
                AddDrop(at + out_ * (0.15f + 0.35f * root), v, size * Random.Range(0.6f, 1.1f), 3f);
            }
        }

        /// <summary>Pushes the water at <paramref name="at"/> down (negative) or up within <paramref name="radius"/> and leaves foam.</summary>
        public void Push(Vector3 at, float radius, float amount, float foam = 0f)
        {
            if (!_built)
                return;
            int r = Mathf.CeilToInt(radius / _cell);
            CellOf(at, out int cx, out int cz);
            for (int z = cz - r; z <= cz + r; z++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 1 || z < 1 || x >= _nx - 1 || z >= _nz - 1)
                    continue;
                int i = x + _nx * z;
                if (_inside[i] == 0)
                    continue;
                float d = math.length(new float2(x - cx, z - cz)) * _cell / radius;
                if (d > 1f)
                    continue;
                float w = 0.5f + 0.5f * Mathf.Cos(d * Mathf.PI);
                _v[i] += amount * w;
                _foamAmount[i] = math.min(1.5f, _foamAmount[i] + foam * w);
            }
        }

        /// <summary>Throws one drop of this water (a spray, a wake): it flies, falls back and rings the water where it lands.</summary>
        public void AddDrop(Vector3 at, Vector3 velocity, float size, float life = 3f)
        {
            if (!_built || _drops.Length >= MAX_DROPS)
                return;
            _drops.Add(new Drop { Position = at, Velocity = velocity, Size = size, Life = life });
        }

        // ---------- Ticking ----------

        private void OnEnable() => VoxelTicks.Add(this);

        private void OnDisable() => VoxelTicks.Remove(this);

        private void LateUpdate() // perf-ok: prototype; ticks itself without the game loop, draws (dt 0) under the pause
        {
            if (!VoxelTicks.Driven)
                VoxelLateUpdate(Time.deltaTime);
            else if (VoxelTicks.Paused)
                VoxelLateUpdate(0f);
        }

        public void VoxelLateUpdate(float deltaTime)
        {
            if (!_built)
                return;
            float dt = Mathf.Min(deltaTime, 0.05f);
            _time += dt;

            if (dt > 0f)
            {
                Bodies(dt);
                Rain(dt);
                _carry += dt;
                while (_carry >= STEP)
                {
                    _carry -= STEP;
                    new WaveJob
                    {
                        H = _h, V = _v, Foam = _foamAmount, Inside = _inside, Nx = _nx, Nz = _nz,
                        Speed = _waveSpeed, Damping = _damping, Dt = STEP
                    }.Run();
                }
            }

            new DropJob
            {
                Drops = _drops, Matrices = _dropMatrices, Count = _dropCount,
                H = _h, V = _v, Foam = _foamAmount, Inside = _inside, Floor = _floor,
                Origin = _origin, Cell = _cell, Nx = _nx, Nz = _nz,
                Gravity = Physics.gravity.y, Dt = dt
            }.Run();

            new SurfaceJob
            {
                H = _h, Foam = _foamAmount, Inside = _inside, Floor = _floor, Depth = _depth,
                Tops = _tops, Texels = _texels, Vertices = _vertices, Indices = _indices, Count = _columnCount,
                Origin = _origin, Cell = _cell, Nx = _nx, Nz = _nz,
                HeightStep = _heightStep, Swell = _swell, Time = _time
            }.Run();

            _texture.SetPixelData(_texels, 0);
            _texture.Apply(false, false);
            Draw();
        }

        /// <summary>Little rings where rain falls on it.</summary>
        private void Rain(float dt)
        {
            if (Drizzle <= 0f)
                return;
            _drizzleDebt += Drizzle * _size.x * _size.y * dt;
            while (_drizzleDebt >= 1f)
            {
                _drizzleDebt -= 1f;
                int i = Random.Range(0, _nx * _nz);
                if (_inside[i] != 0)
                    _v[i] -= 0.006f;
            }
        }

        // ---------- Bodies in it (the tank) ----------

        private void Bodies(float dt)
        {
            foreach (BodyState s in _bodies.Values)
                s.Seen = false;

            Vector3 centre = transform.position;
            int count = Physics.OverlapBoxNonAlloc(centre, new Vector3(_size.x * 0.5f, 1.2f, _size.y * 0.5f), s_overlap,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < count; k++)
            {
                Rigidbody body = s_overlap[k].attachedRigidbody;
                if (body == null)
                    continue;
                if (!_bodies.TryGetValue(body, out BodyState state))
                {
                    state = new BodyState { Local = LocalBounds(body) };
                    _bodies.Add(body, state);
                }
                if (state.Seen)
                    continue;
                state.Seen = true;
                Wade(body, state, dt);
            }

            _gone.Clear();
            foreach (KeyValuePair<Rigidbody, BodyState> pair in _bodies)
                if (!pair.Value.Seen || pair.Key == null)
                    _gone.Add(pair.Key);
            foreach (Rigidbody body in _gone)
                _bodies.Remove(body);
        }

        /// <summary>A body standing or moving in the water: it pushes the water aside, is held back and throws spray.</summary>
        private void Wade(Rigidbody body, BodyState state, float dt)
        {
            Transform t = body.transform;
            Bounds local = state.Local;
            Matrix4x4 toLocal = t.worldToLocalMatrix;
            Matrix4x4 toWorld = t.localToWorldMatrix;

            // The footprint's cells: the world box round the hull's corners.
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = toWorld.MultiplyPoint3x4(new Vector3(
                    (c & 1) == 0 ? local.min.x : local.max.x, (c & 2) == 0 ? local.min.y : local.max.y, (c & 4) == 0 ? local.min.z : local.max.z));
                min = Vector3.Min(min, corner);
                max = Vector3.Max(max, corner);
            }
            if (min.y > Level + 0.3f)
            {
                state.Submerged = 0f;
                return;
            }

            CellOf(min, out int x0, out int z0);
            CellOf(max, out int x1, out int z1);
            x0 = Mathf.Max(1, x0); z0 = Mathf.Max(1, z0);
            x1 = Mathf.Min(_nx - 2, x1); z1 = Mathf.Min(_nz - 2, z1);

            Vector3 velocity = body.linearVelocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            int wetCells = 0;
            float deepest = 0f;
            Vector3 up = t.up;
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int i = x + _nx * z;
                if (_inside[i] == 0)
                    continue;
                float3 c = CellCentre(x, z);
                Vector3 p = toLocal.MultiplyPoint3x4(new Vector3(c.x, Level, c.z));
                if (p.x < local.min.x || p.x > local.max.x || p.z < local.min.z || p.z > local.max.z)
                    continue;
                // The hull's bottom over this cell (the hull may be tilted).
                Vector3 bottomWorld = toWorld.MultiplyPoint3x4(new Vector3(p.x, local.min.y, p.z));
                float bottom = bottomWorld.y - Level;
                if (bottom >= 0.05f)
                    continue;
                wetCells++;
                deepest = Mathf.Max(deepest, -bottom);
                if (_h[i] <= bottom)
                    continue;
                // The water under the hull goes out to the sides and swells there: the bow wave and the wake.
                float excess = _h[i] - bottom;
                _h[i] = bottom;
                _v[i] = 0f;
                float share = excess * 0.25f;
                _v[i - 1] += share; _v[i + 1] += share; _v[i - _nx] += share; _v[i + _nx] += share;
                _foamAmount[i] = math.min(1.2f, _foamAmount[i] + speed * 0.04f);
            }

            float wasIn = state.Submerged;
            state.Submerged = wetCells > 0 ? Mathf.Clamp01(deepest / 0.5f) : 0f;
            if (wetCells == 0)
                return;

            // Into the water fast (dropped, thrown in): a splash the size of its fall.
            if (wasIn <= 0.01f && velocity.y < -1.5f)
            {
                Vector3 at = toWorld.MultiplyPoint3x4(local.center);
                at.y = Level;
                float size = Mathf.Clamp01(local.size.x * local.size.z / 8f);
                Splash(at, Mathf.Clamp(-velocity.y * 0.08f * (0.3f + size), 0.05f, 1.2f), velocity);
            }

            if (body.isKinematic)
                return;

            // Held back a little (the user: the tank slows a little in it).
            float keep = Mathf.Exp(-_drag * state.Submerged * dt);
            body.linearVelocity = new Vector3(velocity.x * keep, velocity.y, velocity.z * keep);
            body.angularVelocity *= Mathf.Exp(-_drag * 0.5f * state.Submerged * dt);

            if (speed < 0.6f)
                return;
            Spray(body, state, local, toWorld, velocity, speed, dt);
        }

        /// <summary>Bow spray off the front and churned water thrown back off the sides (the tracks).</summary>
        private void Spray(Rigidbody body, BodyState state, Bounds local, Matrix4x4 toWorld, Vector3 velocity, float speed, float dt)
        {
            Transform t = body.transform;
            Vector3 forward = t.forward;
            float ahead = Vector3.Dot(velocity, forward);
            float front = ahead >= 0f ? local.max.z : local.min.z;
            Vector3 heading = ahead >= 0f ? forward : -forward;
            Vector3 side = t.right;
            float deep = state.Submerged;

            // Bow: a sheet of drops thrown ahead and up off the front, out to both corners.
            state.SprayDebt += speed * speed * 7f * deep * dt;
            while (state.SprayDebt >= 1f)
            {
                state.SprayDebt -= 1f;
                float across = Random.Range(-1f, 1f);
                Vector3 at = toWorld.MultiplyPoint3x4(new Vector3(local.center.x + across * local.extents.x, local.min.y, front));
                at.y = Level + 0.03f;
                Vector3 v = heading * (speed * Random.Range(0.5f, 1.05f)) + side * (across * Random.Range(1f, 2.6f)) +
                            Vector3.up * Random.Range(1.2f, 2.2f + speed * 0.35f);
                AddDrop(at, v, Random.Range(0.06f, 0.11f), 2.5f);
            }

            // Wake: the tracks churn the water and throw it up and back along both sides.
            state.WakeDebt += speed * 18f * deep * dt;
            while (state.WakeDebt >= 1f)
            {
                state.WakeDebt -= 1f;
                float s = Random.value < 0.5f ? -1f : 1f;
                float along = Random.Range(local.min.z, local.max.z);
                Vector3 at = toWorld.MultiplyPoint3x4(new Vector3(local.center.x + s * local.extents.x, local.min.y, along));
                at.y = Level + 0.03f;
                Vector3 v = -heading * (speed * Random.Range(0.1f, 0.45f)) + side * (s * Random.Range(0.4f, 1.6f)) +
                            Vector3.up * Random.Range(0.8f, 2.4f);
                AddDrop(at, v, Random.Range(0.05f, 0.09f), 2f);
                Push(at, 0.25f, 0.02f, 0.25f);
            }
        }

        /// <summary>A body's solid colliders as one box in its own space.</summary>
        private static Bounds LocalBounds(Rigidbody body)
        {
            Transform t = body.transform;
            bool any = false;
            var b = new Bounds();
            foreach (Collider c in body.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || c.attachedRigidbody != body)
                    continue;
                if (c is BoxCollider box)
                {
                    Vector3 e = box.size * 0.5f;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = box.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                        Vector3 p = t.InverseTransformPoint(box.transform.TransformPoint(corner));
                        if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                        else b.Encapsulate(p);
                    }
                }
                else
                {
                    Bounds w = c.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 corner = new((i & 1) == 0 ? w.min.x : w.max.x, (i & 2) == 0 ? w.min.y : w.max.y, (i & 4) == 0 ? w.min.z : w.max.z);
                        Vector3 p = t.InverseTransformPoint(corner);
                        if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                        else b.Encapsulate(p);
                    }
                }
            }
            if (!any)
                return new Bounds(Vector3.zero, Vector3.one * 0.3f);
            // A vehicle stands on its origin (the tank: on raycast tracks under a hull box): down to it, the tracks go too.
            if (b.min.y > 0f && b.min.y < 1.2f)
                b.min = new Vector3(b.min.x * 1.1f, 0f, b.min.z);
            b.max = new Vector3(b.max.x * (b.max.x > 0f ? 1.1f : 1f), b.max.y, b.max.z);
            return b;
        }

        // ---------- Drawing ----------

        private static readonly int WaterTexId = Shader.PropertyToID("_WaterTex");
        private static readonly int WaterRectId = Shader.PropertyToID("_WaterRect");
        private static readonly int WaterTexelId = Shader.PropertyToID("_WaterTexel");
        private static readonly int ShallowId = Shader.PropertyToID("_Shallow");
        private static readonly int DeepId = Shader.PropertyToID("_Deep");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int DropModeId = Shader.PropertyToID("_DropMode");

        private void CreateLook()
        {
            _mesh ??= VoxelDebris.BuildCubeMesh();
            if (_surface == null)
            {
                _surface = new Mesh { name = "VoxelWater surface (runtime)", indexFormat = IndexFormat.UInt32 };
                _surface.MarkDynamic();
            }
            if (_texture == null || _texture.width != _nx || _texture.height != _nz)
            {
                if (_texture != null)
                    Destroy(_texture);
                _texture = new Texture2D(_nx, _nz, TextureFormat.RGBAFloat, false, true)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VoxelWater (runtime)"
                };
            }

            Shader shader = Shader.Find("Game/VoxelWater");
            if (shader == null)
            {
                Debug.LogError("[VoxelWater] Shader Game/VoxelWater not found");
                return;
            }
            _columnMaterial ??= new Material(shader) { enableInstancing = true, name = "VoxelWater (runtime)" };
            _dropMaterial ??= new Material(shader) { enableInstancing = true, name = "VoxelWater drops (runtime)" };
            foreach (Material m in new[] { _columnMaterial, _dropMaterial })
            {
                m.SetTexture(WaterTexId, _texture);
                m.SetVector(WaterRectId, new Vector4(_origin.x - _cell * 0.5f, _origin.z - _cell * 0.5f, 1f / (_nx * _cell), 1f / (_nz * _cell)));
                m.SetVector(WaterTexelId, new Vector4(1f / _nx, 1f / _nz, _cell, Level));
                m.SetColor(ShallowId, _shallow);
                m.SetColor(DeepId, _deep);
                m.SetColor(FoamColorId, _foam);
            }
            _dropMaterial.SetFloat(DropModeId, 1f);
            _dropMaterial.SetColor(FoamColorId, _dropColor);
        }

        private static readonly VertexAttributeDescriptor[] SurfaceLayout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        private void Draw()
        {
            if (_columnMaterial == null)
                return;
            var bounds = new Bounds(transform.position, new Vector3(_size.x + 20f, 14f, _size.y + 20f));
            var rp = new RenderParams(_columnMaterial)
            {
                worldBounds = bounds,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true,
                layer = gameObject.layer
            };
            int quads = _columnCount.Value;
            if (quads > 0)
            {
                const MeshUpdateFlags QUIET = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds |
                                              MeshUpdateFlags.DontNotifyMeshUsers;
                _surface.SetVertexBufferParams(quads * 4, SurfaceLayout);
                _surface.SetVertexBufferData(_vertices, 0, 0, quads * 4, 0, QUIET);
                _surface.SetIndexBufferParams(quads * 6, IndexFormat.UInt32);
                _surface.SetIndexBufferData(_indices, 0, 0, quads * 6, QUIET);
                _surface.SetSubMesh(0, new SubMeshDescriptor(0, quads * 6), QUIET);
                _surface.bounds = bounds;
                Graphics.RenderMesh(rp, _surface, 0, Matrix4x4.identity);
            }

            int drops = _dropCount.Value;
            if (drops == 0)
                return;
            rp.material = _dropMaterial;
            for (int start = 0; start < drops; start += BATCH)
                Graphics.RenderMeshInstanced(rp, _mesh, 0, _dropMatrices.Reinterpret<Matrix4x4>(), Mathf.Min(BATCH, drops - start), start);
        }

        private void Release()
        {
            s_all.Remove(this);
            if (!_built)
                return;
            _built = false;
            _h.Dispose(); _v.Dispose(); _foamAmount.Dispose(); _floor.Dispose(); _depth.Dispose(); _inside.Dispose(); _texels.Dispose();
            _tops.Dispose(); _vertices.Dispose(); _indices.Dispose(); _columnCount.Dispose(); _drops.Dispose(); _dropMatrices.Dispose(); _dropCount.Dispose();
        }

        private void OnDestroy()
        {
            Release();
            if (_texture != null) Destroy(_texture);
            if (_mesh != null) Destroy(_mesh);
            if (_surface != null) Destroy(_surface);
            if (_columnMaterial != null) Destroy(_columnMaterial);
            if (_dropMaterial != null) Destroy(_dropMaterial);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.6f);
            Gizmos.DrawWireCube(transform.position, new Vector3(_size.x, 0.02f, _size.y));
        }

        // ---------- Jobs ----------

        /// <summary>The height field: each column is pulled towards its neighbours' mean; the shore reflects.</summary>
        [BurstCompile]
        private struct WaveJob : IJob
        {
            public NativeArray<float> H, V, Foam;
            [ReadOnly] public NativeArray<byte> Inside;
            public int Nx, Nz;
            public float Speed, Damping, Dt;

            public void Execute()
            {
                for (int z = 1; z < Nz - 1; z++)
                for (int x = 1; x < Nx - 1; x++)
                {
                    int i = x + Nx * z;
                    if (Inside[i] == 0)
                        continue;
                    float h = H[i];
                    float l = Inside[i - 1] != 0 ? H[i - 1] : h;
                    float r = Inside[i + 1] != 0 ? H[i + 1] : h;
                    float d = Inside[i - Nx] != 0 ? H[i - Nx] : h;
                    float u = Inside[i + Nx] != 0 ? H[i + Nx] : h;
                    V[i] = (V[i] + ((l + r + d + u) * 0.25f - h) * Speed) * Damping;
                }

                for (int i = 0; i < H.Length; i++)
                {
                    if (Inside[i] == 0)
                        continue;
                    // The level holds: a dent fills back slowly (water does not vanish into the ground).
                    float h = math.clamp(H[i] + V[i], -0.6f, 0.6f);
                    H[i] = h * 0.9985f;
                    // Crests churn a little foam; foam fades in a couple of seconds.
                    float churn = math.max(0f, math.abs(V[i]) - 0.025f) * 1.2f;
                    Foam[i] = math.min(1.5f, Foam[i] * (1f - 0.9f * Dt) + churn);
                }
            }
        }

        /// <summary>The drops fly and fall; one that lands in the water rings it and leaves a little foam; then their matrices.</summary>
        [BurstCompile]
        private struct DropJob : IJob
        {
            public NativeList<Drop> Drops;
            [WriteOnly] public NativeArray<float4x4> Matrices;
            public NativeReference<int> Count;
            public NativeArray<float> H, V, Foam;
            [ReadOnly] public NativeArray<byte> Inside;
            [ReadOnly] public NativeArray<float> Floor;
            public float3 Origin;
            public float Cell;
            public int Nx, Nz;
            public float Gravity, Dt;

            public void Execute()
            {
                int alive = 0;
                for (int k = 0; k < Drops.Length; k++)
                {
                    Drop d = Drops[k];
                    if (Dt > 0f)
                    {
                        d.Life -= Dt;
                        d.Velocity.y += Gravity * Dt;
                        d.Velocity *= 1f - 0.25f * Dt; // a little air drag
                        d.Position += d.Velocity * Dt;
                    }
                    if (d.Life <= 0f)
                        continue;

                    int x = (int)math.round((d.Position.x - Origin.x) / Cell);
                    int z = (int)math.round((d.Position.z - Origin.z) / Cell);
                    bool onGrid = x >= 1 && z >= 1 && x < Nx - 1 && z < Nz - 1;
                    if (d.Velocity.y < 0f)
                    {
                        if (onGrid)
                        {
                            int i = x + Nx * z;
                            if (Inside[i] != 0)
                            {
                                if (d.Position.y <= Origin.y + H[i])
                                {
                                    // Back in: a ring the size of the drop.
                                    float push = -d.Size * d.Size * 6f * math.min(1f, -d.Velocity.y * 0.25f);
                                    V[i] += push;
                                    Foam[i] = math.min(1.5f, Foam[i] + d.Size * 2f);
                                    continue;
                                }
                            }
                            else if (d.Position.y <= Floor[i])
                                continue; // on the shore: soaks in
                        }
                        else if (d.Position.y <= Origin.y)
                            continue;
                    }

                    Drops[alive] = d;
                    float s = d.Size * math.saturate(d.Life * 3f + 0.2f);
                    Matrices[alive] = float4x4.TRS(d.Position, quaternion.identity, new float3(s));
                    alive++;
                }
                Drops.ResizeUninitialized(alive);
                Count.Value = alive;
            }
        }

        /// <summary>One vertex of the water's surface mesh: uv is the centre (x, z) of the cell it belongs to.</summary>
        private struct SurfaceVertex
        {
            public float3 Position;
            public float3 Normal;
            public float2 Cell;
        }

        /// <summary>
        /// The water's surface as one mesh: every cell's top (in steps of HeightStep, the swell in) and only the sides a
        /// lower neighbour or the shore lays open, so nothing of the water shows through itself. Also the texture the
        /// shader reads per cell: x the drawn top over the level, y foam, z depth (smoothed), w water (1) or dry (0).
        /// </summary>
        [BurstCompile]
        private struct SurfaceJob : IJob
        {
            [ReadOnly] public NativeArray<float> H, Foam, Floor, Depth;
            [ReadOnly] public NativeArray<byte> Inside;
            public NativeArray<float> Tops;
            [WriteOnly] public NativeArray<float4> Texels;
            [WriteOnly] public NativeArray<SurfaceVertex> Vertices;
            [WriteOnly] public NativeArray<uint> Indices;
            public NativeReference<int> Count; // quads
            public float3 Origin;
            public float Cell;
            public int Nx, Nz;
            public float HeightStep, Swell, Time;

            public void Execute()
            {
                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    if (Inside[i] == 0)
                    {
                        Texels[i] = float4.zero;
                        continue;
                    }
                    float3 c = Origin + new float3(x * Cell, 0f, z * Cell);
                    // The swell: two slow, long waves across each other.
                    float swell = Swell * (math.sin(c.x * 0.9f + c.z * 0.35f - Time * 1.1f) * 0.6f +
                                           math.sin(c.z * 1.2f - c.x * 0.5f - Time * 1.4f) * 0.4f);
                    float top = math.round((H[i] + swell) / HeightStep) * HeightStep;
                    top = math.max(top, Bottom(i) + HeightStep);
                    Tops[i] = top;
                    Texels[i] = new float4(top, math.saturate(Foam[i]), Depth[i], 1f);
                }

                int q = 0;
                float h = Cell * 0.5f;
                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    if (Inside[i] == 0)
                        continue;
                    float3 c = Origin + new float3(x * Cell, 0f, z * Cell);
                    float2 cell = c.xz;
                    float y = Origin.y + Tops[i];
                    float x0 = c.x - h, x1 = c.x + h, z0 = c.z - h, z1 = c.z + h;
                    Quad(ref q, new float3(x0, y, z1), new float3(x1, y, z1), new float3(x1, y, z0), new float3(x0, y, z0), new float3(0, 1, 0), cell);

                    // Sides: down to a lower neighbour's top, or to the ground at the shore.
                    float b;
                    if (Side(i, x + 1, z, out b))
                        Quad(ref q, new float3(x1, y, z0), new float3(x1, y, z1), new float3(x1, b, z1), new float3(x1, b, z0), new float3(1, 0, 0), cell);
                    if (Side(i, x - 1, z, out b))
                        Quad(ref q, new float3(x0, y, z1), new float3(x0, y, z0), new float3(x0, b, z0), new float3(x0, b, z1), new float3(-1, 0, 0), cell);
                    if (Side(i, x, z + 1, out b))
                        Quad(ref q, new float3(x1, y, z1), new float3(x0, y, z1), new float3(x0, b, z1), new float3(x1, b, z1), new float3(0, 0, 1), cell);
                    if (Side(i, x, z - 1, out b))
                        Quad(ref q, new float3(x0, y, z0), new float3(x1, y, z0), new float3(x1, b, z0), new float3(x0, b, z0), new float3(0, 0, -1), cell);
                }
                Count.Value = q;
            }

            private float Bottom(int i) => math.max(Floor[i] - Origin.y, -0.8f) - 0.02f;

            private bool Side(int i, int nx, int nz, out float bottom)
            {
                float top = Tops[i];
                bool water = nx >= 0 && nz >= 0 && nx < Nx && nz < Nz && Inside[nx + Nx * nz] != 0;
                float below = water ? Tops[nx + Nx * nz] : Bottom(i);
                bottom = Origin.y + below;
                return below < top - 1e-4f;
            }

            /// <summary>Corners clockwise seen from the side the normal points to (Unity's front face).</summary>
            private void Quad(ref int q, float3 a, float3 b, float3 c, float3 d, float3 n, float2 cell)
            {
                if ((q + 1) * 4 > Vertices.Length)
                    return;
                int v = q * 4;
                Vertices[v] = new SurfaceVertex { Position = a, Normal = n, Cell = cell };
                Vertices[v + 1] = new SurfaceVertex { Position = b, Normal = n, Cell = cell };
                Vertices[v + 2] = new SurfaceVertex { Position = c, Normal = n, Cell = cell };
                Vertices[v + 3] = new SurfaceVertex { Position = d, Normal = n, Cell = cell };
                int k = q * 6;
                Indices[k] = (uint)v; Indices[k + 1] = (uint)(v + 1); Indices[k + 2] = (uint)(v + 2);
                Indices[k + 3] = (uint)v; Indices[k + 4] = (uint)(v + 2); Indices[k + 5] = (uint)(v + 3);
                q++;
            }
        }
    }
}
