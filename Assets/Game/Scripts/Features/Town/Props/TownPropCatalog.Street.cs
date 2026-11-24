using Unity.Mathematics;
using M = Game.TownPropMaterial;

namespace Game
{
    /// <summary>Street furniture: lamps, poles and wires, signs, bins, barrels, crates, barriers, a bench, a hydrant.</summary>
    public static partial class TownPropCatalog
    {
        /// <summary>
        /// LightPole_01: a cast-iron lamp post 4.9 m high: a stepped foot, a round shaft with a collar, a cross-bar at the
        /// top along X with a glass globe standing on each end under a little cap.
        /// </summary>
        private static TownPropBlueprint StreetLamp(uint seed)
        {
            var b = new TownPropBlueprint(11, 49, 5, seed) { Density = 1200f };
            b.Box(M.Iron, 3, 8, 0, 2, 0, 5);
            b.Box(M.Iron, 4, 7, 2, 5, 1, 4);
            b.ColumnY(M.Iron, 5.5f, 2.5f, 1.1f, 5, 42);
            b.Box(M.Iron, 4, 7, 20, 21, 1, 4);
            b.Box(M.Iron, 0, 11, 40, 42, 2, 3);
            foreach (int x in new[] { 0, 8 })
            {
                b.Box(M.Iron, x + 1, x + 2, 42, 43, 2, 3);
                b.Box(M.LampGlass, x, x + 3, 43, 46, 1, 4);
                b.Box(M.Iron, x + 1, x + 2, 46, 47, 2, 3);
            }

            return b;
        }

        /// <summary>Powerpole_01: a 6.4 m wooden pole, a cross-arm 2.4 m wide near the top with three insulators; on some a transformer drum.</summary>
        private static TownPropBlueprint PowerPole(uint seed)
        {
            var b = new TownPropBlueprint(24, 66, 10, seed) { Density = 600f };
            Pole(b, 12f, 4f, 64, false);
            if (b.Chance(3, 3, 3) < 0.5f)
            {
                b.ColumnY(M.Steel, 12f, 7f, 2.2f, 40, 50);
                b.Box(M.Iron, 11, 13, 46, 48, 5, 8);
            }

            return b;
        }

        /// <summary>Insulator offsets along a cross-arm, voxels from the pole.</summary>
        private static readonly int[] Insulators = { -11, -1, 10 };

        /// <summary>The pole, its cross-arm (along X, or along Z for a line running along X) and insulators, <paramref name="top"/> voxels high.</summary>
        private static void Pole(TownPropBlueprint b, float cx, float cz, int top, bool armAlongZ)
        {
            b.ColumnY(M.Bark, cx, cz, 1.4f, 0, top);
            int x = (int)math.floor(cx), z = (int)math.floor(cz);
            if (armAlongZ)
                b.Box(M.WoodDark, x - 1, x + 1, top - 8, top - 6, z - 12, z + 12);
            else
                b.Box(M.WoodDark, x - 12, x + 12, top - 8, top - 6, z - 1, z + 1);
            foreach (int d in Insulators)
            {
                int ix = armAlongZ ? x : x + d, iz = armAlongZ ? z + d : z;
                b.Box(M.PaintWhite, ix, ix + 1, top - 6, top - 3, iz, iz + 1);
                b.Set(M.Glass, ix, top - 3, iz);
            }
        }

