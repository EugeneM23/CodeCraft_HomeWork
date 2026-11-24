using System.Collections.Generic;

namespace Game.Voxels
{
    /// <summary>
    /// The rest of the PolygonApocalypse pack's whole buildings as our town blueprints (the user: «Дома из Полигон
    /// Апокалипсиса нужно переработать в нашем воксельном стиле и сделать разрушаемыми»), named "PA " and the pack's
    /// prefab name. Straight whole-voxel forms in our muted palette with our detailing; big ones scaled down to about
    /// 50k solid voxels; the pack's damage (gutted floors, broken corners, holes in roofs, boarded and smashed windows,
    /// roof junk) drawn in. The four first ones are in VoxelStructure.TownApocalypse.cs.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        /// <summary>The first of these in the catalog (PA Apartment 01); <see cref="ApocalypseNames"/> in order from it.</summary>
        public const int APOCALYPSE_ALL_FIRST = 32;

        /// <summary>The pack prefab (SM_Bld_*) each blueprint from <see cref="APOCALYPSE_ALL_FIRST"/> on is drawn from.</summary>
        public static readonly string[] ApocalypseNames =
        {
            "Apartment_01", "AutoRepair_01", "Cafe_01", "Church_01", "Commercial_Large_01", "Commercial_Medium_01",
            "Commercial_Small_01", "Diner_01", "House_02", "Industrial_Large_01", "Industrial_Medium_01", "Industrial_Small_01",
            "Motel_01", "Shop_Large_01", "Shop_Large_02", "Shop_Medium_01", "Shop_Medium_02", "Shop_Small_02", "Shop_Small_03",
            "Warehouse_Brick_01", "Warehouse_Concrete_01", "Market_Large_01", "Market_Medium_01", "Trailer_01", "Lighthouse_01"
        };

