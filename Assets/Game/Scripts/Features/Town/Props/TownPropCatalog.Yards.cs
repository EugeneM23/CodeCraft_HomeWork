using Unity.Mathematics;
using M = Game.TownPropMaterial;

namespace Game
{
    /// <summary>Yards, shops and the park: gates, garages, sheds, washing lines, bins, hedges, pumps, park lamps, a fountain.</summary>
    public static partial class TownPropCatalog
    {
        /// <summary>A garden gate: two posts <paramref name="width"/> apart, the picket leaf swung open inward (+Z).</summary>
        private static TownPropBlueprint Gate(uint seed, int width)
        {
            int leaf = math.max(4, width - 4);
            var b = new TownPropBlueprint(width, 13, leaf + 2, seed) { Density = 500f };
            b.Box(M.WoodPainted, 0, 2, 0, 13, 0, 2);
            b.Box(M.WoodPainted, width - 2, width, 0, 13, 0, 2);
            // The leaf hangs on the left post, open along +Z: two rails, pickets every other voxel.
            for (int z = 2; z < leaf + 2; z++)
            {
                b.Set(M.WoodPainted, 1, 3, z);
                b.Set(M.WoodPainted, 1, 8, z);
                if ((z & 1) == 0)
                    for (int y = 1; y < 11; y++)
                        b.Set(b.Chance(z, y, 5) < 0.1f ? M.Wood : M.WoodPainted, 1, y, z);
            }

            return b;
        }

        /// <summary>A single brick garage 3.4 x 6 m, 2.6 m high, a flat tarred roof; its roller door (-Z) a third open.</summary>
        private static TownPropBlueprint Garage(uint seed)
        {
            const int w = 34, h = 26, d = 60;
            var b = new TownPropBlueprint(w, h + 1, d, seed) { Density = 1600f };
            b.Box(M.Brick, 0, w, 0, h, 0, d);
            b.ClearBox(2, w - 2, 0, h - 2, 2, d - 2);
            b.Box(M.ConcreteDark, 0, w, 0, 2, 0, d);
            b.ClearBox(2, w - 2, 0, h - 2, 2, d - 2);
            b.Box(M.Iron, 0, w, h - 1, h + 1, 0, d);
            // The door: steel slats, the bottom third rolled up showing the dark inside.
            b.ClearBox(3, w - 3, 0, h - 4, 0, 2);
            int open = 6 + (int)(b.Hash(1, 2, 3) % 4);
            for (int y = open; y < h - 4; y++)
                b.Box(y % 2 == 0 ? M.Steel : M.ConcreteDark, 3, w - 3, y, y + 1, 1, 2);
            b.Box(M.Concrete, 2, w - 2, h - 4, h - 3, 0, 1);
            // A small window in the side.
            b.Box(M.Glass, 0, 1, 12, 18, 30, 40);
            return b;
        }

        /// <summary>A garden shed 2.4 x 2 m: upright boards, a door in front, a stepped gable roof (ridge along X) of tin.</summary>
        private static TownPropBlueprint Shed(uint seed)
        {
            const int w = 24, d = 20, wall = 20;
            var b = new TownPropBlueprint(w + 2, wall + d / 2 + 2, d + 2, seed) { Density = 500f };
            for (int x = 1; x < w + 1; x += 2)
            {
                b.Piece(M.Wood, x, x + 2, 0, wall, 1, 2);
                b.Piece(M.Wood, x, x + 2, 0, wall, d, d + 1);
            }

            for (int z = 1; z < d + 1; z += 2)
            {
                b.Piece(M.Wood, 1, 2, 0, wall, z, z + 2);
                b.Piece(M.Wood, w, w + 1, 0, wall, z, z + 2);
            }

            b.Box(M.WoodDark, 9, 16, 0, 16, 1, 2);
            // The roof: a step up every voxel from both eaves, an overhang all round.
            for (int z = 0; z < d + 2; z++)
            {
                int rise = math.min(z, d + 1 - z) / 2;
                b.Box(M.Rust, 0, w + 2, wall + rise, wall + rise + 1, z, z + 1);
                if (z > 0 && z < d + 1)
                    b.Box(M.WoodDark, 1, w + 1, wall, wall + rise, z, z + 1);
            }

            return b;
        }

