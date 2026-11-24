using Unity.Mathematics;
using M = Game.TownPropMaterial;

namespace Game
{
    /// <summary>
    /// Wrecked cars, front to -Z: a side profile (Belt, Roof) turned into voxels — the body to the belt line, the cabin
    /// over it a voxel in at each side, the windscreen and rear window as stairs of glass (whole voxels, nothing tilted),
    /// a flat painted roof; round wheels in cleared arches. Faded paint by the seed, rust low down, panes smashed, a
    /// wheel gone, a door missing.
    /// </summary>
    public static partial class TownPropCatalog
    {
        private enum CarShape
        {
            Sedan,
            Suv,
            Van
        }

        private const int CAR_WIDTH = 20;
        private const int CAR_LENGTH = 52;

        /// <summary>The top of the body (exclusive) at a slice along the car, voxels.</summary>
        private static int Belt(CarShape shape, int z, int len)
        {
            int back = len - 1 - z;
            if (z < 2 || back < 2)
                return 6;
            return shape switch
            {
                CarShape.Sedan => z < 4 ? 7 : z < 13 ? 8 : back < 4 ? 8 : 9,
                CarShape.Suv => z < 4 ? 8 : 10,
                _ => z < 4 ? 8 : 10
            };
        }

        /// <summary>The top of the cabin (exclusive) at a slice, or 0 where there is none.</summary>
        private static int Roof(CarShape shape, int z, int len)
        {
            switch (shape)
            {
                case CarShape.Sedan:
                    if (z < 13 || z >= 40)
                        return 0;
                    if (z < 19)
                        return 9 + (z - 13);
                    if (z < 33)
                        return 15;
                    return 15 - (z - 32);
                case CarShape.Suv:
                    if (z < 12 || z >= len - 2)
                        return 0;
                    if (z < 17)
                        return 11 + (z - 12) + 1;
                    return z >= len - 4 ? 17 : 18;
                default:
                    if (z < 8 || z >= len - 1)
                        return 0;
                    if (z < 17)
                        return 11 + (z - 8);
                    return 20;
            }
        }

        private static TownPropBlueprint Car(uint seed, CarShape shape)
        {
            int w = CAR_WIDTH, len = CAR_LENGTH;
            int h = shape switch { CarShape.Sedan => 15, CarShape.Suv => 18, _ => 20 };
            var b = new TownPropBlueprint(w, h, len, seed) { Density = 1000f };
            b.CarPaint = CarPaints[seed % (uint)CarPaints.Length];
            int topRoof = 0;
            for (int z = 0; z < len; z++)
                topRoof = math.max(topRoof, Roof(shape, z, len));

            // The B pillar (and the van's C pillar) on the flat of the roof; the van's sides are panels behind it.
            int firstFlat = 0, lastFlat = 0;
            for (int z = 0; z < len; z++)
                if (Roof(shape, z, len) == topRoof)
                {
                    if (firstFlat == 0)
                        firstFlat = z;
                    lastFlat = z;
                }

            int pillarB = (firstFlat + lastFlat) / 2 - (shape == CarShape.Van ? 6 : 0);
            int missingDoor = (int)(b.Hash(5, 5, 5) % 4);

            for (int z = 0; z < len; z++)
            {
                int belt = Belt(shape, z, len), roof = Roof(shape, z, len);
                bool nose = z == 0 || z == len - 1;
                for (int x = 0; x < w; x++)
                {
                    bool side = x == 0 || x == w - 1;
                    if (nose && side)
                        continue;

                    // The body: sill to belt.
                    for (int y = 2; y < belt; y++)
                        b.Set(M.CarPaint, x, y, z);

                    // The cabin, a voxel in from the body's sides.
                    if (roof <= belt || x == 0 || x == w - 1)
                        continue;
                    bool cabinSide = x == 1 || x == w - 2;
                    for (int y = belt; y < roof; y++)
                    {
                        bool top = y == roof - 1;
                        M m;
                        if (top)
                            m = roof == topRoof ? M.CarPaint : M.Glass;
                        else if (cabinSide)
                        {
                            bool pillar = z == firstFlat || z == lastFlat || z == pillarB || Roof(shape, z - 1, len) == 0 ||
                                          Roof(shape, z + 1, len) == 0 || (shape == CarShape.Van && z > pillarB + 9);
                            m = pillar || y == belt ? M.CarPaint : M.Glass;
                        }
                        else
                            m = M.Seat;
                        b.Set(m, x, y, z);
                    }
                }
            }

            // Lights, a grille, the bumpers in steel.
            b.Box(M.Steel, 1, w - 1, 2, 4, 0, 1);
            b.Box(M.Steel, 1, w - 1, 2, 4, len - 1, len);
            b.Box(M.PaintWhite, 2, 5, 5, 7, 0, 1);
            b.Box(M.PaintWhite, w - 5, w - 2, 5, 7, 0, 1);
            b.Box(M.Iron, 6, w - 6, 4, 7, 0, 1);
            b.Box(M.PaintRed, 2, 4, Belt(shape, len - 3, len) - 3, Belt(shape, len - 3, len) - 1, len - 1, len);
            b.Box(M.PaintRed, w - 4, w - 2, Belt(shape, len - 3, len) - 3, Belt(shape, len - 3, len) - 1, len - 1, len);

            // A front door gone (the seats show), smashed panes, rust in blotches low down.
            if (missingDoor < 2)
            {
                int dx = missingDoor == 0 ? 0 : w - 1;
                for (int z = firstFlat + 1; z < pillarB; z++)
                for (int y = 3; y < topRoof - 1; y++)
                {
                    b.Clear(dx, y, z);
                    if (y >= Belt(shape, z, len))
                        b.Clear(dx == 0 ? 1 : w - 2, y, z);
                }
            }

            for (int z = 0; z < len; z++)
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!b.Has(x, y, z))
                    continue;
                M m = b.MaterialAt(x, y, z);
                int pane = z / 7 + (x < w / 2 ? 0 : 50) + (y >= topRoof - 1 ? 100 : 0);
                if (m == M.Glass && b.Chance(pane, 0, 21) < 0.4f)
                    b.Clear(x, y, z);
                else if (m == M.CarPaint && b.Chance(x / 3, y / 2, z / 3) < 0.1f + (y < 5 ? 0.25f : 0f))
                    b.Set(M.Rust, x, y, z);
            }

            // Wheels in their arches; one is gone on most wrecks, and that corner sits on its sill.
            const float r = 3.4f;
            float[] axles = { 10.5f, len - 10.5f };
            int missing = (int)(b.Hash(9, 9, 9) % 5);
            for (int i = 0; i < 4; i++)
            {
                float az = axles[i / 2];
                bool left = i % 2 == 0;
                int x0 = left ? 0 : w - 4, x1 = left ? 4 : w;
                for (int z = (int)(az - r - 2f); z <= (int)(az + r + 2f); z++)
                for (int y = 0; y < 9; y++)
                {
                    float dy = y + 0.5f - r, dz = z + 0.5f - az;
                    if (dy * dy + dz * dz <= (r + 1f) * (r + 1f))
                        b.ClearBox(x0, x1, y, y + 1, z, z + 1);
                }

                if (i == missing)
                    continue;
                b.ColumnX(M.Rubber, r, az, r, left ? 0 : w - 3, left ? 3 : w);
                b.ColumnX(M.Steel, r, az, 1.4f, left ? 0 : w - 1, left ? 1 : w);
            }

            return b;
        }
    }
}
