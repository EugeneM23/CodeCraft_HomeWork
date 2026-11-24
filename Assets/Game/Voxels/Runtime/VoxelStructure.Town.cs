using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// The SimplePoly City buildings redrawn as our voxel houses from blueprints: each a short list of parts — blocks of
    /// storeys with walls, floors, windows and a parapet; openings cut into them; boxes for slabs, canopies and posts;
    /// stepped awnings; sign boards with pixel letters; iron railings. Every part a box on the grid, in whole voxels.
    /// The colours are ours and muted: brick or stucco by the seed, stone trims, slate roofs, dark joinery.
    /// </summary>
    public sealed partial class VoxelStructure
    {
        // ---------------------------------------------------------------- parts

        private const int TP_BLOCK = 1;
        private const int TP_SOLID = 2;
        private const int TP_CUT = 3;
        private const int TP_AWNING = 4;
        private const int TP_SIGN = 5;
        private const int TP_RAIL = 6;
        private const int TP_OPENING = 7;
        private const int TP_RUIN = 8;
        private const int TP_MODEL = 9;   // a baked voxel grid (a pack building voxelised: VoxelStructure.TownModels.cs)    // a ragged hole: eroded outline, charred rim, dangling rafters, scorched floor under it

        // Block flags.
        private const int F_NO_GROUND_FRONT = 1;
        private const int F_NO_SIDES = 2;
        private const int F_NO_BACK = 4;
        private const int F_BANDS = 8;
        private const int F_QUOINS = 16;
        private const int F_NO_WINDOWS = 32;
        private const int F_NO_GROUND_SIDES = 64;
        private const int F_SHUTTERS = 128;
        private const int F_SIDING = 256;     // clapboard: a darker line every third course of the outer wall
        private const int F_NO_ROOF = 512;    // no slab or parapet: a pitched roof (a Solid part before it) sits on the walls
        private const int F_BURNT = 1024;     // soot over the outer wall, thicker toward the top (the burnt house)
        private const int F_GUTTED = 2048;    // the window rows without glass: an empty shell (the ruined offices)

        // Solid patterns.
        private const int SP_PLAIN = 0;
        private const int SP_STRIPES = 1;
        private const int SP_RIM = 2;
        private const int SP_TUBE = 3;
        private const int SP_WEDGE = 4;
        private const int SP_SEATS = 5;
        private const int SP_SAWTOOTH = 6;
        private const int SP_BEAMS = 7;
        private const int SP_FLOWERS = 8;
        private const int SP_SLATS = 9;
        private const int SP_GABLE = 10;
        private const int SP_SPIRE = 11;
        private const int SP_HIP = 12;
        private const int SP_GABLE_Z = 13;
        private const int SP_CHECK = 14;      // a chequer of two materials, two voxels a square (the diner's band)
        private const int SP_HEAP = 15;      // a mound of rubble and ash: charcoal, ash, fallen slates, burnt boards

        // Opening kinds.
        private const int OP_WINDOW = 0;
        private const int OP_DOOR = 1;
        private const int OP_ROLLER = 2;
        private const int OP_OPEN = 3;
        private const int OP_PLANKS = 4;

        /// <summary>
        /// One part of a blueprint, a box [Min, Max) in the grid. What A..E mean depends on the kind: a block's storey height,
        /// window half-width, window period, flags and ground-storey material; a solid's pattern and its parameter; an
        /// awning's facing; a sign's text; a railing's sides; an opening's kind, glazing bars and transom.
        /// </summary>
        public struct TownPart
        {
            public int Kind, Group, Mat, Mat2, A, B, C, D, E;
            public int3 Min, Max;
        }

        /// <summary>A building's blueprint: its grid and its parts, details first (the first part that claims a voxel wins).</summary>
        private sealed class Blueprint
        {
            public readonly string Name;
            public int3 Size;
            public readonly List<TownPart> Parts = new();
            public readonly System.Text.StringBuilder Text = new();

            /// <summary>A baked grid this blueprint builds from (Resources/TownModels/{Model}.bytes), or null.</summary>
            public string Model;

            public Blueprint(string name, int x, int y, int z)
            {
                Name = name;
                Size = new int3(x, y, z);
            }

            private Blueprint Add(int kind, int x0, int x1, int y0, int y1, int z0, int z1, int mat = 0, int mat2 = 0,
                int a = 0, int b = 0, int c = 0, int d = 0, int e = -1, int group = 0)
            {
                Parts.Add(new TownPart
                {
                    Kind = kind, Group = group, Mat = mat, Mat2 = mat2, A = a, B = b, C = c, D = d, E = e,
                    Min = new int3(x0, y0, z0), Max = new int3(x1, y1, z1)
                });
                return this;
            }

            /// <summary>A box of one material (or a pattern of two); bearing ones belong to the skeleton.</summary>
            public Blueprint Solid(Material m, int x0, int x1, int y0, int y1, int z0, int z1, int pattern = SP_PLAIN,
                Material m2 = Material.Stone, int param = 0, bool bearing = false) =>
                Add(TP_SOLID, x0, x1, y0, y1, z0, z1, (int)m, (int)m2, pattern, param, group: bearing ? 1 : 0);

            public Blueprint Cut(int x0, int x1, int y0, int y1, int z0, int z1) => Add(TP_CUT, x0, x1, y0, y1, z0, z1);

            /// <summary>
            /// A ragged hole in whatever the parts after it build: an eroded, irregular outline inside the box (no straight
            /// edge), a charred rim round it, with <paramref name="rafters"/> charred beams spanning in from its edges,
            /// sagging and broken off; <paramref name="scorch"/> voxels under it burnt (the floor the roof fell on).
            /// </summary>
            public Blueprint Ruin(int x0, int x1, int y0, int y1, int z0, int z1, bool rafters = true, int scorch = 0) =>
                Add(TP_RUIN, x0, x1, y0, y1, z0, z1, 0, 0, rafters ? 1 : 0, scorch);

            /// <summary>A striped awning stepping down and out of a wall: facing 0 front (-Z), 1 back, 2 left, 3 right.</summary>
            public Blueprint Awning(int x0, int x1, int y0, int y1, int z0, int z1, Material m = Material.Fabric,
                Material m2 = Material.Stucco, int facing = 0) =>
                Add(TP_AWNING, x0, x1, y0, y1, z0, z1, (int)m, (int)m2, facing);

            /// <summary>A board with a stone frame and pixel letters on its front (-Z) face.</summary>
            public Blueprint Sign(string text, int x0, int x1, int y0, int y1, int z0, int z1,
                Material board = Material.Panel, Material ink = Material.Trim)
            {
                int at = Text.Length;
                Text.Append(text);
                return Add(TP_SIGN, x0, x1, y0, y1, z0, z1, (int)board, (int)ink, at, text.Length);
            }

            /// <summary>An iron railing round the box's sides: 1 front, 2 back, 4 left, 8 right.</summary>
            public Blueprint Rail(int x0, int x1, int y0, int y1, int z0, int z1, int sides) =>
                Add(TP_RAIL, x0, x1, y0, y1, z0, z1, (int)Material.Iron, 0, sides);

            /// <summary>An opening cut into a block's wall: a window, a door, a roller door or an open bay.</summary>
            public Blueprint Opening(int kind, int x0, int x1, int y0, int y1, int z0, int z1, int bars = 0, int transom = -1) =>
                Add(TP_OPENING, x0, x1, y0, y1, z0, z1, 0, 0, kind, bars, transom);

            /// <summary>
            /// Our detailing on every house: shutters by the windows of dwelling storeys, a brick chimney with a stone cap
            /// and two pots on the main block of every house of two storeys or more (or a lone one storey high).
            /// </summary>
            public void Dress()
            {
                int main = -1;
                for (int i = 0; i < Parts.Count; i++)
                {
                    TownPart t = Parts[i];
                    if (t.Kind != TP_BLOCK)
                        continue;
                    if (t.A == ST && t.B >= 3 && t.C >= 2 * t.B + 7)
                        t.D |= F_SHUTTERS;
                    Parts[i] = t;
                    if (main < 0 || (t.Max.x - t.Min.x) * (t.Max.z - t.Min.z) > (Parts[main].Max.x - Parts[main].Min.x) * (Parts[main].Max.z - Parts[main].Min.z))
                        main = i;
                }

                if (main < 0 || Name is "Factory" or "Stadium" or "Gas Station" or "Super Market" or "Church"
                        or "Brick House" or "Cottage" or "Burnt House" || Name.StartsWith("PA "))
                    return;
                TownPart m = Parts[main];
                int x0 = m.Min.x + 6, z0 = m.Max.z - 10, roof = m.Max.y - 4, cap = m.Max.y + 8;
                var chimney = new List<TownPart>();
                void Box(int kind, Material mat, int a, int x1, int x2, int y1, int y2, int z1, int z2, int group) => chimney.Add(new TownPart
                    { Kind = kind, Mat = (int)mat, A = a, Group = group, Min = new int3(x1, y1, z1), Max = new int3(x2, y2, z2) });
                Box(TP_SOLID, Material.Pot, SP_PLAIN, x0 + 1, x0 + 2, cap + 2, cap + 5, z0 + 2, z0 + 4, 0);
                Box(TP_SOLID, Material.Pot, SP_PLAIN, x0 + 4, x0 + 5, cap + 2, cap + 5, z0 + 2, z0 + 4, 0);
                Box(TP_SOLID, Material.Stone, SP_PLAIN, x0 - 1, x0 + 7, cap, cap + 2, z0 - 1, z0 + 7, 1);
                Box(TP_SOLID, Material.BrickRed, SP_PLAIN, x0, x0 + 6, roof, cap, z0, z0 + 6, 1);
                Parts.InsertRange(0, chimney);
                Size.y = math.max(Size.y, cap + 6);
            }

            /// <summary>
            /// A block of <paramref name="storeys"/> storeys of <paramref name="storey"/> voxels on a 3-voxel plinth, with a
            /// 2-voxel roof slab and a 2-voxel parapet over it. Blocks of one group are one building: their walls merge.
            /// Wall -1: the seed's brick or stucco. Windows: <paramref name="half"/> either side of centres spread
            /// <paramref name="period"/> apart.
            /// </summary>
            public Blueprint Block(int x0, int x1, int z0, int z1, int storeys, int storey = 28, int y0 = 0, int wall = -1,
                Material trim = Material.Stone, int half = 4, int period = 20, int flags = 0, int ground = -1, int group = 0) =>
                Add(TP_BLOCK, x0, x1, y0, y0 + 7 + storeys * storey, z0, z1, wall, (int)trim, storey, half, period, flags, ground, group);
        }

        // ---------------------------------------------------------------- the catalog

        private static Blueprint[] s_catalog;

        private static Blueprint[] Catalog => s_catalog ??= BuildCatalog();

        /// <summary>How many town blueprints there are.</summary>
        public static int TownCount => Catalog.Length;

        /// <summary>A town blueprint's name (the SimplePoly building it is drawn from).</summary>
        public static string TownName(int blueprint) => Catalog[math.clamp(blueprint, 0, Catalog.Length - 1)].Name;

        /// <summary>A town blueprint's grid, in voxels.</summary>
        public static Vector3Int TownSize(int blueprint)
        {
            int3 s = Catalog[math.clamp(blueprint, 0, Catalog.Length - 1)].Size;
            return new Vector3Int(s.x, s.y, s.z);
        }

        /// <summary>What to build: a Town shape's parts and text (a placeholder for other shapes, the job wants every array).</summary>
        private void MakeTownParts(out NativeArray<TownPart> parts, out NativeArray<byte> text)
        {
            if (_shape != Shape.Town)
            {
                parts = new NativeArray<TownPart>(1, Allocator.TempJob);
                text = new NativeArray<byte>(1, Allocator.TempJob);
                return;
            }

            Blueprint b = Catalog[math.clamp(_blueprint, 0, Catalog.Length - 1)];
            parts = new NativeArray<TownPart>(math.max(1, b.Parts.Count), Allocator.TempJob);
            for (int i = 0; i < b.Parts.Count; i++)
                parts[i] = b.Parts[i];
            string s = b.Text.ToString();
            byte[] model = b.Model != null ? LoadModel(b.Model, out _) : null;
            text = new NativeArray<byte>(math.max(1, s.Length + (model?.Length ?? 0)), Allocator.TempJob);
            for (int i = 0; i < s.Length; i++)
                text[i] = (byte)s[i];
            if (model == null)
                return;
            // The baked grid after the signs' letters: the model part reads it from there.
            NativeArray<byte>.Copy(model, 0, text, s.Length, model.Length);
            for (int i = 0; i < b.Parts.Count; i++)
                if (b.Parts[i].Kind == TP_MODEL)
                {
                    TownPart t = parts[i];
                    t.A = s.Length;
                    parts[i] = t;
                }
        }

        /// <summary>Set from code before the build: a town house from blueprint <paramref name="blueprint"/>.</summary>
        public void ConfigureTown(int blueprint, int seed)
        {
            if (_body != null)
                return;
            _shape = Shape.Town;
            _blueprint = blueprint;
            _size = TownSize(blueprint);
            _seed = seed;
        }

#if UNITY_EDITOR
        /// <summary>Editor previews: runs the voxel job alone and hands over the grid and palette (the caller disposes them).</summary>
        public void GenerateForPreview(out NativeArray<byte> voxels, out NativeArray<Color32> palette, out int3 size)
        {
            PendingBuild p = BeginBuild();
            p.Handle.Complete();
            p.Pads.Dispose();
            p.Streets.Dispose();
            p.Parts.Dispose();
            p.Text.Dispose();
            voxels = p.Voxels;
            palette = p.Palette;
            size = p.Size;
        }
#endif

        private const int OPEN = 0;  // a plain storey
        private const int ST = 28;   // our storey: 2.8 m

        private static Blueprint[] BuildCatalog()
        {
            const int NGF = F_NO_GROUND_FRONT;
            const Material Stone = Material.Stone;

            var list = new List<Blueprint>();

            // 0 — Building Sky_big: a slim tower of flats, four storeys, a stair bay up the middle of the front.
            list.Add(new Blueprint("Apartments", 52, 124, 48)
                .Solid(Stone, 15, 37, 27, 29, 0, 4)
                .Opening(OP_DOOR, 21, 31, 3, 24, 2, 4, 2, 3)
                .Block(16, 36, 2, 8, 4, half: 2, period: 8, flags: NGF | F_NO_SIDES, wall: (int)Material.Stucco)
                .Block(2, 50, 6, 46, 4, half: 5, period: 16, flags: F_BANDS | F_QUOINS));

            // 1 — Building Sky_small: offices over a ground floor of brick, a canopy across the front.
            list.Add(new Blueprint("Offices", 64, 96, 60)
                .Solid(Stone, 4, 60, 28, 30, 0, 8)
                .Opening(OP_DOOR, 26, 38, 3, 25, 8, 12, 2, 3)
                .Opening(OP_WINDOW, 6, 22, 8, 24, 10, 12, 4, 11)
                .Opening(OP_WINDOW, 42, 58, 8, 24, 10, 12, 4, 11)
                .Block(24, 40, 6, 12, 3, half: 2, period: 8, flags: NGF | F_NO_SIDES, wall: (int)Material.Stucco)
                .Block(2, 62, 10, 56, 3, half: 6, period: 20, flags: NGF | F_BANDS, ground: (int)Material.BrickRed));

            // 2 — Building_Auto Service: a garage with two open bays and a band of wood, AUTO SERVICE over them.
            list.Add(new Blueprint("Auto Service", 100, 48, 50)
                .Sign("AUTO SERVICE", 20, 80, 33, 42, 2, 4)
                .Solid(Material.Wood, 2, 98, 31, 33, 3, 4)
                .Solid(Material.Wood, 2, 98, 43, 45, 3, 4)
                .Opening(OP_OPEN, 10, 36, 3, 30, 4, 6)
                .Opening(OP_OPEN, 42, 68, 3, 30, 4, 6)
                .Opening(OP_DOOR, 78, 86, 3, 24, 4, 6, 1, 0)
                .Block(2, 98, 4, 48, 1, storey: 40, half: 3, period: 18, flags: NGF | F_NO_SIDES));

            // 3, 4 — Building_Bar and Building_Restaurant: a narrow two-storey house, a door and a shop window under an awning.
            foreach ((string name, string word, Material stripe) in new[] { ("Bar", "BAR", Material.Fabric), ("Restaurant", "RESTAURANT", Material.Wood) })
                list.Add(new Blueprint(name, 48, 70, 52)
                    .Awning(4, 44, 22, 27, 0, 6, stripe)
                    .Sign(word, 3, 45, 27, 34, 4, 6)
                    .Solid(Stone, 1, 47, 64, 67, 5, 51, SP_RIM)
                    .Opening(OP_DOOR, 6, 15, 3, 22, 6, 8, 1, 3)
                    .Opening(OP_WINDOW, 22, 40, 7, 21, 6, 8, 6, -1)
                    .Block(2, 46, 6, 50, 2, half: 4, period: 22, flags: NGF | F_BANDS));

            // 5, 6 — Building_Books Shop and Building_Shoes Shop: a corner shop, its corner a step in (the pack's bevel),
            // the door in the step, shop windows under awnings on both streets.
            foreach ((string name, string word, Material stripe) in new[] { ("Books Shop", "BOOKS", Material.Slate), ("Shoes Shop", "SHOES", Material.Fabric) })
                list.Add(new Blueprint(name, 76, 70, 76)
                    .Awning(34, 68, 22, 26, 2, 8, stripe)
                    .Awning(2, 8, 22, 26, 38, 68, stripe, facing: 2)
                    .Sign(word, 30, 64, 26, 34, 6, 8)
                    .Opening(OP_DOOR, 9, 18, 3, 24, 20, 22, 1, 3)
                    .Opening(OP_WINDOW, 36, 66, 6, 22, 8, 10, 6, -1)
                    .Opening(OP_WINDOW, 8, 10, 6, 22, 40, 66, 6, -1)
                    .Block(20, 74, 8, 74, 2, half: 4, period: 22, flags: NGF | F_NO_GROUND_SIDES | F_BANDS)
                    .Block(8, 20, 20, 74, 2, half: 4, period: 22, flags: NGF | F_NO_GROUND_SIDES | F_BANDS));

            // 7, 8, 9 — Building_Chicken Shop, Building_Fast Food, Building_Music Store: two storeys, a sign band over the
            // shop floor, hoods over the upper windows.
            list.Add(new Blueprint("Chicken Shop", 70, 70, 66)
                .Awning(4, 66, 22, 26, 0, 6, Material.Slate, Material.Slate)
                .Sign("CHICKEN", 6, 64, 27, 34, 4, 6)
                .Solid(Stone, 7, 20, 51, 53, 4, 6).Solid(Stone, 29, 42, 51, 53, 4, 6).Solid(Stone, 51, 64, 51, 53, 4, 6)
                .Opening(OP_WINDOW, 8, 20, 7, 22, 6, 8, 4, 10)
                .Opening(OP_DOOR, 30, 40, 3, 24, 6, 8, 1, 0)
                .Opening(OP_WINDOW, 50, 62, 7, 22, 6, 8, 4, 10)
                .Block(2, 68, 6, 64, 2, half: 4, period: 18, flags: NGF | F_BANDS));
            foreach ((string name, string word) in new[] { ("Fast Food", "FAST FOOD"), ("Music Store", "MUSIC") })
                list.Add(new Blueprint(name, 70, 70, 66)
                    .Sign(word, 4, 66, 26, 34, 2, 6)
                    .Solid(Stone, 7, 20, 51, 53, 4, 6).Solid(Stone, 29, 42, 51, 53, 4, 6).Solid(Stone, 51, 64, 51, 53, 4, 6)
                    .Opening(OP_WINDOW, 8, 20, 7, 22, 6, 8, 4, 10)
                    .Opening(OP_WINDOW, 28, 40, 7, 22, 6, 8, 4, 10)
                    .Opening(OP_DOOR, 52, 62, 3, 24, 6, 8, 1, 3)
                    .Block(2, 68, 6, 64, 2, half: 4, period: 18, flags: NGF | F_BANDS));

            // 10, 11 — Building_Clothing and Building_Fruits Shop: a two-storey corner shop, stone pilasters either side of
            // its stepped corner, awnings over both storeys on both streets.
            foreach ((string name, string word, Material stripe) in new[] { ("Clothing", "CLOTHES", Material.Slate), ("Fruits Shop", "FRUITS", Material.Fabric) })
                list.Add(new Blueprint(name, 76, 70, 76)
                    .Solid(Stone, 18, 22, 0, 68, 6, 10, bearing: true)
                    .Solid(Stone, 6, 10, 0, 68, 18, 22, bearing: true)
                    .Awning(24, 72, 22, 26, 2, 8, stripe).Awning(24, 72, 50, 54, 2, 8, stripe)
                    .Awning(2, 8, 22, 26, 24, 72, stripe, facing: 2).Awning(2, 8, 50, 54, 24, 72, stripe, facing: 2)
                    .Sign(word, 26, 58, 27, 34, 6, 8)
                    .Opening(OP_DOOR, 9, 18, 3, 24, 20, 22, 1, 3)
                    .Opening(OP_WINDOW, 30, 66, 6, 22, 8, 10, 6, -1)
                    .Opening(OP_WINDOW, 8, 10, 6, 22, 30, 66, 6, -1)
                    .Block(20, 74, 8, 74, 2, half: 4, period: 18, flags: NGF | F_NO_GROUND_SIDES | F_BANDS)
                    .Block(8, 20, 20, 74, 2, half: 4, period: 18, flags: NGF | F_NO_GROUND_SIDES | F_BANDS));

            // 12 — Building_Coffee Shop: one long storey, a dark fascia with COFFEE, a stone portal round the door.
            list.Add(new Blueprint("Coffee Shop", 120, 44, 68)
                .Awning(10, 42, 22, 26, 2, 8, Material.Fabric).Awning(78, 110, 22, 26, 2, 8, Material.Fabric)
                .Sign("COFFEE", 40, 80, 30, 39, 6, 8)
                .Cut(52, 68, 3, 28, 3, 8)
                .Solid(Stone, 48, 72, 3, 32, 3, 8, bearing: true)
                .Solid(Material.Panel, 2, 118, 28, 40, 6, 8)
                .Opening(OP_DOOR, 52, 68, 3, 26, 8, 10, 2, 3)
                .Opening(OP_WINDOW, 12, 40, 7, 22, 8, 10, 4, -1)
                .Opening(OP_WINDOW, 80, 108, 7, 22, 8, 10, 4, -1)
                .Block(2, 118, 8, 66, 1, storey: 32, half: 4, period: 22, flags: NGF | F_QUOINS));

            // 13, 14 — Building_Drug Store and Building_Gift Shop: one storey under an awning the width of the front, a
            // board on the roof.
            foreach ((string name, string word, Material stripe) in new[] { ("Drug Store", "PHARMACY", Material.Slate), ("Gift Shop", "GIFTS", Material.Wood) })
                list.Add(new Blueprint(name, 70, 46, 70)
                    .Awning(4, 66, 22, 27, 2, 8, stripe)
                    .Sign(word, 16, 66, 37, 46, 8, 10)
                    .Opening(OP_DOOR, 30, 40, 3, 24, 8, 10, 1, 0)
                    .Opening(OP_WINDOW, 8, 22, 7, 22, 8, 10, 4, 10)
                    .Opening(OP_WINDOW, 48, 62, 7, 22, 8, 10, 4, 10)
                    .Block(2, 68, 8, 68, 1, storey: 30, half: 4, period: 22, flags: NGF));

            // 15 — Building_Factory: a brick hall with a sawtooth roof, roller doors to the front, two square chimneys.
            list.Add(new Blueprint("Factory", 64, 120, 96)
                .Solid(Material.BrickRed, 6, 14, 0, 118, 86, 94, SP_TUBE, Stone, bearing: true)
                .Solid(Material.BrickRed, 20, 28, 0, 110, 86, 94, SP_TUBE, Stone, bearing: true)
                .Solid(Material.Slate, 2, 62, 47, 62, 4, 84, SP_SAWTOOTH, Material.Glass, 26)
                .Sign("FACTORY", 12, 52, 34, 43, 2, 4)
                .Opening(OP_ROLLER, 6, 28, 3, 30, 4, 6)
                .Opening(OP_ROLLER, 36, 58, 3, 30, 4, 6)
                .Block(2, 62, 4, 84, 1, storey: 40, half: 2, period: 8, flags: NGF | F_NO_BACK, wall: (int)Material.BrickRed));

            // 16 — Building_Gas Station: a canopy on four posts over two pump islands, a small shop behind.
            var gas = new Blueprint("Gas Station", 84, 44, 110)
                .Sign("FUEL", 44, 68, 34, 42, 3, 5)
                .Solid(Stone, 30, 82, 34, 42, 4, 56, SP_RIM)
                .Solid(Material.Concrete, 30, 82, 38, 40, 4, 56)
                .Opening(OP_DOOR, 10, 18, 3, 24, 64, 66, 1, 0)
                .Opening(OP_WINDOW, 24, 40, 7, 22, 64, 66, 4, -1)
                .Block(2, 46, 64, 106, 1, half: 4, period: 18, flags: NGF);
            foreach (int px in new[] { 38, 70 })
            foreach (int pz in new[] { 14, 42 })
                gas.Solid(Material.Stucco, px, px + 4, 0, 38, pz, pz + 4, bearing: true);
            foreach (int iz in new[] { 12, 40 })
            {
                gas.Solid(Material.Concrete, 34, 78, 0, 2, iz, iz + 8);
                foreach (int ux in new[] { 48, 60 })
                    gas.Solid(Material.Fabric, ux - 1, ux + 5, 15, 18, iz + 1, iz + 7).Solid(Material.Iron, ux, ux + 4, 2, 15, iz + 2, iz + 6);
            }
            list.Add(gas);

            // 17 — Building_House_01: a two-storey house, a one-storey wing with a terrace and a pergola on wooden posts.
            list.Add(new Blueprint("House 01", 98, 64, 74)
                .Solid(Material.Wood, 60, 96, 58, 60, 24, 72, SP_BEAMS, param: 6)
                .Solid(Material.Wood, 92, 96, 35, 58, 24, 28, bearing: true)
                .Solid(Material.Wood, 92, 96, 35, 58, 68, 72, bearing: true)
                .Rail(58, 96, 35, 45, 24, 72, 1 | 2 | 8)
                .Rail(20, 58, 31, 41, 8, 16, 1 | 4)
                .Solid(Material.Concrete, 20, 58, 29, 31, 8, 16)
                .Opening(OP_WINDOW, 10, 40, 36, 52, 16, 18, 6, -1)
                .Opening(OP_DOOR, 42, 52, 3, 24, 16, 18, 1, 3)
                .Opening(OP_WINDOW, 8, 30, 7, 22, 16, 18, 4, -1)
                .Opening(OP_WINDOW, 66, 90, 7, 22, 24, 26, 6, -1)
                .Block(2, 58, 16, 72, 2, half: 4, period: 18, flags: NGF | F_QUOINS)
                .Block(56, 96, 24, 72, 1, half: 4, period: 18, flags: NGF, group: 1));

            // 18 — Building_House_03: a two-storey villa, a portico of two storeys over the door, a balcony across the front.
            list.Add(new Blueprint("House 03", 96, 66, 72)
                .Solid(Stone, 32, 64, 58, 63, 0, 16)
                .Solid(Material.Stucco, 34, 62, 52, 58, 1, 5)
                .Solid(Material.Stucco, 34, 38, 0, 52, 1, 5, bearing: true)
                .Solid(Material.Stucco, 58, 62, 0, 52, 1, 5, bearing: true)
                .Rail(8, 88, 31, 41, 6, 14, 1 | 4 | 8)
                .Solid(Material.Concrete, 8, 88, 29, 31, 6, 14)
                .Opening(OP_DOOR, 42, 54, 3, 26, 14, 16, 2, 3)
                .Block(2, 94, 14, 70, 2, half: 2, period: 10, flags: NGF | F_QUOINS | F_BANDS));

            // 19 — Building_House_04: a two-storey house, a slab over its door, a tall stair window, a carport beside it.
            list.Add(new Blueprint("House 04", 122, 64, 72)
                .Solid(Material.Slate, 70, 120, 30, 32, 14, 62)
                .Solid(Material.Stucco, 114, 118, 0, 30, 16, 20, bearing: true)
                .Solid(Material.Stucco, 114, 118, 0, 30, 56, 60, bearing: true)
                .Solid(Material.Concrete, 2, 40, 30, 32, 2, 10)
                .Opening(OP_DOOR, 14, 24, 3, 24, 10, 12, 1, 3)
                .Opening(OP_WINDOW, 46, 58, 6, 56, 10, 12, 4, 25)
                .Block(2, 66, 10, 70, 2, half: 5, period: 16, flags: NGF | F_BANDS));

            // 20 — Building_Pizza: one storey, a stone bay round the door, three awnings, flower boxes, PIZZA on posts.
            list.Add(new Blueprint("Pizza", 92, 52, 84)
                .Sign("PIZZA", 30, 62, 42, 51, 6, 8)
                .Solid(Material.Iron, 34, 36, 39, 42, 6, 8).Solid(Material.Iron, 56, 58, 39, 42, 6, 8)
                .Awning(8, 32, 25, 29, 4, 10, Material.Fabric).Awning(60, 84, 25, 29, 4, 10, Material.Fabric)
                .Awning(36, 56, 30, 34, 0, 6, Material.Fabric)
                .Solid(Material.LeavesDark, 10, 30, 6, 7, 7, 10, SP_FLOWERS, Material.Fabric)
                .Solid(Material.LeavesDark, 62, 82, 6, 7, 7, 10, SP_FLOWERS, Material.Fabric)
                .Solid(Material.Pot, 10, 30, 3, 6, 7, 10).Solid(Material.Pot, 62, 82, 3, 6, 7, 10)
                .Cut(38, 54, 3, 30, 6, 10)
                .Solid(Stone, 34, 58, 3, 39, 6, 10, bearing: true)
                .Opening(OP_DOOR, 38, 54, 3, 26, 10, 12, 2, 3)
                .Opening(OP_WINDOW, 10, 30, 8, 24, 10, 12, 4, -1)
                .Opening(OP_WINDOW, 62, 82, 8, 24, 10, 12, 4, -1)
                .Block(2, 90, 10, 82, 1, storey: 32, half: 4, period: 22, flags: NGF | F_QUOINS));

            // 21 — Building_Residential: three storeys of flats, framed balconies on the upper two, a tall stair window.
            var flats = new Blueprint("Residential", 64, 96, 58)
                .Opening(OP_WINDOW, 2, 4, 10, 84, 22, 28, 0, -1)
                .Opening(OP_DOOR, 26, 36, 3, 24, 10, 12, 1, 3);
            foreach (int floor in new[] { 30, 58 })
                flats.Rail(8, 56, floor + 1, floor + 10, 2, 10, 1)
                    .Solid(Material.Concrete, 6, 58, floor - 1, floor + 1, 2, 10)
                    .Solid(Stone, 6, 58, floor + 25, floor + 27, 2, 10)
                    .Solid(Stone, 6, 8, floor + 1, floor + 25, 2, 10).Solid(Stone, 56, 58, floor + 1, floor + 25, 2, 10);
            list.Add(flats.Block(2, 62, 10, 56, 3, half: 5, period: 16, flags: F_BANDS | F_QUOINS));

            // 22 — Building_Stadium: a small grandstand — stepped seats, a back wall, a roof on posts, two floodlights.
            var stand = new Blueprint("Stadium", 110, 72, 60)
                .Sign("STADIUM", 38, 72, 54, 62, 18, 20)
                .Solid(Material.Slate, 2, 108, 60, 62, 20, 56)
                .Solid(Material.Stucco, 2, 108, 56, 60, 20, 22)
                .Solid(Material.Concrete, 4, 106, 0, 62, 50, 52, bearing: true)
                .Solid(Material.Concrete, 4, 106, 0, 40, 8, 48, SP_SEATS, Material.Fabric, 4)
                .Solid(Stone, 2, 4, 0, 40, 8, 52, SP_WEDGE, param: 4)
                .Solid(Stone, 106, 108, 0, 40, 8, 52, SP_WEDGE, param: 4)
                .Solid(Material.Slate, 0, 6, 64, 69, 0, 2).Solid(Material.Iron, 0, 2, 0, 64, 0, 2, bearing: true)
                .Solid(Material.Slate, 104, 110, 64, 69, 0, 2).Solid(Material.Iron, 108, 110, 0, 64, 0, 2, bearing: true);
            foreach (int px in new[] { 30, 55, 80 })
                stand.Solid(Material.Iron, px, px + 2, 0, 60, 20, 22, bearing: true);
            list.Add(stand);

            // 23 — our Villa (Building_House_02) at 0.8 of its first size: a two-storey block, its upper front half a step
            // forward with a door onto the terrace, a boarded ground floor in front, a garage with plank doors, iron railings.
            list.Add(new Blueprint("Villa", 88, 66, 60)
                .Rail(8, 36, 35, 45, 6, 16, 1 | 4)
                .Rail(56, 86, 35, 45, 6, 40, 1 | 2 | 8)
                .Opening(OP_WINDOW, 6, 32, 36, 51, 16, 18, 6, 10)
                .Opening(OP_DOOR, 40, 50, 31, 50, 11, 13, 1, 4)
                .Opening(OP_DOOR, 25, 33, 3, 24, 6, 8, 1, 3)
                .Opening(OP_WINDOW, 11, 22, 8, 22, 6, 8, 4, 9)
                .Opening(OP_WINDOW, 37, 50, 8, 22, 6, 8, 4, 9)
                .Opening(OP_PLANKS, 60, 82, 3, 25, 6, 8)
                .Block(36, 54, 11, 16, 1, y0: 28, half: 0, flags: NGF)
                .Block(2, 54, 16, 56, 2, half: 4, period: 18, flags: NGF | F_QUOINS)
                .Block(8, 54, 6, 16, 1, half: 0, flags: NGF, ground: (int)Material.Wood)
                .Block(56, 86, 6, 40, 1, half: 3, period: 14, flags: NGF, group: 1));

            // 24 — Building_Super Market: a tall middle hall with two doors, a canopy and the name, a lower wing either side.
            list.Add(new Blueprint("Super Market", 130, 44, 74)
                .Sign("SUPERMARKET", 42, 88, 33, 42, 4, 6)
                .Solid(Material.Furniture, 44, 86, 29, 31, 0, 6)
                .Solid(Material.Furniture, 6, 38, 25, 31, 10, 14, SP_SLATS).Solid(Material.Furniture, 92, 124, 25, 31, 10, 14, SP_SLATS)
                .Opening(OP_DOOR, 48, 62, 3, 28, 6, 8, 2, 4)
                .Opening(OP_DOOR, 68, 82, 3, 28, 6, 8, 2, 4)
                .Opening(OP_WINDOW, 8, 36, 7, 24, 14, 16, 4, -1)
                .Opening(OP_WINDOW, 94, 122, 7, 24, 14, 16, 4, -1)
                .Block(42, 88, 6, 72, 1, storey: 36, half: 4, period: 22, flags: NGF | F_BANDS)
                .Block(2, 42, 14, 72, 1, half: 4, period: 18, flags: NGF)
                .Block(88, 128, 14, 72, 1, half: 4, period: 18, flags: NGF));

            // 25 — the church for the village (no SimplePoly church): a tall nave of stucco with lancet windows under
            // a stepped gable of slate, a tower at its west end with the door and a stepped spire.
            list.Add(new Blueprint("Church", 82, 146, 58)
                .Solid(Material.Slate, 0, 20, 115, 145, 18, 46, SP_SPIRE)
                .Solid(Material.Slate, 16, 80, 64, 90, 10, 50, SP_GABLE, Material.Stucco, bearing: true)
                .Opening(OP_DOOR, 5, 15, 3, 30, 20, 22, 2, 4)
                .Block(2, 18, 20, 44, 3, storey: 36, half: 1, period: 6, flags: NGF, wall: (int)Material.Stucco)
                .Block(16, 80, 12, 48, 1, storey: 60, half: 2, period: 12, wall: (int)Material.Stucco, flags: F_QUOINS));

            // 26 — the police station: the offices with POLICE over the canopy.
            list.Add(new Blueprint("Police Station", 64, 96, 60)
                .Sign("POLICE", 16, 48, 30, 39, 0, 2)
                .Solid(Stone, 4, 60, 28, 30, 0, 8)
                .Opening(OP_DOOR, 26, 38, 3, 25, 8, 12, 2, 3)
                .Opening(OP_WINDOW, 6, 22, 8, 24, 10, 12, 4, 11)
                .Opening(OP_WINDOW, 42, 58, 8, 24, 10, 12, 4, 11)
                .Block(24, 40, 6, 12, 3, half: 2, period: 8, flags: NGF | F_NO_SIDES, wall: (int)Material.Stucco)
                .Block(2, 62, 10, 56, 3, half: 6, period: 20, flags: NGF | F_BANDS, ground: (int)Material.Stone));

            // 27 — the diner: the coffee shop with DINER on its fascia.
            list.Add(new Blueprint("Diner", 120, 44, 68)
                .Awning(10, 42, 22, 26, 2, 8, Material.Slate).Awning(78, 110, 22, 26, 2, 8, Material.Slate)
                .Sign("DINER", 40, 80, 30, 39, 6, 8)
                .Cut(52, 68, 3, 28, 3, 8)
                .Solid(Stone, 48, 72, 3, 32, 3, 8, bearing: true)
                .Solid(Material.Panel, 2, 118, 28, 40, 6, 8)
                .Opening(OP_DOOR, 52, 68, 3, 26, 8, 10, 2, 3)
                .Opening(OP_WINDOW, 12, 40, 7, 22, 8, 10, 4, -1)
                .Opening(OP_WINDOW, 80, 108, 7, 22, 8, 10, 4, -1)
                .Block(2, 118, 8, 66, 1, storey: 32, half: 4, period: 22, flags: NGF | F_QUOINS));

            AddApocalypse(list);
            AddApocalypseAll(list);
            UseApocalypseModels(list);

            foreach (Blueprint b in list)
                b.Dress();
            return list.ToArray();
        }

        // ---------------------------------------------------------------- the job

        private partial struct BuildVoxelsJob
        {
            private static bool Has(in TownPart t, int x, int y, int z) =>
                x >= t.Min.x && x < t.Max.x && y >= t.Min.y && y < t.Max.y && z >= t.Min.z && z < t.Max.z;

            /// <summary>A voxel of a town house: the first part that claims it.</summary>
            private int Town(int3 p)
            {
                bool charred = false;
                for (int i = 0; i < Parts.Length; i++)
                {
                    TownPart t = Parts[i];
                    if (t.Kind == TP_RUIN)
                    {
                        int r = TownRuin(t, p, ref charred);
                        if (r != NONE)
                            return r;
                        continue;
                    }

                    if (t.Kind == 0 || !Has(t, p.x, p.y, p.z))
                        continue;
                    int m = t.Kind switch
                    {
                        TP_BLOCK => TownBlock(t, p),
                        TP_SOLID => TownSolid(t, p),
                        TP_CUT => EMPTY,
                        TP_AWNING => TownAwning(t, p),
                        TP_SIGN => TownSign(t, p),
                        TP_RAIL => TownRail(t, p),
                        TP_MODEL => TownModel(t, p),
                        _ => NONE
                    };
                    if (m != NONE)
                        return charred ? Char(m, p) : m;
                }

                int jut = TownJut(p);
                return charred ? Char(jut, p) : jut;
            }

            /// <summary>Burnt: charcoal or ash for whatever was here (a load-bearing voxel keeps bearing).</summary>
            private int Char(int m, int3 p)
            {
                if (m < 0)
                    return m;
                int bearing = m & BEARING;
                return bearing | (VoxelMath.Hash01(p, Seed + 4049u) < 0.45f ? (int)Material.Iron : (int)Material.Joint);
            }

            /// <summary>Smooth-ish noise in [0, 1]: coarse cells with finer ones over them, for eroded outlines.</summary>
            private float RuinNoise(int3 p) =>
                0.5f * VoxelMath.Hash01(p / 4, Seed + 3001u) + 0.3f * VoxelMath.Hash01((p + 1) / 2, Seed + 3002u)
                + 0.2f * VoxelMath.Hash01(p, Seed + 3003u);

            /// <summary>
            /// A ruin part at p: EMPTY in its ragged hole, a charred rafter where one survives across it, NONE elsewhere
            /// (the parts after it build); sets <paramref name="charred"/> on its rim and on the floor scorched under it.
            /// </summary>
            private int TownRuin(in TownPart t, int3 p, ref bool charred)
            {
                bool overX = p.x >= t.Min.x && p.x < t.Max.x, overZ = p.z >= t.Min.z && p.z < t.Max.z;
                if (!overX || !overZ || p.y >= t.Max.y)
                    return NONE;
                float3 c = (float3)(t.Min + t.Max) * 0.5f;
                float3 h = math.max((float3)(t.Max - t.Min) * 0.5f, 1f);
                float3 q = ((float3)p + 0.5f - c) / h;
                float n = RuinNoise(p);
                if (p.y < t.Min.y)
                {
                    // The scorched floor under the hole: within the hole's outline seen from above, B voxels down.
                    if (t.B > 0 && p.y >= t.Min.y - t.B && math.length(q.xz) < 0.85f + 0.3f * (n - 0.5f))
                        charred |= VoxelMath.Hash01(p, Seed + 3004u) < 0.75f;
                    return NONE;
                }

                float d = math.length(q);
                float edge = 0.8f + 0.45f * (n - 0.5f);
                if (d >= edge)
                {
                    if (d < edge + 0.25f)
                        charred = true; // soot round the edge
                    return NONE;
                }

                if (t.A != 0)
                {
                    // Charred rafters across it every 7 voxels along X, two voxels square: each runs in from both sides
                    // of the hole, sagging a voxel every four in, and breaks off somewhere short of meeting the other.
                    int along = p.x - t.Min.x;
                    if (along % 7 is 3 or 4)
                    {
                        int fromEdge = math.min(p.z - t.Min.z, t.Max.z - 1 - p.z);
                        int k = along / 7;
                        bool front = p.z - t.Min.z <= t.Max.z - 1 - p.z;
                        float reach = (0.15f + 0.4f * VoxelMath.Hash01(new int3(k, front ? 1 : 2, t.Min.y), Seed + 3005u)) * (t.Max.z - t.Min.z);
                        int ry = t.Max.y - 3 - fromEdge / 4;
                        if (fromEdge <= reach && (p.y == ry || p.y == ry - 1))
                            return (int)Material.Iron;
                    }
                }

                return EMPTY;
            }

            /// <summary>Whether any block of the group stands at (x, y, z).</summary>
            private bool InGroup(int group, int x, int y, int z)
            {
                for (int i = 0; i < Parts.Length; i++)
                    if (Parts[i].Kind == TP_BLOCK && Parts[i].Group == group && Has(Parts[i], x, y, z))
                        return true;
                return false;
            }

            /// <summary>As Layer, over a group of blocks at height y.</summary>
            private int GroupLayer(int g, int x, int y, int z, out int face)
            {
                for (int k = 1; k <= 2; k++)
                {
                    face = !InGroup(g, x, y, z - k) ? 0 : !InGroup(g, x, y, z + k) ? 1 : !InGroup(g, x - k, y, z) ? 2 : !InGroup(g, x + k, y, z) ? 3 : -2;
                    if (face != -2)
                        return k - 1;
                    if (!InGroup(g, x - k, y, z - k) || !InGroup(g, x + k, y, z - k) || !InGroup(g, x - k, y, z + k) || !InGroup(g, x + k, y, z + k))
                    {
                        face = -1;
                        return k - 1;
                    }
                }

                face = -2;
                return 2;
            }

            private bool GroupCorner(int g, int x, int y, int z, int reach)
            {
                bool alongX = false, alongZ = false;
                for (int k = 1; k <= reach; k++)
                {
                    alongX |= !InGroup(g, x - k, y, z) || !InGroup(g, x + k, y, z);
                    alongZ |= !InGroup(g, x, y, z - k) || !InGroup(g, x, y, z + k);
                }

                return alongX && alongZ;
            }

            /// <summary>Whether a floor's voxel lies within reach of the walls: there it bears.</summary>
            private bool NearWall(int g, int x, int y, int z) =>
                !InGroup(g, x - 2 - FLOOR_EDGE, y, z) || !InGroup(g, x + 2 + FLOOR_EDGE, y, z) ||
                !InGroup(g, x, y, z - 2 - FLOOR_EDGE) || !InGroup(g, x, y, z + 2 + FLOOR_EDGE);

            /// <summary>
            /// A block of storeys: a stone plinth, walls two voxels thick (outside the seed's brick or stucco, inside paper over
            /// a dado), a floor at every storey, a roof slab and a parapet; windows in rows unless the flags say otherwise.
            /// </summary>
            private int TownBlock(in TownPart t, int3 p)
            {
                int x = p.x, y = p.y, z = p.z;
                int storey = math.max(8, t.A);
                int floors = math.max(1, (t.Max.y - t.Min.y - 7) / storey);
                int baseY = t.Min.y + 3;
                int top = baseY + floors * storey;
                int layer = GroupLayer(t.Group, x, y, z, out int face);
                int s = y >= baseY ? math.min((y - baseY) / storey, floors - 1) : 0;
                int rel = y - baseY - s * storey;

                if (layer == 2)
                {
                    if (y < baseY - 1)
                        return EMPTY;
                    if (y == baseY - 1)
                        return (int)Material.FloorWood;
                    if (y >= top + 2 || (y >= top && (t.D & F_NO_ROOF) != 0))
                        return EMPTY;
                    bool slab = y >= top;
                    bool floor = !slab && rel == storey - 1 && s < floors - 1;
                    if (!slab && !floor)
                        return TownFurniture(t, x, y, z, s, rel + 1, storey);
                    int m = slab ? (y == top + 1 ? (int)Material.Slate : (int)Material.Concrete) : (int)Material.FloorWood;
                    return NearWall(t.Group, x, y, z) ? Bear(m) : m;
                }

                int wall = t.Mat >= 0 ? t.Mat : WallMaterial;
                if (s == 0 && t.E >= 0)
                    wall = t.E;

                int mat;
                if (y >= top && (t.D & F_NO_ROOF) != 0)
                    return EMPTY;
                if (y < baseY)
                    mat = (int)Material.Stone;
                else if (y >= top)
                    mat = y == t.Max.y - 1 ? t.Mat2 : layer == 1 && y < top + 2 ? (int)Material.Concrete : wall;
                else
                {
                    int o = TownOpening(x, y, z, layer, face);
                    if (o == NONE)
                        o = AutoWindow(t, x, z, layer, face, s, rel, storey);
                    if (o != NONE)
                        mat = o;
                    else if (layer == 1)
                        mat = InnerWall(s, 0, rel);
                    else if ((t.D & F_SHUTTERS) != 0 && Shutter(t, x, z, face, rel, storey))
                        mat = rel % 2 == 0 ? (int)Material.Wood : (int)Material.Panel;
                    else if ((t.D & F_BANDS) != 0 && (rel == storey - 1 || y == top - 1))
                        mat = t.Mat2;
                    else if ((t.D & F_QUOINS) != 0 && GroupCorner(t.Group, x, y, z, (y - baseY) / 4 % 2 == 0 ? 4 : 2))
                        mat = t.Mat2;
                    else if ((t.D & F_SIDING) != 0 && (y - baseY) % 3 == 2)
                        mat = wall == (int)Material.Wood ? (int)Material.Panel : (int)Material.Stone;
                    else
                        mat = wall;
                }

                if (mat < 0)
                    return mat;
                if ((t.D & F_BURNT) != 0 && layer == 0 && mat != (int)Material.Glass && mat != (int)Material.Frame)
                {
                    // Soot: streaks down from the top of the wall where the fire came out, each column of three voxels
                    // reaching its own way down, blacker near the top; a few big patches lower down.
                    float up = math.saturate((y - t.Min.y) / (float)math.max(1, t.Max.y - t.Min.y));
                    int u = face <= 1 ? x : z;
                    float reach = VoxelMath.Hash01(new int3(u / 3, face, t.Min.x), Seed + 517u);
                    float edge = 0.25f + 0.55f * reach;
                    if (up > edge)
                        mat = up > edge + 0.25f ? (int)Material.Iron : (int)Material.Joint;
                    else if (VoxelMath.Hash01(new int3(u / 7, y / 7, face), Seed + 811u) < 0.12f)
                        mat = (int)Material.Joint;
                }
                bool bearing = y >= baseY && (GroupCorner(t.Group, x, y, z, PIER - 1) || rel >= storey - BEAM || y >= top);
                return bearing ? Bear(mat) : mat;
            }

            /// <summary>The window rows of a block's faces: centres spread evenly, clear of the corners.</summary>
            private int AutoWindow(in TownPart t, int x, int z, int layer, int face, int s, int rel, int storey)
            {
                int pane = AutoPane(t, x, z, layer, face, s, rel, storey, out int k);
                if (pane != (int)Material.Glass && pane != (int)Material.Frame)
                    return pane;

                if ((t.D & F_GUTTED) != 0 && pane == (int)Material.Glass)
                    return EMPTY;
                // A house that has seen the war: some windows boarded up, some with their panes gone.
                float wear = VoxelMath.Hash01(new int3(k, s, face + 7 * t.Min.x), Seed + 911u);
                if (wear < 0.14f)
                    return rel % 3 == 2 ? (int)Material.Panel : (int)Material.Wood;
                if (wear < 0.26f && pane == (int)Material.Glass && VoxelMath.Hash01(new int3(x, rel, z), Seed) < 0.6f)
                    return EMPTY;
                return pane;
            }

            /// <summary>Whether a wall voxel is a shutter: two voxels wide either side of a window of the row.</summary>
            private static bool Shutter(in TownPart t, int x, int z, int face, int rel, int storey)
            {
                if (face < 0 || t.B <= 0 || rel < storey / 4 || rel >= storey - 6)
                    return false;
                int du = NearestWindow(t, face, x, z);
                return du > t.B && du <= t.B + 2;
            }

            /// <summary>How far along the face a voxel is from the nearest window centre of the block's rows.</summary>
            private static int NearestWindow(in TownPart t, int face, int x, int z)
            {
                int u = face <= 1 ? x - t.Min.x : z - t.Min.z;
                int length = face <= 1 ? t.Max.x - t.Min.x : t.Max.z - t.Min.z;
                if (length < 2 * PIER + 2 * t.B + 1)
                    return int.MaxValue;
                int count = math.max(1, (length - 2 * PIER) / math.max(1, t.C));
                int best = int.MaxValue;
                for (int k = 0; k < count; k++)
                    best = math.min(best, math.abs(u - length * (2 * k + 1) / (2 * count)));
                return best;
            }

            /// <summary>
            /// What juts out of a block's walls, as on our town houses: a cornice with dentils under the parapet, a string
            /// course at every floor, sills and lintels at the windows, a lip on the coping, a foot to the plinth, drainpipes
            /// down the front and back; steps and a hood at every street door.
            /// </summary>
            private int TownJut(int3 p)
            {
                int y = p.y;
                for (int i = 0; i < Parts.Length; i++)
                {
                    TownPart t = Parts[i];
                    if (t.Kind != TP_BLOCK || y < t.Min.y || y >= t.Max.y)
                        continue;

                    bool inX = p.x >= t.Min.x && p.x < t.Max.x, inZ = p.z >= t.Min.z && p.z < t.Max.z;
                    int face, @out;
                    if (inX && !inZ)
                    {
                        face = p.z < t.Min.z ? 0 : 1;
                        @out = face == 0 ? t.Min.z - p.z : p.z - t.Max.z + 1;
                    }
                    else if (inZ && !inX)
                    {
                        face = p.x < t.Min.x ? 2 : 3;
                        @out = face == 2 ? t.Min.x - p.x : p.x - t.Max.x + 1;
                    }
                    else
                        continue;

                    if (@out > 2 || InGroup(t.Group, p.x, y, p.z))
                        continue;
                    // Against an outer wall only: the voxel back toward the block must be in it.
                    int bx = face == 2 ? t.Min.x : face == 3 ? t.Max.x - 1 : p.x;
                    int bz = face == 0 ? t.Min.z : face == 1 ? t.Max.z - 1 : p.z;
                    if (!InGroup(t.Group, bx, y, bz) || GroupLayer(t.Group, bx, y, bz, out _) != 0)
                        continue;

                    int storey = math.max(8, t.A);
                    int floors = math.max(1, (t.Max.y - t.Min.y - 7) / storey);
                    int baseY = t.Min.y + 3;
                    int top = baseY + floors * storey;
                    int u = face <= 1 ? p.x - t.Min.x : p.z - t.Min.z;
                    int length = face <= 1 ? t.Max.x - t.Min.x : t.Max.z - t.Min.z;
                    if (y >= top && (t.D & F_NO_ROOF) != 0)
                        continue; // the pitched roof's eaves instead

                    // The cornice: two courses, the lower one dentilled, the upper one two voxels out.
                    if (y >= top && y < top + 2)
                    {
                        if (@out == 1)
                            return y == top && u % 2 == 1 ? EMPTY : t.Mat2;
                        return y == top + 1 ? t.Mat2 : EMPTY;
                    }

                    if (@out != 1)
                        continue;
                    if (y == t.Max.y - 1)
                        return t.Mat2;
                    if (y < 2)
                        return (int)Material.Stone;
                    if (y < baseY || y >= top)
                        continue;

                    if ((y - baseY + 1) % storey == 0)
                        return t.Mat2;
                    if (face <= 1 && (u == 1 || u == length - 2))
                        return (int)Material.Iron;

                    int s = (y - baseY) / storey, rel = (y - baseY) % storey;
                    bool rows = t.B > 0 && (t.D & F_NO_WINDOWS) == 0 && !(face == 0 && s == 0 && (t.D & F_NO_GROUND_FRONT) != 0)
                                && !(face >= 2 && ((t.D & F_NO_SIDES) != 0 || (s == 0 && (t.D & F_NO_GROUND_SIDES) != 0)))
                                && !(face == 1 && (t.D & F_NO_BACK) != 0);
                    if (rows && NearestWindow(t, face, p.x, p.z) <= t.B + 1 && (rel == storey / 4 - 1 || rel == storey - 6))
                        return (int)Material.Trim;
                }

                // Street doors: stone steps up to them and a hood over them.
                for (int i = 0; i < Parts.Length; i++)
                {
                    TownPart o = Parts[i];
                    if (o.Kind != TP_OPENING || o.A != OP_DOOR || o.Min.y > 3 || p.z >= o.Min.z)
                        continue;
                    int dz = o.Min.z - p.z;
                    bool span = p.x >= o.Min.x - 1 && p.x < o.Max.x + 1;
                    if (span && dz <= 3 && y < 4 - dz && InGroupAny(p.x, 0, o.Min.z) )
                        return (int)Material.Stone;
                    if (dz == 1 && y == o.Max.y && p.x >= o.Min.x - 2 && p.x < o.Max.x + 2)
                        return (int)Material.Trim;
                    if (dz <= 2 && y == o.Max.y + 1 && p.x >= o.Min.x - 2 && p.x < o.Max.x + 2)
                        return (int)Material.Trim;
                }

                return EMPTY;
            }

            /// <summary>Whether any block at all stands at (x, y, z).</summary>
            private bool InGroupAny(int x, int y, int z)
            {
                for (int i = 0; i < Parts.Length; i++)
                    if (Parts[i].Kind == TP_BLOCK && Has(Parts[i], x, y, z))
                        return true;
                return false;
            }

            /// <summary>
            /// Rooms furnished as ours are: downstairs a table with two chairs and a dresser against the back wall, upstairs
            /// a bed against the left wall and a wardrobe on the right. <paramref name="h"/> is the height over the floor.
            /// </summary>
            private static int TownFurniture(in TownPart t, int x, int y, int z, int s, int h, int storey)
            {
                int ix0 = t.Min.x + 2, ix1 = t.Max.x - 2, iz0 = t.Min.z + 2, iz1 = t.Max.z - 2;
                if (ix1 - ix0 < 24 || iz1 - iz0 < 20 || h > storey - 4)
                    return EMPTY;
                int cx = (ix0 + ix1) / 2, cz = (iz0 + iz1) / 2;
                var q = new int3(x, 0, z);
                if (s == 0)
                {
                    if (Table(q, h, cx - 4, cx + 4, cz - 3, cz + 3, 7))
                        return (int)Material.Furniture;
                    if (Chair(q, h, cx - 2, cz - 8, 2) || Chair(q, h, cx - 2, cz + 4, 3))
                        return (int)Material.Furniture;
                    if (In(x, cx - 6, cx + 6) && In(z, iz1 - 4, iz1) && h <= 16)
                        return z == iz1 - 4 && h >= 10 && x % 2 == 0 ? (int)Material.Linen : (int)Material.Furniture;
                    return EMPTY;
                }

                if (In(x, ix0, ix0 + 18) && In(z, cz - 6, cz + 6))
                {
                    if (x <= ix0 + 1 && h <= 9)
                        return (int)Material.Furniture;
                    if (h <= 3)
                        return (int)Material.Furniture;
                    if (h == 4)
                        return x >= ix0 + 6 ? (int)Material.Fabric : (int)Material.Linen;
                }

                if (In(x, ix1 - 5, ix1) && In(z, cz - 5, cz + 4) && h <= 20)
                    return (int)Material.Furniture;
                return EMPTY;
            }

            private static int AutoPane(in TownPart t, int x, int z, int layer, int face, int s, int rel, int storey, out int window)
            {
                window = 0;
                if (face < 0 || t.B <= 0 || (t.D & F_NO_WINDOWS) != 0)
                    return NONE;
                if (face == 0 && s == 0 && (t.D & F_NO_GROUND_FRONT) != 0)
                    return NONE;
                if (face >= 2 && ((t.D & F_NO_SIDES) != 0 || (s == 0 && (t.D & F_NO_GROUND_SIDES) != 0)))
                    return NONE;
                if (face == 1 && (t.D & F_NO_BACK) != 0)
                    return NONE;

                int u = face <= 1 ? x - t.Min.x : z - t.Min.z;
                int length = face <= 1 ? t.Max.x - t.Min.x : t.Max.z - t.Min.z;
                if (length < 2 * PIER + 2 * t.B + 1)
                    return NONE;
                int count = math.max(1, (length - 2 * PIER) / math.max(1, t.C));
                int sill = storey / 4, head = storey - 6;
                for (int k = 0; k < count; k++)
                {
                    int c = length * (2 * k + 1) / (2 * count);
                    int w = Window(u, rel, layer, c - t.B, c + t.B + 1, sill, head, t.B >= 3 ? t.B : 0, (head - sill) * 2 / 3);
                    if (w != NONE)
                    {
                        window = k;
                        return w == (int)Material.Trim ? (int)Material.Stone : w;
                    }
                }

                return NONE;
            }

            /// <summary>An opening part at this wall voxel: what it puts there, or NONE.</summary>
            private int TownOpening(int x, int y, int z, int layer, int face)
            {
                for (int i = 0; i < Parts.Length; i++)
                {
                    TownPart o = Parts[i];
                    if (o.Kind != TP_OPENING || !Has(o, x, y, z))
                        continue;

                    bool alongX = face <= 1;
                    int u = alongX ? x - o.Min.x : z - o.Min.z;
                    int w = alongX ? o.Max.x - o.Min.x : o.Max.z - o.Min.z;
                    int v = y - o.Min.y, h = o.Max.y - o.Min.y;
                    if (o.A == OP_OPEN)
                        return EMPTY;
                    if (layer == 0)
                        return EMPTY;
                    switch (o.A)
                    {
                        case OP_WINDOW:
                            return Pane(u, v, w, h, o.B, o.C);
                        case OP_PLANKS:
                            // Plank doors, two leaves, a row of small panes along the top.
                            if (u == 0 || u == w - 1 || v == h - 1 || u == w / 2 || u == (w - 1) / 2)
                                return (int)Material.Frame;
                            if (v >= h - 6 && v < h - 2 && (u - 1) % 6 != 5)
                                return Pane((u - 1) % 6, v - (h - 6), 5, 4, 0, -1);
                            return u % 3 == 2 ? (int)Material.Panel : (int)Material.Wood;
                        case OP_ROLLER:
                            return u == 0 || u == w - 1 || v == h - 1 ? (int)Material.Panel : v % 2 == 0 ? (int)Material.Iron : (int)Material.Slate;
                        default:
                        {
                            // A door: a frame, one or two leaves, a fanlight over it.
                            if (u == 0 || u == w - 1 || v == h - 1)
                                return (int)Material.Panel;
                            if (o.C > 0 && v >= h - 1 - o.C)
                                return v == h - 2 - o.C ? (int)Material.Panel : (int)Material.Glass;
                            if (o.B == 2 && (u == w / 2 || u == (w - 1) / 2))
                                return (int)Material.Panel;
                            return (int)Material.Door;
                        }
                    }
                }

                return NONE;
            }

            private int TownSolid(in TownPart t, int3 p)
            {
                int x = p.x, y = p.y, z = p.z;
                int m = t.Mat;
                switch (t.A)
                {
                    case SP_STRIPES:
                        m = ((x - t.Min.x) / 3) % 2 == 0 ? t.Mat : t.Mat2;
                        break;
                    case SP_RIM:
                    case SP_TUBE:
                        if (x != t.Min.x && x != t.Max.x - 1 && z != t.Min.z && z != t.Max.z - 1)
                            return t.A == SP_TUBE && y >= t.Max.y - 2 ? EMPTY : t.A == SP_TUBE ? EMPTY : NONE;
                        if (t.A == SP_TUBE && y >= t.Max.y - 3)
                            m = t.Mat2; // the chimney's cap band
                        break;
                    case SP_WEDGE:
                        // Rising toward +Z a voxel every B.
                        if (y >= t.Min.y + (z - t.Min.z) / math.max(1, t.B) * math.max(1, t.B) + t.B)
                            return NONE;
                        break;
                    case SP_SEATS:
                    {
                        // Steps B deep and B high toward +Z, only their skin: the tread, the riser, a row of seats.
                        int b = math.max(2, t.B);
                        int k = (z - t.Min.z) / b, along = (z - t.Min.z) % b;
                        int tread = t.Min.y + (k + 1) * b;
                        if (y >= tread || y < tread - 2 && along != 0)
                            return y == tread && along is 1 or 2 ? t.Mat2 : NONE;
                        if (y < tread - b)
                            return NONE;
                        break;
                    }
                    case SP_SAWTOOTH:
                    {
                        // Teeth B long along Z, each rising toward the front, its glazed face upright at the front.
                        int b = math.max(4, t.B);
                        int along = (z - t.Min.z) % b;
                        int rise = (b - 1 - along) / 2;
                        int crest = t.Min.y + rise;
                        if (along == 0)
                        {
                            if (y > crest)
                                return NONE;
                            bool frame = y == t.Min.y || y == crest || (x - t.Min.x) % 6 == 0;
                            return frame ? (int)Material.Panel : t.Mat2;
                        }

                        if (y != crest && y != crest - 1)
                            return NONE;
                        break;
                    }
                    case SP_BEAMS:
                        if ((x - t.Min.x) % math.max(2, t.B) >= 2)
                            return NONE;
                        break;
                    case SP_CHECK:
                        m = ((x + z) / 2 + y / 2) % 2 == 0 ? t.Mat : t.Mat2;
                        break;
                    case SP_FLOWERS:
                        m = (x * 7 + z * 3 + y) % 5 < 3 ? t.Mat : t.Mat2;
                        break;
                    case SP_GABLE:
                    {
                        // A gable roof, its ridge along X, a voxel up for every one in: slates two deep, the gable ends walled.
                        int halfZ = (t.Max.z - t.Min.z) / 2;
                        int inward = math.min(z - t.Min.z, t.Max.z - 1 - z);
                        int crest = t.Min.y + math.min(inward, halfZ);
                        if (y > crest)
                            return NONE;
                        if (y >= crest - 1)
                            break;
                        if (x <= t.Min.x + 1 || x >= t.Max.x - 2)
                        {
                            m = t.Mat2;
                            return t.Group == 1 ? Bear(m) : m;
                        }

                        return NONE;
                    }
                    case SP_SPIRE:
                    {
                        // A stepped spire: the ring a voxel in for every two up.
                        int inset = (y - t.Min.y) / 2;
                        int x0 = t.Min.x + inset, x1 = t.Max.x - 1 - inset, z0 = t.Min.z + inset, z1 = t.Max.z - 1 - inset;
                        if (x < x0 || x > x1 || z < z0 || z > z1)
                            return NONE;
                        if (x1 - x0 > 1 && z1 - z0 > 1 && x > x0 && x < x1 && z > z0 && z < z1)
                            return NONE;
                        break;
                    }
                    case SP_SLATS:
                        if ((y - t.Min.y) % 2 != 0)
                            return NONE;
                        break;
                    case SP_HEAP:
                    {
                        // A mound of what fell in: highest in the middle, lumpy, a mix of ash, charcoal, slates and boards.
                        float2 c = (float2)(t.Min.xz + t.Max.xz) * 0.5f;
                        float2 half = math.max((float2)(t.Max.xz - t.Min.xz) * 0.5f, 1f);
                        float r = math.length(((float2)new int2(x, z) + 0.5f - c) / half);
                        float lump = 0.55f + 0.45f * VoxelMath.Hash01(new int3(x / 2, 0, z / 2), Seed + 3101u);
                        if (y - t.Min.y >= (1f - r) * (t.Max.y - t.Min.y) * lump + 0.5f)
                            return NONE;
                        float pick = VoxelMath.Hash01(new int3(x, y, z), Seed + 3102u);
                        return pick < 0.4f ? (int)Material.Joint : pick < 0.62f ? (int)Material.Iron
                            : pick < 0.82f ? (int)Material.Slate : (int)Material.Wood;
                    }
                    case SP_HIP:
                    {
                        // A hipped roof: every course B voxels in from the one under it on all four sides, a ring of
                        // B + 1 wide (watertight at the corners); the top courses meet in a ridge.
                        int run = math.max(1, t.B);
                        int d = math.min(math.min(x - t.Min.x, t.Max.x - 1 - x), math.min(z - t.Min.z, t.Max.z - 1 - z));
                        int inset = (y - t.Min.y) * run;
                        if (d < inset || d > inset + run)
                            return NONE;
                        break;
                    }
                    case SP_GABLE_Z:
                    {
                        // A gable roof, its ridge along Z, a voxel up for every one in: as SP_GABLE turned.
                        int halfX = (t.Max.x - t.Min.x) / 2;
                        int inward = math.min(x - t.Min.x, t.Max.x - 1 - x);
                        int crest = t.Min.y + math.min(inward, halfX);
                        if (y > crest)
                            return NONE;
                        if (y >= crest - 1)
                            break;
                        if (z <= t.Min.z + 1 || z >= t.Max.z - 2)
                        {
                            m = t.Mat2;
                            return t.Group == 1 ? Bear(m) : m;
                        }

                        return NONE;
                    }
                }

                return t.Group == 1 ? Bear(m) : m;
            }

            /// <summary>A striped awning, a voxel down for every two out, a scalloped valance at its edge.</summary>
            private static int TownAwning(in TownPart t, int3 p)
            {
                int depth, d, u;
                switch (t.A)
                {
                    case 1: depth = t.Max.z - t.Min.z; d = p.z - t.Min.z; u = p.x - t.Min.x; break;
                    case 2: depth = t.Max.x - t.Min.x; d = t.Max.x - 1 - p.x; u = p.z - t.Min.z; break;
                    case 3: depth = t.Max.x - t.Min.x; d = p.x - t.Min.x; u = p.z - t.Min.z; break;
                    default: depth = t.Max.z - t.Min.z; d = t.Max.z - 1 - p.z; u = p.x - t.Min.x; break;
                }

                int top = t.Max.y - 1 - d / 2;
                int cloth = (u / 3) % 2 == 0 ? t.Mat : t.Mat2;
                if (p.y == top)
                    return cloth;
                if (d == depth - 1 && p.y < top && p.y >= top - 3 + (u % 4 < 2 ? 0 : 1))
                    return cloth;
                return NONE;
            }

            /// <summary>A board in a stone frame, its text in pixel letters on the front face, centred.</summary>
            private int TownSign(in TownPart t, int3 p)
            {
                int x = p.x, y = p.y, z = p.z;
                if (x == t.Min.x || x == t.Max.x - 1 || y == t.Min.y || y == t.Max.y - 1)
                    return (int)Material.Stone;
                if (z != t.Min.z)
                    return t.Mat;

                int len = t.B;
                int width = len * 4 - 1;
                int x0 = t.Min.x + (t.Max.x - t.Min.x - width) / 2;
                int rowTop = t.Min.y + (t.Max.y - t.Min.y - 5) / 2 + 4;
                int u = x - x0, row = rowTop - y;
                if (u < 0 || u >= width || row < 0 || row >= 5 || u % 4 == 3)
                    return t.Mat;
                int glyph = Glyph(Text[t.A + u / 4]);
                int col = u % 4;
                return (glyph >> ((4 - row) * 3 + (2 - col)) & 1) != 0 ? t.Mat2 : t.Mat;
            }

            /// <summary>An iron railing on the chosen sides of the box: posts every 6 voxels, a top rail and a middle one.</summary>
            private static int TownRail(in TownPart t, int3 p)
            {
                int x = p.x, y = p.y, z = p.z;
                bool front = (t.A & 1) != 0 && z == t.Min.z, back = (t.A & 2) != 0 && z == t.Max.z - 1;
                bool left = (t.A & 4) != 0 && x == t.Min.x, right = (t.A & 8) != 0 && x == t.Max.x - 1;
                if (!front && !back && !left && !right)
                    return NONE;
                int u = front || back ? x - t.Min.x : z - t.Min.z;
                bool post = u % 6 == 0 || (front || back ? x == t.Max.x - 1 : z == t.Max.z - 1);
                bool rail = y == t.Max.y - 1 || y == t.Min.y + (t.Max.y - t.Min.y) / 2;
                return post || rail ? (int)Material.Iron : NONE;
            }

            /// <summary>A 3 × 5 pixel letter: 3 bits a row, the top row the highest, the left pixel the highest bit of a row.</summary>
            private static int Glyph(byte c) => c switch
            {
                (byte)'A' => 0b010_101_111_101_101,
                (byte)'B' => 0b110_101_110_101_110,
                (byte)'C' => 0b011_100_100_100_011,
                (byte)'D' => 0b110_101_101_101_110,
                (byte)'E' => 0b111_100_110_100_111,
                (byte)'F' => 0b111_100_110_100_100,
                (byte)'G' => 0b011_100_101_101_011,
                (byte)'H' => 0b101_101_111_101_101,
                (byte)'I' => 0b111_010_010_010_111,
                (byte)'K' => 0b101_110_100_110_101,
                (byte)'L' => 0b100_100_100_100_111,
                (byte)'M' => 0b101_111_111_101_101,
                (byte)'N' => 0b110_101_101_101_101,
                (byte)'O' => 0b010_101_101_101_010,
                (byte)'P' => 0b110_101_110_100_100,
                (byte)'R' => 0b110_101_110_101_101,
                (byte)'S' => 0b011_100_010_001_110,
                (byte)'T' => 0b111_010_010_010_010,
                (byte)'U' => 0b101_101_101_101_111,
                (byte)'V' => 0b101_101_101_101_010,
                (byte)'W' => 0b101_101_111_111_101,
                (byte)'X' => 0b101_101_010_101_101,
                (byte)'Y' => 0b101_101_010_010_010,
                (byte)'Z' => 0b111_001_010_100_111,
                _ => 0
            };
        }
    }
}