        /// <summary>Powerpole_Broken: a pole snapped at 4 m, splinters at the break, its top lying along the ground with the arm.</summary>
        private static TownPropBlueprint PowerPoleBroken(uint seed)
        {
            var b = new TownPropBlueprint(60, 46, 26, seed) { Density = 600f };
            const float cx = 6f, cz = 13f;
            int snap = 38 + (int)(b.Hash(1, 0, 0) % 5);
            b.ColumnY(M.Bark, cx, cz, 1.4f, 0, snap);
            for (int i = 0; i < 6; i++)
            {
                int dx = (int)(b.Hash(i, 1, 0) % 3) - 1, dz = (int)(b.Hash(i, 2, 0) % 3) - 1;
                b.Box(M.Wood, 5 + dx, 6 + dx, snap, snap + 2 + (int)(b.Hash(i, 3, 0) % 4), 12 + dz, 13 + dz);
            }

            // The top: lying along X on the ground, its cross-arm standing up off it.
            b.ColumnX(M.Bark, 1.5f, cz, 1.4f, 12, 58);
            b.Box(M.WoodDark, 50, 52, 0, 3, 1, 25);
            b.Box(M.PaintWhite, 50, 51, 3, 5, 2, 3);
            b.Box(M.PaintWhite, 50, 51, 3, 5, 22, 23);
            return b;
        }

        /// <summary>
        /// Powerpole_Lines: two poles <paramref name="length"/> apart and the three wires between them, one off each
        /// insulator, each sagging a metre at mid-span in whole-voxel steps (each step joined to the next face to face,
        /// so the wire holds).
        /// </summary>
        private static TownPropBlueprint PowerLine(uint seed, int length, bool endPole = true)
        {
            const int top = 64, depth = 24;
            var b = new TownPropBlueprint(length, top + 2, depth, seed) { Density = 600f };
            float zc = depth * 0.5f;
            Pole(b, 2f, zc, top, true);
            if (endPole)
                Pole(b, length - 2f, zc, top, true);
            foreach (int dz in Insulators)
            {
                int z = (int)zc + dz;
                int x0 = 2, x1 = endPole ? length - 3 : length - 1;
                int last = top - 3;
                for (int x = x0; x <= x1; x++)
                {
                    float t = (x - x0) / (float)math.max(1, x1 - x0);
                    int y = top - 3 - (int)math.round(10f * (1f - (2f * t - 1f) * (2f * t - 1f)));
                    for (int yy = math.min(y, last); yy <= math.max(y, last); yy++)
                        b.Set(M.Iron, x, yy, z);
                    last = y;
                }
            }

            return b;
        }

        /// <summary>TrafficLight_01: a steel post 4 m high with a three-lamp head facing -Z under visors, the lamps dark.</summary>
        private static TownPropBlueprint TrafficLight(uint seed)
        {
            var b = new TownPropBlueprint(6, 44, 6, seed) { Density = 1200f };
            b.Box(M.ConcreteDark, 1, 5, 0, 2, 1, 5);
            b.ColumnY(M.Steel, 3f, 3f, 1.1f, 2, 32);
            b.Box(M.PaintYellow, 1, 5, 31, 44, 2, 5);
            int[] lamp = { 41, 37, 33 };
            M[] colour = { M.PaintRed, M.PaintYellow, M.PaintGreen };
            for (int i = 0; i < 3; i++)
            {
                b.Box(M.Iron, 2, 4, lamp[i] - 1, lamp[i] + 2, 1, 2);
                b.Box(colour[i] == M.PaintYellow ? M.LampGlass : colour[i], 2, 4, lamp[i] - 1, lamp[i] + 1, 1, 2);
                b.Box(M.Iron, 1, 5, lamp[i] + 1, lamp[i] + 2, 0, 2);
            }

            return b;
        }

        /// <summary>Sign_Stop_01: a square steel post 2.4 m, an octagon 80 cm across, red with a white rim and a white band for the word.</summary>
        private static TownPropBlueprint StopSign(uint seed)
        {
            var b = new TownPropBlueprint(9, 29, 2, seed) { Density = 1000f };
            b.Box(M.Steel, 4, 5, 0, 24, 1, 2);
            for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
            {
                int cx = math.min(x, 8 - x), cy = math.min(y, 8 - y);
                if (cx + cy < 2)
                    continue;
                bool rim = cx == 0 || cy == 0 || cx + cy == 2;
                bool band = y is 3 or 4 or 5 && x is >= 2 and <= 6;
                b.Set(rim || band ? M.PaintWhite : M.PaintRed, x, 20 + y, 0);
            }

            return b;
        }

