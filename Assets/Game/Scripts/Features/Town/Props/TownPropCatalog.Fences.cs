using Unity.Mathematics;
using M = Game.TownPropMaterial;

namespace Game
{
    /// <summary>Fences and walls of the town: runs along X, the posts' feet on the bottom (anchor) layer.</summary>
    public static partial class TownPropCatalog
    {
        /// <summary>
        /// Fence_Wood_Straight: a close-boarded wooden fence 2 m high, square posts every 2 m, two rails behind,
        /// boards 2 voxels wide side by side, their tops a little uneven. Broken: boards gone or snapped short, a run
        /// of rail missing, boards lying in the grass in front.
        /// </summary>
        private static TownPropBlueprint FenceWood(uint seed, int length, bool broken)
        {
            const int height = 20, front = 6;
            int depth = broken ? front + 3 : 3;
            int z0 = depth - 3;
            var b = new TownPropBlueprint(length, height, depth, seed) { Density = 600f };
            int spans = math.max(1, (length - 2) / 20);
            int gapSpan = broken ? (int)(b.Hash(1, 2, 3) % (uint)spans) : -1;

            for (int s = 0; s <= spans; s++)
            {
                int x = (int)math.round(s * (length - 2) / (float)spans);
                bool snapped = broken && b.Chance(s, 0, 9) < 0.3f;
                b.Piece(M.WoodDark, x, x + 2, 0, snapped ? 7 + (int)(b.Hash(s, 1, 9) % 4) : height, z0 + 1, z0 + 3);
            }

            for (int x = 0; x < length; x++)
            {
                int span = math.min(spans - 1, x * spans / length);
                if (span != gapSpan || x % 20 < 4)
                {
                    b.Set(M.WoodDark, x, 3, z0 + 2, new int3(span, 3, 0));
                    b.Set(M.WoodDark, x, 15, z0 + 2, new int3(span, 15, 0));
                }
            }

            for (int x = 0; x + 1 < length; x += 2)
            {
                int board = x / 2;
                float roll = b.Chance(board, 5, 1);
                int top = height - 2 + (int)(b.Hash(board, 6, 1) % 3);
                if (broken)
                {
                    if (roll < 0.22f)
                    {
                        // Gone: some of these lie in the grass in front.
                        if (b.Chance(board, 7, 1) < 0.4f && x + 12 < length)
                            b.Piece(M.Wood, x, x + 12, 0, 1, (int)(b.Hash(board, 8, 1) % 3), (int)(b.Hash(board, 8, 1) % 3) + 2);
                        continue;
                    }

                    if (roll < 0.42f)
                        top = 4 + (int)(b.Hash(board, 9, 1) % 6);
                }
                else if (roll < 0.03f)
                    continue;

                b.Piece(M.Wood, x, x + 2, 1, top, z0, z0 + 1);
            }

            return b;
        }

        /// <summary>
        /// Fence_White_Straight: a white picket fence 1 m high gone grey, one-voxel pickets with a voxel's gap, two
        /// rails, square posts with caps every 1.8 m; the paint flaked to bare wood here and there, the odd picket gone.
        /// </summary>
        private static TownPropBlueprint FencePicket(uint seed, int length)
        {
            const int height = 11;
            var b = new TownPropBlueprint(length, height + 1, 3, seed) { Density = 500f };
            int spans = math.max(1, (length - 2) / 18);
            for (int s = 0; s <= spans; s++)
            {
                int x = (int)math.round(s * (length - 2) / (float)spans);
                b.Box(M.WoodPainted, x, x + 2, 0, height, 1, 3);
                b.Box(M.WoodPainted, x, x + 2, height, height + 1, 1, 3);
            }

            for (int x = 0; x < length; x++)
            {
                b.Set(M.WoodPainted, x, 3, 1);
                b.Set(M.WoodPainted, x, 8, 1);
                if ((x & 1) == 0 || b.Chance(x, 1, 1) < 0.07f)
                    continue;
                int top = 9 + (int)(b.Hash(x, 2, 1) % 2);
                for (int y = 1; y < top; y++)
                    b.Set(b.Chance(x, y, 3) < 0.12f ? M.Wood : M.WoodPainted, x, y, 0);
            }

            return b;
        }