        /// <summary>A washing line: two T-posts 4 m apart, two lines between them, sheets and shirts hanging off them.</summary>
        private static TownPropBlueprint WashingLine(uint seed)
        {
            var b = new TownPropBlueprint(41, 19, 7, seed) { Density = 400f };
            foreach (int x in new[] { 0, 40 })
            {
                b.Box(M.Steel, x, x + 1, 0, 18, 3, 4);
                b.Box(M.Steel, x, x + 1, 17, 18, 0, 7);
            }

            M[] cloth = { M.PaintWhite, M.Seat, M.PaintBlue, M.Sackcloth, M.PaintRed };
            foreach (int z in new[] { 1, 5 })
            {
                b.Box(M.Iron, 0, 41, 17, 18, z, z + 1);
                for (int x = 3; x < 36; x += 8 + (int)(b.Hash(x, z, 1) % 3))
                {
                    if (b.Chance(x, z, 2) < 0.25f)
                        continue;
                    int w = 4 + (int)(b.Hash(x, z, 3) % 4), h = 4 + (int)(b.Hash(x, z, 4) % 5);
                    b.Piece(cloth[b.Hash(x, z, 5) % (uint)cloth.Length], x, math.min(39, x + w), 17 - h, 17, z, z + 1);
                }
            }

            return b;
        }

        /// <summary>LetterBox_01: a mailbox on a post at the kerb, its little flag up.</summary>
        private static TownPropBlueprint LetterBox(uint seed)
        {
            var b = new TownPropBlueprint(4, 14, 6, seed) { Density = 700f };
            b.Box(M.WoodDark, 1, 3, 0, 10, 2, 4);
            b.Box(seed % 2 == 0 ? M.Steel : M.PaintGreen, 0, 4, 10, 13, 0, 6);
            b.Box(seed % 2 == 0 ? M.Steel : M.PaintGreen, 1, 3, 13, 14, 0, 6);
            b.Box(M.PaintRed, 4 - 1, 4, 13, 14, 4, 5);
            return b;
        }

        /// <summary>A wheelie bin 60 x 70 cm, a metre high: body, a lid over its edge, two wheels and the handle at the back.</summary>
        private static TownPropBlueprint WheelieBin(uint seed)
        {
            var b = new TownPropBlueprint(6, 11, 8, seed) { Density = 600f };
            M body = (seed % 3) switch { 0 => M.PaintGreen, 1 => M.PaintBlue, _ => M.ConcreteDark };
            b.Box(body, 0, 6, 1, 10, 0, 7);
            b.Box(M.Iron, 0, 6, 10, 11, 0, 8);
            b.Box(M.Rubber, 0, 1, 0, 2, 5, 7);
            b.Box(M.Rubber, 5, 6, 0, 2, 5, 7);
            b.Box(M.Iron, 1, 5, 9, 10, 7, 8);
            return b;
        }

        /// <summary>A privet hedge, a run along X 80 cm thick, 1.3 m high, clipped square but grown ragged on top.</summary>
        private static TownPropBlueprint Hedge(uint seed, int length)
        {
            var b = new TownPropBlueprint(length, 14, 8, seed) { Density = 250f, ColliderCell = 2 };
            for (int x = 0; x < length; x++)
            for (int z = 0; z < 8; z++)
            {
                float n = noise.snoise(new float3(x, z, seed) * 0.25f);
                int top = 11 + (int)math.round(n * 2.5f);
                bool edge = z == 0 || z == 7;
                for (int y = edge ? 1 : 0; y < top - (edge ? 1 : 0); y++)
                    b.Set(b.Chance(x, y, z) < 0.3f ? M.Leaves : M.LeavesDark, x, y, z);
            }

            b.Box(M.BarkDark, 0, length, 0, 1, 3, 5);
            return b;
        }