        /// <summary>Mailbox_01: a street post box 1.1 m high, blue, a rounded top, a slot, on four short legs.</summary>
        private static TownPropBlueprint Mailbox(uint seed)
        {
            var b = new TownPropBlueprint(6, 12, 6, seed) { Density = 900f };
            foreach (int x in new[] { 0, 5 })
            foreach (int z in new[] { 0, 5 })
                b.Box(M.Iron, x, x + 1, 0, 2, z, z + 1);
            b.Box(M.PaintBlue, 0, 6, 2, 10, 0, 6);
            b.Box(M.PaintBlue, 1, 5, 10, 12, 0, 6);
            b.Box(M.PaintBlue, 0, 6, 10, 11, 1, 5);
            b.Box(M.Iron, 1, 5, 8, 9, 0, 1);
            b.Box(M.PaintWhite, 2, 4, 5, 6, 0, 1);
            return b;
        }

        /// <summary>TrashCan_01: a round steel bin 90 cm high with a rim, a lid a little wider, a band of rust at its foot.</summary>
        private static TownPropBlueprint TrashCan(uint seed)
        {
            var b = new TownPropBlueprint(7, 10, 7, seed) { Density = 900f };
            b.ColumnY(M.Rust, 3.5f, 3.5f, 2.9f, 0, 2);
            b.ColumnY(M.Steel, 3.5f, 3.5f, 2.9f, 2, 8);
            b.ColumnY(M.Iron, 3.5f, 3.5f, 3.2f, 8, 9);
            b.ColumnY(M.Steel, 3.5f, 3.5f, 1.2f, 9, 10);
            return b;
        }

        /// <summary>Dumpster_01: a green steel skip 1.9 x 1.1 m, 1.25 m high, a lid propped open a crack, rubbish bags on top, wheels.</summary>
        private static TownPropBlueprint Dumpster(uint seed)
        {
            var b = new TownPropBlueprint(24, 18, 14, seed) { Density = 1400f };
            foreach (int x in new[] { 1, 20 })
            foreach (int z in new[] { 1, 10 })
                b.Box(M.Rubber, x, x + 3, 0, 2, z, z + 3);
            b.Box(M.PaintGreen, 0, 24, 2, 15, 0, 14);
            b.ClearBox(1, 23, 4, 15, 1, 13);
            b.Box(M.Rust, 0, 24, 2, 4, 0, 14);
            b.Box(M.Steel, 0, 24, 10, 11, 0, 1);
            b.Box(M.Iron, 0, 12, 15, 16, 0, 14);
            b.Box(M.Iron, 12, 24, 15, 16, 0, 7);
            if (b.Chance(1, 1, 1) < 0.7f)
                b.Blob(M.Iron, M.Rubber, new float3(17.5f, 13f, 9.5f), new float3(4.5f, 3.5f, 3.5f), 0.2f, 4);

            return b;
        }

        /// <summary>Barrel_01: an oil drum 60 cm across, 90 cm high, two raised rings, rusted paint, a bung in the lid.</summary>
        private static TownPropBlueprint Barrel(uint seed)
        {
            var b = new TownPropBlueprint(7, 10, 7, seed) { Density = 900f };
            M paint = (seed % 4) switch { 0 => M.PaintRed, 1 => M.PaintBlue, _ => M.Steel };
            for (int y = 0; y < 10; y++)
            {
                bool ring = y is 3 or 6;
                b.ColumnY(ring ? M.Iron : paint, 3.5f, 3.5f, 3.1f, y, y + 1);
            }

            for (int y = 0; y < 10; y++)
            for (int x = 0; x < 7; x++)
            for (int z = 0; z < 7; z++)
                if (b.Has(x, y, z) && b.Chance(x / 2, y / 2, z / 2) < (y < 2 ? 0.45f : 0.1f))
                    b.Set(M.Rust, x, y, z);
            b.Set(M.Iron, 2, 9, 2);
            return b;
        }