        /// <summary>
        /// Wall_Wire: chain-link 2 m high on round steel posts every 2.5 m, a top rail, two strands of barbed wire over it.
        /// The mesh is a square lattice of single voxels four apart, every strand face-joined. Damaged: holes torn in
        /// the mesh, a post bent off short, a sheet of mesh lying flat in front.
        /// </summary>
        private static TownPropBlueprint FenceChain(uint seed, int length, bool broken)
        {
            const int height = 27, mesh = 23;
            int depth = broken ? 10 : 4;
            int z = depth - 3;
            var b = new TownPropBlueprint(length, height, depth, seed) { Density = 400f, ColliderCell = 2 };
            int spans = math.max(1, (length - 3) / 25);
            int bent = broken ? (int)(b.Hash(4, 4, 4) % (uint)(spans + 1)) : -1;

            for (int s = 0; s <= spans; s++)
            {
                float x = 1.5f + s * (length - 3) / (float)spans;
                b.ColumnY(M.Steel, x, z + 1.5f, 1.3f, 0, s == bent ? 9 : mesh + 1);
            }

            float2 hole = new float2(b.Chance(1, 1, 7) * length, 4f + b.Chance(1, 2, 7) * 10f);
            for (int x = 0; x < length; x++)
            {
                b.Set(M.Steel, x, mesh, z + 1);
                for (int y = 1; y < mesh; y++)
                {
                    if (x % 4 != 0 && y % 4 != 1)
                        continue;
                    if (broken)
                    {
                        float d = math.length((new float2(x, y) - hole) / new float2(9f, 6f));
                        if (d < 1f + (b.Chance(x, y, 8) - 0.5f) * 0.5f)
                            continue;
                    }

                    b.Set(b.Chance(x, y, 2) < 0.1f ? M.Rust : M.Steel, x, y, z + 1);
                }

                // Barbed wire: two strands, a barb every third voxel.
                for (int strand = 0; strand < 2; strand++)
                {
                    int y = mesh + 1 + strand * 2;
                    if (broken && b.Chance(x / 6, strand, 11) < 0.25f)
                        continue;
                    b.Set(M.Iron, x, y, z + 1);
                    if (x % 3 == 1)
                        b.Set(M.Iron, x, y + 1, z + 1);
                }
            }

            if (broken)
            {
                // A sheet of torn mesh lying in front, tied to nothing: it lies on the ground.
                int x0 = (int)(b.Chance(2, 2, 2) * math.max(1, length - 14));
                for (int x = x0; x < math.min(length, x0 + 12); x++)
                for (int zz = 0; zz < z - 1; zz++)
                    if (x % 4 == 0 || zz % 4 == 1)
                        b.Set(M.Steel, x, 0, zz);
            }

            return b;
        }

        /// <summary>
        /// Sandbag_Wall: a wall of sacks 90 cm high, three courses, each sack 60 x 30 x 40 cm in its own shade; the
        /// courses stagger by half a sack and the top one is a single sack deep.
        /// </summary>
        private static TownPropBlueprint Sandbags(uint seed, int length)
        {
            var b = new TownPropBlueprint(length, 9, 8, seed) { Density = 1500f };
            for (int course = 0; course < 3; course++)
            {
                int y0 = course * 3;
                int shift = course % 2 == 0 ? 0 : 3;
                int rows = course < 2 ? 2 : 1;
                for (int row = 0; row < rows; row++)
                {
                    int z0 = course < 2 ? row * 4 : 2;
                    for (int x = -shift; x < length; x += 6)
                    {
                        int x0 = math.max(0, x), x1 = math.min(length, x + 6);
                        if (x1 - x0 < 2)
                            continue;
                        b.Piece(M.Sackcloth, x0, x1, y0, y0 + 3, z0, z0 + 4);
                        // Sacks sag at their ends: the top corners are rounded off.
                        b.Clear(x0, y0 + 2, z0);
                        b.Clear(x1 - 1, y0 + 2, z0);
                        b.Clear(x0, y0 + 2, z0 + 3);
                        b.Clear(x1 - 1, y0 + 2, z0 + 3);
                    }
                }
            }

            return b;
        }
    }
}