        /// <summary>Gaspump_01 on its island: a concrete kerb 3 m long, two pumps with displays and hoses, yellow bollards.</summary>
        private static TownPropBlueprint GasPumps(uint seed)
        {
            var b = new TownPropBlueprint(30, 18, 10, seed) { Density = 1400f };
            b.Box(M.Concrete, 0, 30, 0, 2, 0, 10);
            foreach (int x in new[] { 6, 19 })
            {
                b.Box(M.PaintWhite, x, x + 5, 2, 16, 3, 7);
                b.Box(M.PaintRed, x, x + 5, 14, 18, 3, 7);
                b.Box(M.Glass, x + 1, x + 4, 10, 13, 2, 3);
                b.Box(M.Glass, x + 1, x + 4, 10, 13, 7, 8);
                b.Box(M.Iron, x + 5, x + 6, 6, 12, 4, 5);
                b.Box(M.Iron, x + 6, x + 7, 3, 7, 4, 5);
            }

            foreach (int x in new[] { 0, 28 })
                b.Box(M.PaintYellow, x, x + 2, 2, 9, 4, 6);
            return b;
        }

        /// <summary>A park lamp 3.5 m: an iron post on a foot, a square lantern of glass under a cap.</summary>
        private static TownPropBlueprint ParkLamp(uint seed)
        {
            var b = new TownPropBlueprint(4, 36, 4, seed) { Density = 1200f };
            b.Box(M.Iron, 0, 4, 0, 2, 0, 4);
            b.Box(M.Iron, 1, 3, 2, 30, 1, 3);
            b.Box(M.Iron, 0, 4, 30, 31, 0, 4);
            b.Box(M.LampGlass, 0, 4, 31, 34, 0, 4);
            b.Box(M.Iron, 0, 4, 34, 35, 0, 4);
            b.Box(M.Iron, 1, 3, 35, 36, 1, 3);
            return b;
        }

        /// <summary>Fountain_01: a round stone basin 4.4 m across, dark still water in it, a column with a bowl in the middle.</summary>
        private static TownPropBlueprint Fountain(uint seed)
        {
            const float c = 22f;
            var b = new TownPropBlueprint(44, 18, 44, seed) { Density = 2000f };
            for (int z = 0; z < 44; z++)
            for (int x = 0; x < 44; x++)
            {
                float r = math.length(new float2(x + 0.5f - c, z + 0.5f - c));
                if (r > 22f)
                    continue;
                if (r > 19.5f)
                    b.Box(M.Concrete, x, x + 1, 0, 5, z, z + 1);
                else
                {
                    b.Set(M.ConcreteDark, x, 0, z);
                    b.Box(M.Glass, x, x + 1, 1, 3, z, z + 1);
                }
            }

            b.ColumnY(M.Concrete, c, c, 2.2f, 1, 12);
            b.ColumnY(M.Concrete, c, c, 6f, 12, 13);
            b.ColumnY(M.Concrete, c, c, 6f, 13, 14);
            b.ColumnY(M.Glass, c, c, 5f, 13, 14);
            b.ColumnY(M.Concrete, c, c, 1.2f, 14, 18);
            return b;
        }

        /// <summary>Playground_Swing_01: a steel frame 3 m wide, 2.2 m high, two seats on chains, one chain snapped.</summary>
        private static TownPropBlueprint Swing(uint seed)
        {
            var b = new TownPropBlueprint(31, 23, 11, seed) { Density = 1000f };
            foreach (int x in new[] { 0, 30 })
            foreach (int z in new[] { 0, 10 })
                b.Box(M.PaintBlue, x, x + 1, 0, 22, z, z + 1);
            foreach (int x in new[] { 0, 30 })
                b.Box(M.PaintBlue, x, x + 1, 21, 22, 0, 11);
            b.Box(M.PaintBlue, 0, 31, 22, 23, 5, 6);
            foreach (int x0 in new[] { 8, 18 })
            {
                b.Box(M.Iron, x0, x0 + 1, 5, 22, 5, 6);
                b.Box(M.Iron, x0 + 4, x0 + 5, x0 == 18 ? 14 : 5, 22, 5, 6);
                b.Box(M.WoodDark, x0, x0 + 5, 4, 5, 4, 7);
            }

            return b;
        }