        /// <summary>Crate_01: a wooden crate 80 cm on a side, dark frame on every edge, a brace across each face.</summary>
        private static TownPropBlueprint Crate(uint seed)
        {
            const int n = 8;
            var b = new TownPropBlueprint(n, n, n, seed) { Density = 500f };
            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                bool ex = x == 0 || x == n - 1, ey = y == 0 || y == n - 1, ez = z == 0 || z == n - 1;
                int edges = (ex ? 1 : 0) + (ey ? 1 : 0) + (ez ? 1 : 0);
                if (edges == 0)
                    continue;
                bool frame = edges >= 2;
                bool brace = (ez && x == y) || (ex && z == y);
                b.Set(frame || brace ? M.WoodDark : M.Wood, x, y, z, frame || brace ? null : new int3(0, y / 2, 0));
            }

            return b;
        }

        /// <summary>Pallet_01: a square pallet 1.4 m, 20 cm high: three runners, top boards with gaps.</summary>
        private static TownPropBlueprint Pallet(uint seed)
        {
            var b = new TownPropBlueprint(14, 2, 14, seed) { Density = 500f };
            foreach (int x in new[] { 0, 6, 12 })
                b.Piece(M.WoodDark, x, x + 2, 0, 1, 0, 14);
            for (int z = 0; z < 14; z += 3)
                b.Piece(M.Wood, 0, 14, 1, 2, z, math.min(14, z + 2));
            return b;
        }

        /// <summary>Barricade_01: a rough wooden barricade 1.7 m long, 1.4 m high: two posts, three planks nailed across at odd lengths.</summary>
        private static TownPropBlueprint Barricade(uint seed)
        {
            var b = new TownPropBlueprint(18, 15, 3, seed) { Density = 500f };
            foreach (int x in new[] { 2, 14 })
                b.Piece(M.WoodDark, x, x + 2, 0, 14 + (x == 2 ? 1 : 0), 1, 3);
            int[] heights = { 4, 8, 11 };
            for (int i = 0; i < 3; i++)
            {
                int x0 = (int)(b.Hash(i, 0, 3) % 3), x1 = 18 - (int)(b.Hash(i, 1, 3) % 3);
                b.Piece(M.Wood, x0, x1, heights[i], heights[i] + 2, 0, 1);
            }

            return b;
        }

        /// <summary>
        /// Road_Barrier_01: a boom barrier 6 m long — a striped red-and-white bar on two steel stands, the near one a
        /// box with the counterweight.
        /// </summary>
        private static TownPropBlueprint RoadBarrier(uint seed)
        {
            var b = new TownPropBlueprint(60, 11, 4, seed) { Density = 600f };
            b.Box(M.Steel, 0, 4, 0, 2, 0, 4);
            b.Box(M.PaintRed, 1, 3, 2, 10, 1, 3);
            b.Box(M.Iron, 0, 4, 7, 10, 0, 4);
            b.Box(M.Steel, 54, 58, 0, 1, 0, 4);
            b.Box(M.Steel, 55, 57, 1, 9, 1, 3);
            for (int x = 3; x < 60; x++)
                b.Box(((x - 3) / 5) % 2 == 0 ? M.PaintRed : M.PaintWhite, x, x + 1, 9, 10, 1, 3);
            return b;
        }

        /// <summary>
        /// Barrier_Concrete_01: a concrete jersey barrier 2 m long, 90 cm high, stepped from 60 cm at the foot to 20 cm on
        /// top, a faded yellow band along its flank, chipped.
        /// </summary>
        private static TownPropBlueprint ConcreteBarrier(uint seed)
        {
            var b = new TownPropBlueprint(20, 9, 6, seed) { Density = 2200f };
            b.Piece(M.Concrete, 0, 20, 0, 2, 0, 6);
            b.Piece(M.Concrete, 0, 20, 2, 4, 1, 5);
            b.Piece(M.Concrete, 0, 20, 4, 9, 2, 4);
            b.Box(M.PaintYellow, 0, 20, 5, 6, 2, 4);
            for (int x = 0; x < 20; x++)
            for (int y = 0; y < 9; y++)
            for (int z = 0; z < 6; z++)
                if (b.Has(x, y, z) && b.Chance(x, y, z) < 0.05f)
                    b.Set(M.ConcreteDark, x, y, z);
            int chip = (int)(b.Hash(2, 2, 2) % 16);
            b.ClearBox(chip, chip + 3, 7, 9, 2, 4);
            return b;
        }

