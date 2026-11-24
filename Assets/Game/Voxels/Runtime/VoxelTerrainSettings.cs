using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// Put on the parent of the ground tiles (VoxelStructure, Ground): the tiles then rise and
    /// fall with <see cref="VoxelTerrain"/> instead of lying flat. Holds the shape of the hills and
    /// the flat pads the town stands on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VoxelTerrainSettings : MonoBehaviour
    {
        [SerializeField] private TerrainShape _shape = TerrainShape.Default;

        [Tooltip("Draw the ground as a smooth surface over the voxels (no 10 cm terraces). Off: plain cubes.")]
        [SerializeField] private bool _smooth;

        [Tooltip("Streets: centre lines (x0, z0, x1, z1), cobbled, with a kerb either side and a frayed verge beyond.")]
        [SerializeField] private Vector4[] _streets = new Vector4[0];
        [Tooltip("Half the width (m) of a street's road.")]
        [SerializeField] private float _roadHalfWidth = 1.6f;
        [Tooltip("Width (m) of the frayed strip beyond each kerb, where cobbles and earth give way to the ground.")]
        [SerializeField] private float _vergeWidth = 1.2f;

        [Tooltip("A town's streets: asphalt with painted lines and a flagstone pavement (the verge's width) beyond the kerb, not cobbles.")]
        [SerializeField] private bool _asphalt;

        [Tooltip("Asphalt only, one per street: half the carriageway (x) and the pavement beyond the kerb (y), m. Missing: the road half and verge above.")]
        [SerializeField] private Vector2[] _streetWidths = new Vector2[0];

        [Tooltip("Asphalt only: paved and planted areas off the street, rectangles x0, z0, x1, z1 (m); the kind of each in Paved Kinds (VoxelTerrain.PAVED_*).")]
        [SerializeField] private Vector4[] _paved = new Vector4[0];

        [SerializeField] private int[] _pavedKinds = new int[0];

        [Tooltip("Flat pads: x, z, radius (m), level (world height). They blend into the hills over a few metres.")]
        [SerializeField] private Vector4[] _pads = new Vector4[0];

        private static VoxelTerrainSettings s_active;

        public TerrainShape Shape => _shape;
        public Vector4[] Pads => _pads;
        public bool Smooth => _smooth;
        public Vector4[] Streets => _streets;
        public float RoadHalfWidth => _roadHalfWidth;
        public float VergeWidth => _vergeWidth;
        public bool Asphalt => _asphalt;

        /// <summary>
        /// Everything a town (asphalt) ground needs in one list for the voxel job: the street segments, then one (half,
        /// pavement, 0, 0) per street, then each paved area as its rectangle and (kind, 0, 0, 0).
        /// </summary>
        public Vector4[] AsphaltData()
        {
            int n = _streets.Length;
            var data = new Vector4[n * 2 + _paved.Length * 2];
            for (int i = 0; i < n; i++)
            {
                data[i] = _streets[i];
                Vector2 w = i < _streetWidths.Length ? _streetWidths[i] : new Vector2(_roadHalfWidth, _vergeWidth);
                data[n + i] = new Vector4(w.x, w.y, 0f, 0f);
            }

            for (int r = 0; r < _paved.Length; r++)
            {
                data[2 * n + 2 * r] = _paved[r];
                data[2 * n + 2 * r + 1] = new Vector4(r < _pavedKinds.Length ? _pavedKinds[r] : 0, 0f, 0f, 0f);
            }

            return data;
        }

        /// <summary>The terrain of the scene, if it has one.</summary>
        public static VoxelTerrainSettings Active => s_active;

        public float HeightAt(Vector3 world) => VoxelTerrain.Height(new Vector2(world.x, world.z), _shape, _pads);

        /// <summary>The soil the ground was made with at a point (a crater shows earth, but still counts as its soil).</summary>
        public TerrainSoil SoilAt(Vector3 world)
        {
            var xz = new Vector2(world.x, world.z);
            if (_asphalt)
                return TownPaved(xz) ? TerrainSoil.Paved : VoxelTerrain.Soil(xz, _shape, _pads);
            int zone = VoxelTerrain.StreetZone(xz, _streets, _roadHalfWidth, _vergeWidth);
            return zone is VoxelTerrain.STREET_ROAD or VoxelTerrain.STREET_KERB
                ? TerrainSoil.Paved
                : VoxelTerrain.Soil(xz, _shape, _pads);
        }

        /// <summary>A town point on a carriageway, kerb or pavement (by each street's own widths), or on a hard paved area.</summary>
        private bool TownPaved(Vector2 xz)
        {
            for (int i = 0; i < _streets.Length; i++)
            {
                Vector4 s = _streets[i];
                Vector2 a = new(s.x, s.y), ab = new Vector2(s.z, s.w) - a;
                float t = Mathf.Clamp01(Vector2.Dot(xz - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                Vector2 w = i < _streetWidths.Length ? _streetWidths[i] : new Vector2(_roadHalfWidth, _vergeWidth);
                if (Vector2.Distance(xz, a + ab * t) < w.x + VoxelTerrain.KERB + w.y)
                    return true;
            }

            for (int r = 0; r < _paved.Length; r++)
            {
                Vector4 p = _paved[r];
                int kind = r < _pavedKinds.Length ? _pavedKinds[r] : 0;
                if (kind is VoxelTerrain.PAVED_DRIVEWAY or VoxelTerrain.PAVED_PATH or VoxelTerrain.PAVED_LOT && xz.x >= p.x && xz.x < p.z && xz.y >= p.y && xz.y < p.w)
                    return true;
            }

            return false;
        }

        public void Set(TerrainShape shape, Vector4[] pads, Vector4[] streets = null)
        {
            _shape = shape;
            _pads = pads;
            _streets = streets ?? new Vector4[0];
        }

        private void OnEnable() => s_active = this;

        private void OnDisable()
        {
            if (s_active == this)
                s_active = null;
        }
    }
}