        /// <summary>A picnic table 1.8 m: a slatted top, two benches, the legs.</summary>
        private static TownPropBlueprint PicnicTable(uint seed)
        {
            var b = new TownPropBlueprint(18, 8, 14, seed) { Density = 600f };
            for (int z = 3; z < 11; z += 2)
                b.Piece(M.Wood, 0, 18, 7, 8, z, z + 1);
            b.Box(M.Wood, 0, 18, 7, 8, 4, 10);
            b.Piece(M.Wood, 0, 18, 4, 5, 0, 3);
            b.Piece(M.Wood, 0, 18, 4, 5, 11, 14);
            foreach (int x in new[] { 2, 15 })
            {
                b.Box(M.WoodDark, x, x + 1, 0, 7, 6, 8);
                b.Box(M.WoodDark, x, x + 1, 0, 4, 1, 2);
                b.Box(M.WoodDark, x, x + 1, 0, 4, 12, 13);
                b.Box(M.WoodDark, x, x + 1, 3, 4, 1, 13);
            }

            return b;
        }

        /// <summary>Dog_House_01: a wooden kennel, a dark doorway in front, a stepped roof.</summary>
        private static TownPropBlueprint Kennel(uint seed)
        {
            var b = new TownPropBlueprint(9, 10, 11, seed) { Density = 500f };
            b.Box(M.Wood, 0, 9, 0, 6, 0, 11);
            b.ClearBox(1, 8, 0, 6, 1, 10);
            b.ClearBox(3, 6, 0, 5, 0, 1);
            for (int x = 0; x < 9; x++)
            {
                int rise = math.min(x, 8 - x);
                b.Box(M.WoodDark, x, x + 1, 6 + rise / 2, 7 + rise / 2, 0, 11);
                if (rise > 1)
                    b.Box(M.Wood, x, x + 1, 6, 6 + rise / 2, 1, 10);
            }

            return b;
        }

        /// <summary>TrashBag_01..: a heap of black bin bags.</summary>
        private static TownPropBlueprint TrashBags(uint seed)
        {
            var b = new TownPropBlueprint(14, 7, 10, seed) { Density = 300f };
            b.Blob(M.Rubber, M.Iron, new float3(4.5f, 2.5f, 4.5f), new float3(3.5f, 2.8f, 3.5f), 0.2f);
            b.Blob(M.Iron, M.Rubber, new float3(9.5f, 2.2f, 5.5f), new float3(3.5f, 2.5f, 3.2f), 0.2f);
            b.Blob(M.Rubber, M.Iron, new float3(7f, 5f, 5f), new float3(2.6f, 2f, 2.6f), 0.2f);
            return b;
        }

        /// <summary>Billboard_Sign_01: a board 3.4 x 1.8 m on two steel legs, the poster faded and half torn off.</summary>
        private static TownPropBlueprint Billboard(uint seed)
        {
            var b = new TownPropBlueprint(34, 48, 3, seed) { Density = 900f };
            foreach (int x in new[] { 5, 27 })
                b.Box(M.Steel, x, x + 2, 0, 31, 1, 3);
            b.Box(M.Iron, 0, 34, 30, 48, 1, 2);
            M[] inks = { M.PaintRed, M.PaintWhite, M.PaintBlue, M.PaintYellow };
            M back = inks[seed % 4], ink = inks[(seed + 1) % 4];
            for (int y = 31; y < 47; y++)
            for (int x = 1; x < 33; x++)
            {
                bool torn = noise.snoise(new float2(x, y) * 0.15f + seed) > 0.35f;
                if (torn)
                    continue;
                bool word = y is >= 38 and < 43 && x is >= 4 and < 30 && (x / 3) % 2 == 0;
                b.Set(word ? ink : back, x, y, 0);
            }

            return b;
        }
    }
}