        /// <summary>ParkBench_Broken_01: a slatted bench 1.8 m on cast-iron ends; one seat slat and the back's middle gone.</summary>
        private static TownPropBlueprint Bench(uint seed)
        {
            var b = new TownPropBlueprint(18, 9, 6, seed) { Density = 600f };
            foreach (int x in new[] { 1, 16 })
            {
                b.Box(M.Iron, x, x + 1, 0, 4, 0, 1);
                b.Box(M.Iron, x, x + 1, 0, 9, 5, 6);
                b.Box(M.Iron, x, x + 1, 3, 4, 0, 6);
            }

            int gone = 1 + (int)(b.Hash(1, 1, 1) % 3);
            for (int z = 0; z < 5; z++)
                if (z / 2 != gone - 1 || z % 2 == 1)
                    b.Piece(M.Wood, 0, 18, 4, 5, z, z + 1);
            foreach (int y in new[] { 6, 8 })
            {
                b.Piece(M.Wood, 0, 7, y, y + 1, 5, 6);
                b.Piece(M.Wood, y == 6 ? 7 : 11, 18, y, y + 1, 5, 6);
            }

            return b;
        }

        /// <summary>Hydrant_01: a red fire hydrant 80 cm: a wider foot, the barrel, two side nozzles, a domed cap and its nut.</summary>
        private static TownPropBlueprint Hydrant(uint seed)
        {
            var b = new TownPropBlueprint(7, 10, 5, seed) { Density = 2000f };
            b.ColumnY(M.PaintRed, 3.5f, 2.5f, 2.4f, 0, 1);
            b.ColumnY(M.PaintRed, 3.5f, 2.5f, 1.8f, 1, 8);
            b.ColumnY(M.PaintRed, 3.5f, 2.5f, 1.2f, 8, 9);
            b.Box(M.Steel, 3, 4, 9, 10, 2, 3);
            b.Box(M.Steel, 0, 7, 5, 6, 2, 3);
            b.Box(M.Steel, 3, 4, 5, 6, 0, 1);
            return b;
        }

        /// <summary>Cone_01: a traffic cone 60 cm: a square foot, then stepping in, a white band.</summary>
        private static TownPropBlueprint Cone(uint seed)
        {
            var b = new TownPropBlueprint(5, 6, 5, seed) { Density = 300f };
            b.Box(M.Plastic, 0, 5, 0, 1, 0, 5);
            b.Box(M.Plastic, 1, 4, 1, 3, 1, 4);
            b.Box(M.PaintWhite, 1, 4, 3, 4, 1, 4);
            b.Box(M.Plastic, 2, 3, 4, 6, 2, 3);
            return b;
        }

        /// <summary>Tire_Pile_01: old tyres 90 cm across lying flat, two stacked, two beside them.</summary>
        private static TownPropBlueprint TirePile(uint seed)
        {
            var b = new TownPropBlueprint(20, 6, 10, seed) { Density = 900f };
            void Tyre(float cx, float cz, int y)
            {
                b.ColumnY(M.Rubber, cx, cz, 4.4f, y, y + 3);
                for (int z = 0; z < 10; z++)
                for (int x = 0; x < 20; x++)
                {
                    float dx = x + 0.5f - cx, dz = z + 0.5f - cz;
                    if (dx * dx + dz * dz <= 2.2f * 2.2f)
                        b.ClearBox(x, x + 1, y, y + 3, z, z + 1);
                }
            }

            Tyre(5f, 5f, 0);
            Tyre(5f, 5f, 3);
            Tyre(14f, 5f, 0);
            return b;
        }
    }
}
