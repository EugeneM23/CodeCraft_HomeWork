using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A town prop's voxel grid while it is drawn: whole-voxel boxes on the grid, and round columns only for things that
    /// are round (poles, barrels, wheels, trunks). Coordinates are voxels, boxes are [min, max). Each voxel takes one of
    /// its material's four shades by a hash of its cell, or of the plank / slab it belongs to.
    /// </summary>
    public sealed class TownPropBlueprint
    {
        public const float VOXEL_SIZE = 0.1f;

        /// <summary>How far a material's four shades spread round its colour.</summary>
        private const float SHADE_SPREAD = 0.09f;

        public readonly int3 Size;
        private readonly byte[] _voxels;
        private readonly uint _seed;

        /// <summary>kg per m³ of what breaks off: wood ~600, metal and stone more.</summary>
        public float Density = 600f;

        /// <summary>Collision cell edge (voxels): 1 every voxel; ragged things (bushes, chain-link) take 2 or 3.</summary>
        public int ColliderCell = 1;

        /// <summary>The colour of the CarPaint slot (a wreck's faded paint, by the seed).</summary>
        public Color CarPaint = new(0.38f, 0.36f, 0.31f);

        /// <summary>A lamp that gives no light (dead, or only sparking): its glass dark.</summary>
        public bool DarkGlass;

        public TownPropBlueprint(int x, int y, int z, uint seed)
        {
            Size = new int3(math.max(1, x), math.max(1, y), math.max(1, z));
            _voxels = new byte[Size.x * Size.y * Size.z];
            _seed = seed == 0 ? 1u : seed;
        }

        public uint Seed => _seed;

        public bool Inside(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < Size.x && y < Size.y && z < Size.z;

        public bool Has(int x, int y, int z) => Inside(x, y, z) && _voxels[x + Size.x * (y + Size.y * z)] != 0;

        /// <summary>One voxel; its shade by <paramref name="cell"/> (a plank, a slab) or, by default, by the voxel itself.</summary>
        public void Set(TownPropMaterial m, int x, int y, int z, int3? cell = null)
        {
            if (!Inside(x, y, z))
                return;
            int3 c = cell ?? new int3(x, y, z);
            int shade = (int)(Hash(c.x, c.y, c.z) % MeshVoxelizer.VARIANTS);
            _voxels[x + Size.x * (y + Size.y * z)] = (byte)(1 + (int)m * MeshVoxelizer.VARIANTS + shade);
        }

        /// <summary>The material of a solid voxel (undefined for an empty one: check Has first).</summary>
        public TownPropMaterial MaterialAt(int x, int y, int z) =>
            (TownPropMaterial)((_voxels[x + Size.x * (y + Size.y * z)] - 1) / MeshVoxelizer.VARIANTS);

        public void Clear(int x, int y, int z)
        {
            if (Inside(x, y, z))
                _voxels[x + Size.x * (y + Size.y * z)] = 0;
        }

        /// <summary>A box [x0, x1) × [y0, y1) × [z0, z1) of one material, one shade a voxel.</summary>
        public void Box(TownPropMaterial m, int x0, int x1, int y0, int y1, int z0, int z1)
        {
            for (int z = z0; z < z1; z++)
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                Set(m, x, y, z);
        }

        /// <summary>A box of one shade throughout: a plank, a slab, a sack.</summary>
        public void Piece(TownPropMaterial m, int x0, int x1, int y0, int y1, int z0, int z1)
        {
            var cell = new int3(x0 * 7 + x1, y0 * 5 + y1, z0 * 3 + z1);
            for (int z = z0; z < z1; z++)
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                Set(m, x, y, z, cell);
        }

        public void ClearBox(int x0, int x1, int y0, int y1, int z0, int z1)
        {
            for (int z = z0; z < z1; z++)
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
                Clear(x, y, z);
        }

        /// <summary>An upright round column, centre (cx, cz) in voxels (x.5 for an even width), radius r.</summary>
        public void ColumnY(TownPropMaterial m, float cx, float cz, float r, int y0, int y1)
        {
            for (int z = (int)math.floor(cz - r); z <= (int)math.ceil(cz + r); z++)
            for (int x = (int)math.floor(cx - r); x <= (int)math.ceil(cx + r); x++)
            {
                float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                if (dx * dx + dz * dz > r * r)
                    continue;
                for (int y = y0; y < y1; y++)
                    Set(m, x, y, z);
            }
        }

        /// <summary>A round piece lying along X (a wheel's axle runs along X), centre (cy, cz), radius r.</summary>
        public void ColumnX(TownPropMaterial m, float cy, float cz, float r, int x0, int x1)
        {
            for (int z = (int)math.floor(cz - r); z <= (int)math.ceil(cz + r); z++)
            for (int y = (int)math.floor(cy - r); y <= (int)math.ceil(cy + r); y++)
            {
                float dy = y + 0.5f - cy, dz = z + 0.5f - cz;
                if (dy * dy + dz * dz > r * r)
                    continue;
                for (int x = x0; x < x1; x++)
                    Set(m, x, y, z);
            }
        }

        /// <summary>A round piece lying along Z, centre (cx, cy), radius r.</summary>
        public void ColumnZ(TownPropMaterial m, float cx, float cy, float r, int z0, int z1)
        {
            for (int y = (int)math.floor(cy - r); y <= (int)math.ceil(cy + r); y++)
            for (int x = (int)math.floor(cx - r); x <= (int)math.ceil(cx + r); x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                if (dx * dx + dy * dy > r * r)
                    continue;
                for (int z = z0; z < z1; z++)
                    Set(m, x, y, z);
            }
        }

        /// <summary>A lumpy blob (a bush, a crown, a heap): an ellipsoid roughened by noise, cut flat at y0.</summary>
        public void Blob(TownPropMaterial m, TownPropMaterial m2, float3 centre, float3 radii, float rough, int y0 = 0)
        {
            int3 lo = (int3)math.floor(centre - radii * (1f + rough)), hi = (int3)math.ceil(centre + radii * (1f + rough));
            for (int z = lo.z; z <= hi.z; z++)
            for (int y = math.max(lo.y, y0); y <= hi.y; y++)
            for (int x = lo.x; x <= hi.x; x++)
            {
                float3 d = (new float3(x, y, z) + 0.5f - centre) / radii;
                float n = noise.snoise(new float3(x, y, z) * 0.22f + _seed * 0.71f);
                if (math.length(d) > 1f + n * rough)
                    continue;
                Set(Hash(x, y, z) % 3 == 0 ? m2 : m, x, y, z);
            }
        }

        /// <summary>A cheap integer hash of a cell and the seed.</summary>
        public uint Hash(int a, int b, int c)
        {
            uint h = _seed * 0x9E3779B1u ^ (uint)a * 0x85EBCA77u ^ (uint)b * 0xC2B2AE3Du ^ (uint)c * 0x27D4EB2Fu;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return h;
        }

        /// <summary>0..1 from the hash.</summary>
        public float Chance(int a, int b, int c) => (Hash(a, b, c) & 0xFFFF) / 65536f;

        /// <summary>The solid voxels, for the report.</summary>
        public int SolidCount
        {
            get
            {
                int n = 0;
                foreach (byte v in _voxels)
                    if (v != 0)
                        n++;
                return n;
            }
        }

        /// <summary>The grid for a body (the caller owns it).</summary>
        public NativeArray<byte> ToVoxels(Allocator allocator) => new(_voxels, allocator);

        /// <summary>The palette: every material's four shades, CarPaint by this blueprint's colour.</summary>
        public NativeArray<Color32> ToPalette(Allocator allocator)
        {
            var palette = new NativeArray<Color32>(256, allocator);
            int count = System.Enum.GetValues(typeof(TownPropMaterial)).Length;
            for (int i = 0; i < count; i++)
            {
                var m = (TownPropMaterial)i;
                Color colour = m == TownPropMaterial.CarPaint ? CarPaint : m == TownPropMaterial.LampGlass && DarkGlass ? new Color(0.16f, 0.16f, 0.15f) : Colour(m);
                float spread = m is TownPropMaterial.Glass or TownPropMaterial.LampGlass ? 0.02f
                    : m is TownPropMaterial.Leaves or TownPropMaterial.LeavesDark or TownPropMaterial.Earth ? 0.14f : SHADE_SPREAD;
                MeshVoxelizer.FillShades(palette, 1 + i * MeshVoxelizer.VARIANTS, colour, spread);
            }

            return palette;
        }

        /// <summary>Our muted night palette: weathered wood, dull paint, grey concrete, dry foliage.</summary>
        public static Color Colour(TownPropMaterial m) => m switch
        {
            TownPropMaterial.Wood => new Color(0.46f, 0.37f, 0.27f),
            TownPropMaterial.WoodDark => new Color(0.27f, 0.21f, 0.15f),
            TownPropMaterial.WoodPainted => new Color(0.56f, 0.54f, 0.49f),
            TownPropMaterial.Iron => new Color(0.13f, 0.13f, 0.14f),
            TownPropMaterial.Steel => new Color(0.42f, 0.43f, 0.43f),
            TownPropMaterial.Rust => new Color(0.36f, 0.21f, 0.13f),
            TownPropMaterial.Concrete => new Color(0.52f, 0.51f, 0.48f),
            TownPropMaterial.ConcreteDark => new Color(0.36f, 0.35f, 0.33f),
            TownPropMaterial.PaintRed => new Color(0.45f, 0.13f, 0.11f),
            TownPropMaterial.PaintWhite => new Color(0.64f, 0.63f, 0.58f),
            TownPropMaterial.PaintYellow => new Color(0.6f, 0.48f, 0.17f),
            TownPropMaterial.PaintGreen => new Color(0.19f, 0.27f, 0.2f),
            TownPropMaterial.PaintBlue => new Color(0.17f, 0.24f, 0.34f),
            TownPropMaterial.Glass => new Color(0.12f, 0.15f, 0.17f),
            TownPropMaterial.Rubber => new Color(0.08f, 0.08f, 0.08f),
            TownPropMaterial.LampGlass => new Color(0.78f, 0.7f, 0.46f),
            TownPropMaterial.Bark => new Color(0.3f, 0.24f, 0.18f),
            TownPropMaterial.BarkDark => new Color(0.21f, 0.17f, 0.13f),
            TownPropMaterial.Leaves => new Color(0.36f, 0.35f, 0.22f),
            TownPropMaterial.LeavesDark => new Color(0.22f, 0.26f, 0.16f),
            TownPropMaterial.Sackcloth => new Color(0.48f, 0.43f, 0.33f),
            TownPropMaterial.Brick => new Color(0.36f, 0.19f, 0.15f),
            TownPropMaterial.Plastic => new Color(0.58f, 0.3f, 0.12f),
            TownPropMaterial.Seat => new Color(0.24f, 0.2f, 0.17f),
            TownPropMaterial.Earth => new Color(0.33f, 0.26f, 0.18f),
            _ => new Color(0.38f, 0.36f, 0.31f)
        };
    }
}
