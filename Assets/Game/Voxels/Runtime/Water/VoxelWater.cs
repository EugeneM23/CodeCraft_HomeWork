using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Game.Voxels
{
    /// <summary>
    /// Voxel water in a pond (a bog, the user). A rectangle centred on the transform is cut into columns; each holds some
    /// water over its ground. The water is a volume that flows ("virtual pipes" between neighbouring cells): it levels out,
    /// makes waves that run and settle, and runs into a crater blown into its bed or bank (the ground is looked at again
    /// where the voxels changed, VoxelSignals), but never out of its basin. Scum and foam float on it and drift with its
    /// flow, so a tank driving through stirs and drags them. Splashes throw voxel drops of its own that fly, fall back and
    /// ring the water where they land.
    ///
    /// Cost (the user: 150 fps with the horde): the simulation steps at a fixed 30 Hz in Burst jobs scheduled at the end of
    /// a frame and completed the next one (or when something touches the water), and sleeps while nothing disturbs it. The
    /// surface is one static mesh (a top and four sides a cell) the vertex shader lifts from a small height texture
    /// (Game/VoxelWater): a frame of the simulation uploads only that texture.
    ///
    /// What disturbs it: <see cref="Splash"/> (a shell, a bullet: <see cref="Cross"/>; anything that drops in), and the
    /// rigid bodies standing in it (the tank): their hulls push the water aside, a smooth wave runs round them, the water
    /// holds them back a little, and VoxelWaterCoat washes them in it and coats them with muck out of it.
    /// </summary>
    public sealed class VoxelWater : MonoBehaviour, IVoxelLateUpdate
    {
        private const int BATCH = 1023;
        private const float STEP = 1f / 30f;     // the simulation's fixed step
        private const int MAX_STEPS = 2;         // steps a frame at most (a slow frame drops time rather than piling work)
        private const int MAX_DROPS = 6000;
        private const float WET = 0.008f;        // m of water a cell needs to count as water
        private const int EDGE_SOAK = 3;         // cells along the rectangle's edge where water soaks away
        private const float BASIN_ROOM = 1.5f;   // m round the pond the water may run into (a crater in the bank)
        private const float SETTLE = 8f;         // s the simulation runs on after the last disturbance, then sleeps
        private const float RESCAN_DELAY = 0.15f; // s after a voxel change before its ground is looked at (colliders rebuilt)

        private static readonly ProfilerMarker TickMarker = new("VoxelWater.Tick");
        private static readonly ProfilerMarker SyncMarker = new("VoxelWater.Sync");
        private static readonly ProfilerMarker BodiesMarker = new("VoxelWater.Bodies");
        private static readonly ProfilerMarker ScheduleMarker = new("VoxelWater.Schedule");
        private static readonly ProfilerMarker UploadMarker = new("VoxelWater.Upload");
        private static readonly ProfilerMarker DrawMarker = new("VoxelWater.Draw");
        private static readonly ProfilerMarker OverlapMarker = new("VoxelWater.Overlap");
        private static readonly ProfilerMarker CellsMarker = new("VoxelWater.WadeCells");

        [Tooltip("Size (m) of the rectangle, X and Z, centred on the transform: the pond and the bank round it.")]
        [SerializeField] private Vector2 _size = new(12f, 8f);
        [Tooltip("Edge (m) of a column.")]
        [SerializeField] private float _cell = 0.2f;
        [Tooltip("The tops are drawn in steps this high (m).")]
        [SerializeField] private float _heightStep = 0.015f;
        [Tooltip("At the start the ground lower than the level (the transform's y) by at least this (m) is filled.")]
        [SerializeField] private float _minDepth = 0.03f;
        [Tooltip("Share of the flow kept each step (1/30 s): lower is thicker, a bog settles sooner.")]
        [SerializeField] private float _viscosity = 0.96f;
        [Tooltip("How much of the difference two neighbouring cells even out each step: kills short ripples, long waves run on.")]
        [SerializeField] private float _smoothing = 0.03f;
        [Tooltip("How hard the water holds back a body fully in it (1/s of its horizontal speed).")]
        [SerializeField] private float _drag = 0.55f;
        [Tooltip("Share of the rectangle under scum (green bog skin) at the start.")]
        [Range(0f, 1f)]
        [SerializeField] private float _scumShare = 0.18f;
        [Tooltip("What the ground is: rays down from over the water look for it.")]
        [SerializeField] private LayerMask _groundMask = ~((1 << 2) | (1 << 12) | (1 << 15) | (1 << 16));
        [Tooltip("Build on Start (a water put in a scene by hand); off when a script digs the ground first and calls Build.")]
        [SerializeField] private bool _buildOnStart = true;

        [Header("Look")]
        [SerializeField] private Color _shallow = new(0.25f, 0.2f, 0.11f, 1f);
        [SerializeField] private Color _deep = new(0.17f, 0.16f, 0.08f, 1f);
        [SerializeField] private Color _foam = new(0.36f, 0.3f, 0.19f, 1f);
        [SerializeField] private Color _dropColor = new(0.33f, 0.28f, 0.18f, 1f);

        private struct Drop
        {
            public float3 Position;
            public float3 Velocity;
            public float Size;
            public float Life;
        }

        private int _nx, _nz;
        private float3 _origin; // the corner cell's centre, at the level
        private NativeArray<float> _floor, _water, _foamAmount, _scum, _foamNext, _scumNext;
        private NativeArray<float4> _flux;  // outflow to L, R, D, U (m/s of height)
        private NativeArray<float> _cap;    // most water a cell may hold: the room under a hull standing in it (bodies, each frame)
        private NativeArray<byte> _basin;   // where the water may be: the pond and BASIN_ROOM round it (MakeBasin)
        private float _volume;              // the water there was at the start: it never grows (HoldVolume)
        private float _holdTimer;
        private NativeArray<float> _over;   // water drawn over a hull standing in it (its deck under water, the bow wave on it)
        private NativeArray<float2> _stir;  // what bodies moving in it push the floating scum with (m/s)
        private NativeArray<half4> _texels; // per cell for the shader: top over the level, foam, depth, 1 + scum (0 dry)
        private NativeArray<half> _floorTexels; // per cell: the ground under it, over the level
        private NativeList<Drop> _drops;
        private NativeArray<float4x4> _dropMatrices;
        private NativeArray<float4x4> _drawMatrices; // the drops as drawn this frame (the job writes the next ones meanwhile)
        private NativeReference<int> _dropCount;
        private bool _built;
        private float _carry;
        private float _drizzleDebt;
        private float _wakeUntil;
        private int _drawnDrops;

        // The jobs of the last frame: done by the next one (Sync), their texture uploaded then.
        private JobHandle _job;
        private bool _jobRunning;
        private bool _textureFresh;
        private bool _floorFresh;

        // Ground to look at again after a voxel change near the pond: rows [from, to), when.
        private readonly List<(int from, int to, float at)> _rescans = new();

        private Texture2D _texture;
        private Texture2D _floorTexture;
        private Mesh _mesh;
        private Mesh _surface;
        private Material _columnMaterial;
        private Material _dropMaterial;

        private readonly Dictionary<Rigidbody, BodyState> _bodies = new();
        private readonly List<Rigidbody> _gone = new();
        private NativeList<int> _capped;    // cells a hull held down last frame (WadeJob), freed the next
        private NativeList<int> _overCells; // cells water was drawn over a hull last frame
        private static readonly Collider[] s_overlap = new Collider[512];
        private static readonly List<VoxelWater> s_all = new();

        private sealed class BodyState
        {
            public Bounds Local;
            public bool Seen;
            public float Submerged;
            public float WaterLevel = float.MinValue; // the level round it, smoothed (the dent under the hull aside)
            public float WakeDebt;
            public VoxelWaterCoat Coat; // rinsed in the water, coated with muck out of it (voxel skins only)
        }

        /// <summary>Every water that is built.</summary>
        public static IReadOnlyList<VoxelWater> All => s_all;

        /// <summary>The still water's level at the start (m, world).</summary>
        public float Level => transform.position.y;

        public bool IsBuilt => _built;

        /// <summary>Size (m) of the rectangle, X and Z.</summary>
        public Vector2 Size => _size;

        /// <summary>Whether the simulation is stepping (not asleep).</summary>
        public bool IsAwake => _built && Time.time < _wakeUntil;

        /// <summary>Little rings from rain while it is awake: drops a second on each square metre (0: none).</summary>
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
        /// Looks at the ground under every column (rays) and fills the pond's basin with water. Call again to start over.
        /// </summary>
        public void Build()
        {
            Release();
            _nx = Mathf.Max(2, Mathf.RoundToInt(_size.x / _cell));
            _nz = Mathf.Max(2, Mathf.RoundToInt(_size.y / _cell));
            int n = _nx * _nz;
            Vector3 p = transform.position;
            _origin = new float3(p.x - (_nx - 1) * 0.5f * _cell, p.y, p.z - (_nz - 1) * 0.5f * _cell);

            _floor = new NativeArray<float>(n, Allocator.Persistent);
            _water = new NativeArray<float>(n, Allocator.Persistent);
            _foamAmount = new NativeArray<float>(n, Allocator.Persistent);
            _scum = new NativeArray<float>(n, Allocator.Persistent);
            _foamNext = new NativeArray<float>(n, Allocator.Persistent);
            _scumNext = new NativeArray<float>(n, Allocator.Persistent);
            _flux = new NativeArray<float4>(n, Allocator.Persistent);
            _cap = new NativeArray<float>(n, Allocator.Persistent);
            _over = new NativeArray<float>(n, Allocator.Persistent);
            for (int i = 0; i < n; i++)
            {
                _cap[i] = float.MaxValue;
                _over[i] = float.MinValue;
            }
            _stir = new NativeArray<float2>(n, Allocator.Persistent);
            _capped = new NativeList<int>(1024, Allocator.Persistent);
            _overCells = new NativeList<int>(1024, Allocator.Persistent);
            _texels = new NativeArray<half4>(n, Allocator.Persistent);
            _floorTexels = new NativeArray<half>(n, Allocator.Persistent);
            _drops = new NativeList<Drop>(MAX_DROPS, Allocator.Persistent);
            _dropMatrices = new NativeArray<float4x4>(MAX_DROPS, Allocator.Persistent);
            _drawMatrices = new NativeArray<float4x4>(MAX_DROPS, Allocator.Persistent);
            _dropCount = new NativeReference<int>(Allocator.Persistent);

            for (int i = 0; i < n; i++)
                _floor[i] = Level + 5f; // no ground found (off the map): dry, a wall
            ApplyScan(ScheduleScan(0, _nz), 0, _nz, true);
            int wet = 0;
            float noise = Random.value * 100f;
            for (int z = 0; z < _nz; z++)
            for (int x = 0; x < _nx; x++)
            {
                int i = x + _nx * z;
                float depth = Level - _floor[i];
                _water[i] = depth >= _minDepth ? depth : 0f;
                // Scum: soft patches over a few metres, about _scumShare of the water.
                float3 c = CellCentre(x, z);
                float k = Mathf.PerlinNoise(c.x * 0.32f + noise, c.z * 0.32f + noise) * 0.75f +
                          Mathf.PerlinNoise(c.x * 1.1f + noise * 2f, c.z * 1.1f + noise * 2f) * 0.25f;
                _scum[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f - _scumShare * 0.5f, 0.76f - _scumShare * 0.5f, k));
            }
            wet = MakeBasin();
            _volume = 0f;
            for (int i = 0; i < n; i++)
                _volume += _water[i];

            CreateLook();
            _built = true;
            if (!s_all.Contains(this))
                s_all.Add(this);
            // The drops' instanced draw set up now (its first use cost a frame almost 2 ms): one drop, folded to nothing.
            if (_dropMaterial != null)
                Graphics.RenderMeshInstanced(new RenderParams(_dropMaterial) { worldBounds = new Bounds(transform.position, Vector3.one) },
                    _mesh, 0, _drawMatrices.Reinterpret<Matrix4x4>(), 1);
            // One frame of the simulation draws its first texture, then it sleeps until disturbed.
            Wake();
            Debug.Log($"[VoxelWater] {name}: {_nx}x{_nz} cells, {wet} of them water, level {Level:F2}");
        }

        /// <summary>Starts (or keeps) the simulation stepping: something disturbed the water.</summary>
        private void Wake() => _wakeUntil = Mathf.Max(_wakeUntil, Time.time + SETTLE);

        private struct Scan
        {
            public NativeArray<RaycastCommand> Commands;
            public NativeArray<RaycastHit> Hits;
            public JobHandle Handle;
        }

        /// <summary>Rays down over rows [from, to), scheduled (Burst raycasts on the workers).</summary>
        private Scan ScheduleScan(int from, int to)
        {
            int count = (to - from) * _nx;
            var scan = new Scan
            {
                Commands = new NativeArray<RaycastCommand>(count, Allocator.TempJob),
                Hits = new NativeArray<RaycastHit>(count, Allocator.TempJob)
            };
            var query = new QueryParameters(_groundMask, false, QueryTriggerInteraction.Ignore, false);
            for (int z = from; z < to; z++)
            for (int x = 0; x < _nx; x++)
            {
                float3 c = CellCentre(x, z);
                scan.Commands[x + _nx * (z - from)] = new RaycastCommand(new Vector3(c.x, Level + 4f, c.z), Vector3.down, query, 12f);
            }
            scan.Handle = RaycastCommand.ScheduleBatch(scan.Commands, scan.Hits, 64, 1);
            return scan;
        }

        /// <summary>
        /// Takes in the ground the rays found. Ground that went lower (blown away) lets the water in; ground that rose
        /// (rubble fell in) pushes it out. A ray that meets a moving body (the tank) keeps the old ground.
        /// </summary>
        private void ApplyScan(Scan scan, int from, int to, bool first)
        {
            scan.Handle.Complete();
            int count = (to - from) * _nx;
            bool changed = false;
            for (int k = 0; k < count; k++)
            {
                RaycastHit hit = scan.Hits[k];
                int i = k + _nx * from;
                if (hit.colliderEntityId == EntityId.None)
                    continue;
                if (!first && hit.collider != null && hit.collider.attachedRigidbody != null)
                    continue;
                float y = hit.point.y;
                if (math.abs(y - _floor[i]) < 0.005f)
                    continue;
                if (!first && y > _floor[i])
                    _water[i] = math.max(0f, _water[i] - (y - _floor[i])); // rubble in the water pushes it out
                _floor[i] = y;
                _floorTexels[i] = (half)(y - Level);
                changed = true;
            }
            scan.Commands.Dispose();
            scan.Hits.Dispose();
            if (changed)
            {
                _floorFresh = true;
                if (!first)
                    Wake();
            }
        }

        /// <summary>
        /// The voxels changed at <paramref name="at"/> within <paramref name="radius"/> (a blast, a crater): if that is by
        /// the water, its ground there is looked at again a moment later (after the colliders are rebuilt) and once more a
        /// second on. Hooked to VoxelSignals; call it after carving the ground by hand.
        /// </summary>
        public void GroundChanged(Vector3 at, float radius)
        {
            if (!_built)
                return;
            float reach = radius + _cell * 2f;
            Vector3 c = transform.position;
            if (Mathf.Abs(at.x - c.x) > _size.x * 0.5f + reach || Mathf.Abs(at.z - c.z) > _size.y * 0.5f + reach ||
                at.y > Level + 3f + reach || at.y < Level - 6f - reach)
                return;
            int from = Mathf.Clamp(Mathf.FloorToInt((at.z - reach - _origin.z) / _cell), 0, _nz);
            int to = Mathf.Clamp(Mathf.CeilToInt((at.z + reach - _origin.z) / _cell) + 1, 0, _nz);
            if (to <= from)
                return;
            _rescans.Add((from, to, Time.time + RESCAN_DELAY));
            _rescans.Add((from, to, Time.time + 1f));
        }

        private void OnCarved(Vector3 at, float radius, int voxels) => GroundChanged(at, radius);

        private void OnDetached(Vector3 middle, Vector3 half, int voxels) => GroundChanged(middle, half.magnitude);

        /// <summary>The ground looked at again where it is due (a batch of rays, waited for here: rare, a few rows).</summary>
        private void Rescan()
        {
            for (int k = _rescans.Count - 1; k >= 0; k--)
            {
                (int from, int to, float at) = _rescans[k];
                if (Time.time < at)
                    continue;
                _rescans.RemoveAt(k);
                ApplyScan(ScheduleScan(from, to), from, to, false);
            }
        }

        /// <summary>
        /// The pond's basin (the user: water spread far over the map, a bug): only the water connected to the middle of the
        /// rectangle is kept (low spots round it start dry), and the water may flow only there and within BASIN_ROOM of it,
        /// enough to fill a crater blown into the bank, never off across the land. Returns the water cells kept.
        /// </summary>
        private int MakeBasin()
        {
            int n = _nx * _nz;
            _basin = new NativeArray<byte>(n, Allocator.Persistent);
            // The pond: the wet cells joined to the wet cell nearest the middle.
            int start = -1;
            float best = float.MaxValue;
            for (int z = 0; z < _nz; z++)
            for (int x = 0; x < _nx; x++)
            {
                int i = x + _nx * z;
                if (_water[i] <= 0f)
                    continue;
                float d = Sq(x - _nx * 0.5f) + Sq(z - _nz * 0.5f);
                if (d < best) { best = d; start = i; }
            }
            var pond = new bool[n];
            int kept = 0;
            if (start >= 0)
            {
                var queue = new Queue<int>();
                queue.Enqueue(start);
                pond[start] = true;
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    kept++;
                    int x = i % _nx, z = i / _nx;
                    Visit(x - 1, z); Visit(x + 1, z); Visit(x, z - 1); Visit(x, z + 1);
                }

                void Visit(int x, int z)
                {
                    if (x < 0 || z < 0 || x >= _nx || z >= _nz)
                        return;
                    int j = x + _nx * z;
                    if (pond[j] || _water[j] <= 0f)
                        return;
                    pond[j] = true;
                    queue.Enqueue(j);
                }
            }
            for (int i = 0; i < n; i++)
                if (!pond[i])
                    _water[i] = 0f;

            // The basin: the pond grown by BASIN_ROOM (a square reach, row by row then column by column).
            int r = Mathf.CeilToInt(BASIN_ROOM / _cell);
            var rows = new bool[n];
            for (int z = 0; z < _nz; z++)
            {
                int last = -100000;
                for (int x = 0; x < _nx; x++)
                    if (pond[x + _nx * z]) last = x;
                    else if (x - last <= r) rows[x + _nx * z] = true;
                last = 100000;
                for (int x = _nx - 1; x >= 0; x--)
                    if (pond[x + _nx * z]) { last = x; rows[x + _nx * z] = true; }
                    else if (last - x <= r) rows[x + _nx * z] = true;
            }
            for (int x = 0; x < _nx; x++)
            {
                int last = -100000;
                for (int z = 0; z < _nz; z++)
                    if (rows[x + _nx * z]) { last = z; _basin[x + _nx * z] = 1; }
                    else if (z - last <= r) _basin[x + _nx * z] = 1;
                last = 100000;
                for (int z = _nz - 1; z >= 0; z--)
                    if (rows[x + _nx * z]) last = z;
                    else if (last - z <= r) _basin[x + _nx * z] = 1;
            }
            return kept;

            static float Sq(float v) => v * v;
        }

        /// <summary>Keeps the water's total from growing (the hull wave and rubble must not add any): scaled back to what it was.</summary>
        private void HoldVolume()
        {
            float total = 0f;
            for (int i = 0; i < _water.Length; i++)
                total += _water[i];
            if (total <= _volume * 1.002f || total <= 0f)
                return;
            float k = _volume / total;
            for (int i = 0; i < _water.Length; i++)
                _water[i] *= k;
        }

        private float3 CellCentre(int x, int z) =>_origin + new float3(x * _cell, 0f, z * _cell);

        private bool CellOf(Vector3 p, out int x, out int z)
        {
            x = Mathf.RoundToInt((p.x - _origin.x) / _cell);
            z = Mathf.RoundToInt((p.z - _origin.z) / _cell);
            return x >= 0 && z >= 0 && x < _nx && z < _nz;
        }

        /// <summary>Is there water over <paramref name="p"/> (its x and z)?</summary>
        public bool IsWater(Vector3 p)
        {
            if (!_built || !CellOf(p, out int x, out int z))
                return false;
            Sync();
            return _water[x + _nx * z] > WET;
        }

        /// <summary>The water's top over <paramref name="p"/> (m, world); the start level where there is none.</summary>
        public float SurfaceY(Vector3 p)
        {
            if (!_built || !CellOf(p, out int x, out int z))
                return Level;
            Sync();
            int i = x + _nx * z;
            return _water[i] > WET ? _floor[i] + _water[i] : Level;
        }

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
                if (a < -0.3f || b >= 0f || a <= b)
                    continue;
                Vector3 p = Vector3.Lerp(from, to, math.saturate(a / (a - b)));
                if (!w.IsWater(p))
                    continue;
                p.y = w.SurfaceY(p);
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
            Push(at, 0.35f + 0.8f * root, -0.35f * root, 0.9f);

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

            // The blast stirs what floats round it outwards.
            Stir(at, 0.6f + 1.2f * root, Vector2.zero, 2.5f * root);
        }

        /// <summary>
        /// Moves water at <paramref name="at"/>: <paramref name="amount"/> (m) is taken out within <paramref name="radius"/>
        /// (negative: a dent) and heaped in a ring round it, or the other way; leaves foam. The volume stays the same.
        /// </summary>
        public void Push(Vector3 at, float radius, float amount, float foam = 0f)
        {
            if (!_built)
                return;
            Sync();
            Wake();
            int r = Mathf.CeilToInt(radius * 2f / _cell);
            CellOf(at, out int cx, out int cz);
            float moved = 0f;
            float ringWeight = 0f;
            for (int pass = 0; pass < 2; pass++)
            for (int z = cz - r; z <= cz + r; z++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || z < 0 || x >= _nx || z >= _nz)
                    continue;
                int i = x + _nx * z;
                if (_water[i] <= WET)
                    continue;
                float d = math.length(new float2(x - cx, z - cz)) * _cell / radius;
                if (pass == 0 && d <= 1f)
                {
                    float w = 0.5f + 0.5f * Mathf.Cos(d * Mathf.PI);
                    float change = math.max(amount * w, -_water[i]);
                    _water[i] += change;
                    moved += change;
                    _foamAmount[i] = math.min(1.5f, _foamAmount[i] + foam * w);
                }
                else if (pass == 0 && d <= 2f)
                    ringWeight += 1f;
                else if (pass == 1 && d > 1f && d <= 2f && ringWeight > 0f)
                    _water[i] = math.max(0f, _water[i] - moved / ringWeight);
            }
        }

        /// <summary>Pushes what floats on the water (scum, foam) within <paramref name="radius"/>: along
        /// <paramref name="velocity"/> and out from the middle at <paramref name="outward"/> m/s.</summary>
        public void Stir(Vector3 at, float radius, Vector2 velocity, float outward = 0f)
        {
            if (!_built)
                return;
            Sync();
            Wake();
            int r = Mathf.CeilToInt(radius / _cell);
            CellOf(at, out int cx, out int cz);
            for (int z = cz - r; z <= cz + r; z++)
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (x < 0 || z < 0 || x >= _nx || z >= _nz)
                    continue;
                float2 off = new float2(x - cx, z - cz) * _cell;
                float d = math.length(off) / radius;
                if (d > 1f)
                    continue;
                float w = 1f - d;
                int i = x + _nx * z;
                float2 add = (float2)velocity * w + (d > 1e-3f ? math.normalize(off) * outward * w : float2.zero);
                _stir[i] = math.clamp(_stir[i] + add, -3f, 3f);
            }
        }

        /// <summary>Throws one drop of this water (a spray, a wake): it flies, falls back and rings the water where it lands.</summary>
        public void AddDrop(Vector3 at, Vector3 velocity, float size, float life = 3f)
        {
            if (!_built)
                return;
            Sync();
            if (_drops.Length >= MAX_DROPS)
                return;
            _drops.Add(new Drop { Position = at, Velocity = velocity, Size = size, Life = life });
        }

        // ---------- Ticking ----------

        private void OnEnable()
        {
            VoxelTicks.Add(this);
            VoxelSignals.Carved += OnCarved;
            VoxelSignals.AirBlasted += OnCarved;
            VoxelSignals.Detached += OnDetached;
        }

        private void OnDisable()
        {
            VoxelTicks.Remove(this);
            VoxelSignals.Carved -= OnCarved;
            VoxelSignals.AirBlasted -= OnCarved;
            VoxelSignals.Detached -= OnDetached;
            Sync();
        }

        private void LateUpdate() // perf-ok: ticks itself without the game loop, draws (dt 0) under the pause
        {
            if (!VoxelTicks.Driven)
                VoxelLateUpdate(Time.deltaTime);
            else if (VoxelTicks.Paused)
                VoxelLateUpdate(0f);
        }

        /// <summary>
        /// Waits for the jobs scheduled at the end of the last frame (they ran on the workers while it was drawn, so this
        /// is normally free). Everything that reads or writes the water on the main thread calls it first.
        /// </summary>
        private void Sync()
        {
            if (!_jobRunning)
                return;
            using (SyncMarker.Auto())
                _job.Complete();
            _jobRunning = false;
        }

        public void VoxelLateUpdate(float deltaTime)
        {
            if (!_built)
                return;
            using (TickMarker.Auto())
                Tick(Mathf.Min(deltaTime, 0.05f));
        }

        private void Tick(float dt)
        {
            Sync();
            // What the last frame's jobs made: the cells' texture, the drops' matrices.
            using (UploadMarker.Auto())
            if (_textureFresh)
            {
                _texture.SetPixelData(_texels, 0);
                _texture.Apply(false, false);
                _textureFresh = false;
            }
            if (_floorFresh)
            {
                _floorTexture.SetPixelData(_floorTexels, 0);
                _floorTexture.Apply(false, false);
                _floorFresh = false;
            }
            _drawnDrops = _dropCount.Value;
            if (_drawnDrops > 0)
                NativeArray<float4x4>.Copy(_dropMatrices, _drawMatrices, _drawnDrops);

            if (dt > 0f)
            {
                if (_rescans.Count > 0)
                    Rescan();
                using (BodiesMarker.Auto())
                    Bodies(dt);
            }

            // Asleep: no disturbance for SETTLE seconds and no drops in the air: nothing to step, the last texture stands.
            bool awake = Time.time < _wakeUntil || _drops.Length > 0;
            if (dt > 0f && awake)
                using (ScheduleMarker.Auto())
                Schedule(dt);
            using (DrawMarker.Auto())
                Draw();
        }

        /// <summary>The frame's simulation as one chain of Burst jobs, completed by the next frame (Sync).</summary>
        private void Schedule(float dt)
        {
            _holdTimer += dt;
            if (_holdTimer > 0.5f)
            {
                _holdTimer = 0f;
                HoldVolume();
            }
            Rain(dt);

            _carry += dt;
            int steps = 0;
            JobHandle chain = default;
            while (_carry >= STEP && steps < MAX_STEPS)
            {
                _carry -= STEP;
                steps++;
                chain = new FlowJob
                {
                    Floor = _floor, Water = _water, Flux = _flux, Cap = _cap, Basin = _basin, Nx = _nx, Nz = _nz,
                    Cell = _cell, Gravity = -Physics.gravity.y, Viscosity = _viscosity, Smooth = _smoothing, Dt = STEP
                }.Schedule(chain);
            }
            if (_carry >= STEP)
                _carry = 0f; // a slow frame: drop the rest rather than pile up steps

            chain = new DriftJob
            {
                Water = _water, Flux = _flux, Stir = _stir, Scum = _scum, Foam = _foamAmount,
                ScumNext = _scumNext, FoamNext = _foamNext, Nx = _nx, Nz = _nz, Cell = _cell, Dt = dt
            }.Schedule(chain);
            chain = new DropJob
            {
                Drops = _drops, Matrices = _dropMatrices, Count = _dropCount,
                Water = _water, Foam = _foamAmount, Floor = _floor,
                Origin = _origin, Cell = _cell, Nx = _nx, Nz = _nz,
                Gravity = Physics.gravity.y, Dt = dt
            }.Schedule(chain);
            chain = new TexelJob
            {
                Water = _water, Foam = _foamAmount, Scum = _scum, Floor = _floor, Over = _over, Texels = _texels,
                Level = Level, HeightStep = _heightStep
            }.Schedule(chain);

            _job = chain;
            _jobRunning = true;
            _textureFresh = true;
            JobHandle.ScheduleBatchedJobs();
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
                int x = Random.Range(1, _nx - 1), z = Random.Range(1, _nz - 1);
                Dent(x + _nx * z, 0.001f);
            }
        }

        /// <summary>A tiny dent: water out of one cell into its four neighbours (a ring starts).</summary>
        private void Dent(int i, float amount)
        {
            if (_water[i] <= WET)
                return;
            amount = math.min(amount, _water[i]);
            _water[i] -= amount;
            _water[i - 1] += amount * 0.25f; _water[i + 1] += amount * 0.25f;
            _water[i - _nx] += amount * 0.25f; _water[i + _nx] += amount * 0.25f;
        }

        // ---------- Bodies in it (the tank) ----------

        private void Bodies(float dt)
        {
            // Last frame's hulls are gone from where they stood: those cells take water again.
            foreach (int i in _capped)
                _cap[i] = float.MaxValue;
            _capped.Clear();
            foreach (int i in _overCells)
                _over[i] = float.MinValue;
            _overCells.Clear();
            foreach (BodyState s in _bodies.Values)
                s.Seen = false;

            Vector3 centre = transform.position;
            OverlapMarker.Begin();
            int count = Physics.OverlapBoxNonAlloc(centre, new Vector3(_size.x * 0.5f, 1.5f, _size.y * 0.5f), s_overlap,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            OverlapMarker.End();
            for (int k = 0; k < count; k++)
            {
                Rigidbody body = s_overlap[k].attachedRigidbody;
                if (body == null)
                    continue;
                if (!_bodies.TryGetValue(body, out BodyState state))
                {
                    state = new BodyState { Local = LocalBounds(body) };
                    if (body.GetComponent<VoxelizedModel>() != null)
                        state.Coat = body.TryGetComponent(out VoxelWaterCoat coat) ? coat : body.gameObject.AddComponent<VoxelWaterCoat>();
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

        /// <summary>A body standing or moving in the water: it pushes the water aside, stirs the scum, is held back and throws spray.</summary>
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
            if (min.y > Level + 0.4f)
            {
                state.Submerged = 0f;
                return;
            }

            // The footprint's cells and a band round it (the swell ahead and alongside, the hollow astern).
            const float PAD = 2.4f;
            CellOf(min - new Vector3(PAD, 0f, PAD), out int x0, out int z0);
            CellOf(max + new Vector3(PAD, 0f, PAD), out int x1, out int z1);
            x0 = Mathf.Max(1, x0); z0 = Mathf.Max(1, z0);
            x1 = Mathf.Min(_nx - 2, x1); z1 = Mathf.Min(_nz - 2, z1);

            Vector3 velocity = body.linearVelocity;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            // Which way along the hull it goes: +1 forward, -1 reversing.
            float way = Vector3.Dot(velocity, t.forward) >= 0f ? 1f : -1f;
            float level = state.WaterLevel > float.MinValue ? state.WaterLevel : Level;
            // The bow wave (the user: a big wave that climbs onto the tank, no spray): as high as the speed and the depth.
            float bow = Mathf.Clamp(speed * 0.06f, 0f, 0.35f) * Mathf.Clamp01(state.Submerged * 1.5f);
            // The cells round the hull, in Burst (managed, this loop alone cost a third of a millisecond).
            var result = new NativeArray<float>(4, Allocator.TempJob);
            CellsMarker.Begin();
            new WadeJob
            {
                Floor = _floor, Basin = _basin, Water = _water, Foam = _foamAmount, Cap = _cap, Over = _over,
                Capped = _capped, OverCells = _overCells, Result = result,
                ToLocal = toLocal, ToWorld = toWorld, Center = local.center, Extents = local.extents, MinY = local.min.y,
                Way = way, LevelHere = level, StartLevel = Level, Bow = bow, Dt = dt,
                X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, Nx = _nx, Origin = _origin, Cell = _cell
            }.Run();
            CellsMarker.End();
            int wetCells = (int)result[0];
            float deepest = result[1];
            float highest = result[2];
            result.Dispose();


            if (highest > float.MinValue)
                state.WaterLevel = state.WaterLevel > float.MinValue ? Mathf.Lerp(state.WaterLevel, highest, 1f - Mathf.Exp(-2f * dt)) : highest;

            float wasIn = state.Submerged;
            state.Submerged = wetCells > 0 ? Mathf.Clamp01(deepest / 0.5f) : 0f;
            if (wetCells == 0)
                return;
            Wake(); // a body in the water keeps it stepping

            if (state.Coat != null && deepest > 0.15f && highest > float.MinValue)
                state.Coat.InWater(highest, dt);

            // What floats is dragged along with the hull and churned round it (the user: the scum mixes as we drive).
            if (speed > 0.2f)
            {
                Vector3 mid = toWorld.MultiplyPoint3x4(local.center);
                float reach = Mathf.Max(local.extents.x, local.extents.z) + 0.8f;
                Stir(mid, reach, new Vector2(velocity.x, velocity.z) * (6f * dt), 0f);
            }

            // Into the water fast (dropped, thrown in): a splash the size of its fall.
            // Into the water from above (dropped, thrown in; not driving down the bank: the user saw drops flung metres up
            // when the tank went in): a splash the size of its fall.
            if (wasIn <= 0.01f && velocity.y < -3f && -velocity.y > speed)
            {
                Vector3 at = toWorld.MultiplyPoint3x4(local.center);
                at.y = SurfaceY(at);
                float size = Mathf.Clamp01(local.size.x * local.size.z / 8f);
                Splash(at, Mathf.Clamp(-velocity.y * 0.05f * (0.3f + size), 0.05f, 0.6f), velocity);
            }

            if (body.isKinematic)
                return;

            // Held back a little (the user: the tank slows a little in it).
            float keep = Mathf.Exp(-_drag * state.Submerged * dt);
            body.linearVelocity = new Vector3(velocity.x * keep, velocity.y, velocity.z * keep);
            body.angularVelocity *= Mathf.Exp(-_drag * 0.5f * state.Submerged * dt);

            if (speed < 0.6f)
                return;
            Churn(body, state, local, toWorld, velocity, speed, dt);
        }

        /// <summary>
        /// The shape of the water round a hull moving through it, in shares of the bow wave's height (smooth, no edges):
        /// <paramref name="ahead"/> m forward of the bow (negative: alongside or behind), <paramref name="aside"/> m out from
        /// the hull's side (negative: in line with the hull), <paramref name="halfLength"/> the hull's half length.
        /// A swell at the bow, parting into ridges that wrap along both sides and sink towards the stern; a hollow
        /// along the rear half and astern.
        /// </summary>
        internal static float HullWave(float ahead, float aside, float halfLength)
        {
            float length = 2f * halfLength;
            float outSide = Mathf.Max(0f, aside);
            // The swell in front of the bow: highest a hand ahead of it, across the bow and a little past its corners.
            float bow = Mathf.Exp(-Sq((ahead - 0.15f) / 0.55f)) * Mathf.Exp(-Sq(outSide / 0.7f)) * (ahead > -0.3f ? 1f : Mathf.Exp(-Sq((ahead + 0.3f) / 0.4f)));
            // Alongside: from the bow (0) to the stern (1).
            float back = Mathf.Clamp01(-ahead / length);
            float beside = aside > -0.05f && ahead < 0.2f && ahead > -length - 0.3f ? 1f : 0f;
            // The ridge the swell parts into, close along the side, sinking and drifting out towards the stern.
            float ridge = beside * Mathf.Exp(-Sq((outSide - 0.2f - 0.5f * back) / (0.35f + 0.3f * back))) * (1f - back * 0.75f) * 0.75f
                          * Smooth01((0.1f - ahead) / 0.6f); // it takes over from the swell past the bow
            // The hollow along the rear half and astern.
            float hollow = beside * Mathf.Exp(-Sq((outSide - 0.1f) / 0.45f)) * Smooth01((back - 0.45f) / 0.55f) * 0.4f;
            float stern = Mathf.Exp(-Sq((ahead + length + 0.4f) / 0.7f)) * Mathf.Exp(-Sq(outSide / 0.8f)) * 0.45f;
            float shape = bow + ridge - hollow - stern;
            return Mathf.Abs(shape) < 0.02f ? 0f : shape;

            static float Sq(float v) => v * v;
            static float Smooth01(float v) { v = Mathf.Clamp01(v); return v * v * (3f - 2f * v); }
        }

        /// <summary>
        /// The tracks churn the water along both sides: foam, the scum swirled, now and then a drop or two (the user: no
        /// heap of voxels thrown off the nose; the bow makes a wave instead).
        /// </summary>
        private void Churn(Rigidbody body, BodyState state, Bounds local, Matrix4x4 toWorld, Vector3 velocity, float speed, float dt)
        {
            Transform t = body.transform;
            Vector3 heading = Vector3.Dot(velocity, t.forward) >= 0f ? t.forward : -t.forward;
            Vector3 side = t.right;
            state.WakeDebt += speed * 10f * state.Submerged * dt;
            while (state.WakeDebt >= 1f)
            {
                state.WakeDebt -= 1f;
                float s = Random.value < 0.5f ? -1f : 1f;
                float along = Random.Range(local.min.z, local.max.z);
                Vector3 at = toWorld.MultiplyPoint3x4(new Vector3(local.center.x + s * (local.extents.x + 0.1f), local.min.y, along));
                at.y = SurfaceY(at) + 0.03f;
                if (Random.value < 0.12f)
                    AddDrop(at, -heading * (speed * Random.Range(0.1f, 0.3f)) + side * (s * Random.Range(0.3f, 0.9f)) +
                                Vector3.up * Random.Range(0.6f, 1.4f), Random.Range(0.04f, 0.07f), 1.5f);
                if (CellOf(at, out int x, out int z) && x > 0 && z > 0 && x < _nx - 1 && z < _nz - 1)
                {
                    _foamAmount[x + _nx * z] = math.min(1.2f, _foamAmount[x + _nx * z] + 0.3f);
                    Stir(at, 0.5f, new Vector2(side.x, side.z) * (s * Random.Range(0.5f, 1.5f)) - new Vector2(heading.x, heading.z) * 0.5f);
                }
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
        private static readonly int FloorTexId = Shader.PropertyToID("_FloorTex");
        private static readonly int WaterRectId = Shader.PropertyToID("_WaterRect");
        private static readonly int WaterTexelId = Shader.PropertyToID("_WaterTexel");
        private static readonly int ShallowId = Shader.PropertyToID("_Shallow");
        private static readonly int DeepId = Shader.PropertyToID("_Deep");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int DropModeId = Shader.PropertyToID("_DropMode");

        /// <summary>
        /// A vertex of the static surface mesh: x and z where it stands (world), y its role (0 a top's corner, 1 a side's
        /// top edge, 2 a side's bottom edge); the face's normal; uv the centre (x, z) of its cell. The vertex shader lifts it
        /// to the heights in the cells' textures.
        /// </summary>
        private struct SurfaceVertex
        {
            public float3 Position;
            public float3 Normal;
            public float2 Cell;
        }

        private static readonly VertexAttributeDescriptor[] SurfaceLayout =
        {
            new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        private void CreateLook()
        {
            _mesh ??= VoxelDebris.BuildCubeMesh();
            BuildSurface();
            if (_texture != null)
                Destroy(_texture);
            _texture = new Texture2D(_nx, _nz, TextureFormat.RGBAHalf, false, true)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VoxelWater cells (runtime)"
            };
            if (_floorTexture != null)
                Destroy(_floorTexture);
            _floorTexture = new Texture2D(_nx, _nz, TextureFormat.RHalf, false, true)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VoxelWater ground (runtime)"
            };
            for (int i = 0; i < _floorTexels.Length; i++)
                _floorTexels[i] = (half)math.clamp(_floor[i] - Level, -100f, 100f);
            _floorTexture.SetPixelData(_floorTexels, 0);
            _floorTexture.Apply(false, false);

            Shader shader = Shader.Find("Game/VoxelWater");
            if (shader == null)
            {
                Debug.LogError("[VoxelWater] Shader Game/VoxelWater not found");
                return;
            }
            _columnMaterial ??= new Material(shader) { name = "VoxelWater (runtime)" };
            _dropMaterial ??= new Material(shader) { enableInstancing = true, name = "VoxelWater drops (runtime)" };
            foreach (Material m in new[] { _columnMaterial, _dropMaterial })
            {
                m.SetTexture(WaterTexId, _texture);
                m.SetTexture(FloorTexId, _floorTexture);
                m.SetVector(WaterRectId, new Vector4(_origin.x - _cell * 0.5f, _origin.z - _cell * 0.5f, 1f / (_nx * _cell), 1f / (_nz * _cell)));
                m.SetVector(WaterTexelId, new Vector4(1f / _nx, 1f / _nz, _cell, Level));
                m.SetColor(ShallowId, _shallow);
                m.SetColor(DeepId, _deep);
                m.SetColor(FoamColorId, _foam);
            }
            _dropMaterial.SetFloat(DropModeId, 1f);
            _dropMaterial.SetColor(FoamColorId, _dropColor);
        }

        /// <summary>
        /// The surface's mesh, made once: for every cell of the basin a top and four sides, all at the level; the vertex
        /// shader lifts them to the water's heights (a dry cell, or a side with nothing lower beside it, folds to nothing).
        /// </summary>
        private void BuildSurface()
        {
            int cells = 0;
            for (int i = 0; i < _basin.Length; i++)
                if (_basin[i] != 0)
                    cells++;
            var vertices = new NativeArray<SurfaceVertex>(cells * 20, Allocator.Temp);
            var indices = new NativeArray<uint>(cells * 30, Allocator.Temp);
            int q = 0;
            float h = _cell * 0.5f;
            for (int z = 0; z < _nz; z++)
            for (int x = 0; x < _nx; x++)
            {
                if (_basin[x + _nx * z] == 0)
                    continue;
                float3 c = CellCentre(x, z);
                float2 cell = c.xz;
                float x0 = c.x - h, x1 = c.x + h, z0 = c.z - h, z1 = c.z + h;
                // Corners clockwise seen from the side the normal points to (Unity's front face); y is the role.
                Quad(new float3(x0, 0, z1), new float3(x1, 0, z1), new float3(x1, 0, z0), new float3(x0, 0, z0), new float3(0, 1, 0));
                Quad(new float3(x1, 1, z0), new float3(x1, 1, z1), new float3(x1, 2, z1), new float3(x1, 2, z0), new float3(1, 0, 0));
                Quad(new float3(x0, 1, z1), new float3(x0, 1, z0), new float3(x0, 2, z0), new float3(x0, 2, z1), new float3(-1, 0, 0));
                Quad(new float3(x1, 1, z1), new float3(x0, 1, z1), new float3(x0, 2, z1), new float3(x1, 2, z1), new float3(0, 0, 1));
                Quad(new float3(x0, 1, z0), new float3(x1, 1, z0), new float3(x1, 2, z0), new float3(x0, 2, z0), new float3(0, 0, -1));

                void Quad(float3 a, float3 b, float3 c2, float3 d, float3 n)
                {
                    int v = q * 4;
                    vertices[v] = new SurfaceVertex { Position = a, Normal = n, Cell = cell };
                    vertices[v + 1] = new SurfaceVertex { Position = b, Normal = n, Cell = cell };
                    vertices[v + 2] = new SurfaceVertex { Position = c2, Normal = n, Cell = cell };
                    vertices[v + 3] = new SurfaceVertex { Position = d, Normal = n, Cell = cell };
                    int k = q * 6;
                    indices[k] = (uint)v; indices[k + 1] = (uint)(v + 1); indices[k + 2] = (uint)(v + 2);
                    indices[k + 3] = (uint)v; indices[k + 4] = (uint)(v + 2); indices[k + 5] = (uint)(v + 3);
                    q++;
                }
            }

            if (_surface == null)
                _surface = new Mesh { name = "VoxelWater surface (runtime)", indexFormat = IndexFormat.UInt32 };
            _surface.Clear();
            _surface.SetVertexBufferParams(q * 4, SurfaceLayout);
            _surface.SetVertexBufferData(vertices, 0, 0, q * 4);
            _surface.SetIndexBufferParams(q * 6, IndexFormat.UInt32);
            _surface.SetIndexBufferData(indices, 0, 0, q * 6);
            _surface.SetSubMesh(0, new SubMeshDescriptor(0, q * 6), MeshUpdateFlags.DontRecalculateBounds);
            _surface.bounds = new Bounds(transform.position, new Vector3(_size.x + 2f, 14f, _size.y + 2f));
            _surface.UploadMeshData(true);
            vertices.Dispose();
            indices.Dispose();
        }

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
            Graphics.RenderMesh(rp, _surface, 0, Matrix4x4.identity);

            int drops = _drawnDrops;
            if (drops == 0)
                return;
            rp.material = _dropMaterial;
            for (int start = 0; start < drops; start += BATCH)
                Graphics.RenderMeshInstanced(rp, _mesh, 0, _drawMatrices.Reinterpret<Matrix4x4>(), Mathf.Min(BATCH, drops - start), start);
        }

        private void Release()
        {
            s_all.Remove(this);
            if (!_built)
                return;
            Sync();
            _built = false;
            _floor.Dispose(); _water.Dispose(); _foamAmount.Dispose(); _scum.Dispose(); _foamNext.Dispose(); _scumNext.Dispose();
            _flux.Dispose(); _cap.Dispose(); _basin.Dispose(); _over.Dispose(); _stir.Dispose(); _texels.Dispose(); _floorTexels.Dispose();
            _drops.Dispose(); _dropMatrices.Dispose(); _drawMatrices.Dispose(); _dropCount.Dispose(); _capped.Dispose(); _overCells.Dispose();
        }

        private void OnDestroy()
        {
            Release();
            if (_texture != null) Destroy(_texture);
            if (_floorTexture != null) Destroy(_floorTexture);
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

        /// <summary>
        /// The water flows ("virtual pipes"): each cell pushes water to every neighbour whose surface is lower, the push
        /// keeps its speed from step to step (waves) and is scaled so no cell gives more than it has. The edge of the
        /// rectangle is a wall.
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct FlowJob : IJob
        {
            [ReadOnly] public NativeArray<float> Floor, Cap;
            [ReadOnly] public NativeArray<byte> Basin;
            public NativeArray<float> Water;
            public NativeArray<float4> Flux;
            public int Nx, Nz;
            public float Cell, Gravity, Viscosity, Smooth, Dt;

            public void Execute()
            {
                float k = Dt * Gravity / (Cell * Cell);
                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    float d = Water[i];
                    if (d <= 0f)
                    {
                        Flux[i] = float4.zero;
                        continue;
                    }
                    float h = Floor[i] + d;
                    float4 f = Flux[i] * Viscosity;
                    f.x = x > 0 ? Pipe(f.x, h, d, i - 1, k) : 0f;
                    f.y = x < Nx - 1 ? Pipe(f.y, h, d, i + 1, k) : 0f;
                    f.z = z > 0 ? Pipe(f.z, h, d, i - Nx, k) : 0f;
                    f.w = z < Nz - 1 ? Pipe(f.w, h, d, i + Nx, k) : 0f;
                    float out_ = (f.x + f.y + f.z + f.w) * Dt;
                    if (out_ > d)
                        f *= d / out_;
                    Flux[i] = f;
                }

                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    float4 f = Flux[i];
                    float inflow = (x > 0 ? Flux[i - 1].y : 0f) + (x < Nx - 1 ? Flux[i + 1].x : 0f) +
                                   (z > 0 ? Flux[i - Nx].w : 0f) + (z < Nz - 1 ? Flux[i + Nx].z : 0f);
                    Water[i] = math.max(0f, Water[i] + (inflow - (f.x + f.y + f.z + f.w)) * Dt);
                    // At the rectangle's edge water soaks away into the ground: it thins out there, no straight wall of
                    // water where the simulation ends (the user drove past it).
                    if (x < EDGE_SOAK || z < EDGE_SOAK || x >= Nx - EDGE_SOAK || z >= Nz - EDGE_SOAK)
                        Water[i] *= 0.97f;
                    else if (Basin[i] == 0)
                        Water[i] *= 0.97f; // out of the basin (pushed onto the bank): it soaks away, never runs on
                }

                // Short ripples die out, long waves run on (the user: a third of the small ripple, rich waves): each pair
                // of wet neighbours evens out a little of its difference, which kills a wave the faster the shorter it is.
                if (Smooth <= 0f)
                    return;
                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    if (Water[i] <= WET)
                        continue;
                    if (x < Nx - 1)
                        Even(i, i + 1);
                    if (z < Nz - 1)
                        Even(i, i + Nx);
                }
            }

            private void Even(int i, int j)
            {
                if (Water[j] <= WET)
                    return;
                float t = Smooth * ((Floor[i] + Water[i]) - (Floor[j] + Water[j]));
                t = t > 0f ? math.min(t, Water[i] * 0.25f) : math.max(t, -Water[j] * 0.25f);
                if ((t > 0f && (Water[j] >= Cap[j] || Basin[j] == 0)) || (t < 0f && (Water[i] >= Cap[i] || Basin[i] == 0)))
                    return; // not into a cell under a hull
                Water[i] -= t;
                Water[j] += t;
            }

            // The push through one pipe grows with the drop in surface; waves run as fast as the water is deep.
            private float Pipe(float f, float h, float d, int j, float k)
            {
                float dj = Water[j];
                // A cell under a hull is full at the hull's bottom: nothing flows back in (no churn round a tank standing still).
                if (dj >= Cap[j] || Basin[j] == 0) // full under a hull, or out of the basin: nothing flows in
                    return 0f;
                float drop = h - (Floor[j] + dj);
                float depth = math.clamp(math.max(d, dj), 0.02f, 0.6f);
                return math.max(0f, f + k * depth * drop);
            }
        }

        /// <summary>
        /// What floats (scum, foam) drifts with the water's flow and the bodies' stir: each cell takes what was upstream of
        /// it (traced back along the flow). Foam fades, the stir dies down.
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct DriftJob : IJob
        {
            [ReadOnly] public NativeArray<float> Water;
            public NativeArray<float> Scum, Foam, ScumNext, FoamNext;
            [ReadOnly] public NativeArray<float4> Flux;
            public NativeArray<float2> Stir;
            public int Nx, Nz;
            public float Cell, Dt;

            public void Execute()
            {
                float fade = math.exp(-0.6f * Dt);
                float calm = math.exp(-1.5f * Dt);
                for (int z = 0; z < Nz; z++)
                for (int x = 0; x < Nx; x++)
                {
                    int i = x + Nx * z;
                    float d = Water[i];
                    if (d <= WET)
                    {
                        ScumNext[i] = Scum[i];
                        FoamNext[i] = 0f;
                        Stir[i] = float2.zero;
                        continue;
                    }
                    // The flow through the cell's faces as a speed (m/s): water across a face over the depth.
                    float4 f = Flux[i];
                    float inL = x > 0 ? Flux[i - 1].y : 0f;
                    float inR = x < Nx - 1 ? Flux[i + 1].x : 0f;
                    float inD = z > 0 ? Flux[i - Nx].w : 0f;
                    float inU = z < Nz - 1 ? Flux[i + Nx].z : 0f;
                    float2 flow = new float2(inL - f.x + f.y - inR, inD - f.z + f.w - inU) * 0.5f * Cell / math.max(d, 0.05f);
                    float2 v = math.clamp(flow * 3f + Stir[i], -3f, 3f);
                    float2 from = new float2(x, z) - v * Dt / Cell;
                    ScumNext[i] = Sample(Scum, from, i);
                    FoamNext[i] = Sample(Foam, from, i) * fade;
                    Stir[i] *= calm;
                }
                Scum.CopyFrom(ScumNext);
                Foam.CopyFrom(FoamNext);
            }

            // Bilinear, from water cells only (a dry neighbour gives this cell's own value).
            private float Sample(NativeArray<float> field, float2 p, int self)
            {
                p = math.clamp(p, 0f, new float2(Nx - 1, Nz - 1));
                int2 a = (int2)math.floor(p);
                int2 b = math.min(a + 1, new int2(Nx - 1, Nz - 1));
                float2 t = p - a;
                float own = field[self];
                float v00 = Value(field, a.x + Nx * a.y, own), v10 = Value(field, b.x + Nx * a.y, own);
                float v01 = Value(field, a.x + Nx * b.y, own), v11 = Value(field, b.x + Nx * b.y, own);
                return math.lerp(math.lerp(v00, v10, t.x), math.lerp(v01, v11, t.x), t.y);
            }

            private float Value(NativeArray<float> field, int i, float own) => Water[i] > WET ? field[i] : own;
        }

        /// <summary>The drops fly and fall; one that lands in the water dents it and leaves a little foam; then their matrices.</summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct DropJob : IJob
        {
            public NativeList<Drop> Drops;
            [WriteOnly] public NativeArray<float4x4> Matrices;
            public NativeReference<int> Count;
            public NativeArray<float> Water, Foam;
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
                            float top = Floor[i] + Water[i];
                            if (d.Position.y <= top)
                            {
                                if (Water[i] > WET)
                                {
                                    // Back in: a ring the size of the drop.
                                    float dent = math.min(Water[i], d.Size * d.Size * 1f * math.min(1f, -d.Velocity.y * 0.25f));
                                    Water[i] -= dent;
                                    Water[i - 1] += dent * 0.25f; Water[i + 1] += dent * 0.25f;
                                    Water[i - Nx] += dent * 0.25f; Water[i + Nx] += dent * 0.25f;
                                    Foam[i] = math.min(1.5f, Foam[i] + d.Size * 2f);
                                }
                                continue; // on the shore: soaks in
                            }
                        }
                        else if (d.Position.y <= Origin.y - 0.5f)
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


        /// <summary>
        /// A body in the water, on its cells (run at once on the main thread, in Burst): under the hull the water goes out to
        /// the sides (and the cell holds no more than the room under the hull), over it the water is drawn at the level round
        /// it with the bow wave washing up the glacis; round it, the water is drawn towards the smooth wave of a hull pushing
        /// through (HullWave), the volume kept. Result: wet cells under the hull, deepest, the highest level round it, -.
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct WadeJob : IJob
        {
            [ReadOnly] public NativeArray<float> Floor;
            [ReadOnly] public NativeArray<byte> Basin;
            public NativeArray<float> Water, Foam, Cap, Over;
            public NativeList<int> Capped, OverCells;
            public NativeArray<float> Result;
            public float4x4 ToLocal, ToWorld;
            public float3 Center, Extents;
            public float MinY, Way, LevelHere, StartLevel, Bow, Dt;
            public int X0, X1, Z0, Z1, Nx;
            public float3 Origin;
            public float Cell;

            public void Execute()
            {
                var band = new NativeList<int>(256, Allocator.Temp);
                float waved = 0f;
                int wetCells = 0;
                float deepest = 0f;
                float highest = float.MinValue;
                float relax = 1f - math.exp(-6f * Dt);
                for (int z = Z0; z <= Z1; z++)
                for (int x = X0; x <= X1; x++)
                {
                    int i = x + Nx * z;
                    float3 c = Origin + new float3(x * Cell, 0f, z * Cell);
                    float top = Floor[i] + Water[i];
                    if (Water[i] > WET && top < StartLevel + 0.6f) // the level it stands in (no odd spike)
                        highest = math.max(highest, top);
                    float3 p = math.transform(ToLocal, new float3(c.x, LevelHere, c.z));
                    float along = Way * (p.z - Center.z); // forward of the hull's middle, the way it goes
                    float aside = math.abs(p.x - Center.x) - Extents.x;
                    bool inside = aside <= 0f && math.abs(p.z - Center.z) <= Extents.z;

                    if (!inside)
                    {
                        if (Bow <= 0f || Water[i] <= WET || Basin[i] == 0) // the wave keeps to the basin
                            continue;
                        float shape = HullWave(along - Extents.z, aside, Extents.z);
                        if (shape == 0f)
                            continue;
                        float want = LevelHere + Bow * shape - Floor[i];
                        if (want <= 0f)
                            continue;
                        float change = (want - Water[i]) * relax;
                        Water[i] += change;
                        waved += change;
                        band.Add(i);
                        if (shape > 0.6f)
                            Foam[i] = math.min(0.8f, Foam[i] + Dt * 0.8f);
                        continue;
                    }

                    // The hull's bottom over this cell (the hull may be tilted).
                    float bottom = math.transform(ToWorld, new float3(p.x, MinY, p.z)).y;
                    // Under the hull when it is lower than the water round it (a cell it emptied stays under it).
                    if (bottom >= math.max(top, LevelHere))
                        continue;
                    wetCells++;
                    deepest = math.max(deepest, math.max(top, LevelHere) - bottom);
                    // The water where the hull is goes out to the sides (not out of the basin).
                    float room = math.max(0f, bottom - Floor[i]);
                    if (Water[i] > room)
                    {
                        float share = (Water[i] - room) * 0.25f;
                        Water[i] = room;
                        Spill(i - 1, share, i); Spill(i + 1, share, i); Spill(i - Nx, share, i); Spill(i + Nx, share, i);
                    }
                    Cap[i] = room;
                    Capped.Add(i);
                    // Over the hull the water is drawn at the level round it; its front takes the bow wave.
                    float front = math.saturate((along / math.max(0.1f, Extents.z) - 0.3f) / 0.7f);
                    front = front * front * (3f - 2f * front);
                    Over[i] = LevelHere + Bow * 0.8f * front;
                    OverCells.Add(i);
                }

                // The wave shape moves water, it does not make or lose any: what it drew in comes out of its band evenly.
                if (band.Length > 0 && waved != 0f)
                {
                    float each = waved / band.Length;
                    for (int k = 0; k < band.Length; k++)
                        Water[band[k]] = math.max(0f, Water[band[k]] - each);
                }
                band.Dispose();
                Result[0] = wetCells;
                Result[1] = deepest;
                Result[2] = highest;
            }

            private void Spill(int j, float amount, int from)
            {
                if (Basin[j] != 0)
                    Water[j] += amount;
                else
                    Water[from] += amount;
            }
        }

        /// <summary>
        /// The cells' texture the shader lifts the surface by: x the top over the level (in steps of HeightStep; over a
        /// hull standing in it, the water drawn over its deck), y foam, z depth, w 1 + scum for water (0 dry).
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct TexelJob : IJob
        {
            [ReadOnly] public NativeArray<float> Water, Foam, Scum, Floor, Over;
            [WriteOnly] public NativeArray<half4> Texels;
            public float Level, HeightStep;

            public void Execute()
            {
                for (int i = 0; i < Water.Length; i++)
                {
                    bool wet = Water[i] > WET || Over[i] > Floor[i] + WET;
                    if (!wet)
                    {
                        Texels[i] = default;
                        continue;
                    }
                    float ground = Floor[i] - Level;
                    float depth = math.max(Water[i], Over[i] - Floor[i]);
                    float top = math.max(math.round((ground + depth) / HeightStep) * HeightStep, ground + 0.01f);
                    Texels[i] = new half4((half)top, (half)math.saturate(Foam[i]), (half)depth, (half)(1f + math.saturate(Scum[i])));
                }
            }
        }
    }
}