        private static void AddApocalypseAll(List<Blueprint> list)
        {
            const int NGF = F_NO_GROUND_FRONT;
            const Material Stone = Material.Stone;
            const Material Iron = Material.Iron;

            // 32 — Apartment_01: four storeys of yellow brick between brick piers, a stone cornice, a shop floor of
            // smashed windows; a corner of the roof gone.
            list.Add(new Blueprint("PA Apartment 01", 60, 108, 56)
                .Ruin(40, 60, 94, 112, 36, 58, scorch: 25).Solid(Material.Joint, 44, 56, 79, 85, 40, 54, SP_HEAP)
                .Solid(Stone, 2, 58, 103, 106, 3, 6)
                .Solid(Material.BrickRed, 4, 8, 0, 103, 4, 6, bearing: true)
                .Solid(Material.BrickRed, 52, 56, 0, 103, 4, 6, bearing: true)
                .Solid(Material.BrickRed, 28, 32, 26, 103, 4, 6, bearing: true)
                .Cut(40, 50, 9, 20, 6, 8)
                .Opening(OP_WINDOW, 9, 25, 7, 21, 6, 8, 4, 16)
                .Opening(OP_DOOR, 26, 34, 3, 23, 6, 8, 1, 3)
                .Opening(OP_WINDOW, 35, 51, 7, 21, 6, 8, 4, 16)
                .Block(4, 56, 6, 54, 4, storey: 25, wall: (int)Material.BrickYellow, half: 5, period: 13, flags: NGF | F_BANDS));

            // 33 — AutoRepair_01: a one-storey garage of three bays, two roller doors and one torn open, a glazed office
            // at the end, dark trim, machines on the flat roof and a hole in it.
            list.Add(new Blueprint("PA Auto Repair 01", 118, 52, 84)
                .Ruin(36, 60, 34, 46, 46, 70, scorch: 34).Solid(Material.Joint, 40, 56, 3, 10, 50, 66, SP_HEAP)
                .Solid(Iron, 20, 30, 41, 47, 40, 50).Solid(Iron, 50, 58, 41, 46, 26, 34).Solid(Iron, 90, 98, 35, 40, 30, 38)
                .Opening(OP_ROLLER, 8, 28, 3, 32, 6, 8)
                .Opening(OP_OPEN, 31, 51, 3, 32, 6, 8)
                .Opening(OP_ROLLER, 54, 74, 3, 32, 6, 8)
                .Opening(OP_DOOR, 82, 90, 3, 26, 6, 8, 1, 3)
                .Opening(OP_WINDOW, 93, 112, 7, 26, 6, 8, 6, -1)
                .Opening(OP_WINDOW, 114, 116, 7, 26, 12, 54, 6, -1)
                .Block(2, 80, 6, 82, 1, storey: 36, wall: (int)Material.Concrete, trim: Material.Slate, half: 4, period: 20, flags: NGF)
                .Block(78, 116, 6, 60, 1, storey: 30, wall: (int)Material.Concrete, trim: Material.Slate, half: 4, period: 20, flags: NGF));

            // 34 — Cafe_01: two storeys of stucco, a dark band between them, a balcony on iron posts across the front
            // with its railing, a glazed upper floor onto it, a smashed shop window under it.
            list.Add(new Blueprint("PA Cafe 01", 60, 70, 90)
                .Rail(2, 58, 33, 42, 2, 18, 1 | 4 | 8)
                .Solid(Material.Concrete, 2, 58, 31, 33, 2, 18)
                .Solid(Iron, 3, 5, 0, 31, 3, 5, bearing: true).Solid(Iron, 55, 57, 0, 31, 3, 5, bearing: true)
                .Cut(30, 44, 10, 20, 18, 20)
                .Opening(OP_DOOR, 8, 18, 3, 25, 18, 20, 1, 3)
                .Opening(OP_WINDOW, 22, 52, 7, 24, 18, 20, 6, -1)
                .Opening(OP_WINDOW, 6, 40, 37, 56, 18, 20, 6, -1)
                .Opening(OP_DOOR, 42, 52, 32, 56, 18, 20, 1, 4)
                .Block(2, 58, 18, 88, 2, storey: 29, wall: (int)Material.Stucco, trim: Material.Panel, half: 4, period: 18, flags: NGF | F_BANDS));

            // 35 — Church_01: a clapboard chapel, a gabled nave of tall windows, a square tower at the front with the
            // door and a stepped spire; its back corner fallen in, a hole in the roof, the boards in a heap behind.
            list.Add(new Blueprint("PA Church 01", 70, 120, 122)
                .Solid(Material.Joint, 44, 68, 0, 4, 104, 118)
                .Solid(Material.Wood, 40, 62, 0, 2, 118, 122)
                .Ruin(36, 72, 10, 84, 86, 124)
                .Solid(Material.Joint, 40, 62, 3, 12, 92, 114, SP_HEAP)
                .Ruin(8, 32, 54, 82, 56, 84, scorch: 50).Solid(Material.Joint, 12, 28, 3, 10, 60, 80, SP_HEAP)
                .Solid(Material.Slate, 25, 45, 77, 118, 4, 22, SP_SPIRE)
                .Solid(Material.Slate, 4, 66, 47, 80, 18, 118, SP_GABLE_Z, Material.Trim, bearing: true)
                .Opening(OP_DOOR, 30, 40, 3, 30, 4, 6, 2, 4)
                .Block(25, 45, 4, 22, 3, storey: 24, wall: (int)Material.Trim, half: 2, period: 8, flags: NGF | F_SIDING)
                .Block(6, 64, 20, 116, 1, storey: 44, wall: (int)Material.Trim, half: 3, period: 16, flags: NGF | F_SIDING | F_NO_ROOF));

            // 36 — Commercial_Large_01: an office tower gutted to its frame, four storeys of empty window bands under a
            // dark red string at every floor, a canopy over the open ground floor, a stair hut on the roof, a top corner
            // broken away.
            list.Add(new Blueprint("PA Office Tower 01", 64, 132, 64)
                .Ruin(0, 28, 76, 136, 4, 34, false)
                .Ruin(0, 16, 58, 84, 4, 22, false).Solid(Material.Joint, 14, 30, 0, 5, 0, 8, SP_HEAP)
                .Solid(Iron, 10, 20, 111, 116, 14, 22).Solid(Iron, 24, 32, 111, 115, 14, 20)
                .Solid(Material.Concrete, 8, 56, 30, 33, 0, 8)
                .Solid(Material.Concrete, 9, 12, 0, 30, 1, 4, bearing: true).Solid(Material.Concrete, 52, 55, 0, 30, 1, 4, bearing: true)
                .Opening(OP_OPEN, 10, 54, 3, 28, 8, 10)
                .Block(36, 56, 30, 56, 1, storey: 20, y0: 108, wall: (int)Material.Concrete, half: 2, period: 8, flags: 0)
                .Block(4, 60, 8, 60, 4, storey: 26, wall: (int)Material.Concrete, trim: Material.Fabric, half: 7, period: 16,
                    flags: NGF | F_BANDS | F_GUTTED));

            // 37 — Commercial_Medium_01: a long three-storey office block of empty window bands, a stair hut on the roof,
            // its right end broken down.
            list.Add(new Blueprint("PA Office Block 01", 110, 112, 58)
                .Ruin(84, 112, 40, 116, 0, 26, false)
                .Ruin(92, 112, 24, 46, 0, 18, false)
                .Solid(Iron, 40, 50, 85, 90, 20, 30)
                .Opening(OP_OPEN, 40, 70, 3, 26, 4, 6)
                .Block(8, 30, 28, 52, 1, storey: 20, y0: 82, wall: (int)Material.Concrete, half: 2, period: 8, flags: 0)
                .Block(4, 106, 4, 54, 3, storey: 26, wall: (int)Material.Concrete, trim: Stone, half: 7, period: 16,
                    flags: NGF | F_BANDS | F_GUTTED));

            // 38 — Commercial_Small_01: a two-storey concrete office of empty window bands, an entrance block in front.
            list.Add(new Blueprint("PA Office Small 01", 100, 72, 82)
                .Solid(Iron, 20, 30, 59, 64, 40, 50).Solid(Iron, 60, 66, 59, 63, 30, 36)
                .Opening(OP_DOOR, 35, 45, 3, 25, 2, 4, 2, 3)
                .Block(30, 50, 2, 12, 1, storey: 26, wall: (int)Material.Concrete, trim: Stone, half: 0, flags: NGF)
                .Block(4, 96, 10, 80, 2, storey: 26, wall: (int)Material.Concrete, trim: Stone, half: 7, period: 16,
                    flags: NGF | F_BANDS | F_GUTTED));

            // 39 — Diner_01: a long one-storey diner, big windows all round, a chequered band, a dark red rim round the
            // roof with its vents, a glazed porch at the door, DINER on the roof; inside booths along the front windows,
            // a counter with stools along the back.
            var diner = new Blueprint("PA Diner 01", 112, 52, 76)
                .Sign("DINER", 38, 74, 40, 49, 12, 14)
                .Solid(Iron, 44, 46, 38, 40, 12, 14).Solid(Iron, 66, 68, 38, 40, 12, 14)
                .Solid(Iron, 20, 24, 38, 40, 30, 34).Solid(Iron, 50, 54, 38, 40, 40, 44).Solid(Iron, 86, 90, 38, 40, 30, 34)
                .Solid(Material.Fabric, 0, 112, 35, 38, 6, 76, SP_RIM)
                .Solid(Material.Linen, 2, 110, 3, 7, 6, 8, SP_CHECK, Iron);
            foreach (int bx in new[] { 8, 26, 74, 92 })
                diner.Solid(Material.Fabric, bx, bx + 4, 3, 9, 12, 20).Solid(Material.Furniture, bx + 5, bx + 11, 3, 10, 13, 19)
                    .Solid(Material.Fabric, bx + 12, bx + 16, 3, 9, 12, 20);
            diner.Solid(Material.Furniture, 20, 92, 3, 12, 56, 60);
            for (int sx = 24; sx < 90; sx += 8)
                diner.Solid(Material.Fabric, sx, sx + 3, 8, 9, 50, 53).Solid(Iron, sx + 1, sx + 2, 3, 8, 51, 52);
            diner.Opening(OP_DOOR, 51, 61, 3, 28, 0, 2, 2, 3)
                .Opening(OP_WINDOW, 6, 44, 9, 28, 8, 10, 6, -1)
                .Opening(OP_WINDOW, 68, 106, 9, 28, 8, 10, 6, -1)
                .Block(44, 68, 0, 10, 1, storey: 32, wall: (int)Material.Trim, trim: Material.Fabric, half: 0, flags: NGF)
                .Block(2, 110, 8, 74, 1, storey: 32, wall: (int)Material.Trim, trim: Material.Fabric, half: 6, period: 16, flags: NGF);
            list.Add(diner);

            // 40 — House_02: a clapboard bungalow under a hipped roof, a door up two steps, a garage with a roller door
            // and its drive, holes in the roof and a split in the boards.
            list.Add(new Blueprint("PA House 02", 112, 64, 92)
                .Ruin(26, 46, 40, 56, 16, 34).Solid(Material.Joint, 30, 42, 3, 8, 20, 30, SP_HEAP)
                .Ruin(20, 30, 11, 20, 6, 10, false)
                .Solid(Material.Slate, 2, 110, 35, 62, 6, 90, SP_HIP, param: 2, bearing: true)
                .Solid(Material.Concrete, 70, 102, 0, 1, 0, 8)
                .Opening(OP_WINDOW, 12, 26, 8, 24, 8, 10, 1, 16)
                .Opening(OP_DOOR, 34, 42, 3, 26, 8, 10, 1, 3)
                .Opening(OP_WINDOW, 50, 62, 8, 24, 8, 10, 1, 16)
                .Opening(OP_ROLLER, 72, 100, 3, 28, 8, 10)
                .Block(4, 108, 8, 88, 1, storey: 32, wall: (int)Material.Stucco, half: 5, period: 22, flags: NGF | F_SIDING | F_NO_ROOF));

            // 41 — Industrial_Large_01: a long two-storey works of yellow brick with brick bands, a three-storey stair
            // tower at its end, a wall blown out at the front.
            list.Add(new Blueprint("PA Factory 01", 124, 96, 52)
                .Ruin(26, 50, 22, 60, 0, 12, false)
                .Solid(Material.Joint, 26, 50, 0, 6, 0, 4, SP_HEAP)
                .Opening(OP_ROLLER, 10, 30, 3, 26, 4, 6)
                .Opening(OP_DOOR, 100, 108, 3, 24, 4, 6, 1, 3)
                .Block(94, 120, 4, 40, 3, storey: 27, wall: (int)Material.BrickYellow, trim: Material.BrickRed, half: 3, period: 10, flags: NGF | F_BANDS)
                .Block(4, 96, 4, 48, 2, storey: 27, wall: (int)Material.BrickYellow, trim: Material.BrickRed, half: 4, period: 12, flags: NGF | F_BANDS));

            // 42 — Industrial_Medium_01: a plain stucco block of three storeys, small windows, stone quoins.
            list.Add(new Blueprint("PA Industrial Block 01", 64, 96, 60)
                .Solid(Iron, 10, 18, 88, 92, 40, 48)
                .Opening(OP_DOOR, 26, 36, 3, 25, 4, 6, 2, 3)
                .Block(4, 60, 4, 56, 3, storey: 27, wall: (int)Material.Stucco, trim: Stone, half: 3, period: 12, flags: NGF | F_QUOINS));

            // 43 — Industrial_Small_01: a small brick substation, two iron doors, a boarded window, a railing round the
            // flat roof and boards and junk up there.
            list.Add(new Blueprint("PA Substation 01", 76, 60, 48)
                .Solid(Material.Wood, 10, 20, 41, 56, 30, 32).Solid(Material.Panel, 50, 62, 41, 58, 36, 38)
                .Solid(Iron, 30, 38, 41, 45, 20, 28)
                .Rail(2, 74, 41, 49, 4, 44, 1 | 2 | 4 | 8)
                .Opening(OP_PLANKS, 10, 24, 8, 24, 4, 6)
                .Opening(OP_DOOR, 32, 42, 3, 28, 4, 6, 1, 0)
                .Opening(OP_DOOR, 48, 58, 3, 28, 4, 6, 1, 0)
                .Block(2, 74, 4, 44, 1, storey: 34, wall: (int)Material.BrickRed, half: 4, period: 18, flags: NGF));

            // 44 — Motel_01: two storeys of rooms, a door and a window each, a walkway along the upper floor on posts with
            // its railing and a canopy, stairs up at the end, MOTEL on posts on the roof.
            var motel = new Blueprint("PA Motel 01", 122, 80, 56)
                .Sign("MOTEL", 34, 86, 66, 75, 30, 32)
                .Solid(Iron, 40, 42, 61, 66, 30, 32).Solid(Iron, 78, 80, 61, 66, 30, 32)
                .Solid(Material.Slate, 0, 116, 59, 61, 0, 18)
                .Rail(2, 112, 31, 40, 2, 16, 1 | 4)
                .Solid(Material.Concrete, 2, 120, 29, 31, 2, 16);
            foreach (int px in new[] { 3, 40, 76, 109 })
                motel.Solid(Material.Concrete, px, px + 2, 0, 59, 2, 4, bearing: true);
            for (int k = 0; k < 9; k++)
                motel.Solid(Material.Concrete, 112, 120, 0, 3 * (k + 1), 43 - 3 * k, 46 - 3 * k);
            for (int k = 0; k < 6; k++)
            {
                int rx = 8 + 17 * k;
                motel.Opening(OP_DOOR, rx, rx + 7, 3, 24, 16, 18, 1, 3)
                    .Opening(OP_DOOR, rx, rx + 7, 31, 51, 16, 18, 1, 3)
                    .Opening(k == 2 ? OP_PLANKS : OP_WINDOW, rx + 9, rx + 15, 8, 22, 16, 18, 1, 9)
                    .Opening(k == 4 ? OP_PLANKS : OP_WINDOW, rx + 9, rx + 15, 36, 50, 16, 18, 1, 9);
            }
            motel.Block(4, 112, 16, 54, 2, storey: 27, wall: (int)Material.Stucco, trim: Stone, half: 4, period: 18, flags: NGF | F_BANDS);
            list.Add(motel);

            // 45 — Shop_Large_01: a three-storey brick corner shop, stone bands, a dark painted shop floor of big windows
            // on both streets.
            list.Add(new Blueprint("PA Corner Shop 01", 68, 92, 68)
                .Opening(OP_WINDOW, 6, 28, 7, 24, 2, 4, 4, 18)
                .Opening(OP_DOOR, 30, 38, 3, 24, 2, 4, 1, 3)
                .Opening(OP_WINDOW, 40, 62, 7, 24, 2, 4, 4, 18)
                .Opening(OP_WINDOW, 64, 66, 7, 24, 10, 40, 4, 18)
                .Block(2, 66, 2, 66, 3, storey: 26, wall: (int)Material.BrickRed, half: 4, period: 14, flags: NGF | F_BANDS,
                    ground: (int)Material.Panel));

            // 46 — Shop_Large_02: a three-storey brick house of stone quoins and bands, a heavy cornice, a door between
            // two shop windows.
            list.Add(new Blueprint("PA Brick Shop 02", 70, 92, 50)
                .Solid(Stone, 0, 70, 82, 85, 2, 5)
                .Opening(OP_WINDOW, 8, 24, 7, 24, 4, 6, 4, 18)
                .Opening(OP_DOOR, 30, 40, 3, 26, 4, 6, 2, 4)
                .Opening(OP_WINDOW, 46, 62, 7, 24, 4, 6, 4, 18)
                .Block(2, 68, 4, 48, 3, storey: 26, wall: (int)Material.BrickRed, half: 4, period: 20, flags: NGF | F_QUOINS | F_BANDS));

            // 47 — Shop_Medium_01: two storeys of brick on a stone shop floor, shop windows, a door and a roller door.
            list.Add(new Blueprint("PA Shop Medium 01", 82, 70, 66)
                .Opening(OP_WINDOW, 6, 24, 7, 24, 4, 6, 4, 18)
                .Opening(OP_DOOR, 28, 36, 3, 24, 4, 6, 1, 3)
                .Opening(OP_WINDOW, 40, 56, 7, 24, 4, 6, 4, 18)
                .Opening(OP_ROLLER, 60, 76, 3, 26, 4, 6)
                .Block(2, 80, 4, 64, 2, storey: 27, wall: (int)Material.BrickRed, half: 5, period: 18, flags: NGF | F_BANDS,
                    ground: (int)Stone));

            // 48 — Shop_Medium_02: two storeys of stucco between brick piers, a torn awning, a ladder up the front, boards
            // and junk on the roof.
            var shop2 = new Blueprint("PA Shop Medium 02", 92, 72, 62)
                .Solid(Material.Wood, 10, 22, 61, 70, 40, 42).Solid(Material.Panel, 60, 72, 61, 68, 30, 32).Solid(Iron, 40, 48, 61, 65, 20, 28)
                .Ruin(38, 62, 22, 32, -2, 6, false)
                .Awning(8, 84, 25, 29, 0, 4, Material.Fabric, Material.Stucco)
                .Solid(Iron, 70, 76, 4, 62, 2, 3, SP_SLATS);
            foreach (int px in new[] { 2, 30, 58, 86 })
                shop2.Solid(Material.BrickRed, px, px + 4, 0, 61, 2, 4, bearing: true);
            shop2.Opening(OP_WINDOW, 8, 28, 7, 24, 4, 6, 4, -1)
                .Opening(OP_DOOR, 38, 48, 3, 24, 4, 6, 1, 3)
                .Opening(OP_PLANKS, 64, 84, 7, 24, 4, 6)
                .Block(2, 90, 4, 60, 2, storey: 27, wall: (int)Material.Stucco, trim: Material.BrickRed, half: 4, period: 14, flags: NGF | F_BANDS);
            list.Add(shop2);

            // 49 — Shop_Small_02: the general store's one-storey sister: clapboard, dark corner posts, a fascia, two shop
            // windows (one smashed) and the door.
            list.Add(new Blueprint("PA Shop Small 02", 74, 50, 86)
                .Cut(54, 62, 12, 22, 6, 8)
                .Solid(Material.Slate, 4, 70, 30, 34, 2, 6)
                .Solid(Material.Slate, 2, 6, 0, 41, 4, 8, bearing: true)
                .Solid(Material.Slate, 68, 72, 0, 41, 4, 8, bearing: true)
                .Opening(OP_WINDOW, 8, 28, 8, 26, 6, 8, 4, 20)
                .Opening(OP_DOOR, 31, 43, 3, 28, 6, 8, 2, 24)
                .Opening(OP_WINDOW, 46, 66, 8, 26, 6, 8, 4, 20)
                .Block(4, 70, 6, 84, 1, storey: 34, wall: (int)Material.Wood, trim: Material.Slate, half: 4, period: 18, flags: NGF | F_SIDING));

            // 50 — Shop_Small_03: a one-storey stucco shop with a dark red fascia, windows and a boarded one, a ladder up
            // the side, boards and junk on the roof.
            list.Add(new Blueprint("PA Shop Small 03", 100, 50, 70)
                .Solid(Material.Wood, 20, 32, 39, 48, 40, 42).Solid(Iron, 60, 68, 39, 43, 30, 38).Solid(Material.Panel, 76, 86, 39, 46, 50, 52)
                .Solid(Iron, 98, 99, 4, 40, 20, 26, SP_SLATS)
                .Solid(Material.Fabric, 2, 98, 28, 32, 3, 6)
                .Opening(OP_WINDOW, 8, 30, 8, 24, 6, 8, 4, -1)
                .Opening(OP_DOOR, 36, 46, 3, 25, 6, 8, 1, 3)
                .Opening(OP_WINDOW, 52, 74, 8, 24, 6, 8, 4, -1)
                .Opening(OP_PLANKS, 80, 94, 8, 24, 6, 8)
                .Block(2, 98, 6, 68, 1, storey: 32, wall: (int)Material.Stucco, trim: Material.Fabric, half: 4, period: 18, flags: NGF));

            // 51, 52 — Warehouse_Brick_01 and Warehouse_Concrete_01: a long shed under a gable roof, its ridge front to
            // back, a big roller door in the gable end, small windows high along the sides.
            foreach ((string name, Material wall, Material gable) in new[]
                     { ("PA Warehouse Brick 01", Material.BrickRed, Material.BrickRed), ("PA Warehouse Concrete 01", Material.Concrete, Material.Concrete) })
                list.Add(new Blueprint(name, 60, 82, 112)
                    .Solid(Material.Slate, 0, 60, 49, 81, 0, 112, SP_GABLE_Z, gable, bearing: true)
                    .Opening(OP_ROLLER, 12, 44, 3, 40, 2, 4)
                    .Block(2, 58, 2, 110, 1, storey: 46, wall: (int)wall, trim: Stone, half: 3, period: 14, flags: NGF | F_NO_ROOF));

            // 53 — Market_Large_01: a one-storey brick supermarket, shop windows either side of the doors, a canopy on
            // posts, a plant room on the roof, machines and a hole up there.
            list.Add(new Blueprint("PA Supermarket 01", 120, 62, 92)
                .Ruin(16, 44, 34, 46, 36, 64, scorch: 36).Solid(Material.Joint, 20, 40, 3, 10, 40, 60, SP_HEAP)
                .Solid(Iron, 70, 80, 41, 46, 20, 30).Solid(Iron, 90, 100, 41, 46, 20, 28)
                .Solid(Material.Concrete, 40, 80, 36, 39, 0, 10)
                .Solid(Material.Concrete, 41, 44, 0, 36, 1, 4, bearing: true).Solid(Material.Concrete, 76, 79, 0, 36, 1, 4, bearing: true)
                .Opening(OP_WINDOW, 8, 50, 7, 30, 10, 12, 6, -1)
                .Opening(OP_DOOR, 54, 66, 3, 30, 10, 12, 2, 4)
                .Opening(OP_WINDOW, 70, 112, 7, 30, 10, 12, 6, -1)
                .Block(60, 100, 50, 82, 1, storey: 16, y0: 39, wall: (int)Material.BrickRed, half: 2, period: 10, flags: 0)
                .Block(2, 118, 10, 90, 1, storey: 36, wall: (int)Material.BrickRed, half: 5, period: 22, flags: NGF));

            // 54 — Market_Medium_01: an L of one-storey shops, a dark red rim round the roof, a door and a window to
            // every shop.
            var mall = new Blueprint("PA Strip Mall 01", 110, 40, 90)
                .Solid(Material.Fabric, 0, 110, 33, 36, 2, 38, SP_RIM)
                .Solid(Material.Fabric, 0, 36, 33, 36, 32, 90, SP_RIM);
            for (int k = 0; k < 4; k++)
            {
                int sx = 38 + 18 * k;
                mall.Opening(OP_DOOR, sx, sx + 6, 3, 24, 4, 6, 1, 3)
                    .Opening(k == 1 ? OP_PLANKS : OP_WINDOW, sx + 7, sx + 16, 7, 24, 4, 6, 2, -1);
            }
            mall.Opening(OP_WINDOW, 8, 30, 7, 24, 4, 6, 4, -1)
                .Opening(OP_DOOR, 34, 36, 3, 24, 44, 52, 1, 3)
                .Opening(OP_WINDOW, 34, 36, 7, 24, 56, 82, 4, -1)
                .Block(2, 108, 4, 36, 1, storey: 30, wall: (int)Material.Stucco, trim: Material.Fabric, half: 4, period: 18, flags: NGF)
                .Block(2, 36, 34, 88, 1, storey: 30, wall: (int)Material.Stucco, trim: Material.Fabric, half: 4, period: 18, flags: NGF);
            list.Add(mall);

            // 55 — Trailer_01: a mobile home on blocks, clapboard with a dark band, a window at the end, the door on the side.
            list.Add(new Blueprint("PA Trailer 01", 42, 44, 98)
                .Solid(Stone, 4, 8, 0, 3, 6, 10).Solid(Stone, 34, 38, 0, 3, 6, 10)
                .Solid(Stone, 4, 8, 0, 3, 88, 92).Solid(Stone, 34, 38, 0, 3, 88, 92)
                .Opening(OP_WINDOW, 8, 32, 12, 26, 2, 4, 4, -1)
                .Opening(OP_DOOR, 38, 40, 6, 28, 50, 58, 1, 3)
                .Block(2, 40, 2, 96, 1, storey: 29, y0: 3, wall: (int)Material.Trim, trim: Material.Slate, half: 4, period: 18,
                    flags: NGF | F_SIDING | F_BANDS));

            // 56 — Lighthouse_01: a square stepped tower of stucco ringed with dark red bands, a gallery with a railing,
            // a glazed lantern under a red cap.
            list.Add(new Blueprint("PA Lighthouse 01", 44, 162, 44)
                .Solid(Material.Fabric, 12, 32, 152, 162, 12, 32, SP_HIP, param: 1)
                .Solid(Material.Glass, 14, 30, 137, 152, 14, 30, SP_RIM)
                .Rail(6, 38, 137, 145, 6, 38, 1 | 2 | 4 | 8)
                .Solid(Material.Concrete, 6, 38, 135, 137, 6, 38)
                .Solid(Material.Fabric, 9, 35, 30, 46, 9, 35, SP_RIM)
                .Solid(Material.Fabric, 9, 35, 82, 98, 9, 35, SP_RIM)
                .Opening(OP_DOOR, 18, 26, 3, 24, 10, 12, 1, 3)
                .Block(10, 34, 10, 34, 5, storey: 26, wall: (int)Material.Stucco, half: 2, period: 10, flags: NGF));
        }
    }
}
