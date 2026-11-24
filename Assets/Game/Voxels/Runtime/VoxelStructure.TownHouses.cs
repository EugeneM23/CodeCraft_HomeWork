using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// Two houses taken from the SimplePoly City pack (House_02 and the Bakery) and redrawn in our style: the pack's
    /// massing measured off its elevations at 0.62 scale (a pack storey of 4.4 m is our 2.8 m), every form a whole-voxel
    /// box on the grid, and our materials instead of the pack's flat colours — brick or stucco by the seed, stone
    /// plinths, trim, sash frames with glass that a blast blows out, a skeleton of corners and ring beams.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        /// <summary>The rooms of a villa or a shop (see <see cref="GetRooms"/>), from the generator's own boxes.</summary>
        private void TownRooms(System.Collections.Generic.List<Room> into)
        {
            float v = _voxelSize;
            float ox = -_size.x * 0.5f * v, oz = -_size.z * 0.5f * v;

            void Add(int x0, int x1, int y0, int y1, int z0, int z1, int outer) =>
                into.Add(Box(ox + x0 * v, ox + x1 * v, y0 * v, y1 * v, oz + z0 * v, oz + z1 * v, outer));

            if (_shape == Shape.Town)
            {
                // A room a storey inside every block of the blueprint.
                foreach (TownPart t in Catalog[math.clamp(_blueprint, 0, Catalog.Length - 1)].Parts)
                {
                    if (t.Kind == TP_MODEL)
                    {
                        // A baked building: a room a storey high inside its grid, three voxels in from its sides.
                        int floors = math.max(1, (t.Max.y - t.Min.y) / math.max(12, t.C));
                        for (int s = 0; s < floors; s++)
                            Add(t.Min.x + 3, t.Max.x - 3, t.Min.y + 2 + s * t.C, t.Min.y + (s + 1) * t.C, t.Min.z + 3, t.Max.z - 3, 1 | 2 | 4 | 8);
                        continue;
                    }

                    if (t.Kind != TP_BLOCK)
                        continue;
                    int storeys = math.max(1, (t.Max.y - t.Min.y - 7) / t.A);
                    for (int s = 0; s < storeys; s++)
                        Add(t.Min.x + 2, t.Max.x - 2, t.Min.y + 3 + s * t.A, t.Min.y + 2 + (s + 1) * t.A, t.Min.z + 2, t.Max.z - 2, 1 | 2 | 4 | 8);
                }

                return;
            }

            if (_shape == Shape.Villa)
            {
                Add(5, 67, 4, 30, 20, 61, 1 | 8);      // the living room, ground floor
                Add(12, 67, 4, 30, 5, 18, 4);          // its front bay
                Add(71, 98, 4, 30, 5, 45, 2 | 4 | 8);  // the garage
                Add(5, 67, 33, 56, 20, 61, 1 | 4 | 8); // upstairs
                return;
            }

            Add(5, 81, 4, 36, 19, 52, 1 | 2 | 4);      // the shop
            Add(5, 81, 4, 36, 54, 65, 1 | 2 | 8);      // the bakehouse behind
        }

        private partial struct BuildVoxelsJob
        {
            // ---------------------------------------------------------------- town houses: common

            /// <summary>No rule here: ask the next one.</summary>
            private const int NONE = -3;

            // The footprints a town house is made of, by kind (see Inside).
            private const int VILLA_HOUSE = 0;
            private const int VILLA_GARAGE = 1;
            private const int VILLA_UPPER = 2;
            private const int VILLA_SLAB = 3;
            private const int VILLA_ROOF = 4;
            private const int SHOP_WALLS = 5;
            private const int SHOP_CORNICE = 6;

            private static bool In2(int x, int z, int x0, int x1, int z0, int z1) => x >= x0 && x < x1 && z >= z0 && z < z1;

            /// <summary>Whether column (x, z) lies in a footprint: unions of boxes on the grid.</summary>
            private static bool Inside(int kind, int x, int z) => kind switch
            {
                VILLA_HOUSE => In2(x, z, 3, 69, 18, 63) || In2(x, z, 10, 69, 3, 18),
                VILLA_GARAGE => In2(x, z, 67, 100, 3, 47),
                VILLA_UPPER => In2(x, z, 3, 47, 18, 63) || In2(x, z, 47, 69, 13, 63),
                VILLA_SLAB => In2(x, z, 8, 103, 0, 50) || In2(x, z, 3, 69, 18, 63),
                VILLA_ROOF => In2(x, z, 0, 50, 15, 66) || In2(x, z, 44, 72, 10, 66),
                SHOP_WALLS => In2(x, z, 3, 83, 17, 67),
                SHOP_CORNICE => In2(x, z, 1, 85, 15, 69),
                _ => false
            };

            /// <summary>
            /// How deep in a footprint a column lies: 0 its outer ring, 1 the ring inside it (a wall is these two), 2
            /// deeper. <paramref name="face"/> is the side the outside lies on: 0 front (-Z), 1 back, 2 left (-X), 3 right;
            /// -1 a re-entrant corner.
            /// </summary>
            private static int Layer(int kind, int x, int z, out int face)
            {
                for (int k = 1; k <= 2; k++)
                {
                    face = !Inside(kind, x, z - k) ? 0 : !Inside(kind, x, z + k) ? 1 : !Inside(kind, x - k, z) ? 2 : !Inside(kind, x + k, z) ? 3 : -2;
                    if (face != -2)
                        return k - 1;
                    if (!Inside(kind, x - k, z - k) || !Inside(kind, x + k, z - k) || !Inside(kind, x - k, z + k) || !Inside(kind, x + k, z + k))
                    {
                        face = -1;
                        return k - 1;
                    }
                }

                face = -2;
                return 2;
            }

            /// <summary>Whether the outside lies within <paramref name="reach"/> along X and along Z both: an outer corner.</summary>
            private static bool Corner(int kind, int x, int z, int reach)
            {
                bool alongX = false, alongZ = false;
                for (int k = 1; k <= reach; k++)
                {
                    alongX |= !Inside(kind, x - k, z) || !Inside(kind, x + k, z);
                    alongZ |= !Inside(kind, x, z - k) || !Inside(kind, x, z + k);
                }

                return alongX && alongZ;
            }

            /// <summary>A pane of a w × h opening at (u, v): the frame round it, a glazing bar every <paramref name="bars"/>, a transom at row <paramref name="transom"/>.</summary>
            private static int Pane(int u, int v, int w, int h, int bars, int transom)
            {
                bool frame = u == 0 || u == w - 1 || v == 0 || v == h - 1 || (bars > 0 && u % bars == 0) || v == transom;
                return frame ? (int)Material.Frame : (int)Material.Glass;
            }

            /// <summary>
            /// A window set in a wall two voxels thick: the outer layer left open (the reveal), the inner one glazed.
            /// Outside a trim sill under it and a lintel over it. <see cref="NONE"/> away from it.
            /// </summary>
            private static int Window(int u, int y, int layer, int u0, int u1, int y0, int y1, int bars, int transom)
            {
                if (u >= u0 && u < u1 && y >= y0 && y < y1)
                    return layer == 0 ? EMPTY : Pane(u - u0, y - y0, u1 - u0, y1 - y0, bars, transom);
                if (layer == 0 && u >= u0 - 1 && u < u1 + 1 && (y == y0 - 1 || y == y1))
                    return (int)Material.Trim;
                return NONE;
            }

            /// <summary>A wall's outer face: the seed's brick or stucco, trim quoins up the outer corners.</summary>
            private int OuterWall(int kind, int x, int z, int y, int from)
            {
                int reach = (y - from) / 4 % 2 == 0 ? 4 : 2;
                return Corner(kind, x, z, reach) ? (int)Material.Trim : WallMaterial;
            }

            // ---------------------------------------------------------------- villa (SimplePoly House_02)

            private const int VL_PLINTH = 3;   // the stone plinth; the ground floor is at its top
            private const int VL_CEIL = 30;    // the ground floor's walls end here
            private const int VL_UP = 33;      // the terrace slab between; the upper floor starts on it
            private const int VL_EAVES = 56;   // the upper walls end here
            private const int VL_TOP = 59;     // the roof slab between
            private const int VL_PARAPET = 61; // the parapet round the roof

            /// <summary>
            /// A villa (House_02): to the left a two-storey block, its upper front half a step forward; in front of it
            /// and to the right a ground floor and a garage under one flat slab, the slab a terrace with an iron railing;
            /// a flat roof with a parapet and a chimney. The pack's slatted cladding is wooden boarding here, its glass
            /// garage door a plank one.
            /// </summary>
            private int Villa(int3 p)
            {
                int x = p.x, y = p.y, z = p.z;

                if (y < VL_PLINTH)
                {
                    if (Inside(VILLA_HOUSE, x, z) || Inside(VILLA_GARAGE, x, z))
                        return (int)Material.Stone;
                    // Steps up to the door; a ramp of concrete steps to the garage.
                    if (In2(x, z, 33, 46, 0, 3) && y <= z)
                        return (int)Material.Stone;
                    if (In2(x, z, 71, 97, 0, 3) && y <= z)
                        return (int)Material.Concrete;
                    return EMPTY;
                }

                if (y < VL_CEIL)
                    return VillaGround(x, y, z);

                if (y < VL_UP)
                    return VillaSlab(x, y, z);

                if (y < VL_EAVES)
                    return Inside(VILLA_UPPER, x, z) ? VillaUpper(x, y, z) : VillaRailing(x, y, z);

                // The chimney on the back wall, through the roof.
                if (In2(x, z, 7, 13, 57, 63) && y < VL_PARAPET + 7)
                    return Bear(WallMaterial == (int)Material.Stucco ? (int)Material.BrickRed : WallMaterial);
                if ((In2(x, z, 8, 9, 59, 61) || In2(x, z, 11, 12, 59, 61)) && y >= VL_PARAPET + 9 && y < VL_PARAPET + 12)
                    return (int)Material.Pot;
                if (In2(x, z, 6, 14, 56, 64) && y >= VL_PARAPET + 7 && y < VL_PARAPET + 9)
                    return Bear((int)Material.Trim);

                if (!Inside(VILLA_ROOF, x, z))
                    return EMPTY;
                int rim = Layer(VILLA_ROOF, x, z, out _);
                if (y < VL_TOP)
                {
                    // The slab: its edge trim, felt on top; over the walls it is the ring beam.
                    bool overWall = Inside(VILLA_UPPER, x, z) && Layer(VILLA_UPPER, x, z, out _) < 2;
                    int slab = rim == 0 ? (int)Material.Trim : y == VL_TOP - 1 ? (int)Material.Slate : (int)Material.Concrete;
                    return overWall ? Bear(slab) : slab;
                }

                return y < VL_PARAPET && rim <= 1 ? (int)Material.Trim : EMPTY;
            }

            private int VillaGround(int x, int y, int z)
            {
                bool house = Inside(VILLA_HOUSE, x, z);
                if (!house && !Inside(VILLA_GARAGE, x, z))
                    return EMPTY;

                int kind = house ? VILLA_HOUSE : VILLA_GARAGE;
                int layer = Layer(kind, x, z, out int face);
                int rel = y - VL_PLINTH;

                if (layer == 2)
                    return house ? VillaRooms(x, y, z, rel) : VillaGarage(x, z, rel);

                int wall = VillaGroundWall(kind, x, y, z, layer, face, rel);
                bool bearing = Corner(kind, x, z, PIER - 1) || y >= VL_CEIL - BEAM;
                return bearing ? Bear(wall) : wall;
            }

            private int VillaGroundWall(int kind, int x, int y, int z, int layer, int face, int rel)
            {
                int u = face <= 1 ? x : z;
                int o = NONE;

                if (face == 0 && z <= 4)
                {
                    // The front: boarded bays with a window either side of the door, the garage door to the right.
                    o = Window(u, y, layer, 14, 27, 10, 24, 4, 17);
                    if (o == NONE)
                        o = Window(u, y, layer, 51, 64, 10, 24, 4, 17);
                    if (o == NONE && u >= 35 && u < 44 && y < 25)
                    {
                        if (layer == 0)
                            return EMPTY;
                        if (y >= 22)
                            return Pane(u - 35, y - 22, 9, 3, 4, -1);
                        return u == 35 || u == 43 || y == 21 || (u == 39 && y > 6) ? (int)Material.Frame : (int)Material.Door;
                    }

                    if (o == NONE && u >= 72 && u < 96 && y < 25)
                    {
                        if (layer == 0)
                            return EMPTY;
                        // Plank doors, two leaves, a row of small panes along the top.
                        if (u == 72 || u == 95 || y == 24 || u == 83 || u == 84)
                            return (int)Material.Frame;
                        if (y >= 19 && y < 23 && (u - 73) % 6 != 5)
                            return Pane((u - 73) % 6, y - 19, 5, 4, 0, -1);
                        return (u - 73) % 3 == 2 ? (int)Material.Panel : (int)Material.Wood;
                    }

                    if (o == NONE && layer == 0 && (In(u, 10, 31) || In(u, 47, 67)))
                        return rel % 4 == 3 ? (int)Material.Panel : (int)Material.Wood; // the boarded bays
                }
                else if (face == 1)
                {
                    for (int k = 0; k < 3 && o == NONE; k++)
                        o = Window(u, y, layer, 10 + k * 22, 19 + k * 22, 10, 24, 4, 17);
                }
                else if (face == 2 && x <= 4)
                {
                    o = Window(u, y, layer, 26, 35, 10, 24, 4, 17);
                    if (o == NONE)
                        o = Window(u, y, layer, 46, 55, 10, 24, 4, 17);
                }
                else if (face == 3 && x >= 98)
                {
                    o = Window(u, y, layer, 20, 29, 12, 22, 4, -1);
                }

                if (o != NONE)
                    return o;
                if (layer == 1)
                    return kind == VILLA_GARAGE ? (int)Material.Concrete : InnerWall(0, 0, rel);
                return OuterWall(kind, x, z, y, VL_PLINTH);
            }

            /// <summary>The ground floor inside: the stairs up along the back wall, a sitting room, the kitchen at the back.</summary>
            private int VillaRooms(int x, int y, int z, int rel)
            {
                if (rel == 0)
                    return In2(x, z, 14, 40, 28, 46) ? (int)Material.Carpet : (int)Material.FloorWood;

                // The stairs, up to the hole in the slab.
                if (In2(x, z, 18, 40, 55, 61))
                {
                    int step = (int)math.ceil((x - 18 + 1) * (float)(VL_UP - VL_PLINTH) / 22f);
                    if (rel < step)
                        return (int)Material.Panel;
                    if (rel == step)
                        return (int)Material.FloorWood;
                    return EMPTY;
                }

                if (Table(new int3(x, 0, z), rel, 22, 32, 33, 41, 7))
                    return (int)Material.Furniture;
                if (Chair(new int3(x, 0, z), rel, 25, 28, 2) || Chair(new int3(x, 0, z), rel, 25, 42, 3))
                    return (int)Material.Furniture;

                // A sofa along the left wall.
                if (In2(x, z, 5, 11, 28, 46) && rel <= 9 && (rel <= 4 || x <= 6 || z == 28 || z == 45))
                    return (int)Material.Fabric;

                // The kitchen range and a dresser at the back right.
                if (In2(x, z, 58, 64, 56, 61) && rel <= 9)
                    return (int)Material.Iron;
                if (In2(x, z, 46, 54, 58, 61) && rel <= 18)
                    return x % 2 == 0 && rel >= 11 && z == 58 ? (int)Material.Linen : (int)Material.Furniture;

                // A sideboard in the front bay.
                if (In2(x, z, 13, 30, 5, 9) && rel <= 9)
                    return (int)Material.Furniture;
                return EMPTY;
            }

            private int VillaGarage(int x, int z, int rel)
            {
                if (rel == 0)
                    return (int)Material.Concrete;
                // A workbench at the back, crates in the corner.
                if (Table(new int3(x, 0, z), rel, 74, 92, 40, 45, 8))
                    return (int)Material.Wood;
                if (In2(x, z, 90, 97, 33, 40) && rel <= (x < 94 ? 6 : 12))
                    return x == 93 || z == 36 ? (int)Material.Panel : (int)Material.Wood;
                return EMPTY;
            }

            /// <summary>The slab over the ground floor: the upper floor inside the upper block, a flagged terrace outside it.</summary>
            private int VillaSlab(int x, int y, int z)
            {
                if (!Inside(VILLA_SLAB, x, z))
                    return EMPTY;

                // The stairs come up through it.
                if (In2(x, z, 26, 40, 55, 61))
                    return EMPTY;

                bool upper = Inside(VILLA_UPPER, x, z);
                int material = Layer(VILLA_SLAB, x, z, out _) == 0 ? (int)Material.Trim
                    : y < VL_UP - 1 ? (int)Material.Concrete
                    : upper ? (int)Material.FloorWood : (int)Material.Flagstone;

                // Over the walls below, and under the walls above, it is the ring beam.
                bool overWall = (Inside(VILLA_HOUSE, x, z) && Layer(VILLA_HOUSE, x, z, out _) < 2)
                                || (Inside(VILLA_GARAGE, x, z) && Layer(VILLA_GARAGE, x, z, out _) < 2)
                                || (upper && Layer(VILLA_UPPER, x, z, out _) < 2);
                return overWall ? Bear(material) : material;
            }

            private int VillaUpper(int x, int y, int z)
            {
                int layer = Layer(VILLA_UPPER, x, z, out int face);
                int rel = y - VL_UP;
                if (layer == 2)
                    return VillaBedroom(x, z, rel);

                int u = face <= 1 ? x : z;
                int o = NONE;
                if (face == 0 && z <= 19 && x < 47)
                    o = Window(u, y, layer, 9, 42, 37, 52, 8, 46);       // the wide window over the terrace
                else if (face == 0)
                {
                    // The glazed door out to the terrace.
                    if (u >= 53 && u < 63 && y < 52)
                    {
                        if (layer == 0)
                            return EMPTY;
                        return y < 40 && u != 53 && u != 62 && y != 33 ? (int)Material.Door : Pane(u - 53, y - 33, 10, 19, 0, 7);
                    }

                    if (layer == 0 && u >= 52 && u < 64 && y == 52)
                        return (int)Material.Trim;
                }
                else if (face == 1)
                {
                    for (int k = 0; k < 3 && o == NONE; k++)
                        o = Window(u, y, layer, 10 + k * 22, 19 + k * 22, 38, 51, 4, 45);
                }
                else if (face == 2)
                {
                    o = Window(u, y, layer, 26, 35, 38, 51, 4, 45);
                    if (o == NONE)
                        o = Window(u, y, layer, 46, 55, 38, 51, 4, 45);
                }
                else if (face == 3)
                {
                    o = Window(u, y, layer, 26, 35, 38, 51, 4, 45);
                }

                int wall = o != NONE ? o : layer == 1 ? InnerWall(1, 0, rel) : OuterWall(VILLA_UPPER, x, z, y, VL_UP);
                bool bearing = Corner(VILLA_UPPER, x, z, PIER - 1) || y >= VL_EAVES - BEAM;
                return bearing ? Bear(wall) : wall;
            }

            private int VillaBedroom(int x, int z, int rel)
            {
                // A double bed, its head to the left wall; a wardrobe at the back right.
                if (In2(x, z, 5, 25, 36, 50))
                {
                    if (x <= 6 && rel <= 10)
                        return (int)Material.Furniture;
                    if (rel <= 3)
                        return (int)Material.Furniture;
                    if (rel == 4)
                        return (int)Material.Linen;
                    if (rel == 5)
                        return x <= 10 && In(z, 38, 48) ? (int)Material.Linen : x >= 11 ? (int)Material.Fabric : EMPTY;
                }

                if (In2(x, z, 58, 66, 50, 60) && rel <= 22)
                    return x == 58 && z == 55 && rel > 2 ? (int)Material.Panel : (int)Material.Furniture;
                return EMPTY;
            }

            /// <summary>An iron railing round the terrace's open edges: posts every 8 voxels, three rails.</summary>
            private int VillaRailing(int x, int y, int z)
            {
                if (!Inside(VILLA_SLAB, x, z) || y >= VL_UP + 11)
                    return EMPTY;
                // One voxel in from the slab's edge, and not against the upper block's walls.
                if (Layer(VILLA_SLAB, x, z, out _) != 1)
                    return EMPTY;
                for (int k = -1; k <= 1; k++)
                for (int j = -1; j <= 1; j++)
                    if (Inside(VILLA_UPPER, x + k, z + j))
                        return EMPTY;
                int rel = y - VL_UP;
                bool post = (x + z) % 8 == 0;
                return post || rel == 10 || rel == 6 || rel == 3 ? (int)Material.Iron : EMPTY;
            }

            // ---------------------------------------------------------------- shop (SimplePoly Bakery)

            private const int SH_PLINTH = 3;
            private const int SH_ROOF = 36;    // the roof slab: concrete, felt on top
            private const int SH_EAVES = 38;   // the walls end here: a cornice and a parapet over them
            private const int SH_CORNICE = 41;

            /// <summary>
            /// A bakery: one tall storey, a shop window either side of a double door, each under a striped awning, flower
            /// boxes under the windows, a porch roof on two columns over the door, a cornice round a flat roof and a board
            /// on posts over the front saying BAKERY. A partition behind the counter closes off the bakehouse with its oven.
            /// </summary>
            private int Shop(int3 p)
            {
                int x = p.x, y = p.y, z = p.z;

                // Drainpipes down the corners of the front and back; a chimney at the back with a stone cap and two pots.
                if ((x == 4 || x == 81) && (z == 16 || z == 67) && y >= SH_PLINTH && y < SH_EAVES)
                    return (int)Material.Iron;
                if (In2(x, z, 70, 76, 56, 62) && y >= SH_ROOF && y < 48)
                    return Bear((int)Material.BrickRed);
                if (In2(x, z, 69, 77, 55, 63) && y >= 48 && y < 50)
                    return Bear((int)Material.Stone);
                if ((In2(x, z, 71, 72, 58, 60) || In2(x, z, 74, 75, 58, 60)) && y >= 50 && y < 53)
                    return (int)Material.Pot;

                int porch = ShopPorch(x, y, z);
                if (porch != NONE)
                    return porch;

                int front = ShopFront(x, y, z);
                if (front != NONE)
                    return front;

                if (y < SH_PLINTH)
                    return In2(x, z, 2, 84, 16, 68) ? (int)Material.Stone : EMPTY;

                if (y < SH_EAVES && Inside(SHOP_WALLS, x, z))
                {
                    int layer = Layer(SHOP_WALLS, x, z, out int face);
                    if (layer == 2)
                    {
                        if (y >= SH_ROOF)
                            return (int)Material.Concrete;
                        return ShopRooms(x, y, z, y - SH_PLINTH);
                    }

                    int wall = ShopWall(x, y, z, layer, face);
                    bool bearing = Corner(SHOP_WALLS, x, z, PIER - 1) || y >= SH_EAVES - BEAM
                                   || (face >= 2 && In(z, 46, 51)) || (face == 1 && In(x, 41, 46));
                    return bearing ? Bear(wall) : wall;
                }

                if (y == SH_EAVES && Inside(SHOP_WALLS, x, z) && Layer(SHOP_WALLS, x, z, out _) == 2)
                    return (int)Material.Slate;

                if (y >= SH_EAVES && y < SH_CORNICE && Inside(SHOP_CORNICE, x, z))
                {
                    // The cornice juts two voxels out, and stands three over the roof as a parapet.
                    int rim = Layer(SHOP_CORNICE, x, z, out _);
                    if (rim <= 1 || !Inside(SHOP_WALLS, x, z) || Layer(SHOP_WALLS, x, z, out _) < 2)
                        return Bear((int)Material.Trim);
                    return EMPTY;
                }

                return ShopSign(x, y, z);
            }

            private int ShopWall(int x, int y, int z, int layer, int face)
            {
                int u = face <= 1 ? x : z;
                int o = NONE;
                if (face == 0)
                {
                    // The shop windows: big, three lights, a transom.
                    o = Window(u, y, layer, 7, 24, 9, 25, 4, 20);
                    if (o == NONE)
                        o = Window(u, y, layer, 62, 79, 9, 25, 4, 20);
                    // The double door, glazed above, under a fanlight.
                    if (o == NONE && u >= 34 && u < 52 && y < 26)
                    {
                        if (layer == 0)
                            return EMPTY;
                        if (y >= 22)
                            return Pane(u - 34, y - 22, 18, 4, 3, -1);
                        int leaf = u < 43 ? u - 34 : u - 43;
                        if (leaf == 0 || leaf == 8 || y == 21 || y == SH_PLINTH)
                            return (int)Material.Frame;
                        if (y >= 13 && y < 20 && leaf >= 2 && leaf <= 6)
                            return leaf == 2 || leaf == 6 || y == 13 || y == 19 ? (int)Material.Frame : (int)Material.Glass;
                        return (int)Material.Door;
                    }
                }
                else if (face == 1)
                {
                    // The back door to the bakehouse and a small window.
                    if (u >= 60 && u < 68 && y < 23)
                    {
                        if (layer == 0)
                            return EMPTY;
                        return u == 60 || u == 67 || y == 22 ? (int)Material.Frame : (int)Material.Door;
                    }

                    o = Window(u, y, layer, 16, 25, 12, 24, 4, -1);
                }
                else
                {
                    o = Window(u, y, layer, 28, 39, 10, 25, 5, 20);
                    if (o == NONE)
                        o = Window(u, y, layer, 56, 63, 12, 24, 3, -1);
                }

                if (o != NONE)
                    return o;
                if (layer == 1)
                    return z >= 52 ? (int)Material.Stucco : InnerWall(0, 1, y - SH_PLINTH);
                // A band of trim over the shop windows, as a fascia.
                if (face == 0 && y == 28)
                    return (int)Material.Trim;
                return OuterWall(SHOP_WALLS, x, z, y, SH_PLINTH);
            }

            /// <summary>Flower boxes under the shop windows and a striped awning over each, stepped down and out.</summary>
            private int ShopFront(int x, int y, int z)
            {
                bool left = In(x, 6, 25), right = In(x, 61, 80);
                if (!left && !right)
                    return NONE;

                if (In(z, 13, 17) && y >= SH_PLINTH && y < SH_PLINTH + 4)
                    return z == 13 || x == 6 || x == 24 || x == 61 || x == 79 || y < SH_PLINTH + 3 ? (int)Material.Pot : (int)Material.Leaves;
                if (In(z, 14, 16) && y >= SH_PLINTH + 4 && y < SH_PLINTH + 6 && (x * 7 + z * 3 + y) % 5 < 3)
                    return y == SH_PLINTH + 5 ? (int)Material.Fabric : (int)Material.Leaves; // flowers among the leaves

                // The awning: out 6 voxels from the wall, a step down every 2, a scalloped valance at its edge.
                int d = 17 - z;
                if (d >= 1 && d <= 7)
                {
                    int top = 31 - (d - 1) / 2;
                    bool stripe = (x / 3) % 2 == 0;
                    int cloth = stripe ? (int)Material.Fabric : (int)Material.Stucco;
                    if (y == top)
                        return cloth;
                    if (d == 7 && y < top && y >= top - 3 + ((x % 4) < 2 ? 0 : 1))
                        return cloth;
                }

                return NONE;
            }

            /// <summary>The porch over the door: two square columns on stone bases, a flat roof with a stepped arch over its front.</summary>
            private int ShopPorch(int x, int y, int z)
            {
                if (!In(x, 27, 59) || z >= 17)
                    return NONE;

                // Steps up to the door.
                if (y < SH_PLINTH && In2(x, z, 32, 54, 13, 17) && y <= z - 14)
                    return (int)Material.Stone;

                bool column = (In(x, 29, 32) || In(x, 54, 57)) && In(z, 3, 6);
                if (column && y < 27)
                    return y < 2 ? (int)Material.Stone : y >= 25 ? Bear((int)Material.Trim) : Bear((int)Material.Stucco);

                if (y >= 27 && y < 30 && In(z, 1, 17))
                    return y == 29 ? (int)Material.Slate : (int)Material.Trim;

                // The arch over its front: stepped up to the middle.
                if (y >= 30 && In(z, 1, 3))
                {
                    int du = math.abs(2 * x - 85) / 2;
                    int rise = du <= 4 ? 6 : du <= 8 ? 5 : du <= 11 ? 4 : du <= 13 ? 2 : 0;
                    if (y < 30 + rise)
                        return y == 30 + rise - 1 ? (int)Material.Slate : (int)Material.Trim;
                }

                return NONE;
            }

            /// <summary>The shop and, behind a partition, the bakehouse.</summary>
            private int ShopRooms(int x, int y, int z, int rel)
            {
                if (rel == 0)
                    return z >= 52 ? (int)Material.Flagstone : (int)Material.FloorWood;

                // The partition, with a doorway behind the counter.
                if (z == 52)
                    return In(x, 60, 68) && rel <= 20 ? EMPTY : InnerWall(0, 2, rel);

                if (z > 52)
                {
                    // The bread oven: a brick vault with an iron door, its flue up to the roof.
                    if (In2(x, z, 6, 22, 56, 65) && rel <= 14)
                        return z == 56 && In(x, 11, 17) && rel >= 4 && rel <= 9 ? (int)Material.Iron : (int)Material.BrickRed;
                    if (In2(x, z, 12, 16, 59, 63))
                        return (int)Material.BrickRed;
                    // A kneading table.
                    if (Table(new int3(x, 0, z), rel, 30, 50, 57, 63, 8))
                        return (int)Material.Wood;
                    return EMPTY;
                }

                // The counter across the shop, loaves on it; shelves of bread along the side walls.
                if (In2(x, z, 14, 72, 40, 44) && rel <= 9)
                    return rel == 9 ? (int)Material.Linen : (int)Material.Furniture;
                if (In2(x, z, 18, 68, 41, 43) && rel == 10 && x % 3 != 0)
                    return (int)Material.Pot;
                if ((In(x, 5, 8) || In(x, 78, 81)) && In(z, 22, 50) && rel <= 24)
                {
                    if (rel % 6 == 0 || x == 5 || x == 80)
                        return (int)Material.Furniture;
                    return (x == 7 || x == 78) && rel % 6 <= 2 && z % 3 != 0 ? (int)Material.Pot : EMPTY;
                }

                return EMPTY;
            }

            /// <summary>The board over the front: dark, framed in trim, BAKERY in pale letters, on two iron posts.</summary>
            private int ShopSign(int x, int y, int z)
            {
                if (!In(z, 18, 20))
                    return EMPTY;
                if ((In(x, 33, 35) || In(x, 51, 53)) && In(y, SH_CORNICE, SH_CORNICE + 3))
                    return (int)Material.Iron;

                int y0 = SH_CORNICE + 3, y1 = y0 + 9, x0 = 28, x1 = 58;
                if (!In(x, x0, x1) || !In(y, y0, y1))
                    return EMPTY;
                if (x == x0 || x == x1 - 1 || y == y0 || y == y1 - 1)
                    return (int)Material.Stone;
                if (z == 18 && Letter(x - 32, y1 - 3 - y))
                    return (int)Material.Trim;
                return (int)Material.Panel;
            }

            /// <summary>BAKERY in a 3 × 5 pixel font, a voxel between letters: whether (u, row) is lit, row 0 the top.</summary>
            private static bool Letter(int u, int row)
            {
                if (u < 0 || u >= 24 || row < 0 || row >= 5 || u % 4 == 3)
                    return false;
                // Bits of each letter, 3 per row from the top, the left pixel the highest bit.
                int glyph = (u / 4) switch
                {
                    0 => 0b110_101_110_101_110, // B
                    1 => 0b010_101_111_101_101, // A
                    2 => 0b101_110_100_110_101, // K
                    3 => 0b111_100_110_100_111, // E
                    4 => 0b110_101_110_101_101, // R
                    _ => 0b101_101_010_010_010  // Y
                };
                int col = u % 4; // seen from the front (-Z) x runs left to right
                return (glyph >> ((4 - row) * 3 + (2 - col)) & 1) != 0;
            }
        }
    }
}
