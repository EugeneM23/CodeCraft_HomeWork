using Unity.Mathematics;
using M = Game.TownPropMaterial;

namespace Game
{
    /// <summary>Dead trees, dry bushes, stumps and heaps of rubble.</summary>
    public static partial class TownPropCatalog
    {
        /// <summary>
        /// Tree_Dead_01: a bare dead tree 8 m high. A round trunk tapering up; limbs that go out level along X or Z
        /// and then turn up, twigs off them the same way — every piece a straight run of voxels, nothing slanted.
        /// </summary>
        private static TownPropBlueprint DeadTree(uint seed)
        {
            const int size = 45, height = 82;
            var b = new TownPropBlueprint(size, height, size, seed) { Density = 600f, ColliderCell = 2 };
            float c = size * 0.5f;
            int trunkTop = 56 + (int)(b.Hash(0, 0, 1) % 10);
            for (int y = 0; y < trunkTop; y++)
            {
                float t = y / (float)trunkTop;
                float radius = math.lerp(3.2f, 1.1f, t) + (y < 4 ? 1.6f * (1f - y / 4f) : 0f);
                b.ColumnY(y < 2 ? M.BarkDark : M.Bark, c, c, radius, y, y + 1);
            }

            int2[] dirs = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
            int limbs = 4 + (int)(b.Hash(0, 0, 2) % 3);
            for (int i = 0; i < limbs; i++)
            {
                int y0 = 22 + i * (trunkTop - 24) / limbs + (int)(b.Hash(i, 1, 0) % 5);
                int2 d = dirs[(i + (int)(b.Hash(0, 0, 3) % 4)) % 4];
                int reach = 8 + (int)(b.Hash(i, 2, 0) % 10);
                int rise = 8 + (int)(b.Hash(i, 3, 0) % 14);
                int thick = i < limbs / 2 ? 2 : 1;
                int2 at = new int2((int)c, (int)c);
                Limb(b, at, y0, d, reach, rise, thick, i);
            }

            // The top: the trunk goes on thin, forked at its end.
            int2 top = new int2((int)c, (int)c);
            b.Box(M.Bark, top.x, top.x + 1, trunkTop, height - 4, top.y, top.y + 1);
            b.Box(M.Bark, top.x - 3, top.x + 4, height - 6, height - 5, top.y, top.y + 1);
            b.Box(M.Bark, top.x - 3, top.x - 2, height - 5, height - 1, top.y, top.y + 1);
            b.Box(M.Bark, top.x + 3, top.x + 4, height - 5, height - 2, top.y, top.y + 1);
            return b;
        }

        /// <summary>A limb: out level from the trunk, then up; a twig off its elbow the other way across.</summary>
        private static void Limb(TownPropBlueprint b, int2 at, int y, int2 d, int reach, int rise, int thick, int i)
        {
            int2 end = at + d * reach;
            Run(b, at, end, y, thick);
            b.Box(M.Bark, end.x, end.x + thick, y, y + rise, end.y, end.y + thick);
            int2 side = new int2(d.y, d.x);
            int2 twig = end + side * (3 + (int)(b.Hash(i, 5, 0) % 4));
            Run(b, end, twig, y + rise / 2, 1);
            b.Box(M.Bark, twig.x, twig.x + 1, y + rise / 2, y + rise / 2 + 4 + (int)(b.Hash(i, 6, 0) % 4), twig.y, twig.y + 1);
        }

        /// <summary>A level run of bark from one column to another (along X or Z), <paramref name="thick"/> square.</summary>
        private static void Run(TownPropBlueprint b, int2 a, int2 e, int y, int thick)
        {
            int2 lo = math.min(a, e), hi = math.max(a, e);
            b.Box(M.Bark, lo.x, hi.x + thick, y, y + thick, lo.y, hi.y + thick);
        }

        /// <summary>Bushes_01: a dry, dusty bush 2.6 m across, 2.3 m high on a short stem, lumpy, two tones of leaves, twigs in it.</summary>
        private static TownPropBlueprint Bush(uint seed)
        {
            var b = new TownPropBlueprint(26, 24, 20, seed) { Density = 250f, ColliderCell = 3 };
            b.Blob(M.LeavesDark, M.Leaves, new float3(13f, 9f, 10f), new float3(11f, 9f, 8.5f), 0.35f, 2);
            b.Blob(M.Leaves, M.LeavesDark, new float3(8f + b.Chance(1, 1, 1) * 10f, 13f, 9f), new float3(6f, 8f, 6f), 0.3f, 2);
            b.ColumnY(M.BarkDark, 13f, 10f, 1.2f, 0, 8);
            return b;
        }

        /// <summary>Generic TreeStump_01: a stump 60 cm across, 45 cm high, roots reaching out along the ground, rings on top.</summary>
        private static TownPropBlueprint TreeStump(uint seed)
        {
            var b = new TownPropBlueprint(13, 5, 13, seed) { Density = 600f };
            b.ColumnY(M.Bark, 6.5f, 6.5f, 3f, 0, 4);
            b.ColumnY(M.Wood, 6.5f, 6.5f, 2.4f, 4, 5);
            b.ColumnY(M.WoodDark, 6.5f, 6.5f, 1.2f, 4, 5);
            b.Box(M.BarkDark, 0, 4, 0, 1, 6, 8);
            b.Box(M.BarkDark, 9, 13, 0, 1, 5, 7);
            b.Box(M.BarkDark, 6, 8, 0, 1, 9, 13);
            b.Box(M.BarkDark, 5, 7, 0, 1, 0, 3);
            return b;
        }

        /// <summary>
        /// Rubble_Concrete_01: a heap 3 m across of broken concrete slabs and brick, lumps stacked smaller toward the
        /// top, rusty reinforcing rods sticking up.
        /// </summary>
        private static TownPropBlueprint Rubble(uint seed)
        {
            const int w = 30, d = 26, h = 11;
            var b = new TownPropBlueprint(w, h, d, seed) { Density = 2000f };
            for (int i = 0; i < 70; i++)
            {
                float t = i / 70f;
                int sx = 3 + (int)(b.Hash(i, 0, 0) % 6), sz = 3 + (int)(b.Hash(i, 1, 0) % 6), sy = 1 + (int)(b.Hash(i, 2, 0) % 3);
                float spread = (1f - t * 0.7f) * 0.5f;
                int cx = (int)(w * (0.5f + (b.Chance(i, 3, 0) - 0.5f) * 2f * spread));
                int cz = (int)(d * (0.5f + (b.Chance(i, 4, 0) - 0.5f) * 2f * spread));
                int y = 0;
                // On top of whatever is already there.
                for (int z = cz - sz / 2; z < cz + sz / 2; z++)
                for (int x = cx - sx / 2; x < cx + sx / 2; x++)
                    while (y < h - sy && b.Has(x, y, z))
                        y++;
                M m = b.Chance(i, 5, 0) < 0.25f ? M.Brick : b.Chance(i, 6, 0) < 0.4f ? M.ConcreteDark : M.Concrete;
                b.Piece(m, cx - sx / 2, cx + sx / 2, y, y + sy, cz - sz / 2, cz + sz / 2);
            }

            for (int i = 0; i < 4; i++)
            {
                int x = 8 + (int)(b.Hash(i, 7, 0) % 14), z = 7 + (int)(b.Hash(i, 8, 0) % 12);
                b.Box(M.Rust, x, x + 1, 0, h, z, z + 1);
            }

            return b;
        }
    }
}
