using System.Collections.Generic;

namespace Game.Voxels
{
    /// <summary>
    /// Town blueprints drawn from the PolygonApocalypse pack (the user: «возьмём оттуда несколько домов для теста и
    /// сделаем из них наши воксельные варианты с разрушением»): a brick bungalow under a hipped roof, a clapboard cottage
    /// with a porch, a burnt house with its roof fallen in, a two-storey general store. Straight whole-voxel forms, our
    /// muted palette; the pack's damage (holes in the roofs, boarded and broken windows, a broken wall, soot, charred
    /// beams) is part of the blueprint. Pitched roofs are stepped courses (SP_HIP, SP_GABLE) on blocks without a slab.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        /// <summary>The first of these in the catalog (Brick House); the rest follow it.</summary>
        public const int APOCALYPSE_FIRST = 28;

        private static void AddApocalypse(List<Blueprint> list)
        {
            const int NGF = F_NO_GROUND_FRONT;
            const Material Stone = Material.Stone;

            // 28 — SM_Bld_House_01: a one-storey brick bungalow on an L plan, the wing set back with the door and two
            // windows, hipped slate roofs, a chimney through the back slope; two holes where the slates are gone.
            list.Add(new Blueprint("Brick House", 124, 70, 94)
                .Ruin(16, 36, 38, 56, 56, 76)
                .Ruin(44, 62, 35, 46, 0, 16)
                .Solid(Material.Joint, 20, 32, 3, 8, 60, 72, SP_HEAP)
                .Solid(Material.Joint, 48, 58, 3, 6, 6, 14, SP_HEAP)
                .Solid(Material.Pot, 31, 33, 66, 69, 72, 74).Solid(Material.Pot, 35, 37, 66, 69, 72, 74)
                .Solid(Stone, 29, 39, 64, 66, 69, 77, bearing: true)
                .Solid(Material.BrickRed, 30, 38, 3, 64, 70, 76, bearing: true)
                .Solid(Material.Slate, 90, 108, 28, 30, 40, 46)
                .Solid(Material.Slate, 0, 80, 35, 57, 0, 92, SP_HIP, param: 2, bearing: true)
                .Solid(Material.Slate, 74, 124, 35, 50, 44, 92, SP_HIP, param: 2, bearing: true)
                .Opening(OP_WINDOW, 81, 91, 8, 24, 46, 48, 1, 16)
                .Opening(OP_DOOR, 94, 104, 3, 26, 46, 48, 1, 3)
                .Opening(OP_WINDOW, 107, 117, 8, 24, 46, 48, 1, 16)
                .Block(2, 78, 2, 90, 1, storey: 32, wall: (int)Material.BrickRed, half: 5, period: 24, flags: F_NO_ROOF)
                .Block(76, 122, 46, 90, 1, storey: 32, wall: (int)Material.BrickRed, half: 5, period: 24, flags: NGF | F_NO_ROOF));

            // 29 — SM_Bld_House_03: a clapboard cottage under a gable roof, a porch on posts the width of the front with
            // its railing and steps, a brick chimney up the left gable; a window boarded, slates missing over it.
            list.Add(new Blueprint("Cottage", 92, 80, 86)
                .Ruin(58, 74, 42, 58, 28, 44)
                .Solid(Material.Joint, 60, 72, 3, 8, 30, 42, SP_HEAP)
                .Solid(Material.Pot, 5, 7, 78, 80, 50, 52).Solid(Material.Pot, 8, 10, 78, 80, 54, 56)
                .Solid(Stone, 2, 11, 76, 78, 45, 59, bearing: true)
                .Solid(Material.BrickRed, 3, 10, 0, 76, 46, 58, SP_TUBE, Stone, bearing: true)
                .Solid(Material.Slate, 10, 90, 37, 69, 24, 86, SP_GABLE, Material.Trim, bearing: true)
                .Solid(Material.Slate, 8, 92, 34, 36, 2, 26)
                .Solid(Material.Wood, 10, 12, 5, 34, 4, 6, bearing: true).Solid(Material.Wood, 30, 32, 5, 34, 4, 6, bearing: true)
                .Solid(Material.Wood, 68, 70, 5, 34, 4, 6, bearing: true).Solid(Material.Wood, 88, 90, 5, 34, 4, 6, bearing: true)
                .Rail(10, 42, 5, 13, 4, 26, 1 | 4)
                .Rail(56, 90, 5, 13, 4, 26, 1 | 8)
                .Solid(Material.Wood, 42, 56, 0, 2, 0, 2)
                .Solid(Material.Wood, 42, 56, 0, 4, 2, 4)
                .Solid(Material.FloorWood, 10, 90, 3, 5, 4, 26)
                .Solid(Material.Panel, 10, 90, 0, 3, 4, 5, SP_SLATS).Solid(Material.Panel, 10, 11, 0, 3, 5, 26, SP_SLATS).Solid(Material.Panel, 89, 90, 0, 3, 5, 26, SP_SLATS)
                .Opening(OP_WINDOW, 18, 30, 9, 25, 26, 28, 1, 17)
                .Opening(OP_DOOR, 44, 54, 5, 28, 26, 28, 1, 4)
                .Opening(OP_PLANKS, 68, 80, 9, 25, 26, 28)
                .Block(10, 90, 26, 82, 1, storey: 34, wall: (int)Material.Trim, half: 5, period: 22,
                    flags: NGF | F_SIDING | F_NO_ROOF));

            // 30 — SM_Bld_House_Burnt_01: a burnt two-storey house, its front slope fallen in and a corner of the upper
            // storey gone, a one-storey wing with its roof caved in and its windows boarded, the porch half down, charred
            // beams and rubble in front; soot over every wall.
            var burnt = new Blueprint("Burnt House", 150, 96, 80)
                // The main roof's front slope fallen in: a ragged hole, charred rafters hanging across it, the upper
                // floor under it burnt and heaped with what came down.
                .Ruin(52, 90, 56, 90, 14, 48, scorch: 32)
                .Solid(Material.Joint, 56, 84, 31, 38, 22, 44, SP_HEAP)
                // The upper storey's front right corner, broken away.
                .Ruin(86, 106, 38, 64, 14, 38, false)
                // The wing's roof caved in onto its floor, its left wall broken down at the back.
                .Ruin(6, 40, 28, 40, 24, 68, scorch: 28)
                .Solid(Material.Joint, 10, 36, 3, 11, 30, 62, SP_HEAP)
                .Ruin(-4, 8, 18, 44, 42, 82, false)
                // The porch: its right half's roof down on the deck, a gap in the railing, the corner post burnt short.
                .Ruin(118, 154, 26, 40, 0, 36, scorch: 30)
                .Solid(Material.Joint, 124, 146, 4, 9, 12, 32, SP_HEAP)
                .Ruin(122, 140, 2, 16, 2, 16, false)
                .Solid(Material.Pot, 69, 71, 94, 96, 65, 67)
                .Solid(Stone, 65, 75, 92, 94, 61, 71, bearing: true)
                .Solid(Material.BrickRed, 66, 74, 3, 92, 62, 70, SP_TUBE, Stone, bearing: true)
                .Solid(Material.Slate, 46, 100, 59, 88, 18, 74, SP_GABLE, Stone, bearing: true)
                .Solid(Material.Slate, 100, 150, 32, 34, 6, 56)
                .Solid(Material.Wood, 120, 122, 4, 32, 8, 10, bearing: true)
                .Solid(Material.Wood, 146, 148, 4, 18, 8, 10, bearing: true)
                .Solid(Material.Wood, 146, 148, 4, 32, 52, 54, bearing: true)
                .Rail(100, 148, 4, 12, 8, 56, 1 | 8)
                .Solid(Material.FloorWood, 100, 148, 2, 4, 8, 56)
                .Solid(Material.Panel, 100, 148, 0, 2, 8, 9, SP_SLATS)
                // Charred beams and rubble on the ground in front.
                .Solid(Material.Iron, 10, 44, 0, 2, 4, 6)
                .Solid(Material.Iron, 60, 62, 0, 2, 2, 16)
                .Solid(Material.Iron, 88, 112, 2, 4, 2, 4)
                .Solid(Material.Joint, 74, 86, 0, 2, 8, 16)
                .Solid(Stone, 78, 84, 2, 4, 10, 14)
                .Solid(Material.Joint, 30, 40, 0, 3, 8, 13)
                .Opening(OP_PLANKS, 8, 20, 8, 24, 14, 16)
                .Opening(OP_PLANKS, 28, 42, 8, 24, 14, 16)
                .Opening(OP_DOOR, 52, 62, 3, 26, 20, 22, 1, 3)
                .Opening(OP_PLANKS, 70, 84, 8, 24, 20, 22)
                .Opening(OP_WINDOW, 88, 96, 8, 24, 20, 22, 1, 16)
                .Block(2, 48, 14, 76, 1, storey: 30, wall: (int)Material.Trim, half: 5, period: 22,
                    flags: NGF | F_SIDING | F_BURNT)
                .Block(46, 100, 20, 72, 2, storey: 28, wall: (int)Material.Trim, half: 4, period: 18,
                    flags: NGF | F_SIDING | F_BURNT | F_NO_ROOF);
            list.Add(burnt);

            // 31 — SM_Bld_Shop_Small_01: a two-storey clapboard general store, dark corner posts, a shop front of two
            // big windows either side of the door under a fascia, STORE over it, three windows upstairs, a cornice.
            list.Add(new Blueprint("General Store", 74, 80, 80)
                .Cut(54, 62, 12, 22, 6, 8)
                .Sign("STORE", 19, 55, 35, 43, 4, 6)
                .Solid(Material.Slate, 2, 72, 64, 67, 3, 6)
                .Solid(Material.Slate, 4, 70, 30, 34, 2, 6)
                .Solid(Material.Slate, 2, 6, 0, 71, 4, 8, bearing: true)
                .Solid(Material.Slate, 68, 72, 0, 71, 4, 8, bearing: true)
                .Opening(OP_WINDOW, 8, 28, 8, 28, 6, 8, 4, 22)
                .Opening(OP_DOOR, 31, 43, 3, 30, 6, 8, 2, 26)
                .Opening(OP_WINDOW, 46, 66, 8, 28, 6, 8, 4, 22)
                .Block(4, 70, 6, 76, 2, storey: 32, wall: (int)Material.Wood, trim: Material.Slate, half: 4, period: 18,
                    flags: NGF | F_SIDING | F_BANDS));
        }
    }
}
