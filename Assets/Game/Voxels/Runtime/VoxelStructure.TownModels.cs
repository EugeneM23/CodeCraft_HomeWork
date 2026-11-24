using System.Collections.Generic;
using System.IO;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// The PolygonApocalypse town blueprints (28-56) built from the pack's own meshes voxelised (the user: «наши
    /// воксельные дома иногда слишком далеко по дизайну от тех, что в паке»): Tools/Village/Bake PolygonApocalypse
    /// Models rasterises each prefab into our 0.1 m grid with our palette and its skeleton, and writes it to
    /// Resources/TownModels; here a blueprint becomes one model part over that grid. Same indices and names as the hand
    /// drawn ones it replaces (those stay as the fallback when a grid is missing).
    /// </summary>
    public sealed partial class VoxelStructure
    {
        private const string MODELS = "TownModels/";

        /// <summary>Each PolygonApocalypse blueprint and the pack prefab (SM_Bld_*) it is baked from.</summary>
        public static IEnumerable<(int blueprint, string pack)> ApocalypseModels
        {
            get
            {
                yield return (APOCALYPSE_FIRST, "House_01");
                yield return (APOCALYPSE_FIRST + 1, "House_03");
                yield return (APOCALYPSE_FIRST + 2, "House_Burnt_01");
                yield return (APOCALYPSE_FIRST + 3, "Shop_Small_01");
                for (int i = 0; i < ApocalypseNames.Length; i++)
                    yield return (APOCALYPSE_ALL_FIRST + i, ApocalypseNames[i]);
                for (int i = 0; i < ApocalypseExtras.Length; i++)
                    yield return (APOCALYPSE_EXTRA_FIRST + i, ApocalypseExtras[i].pack);
            }
        }

        /// <summary>The first of the pack's buildings first left out (the high-rise kit put together, the other trailers,
        /// the water tower and tank): blueprints 57 on, in <see cref="ApocalypseExtras"/> order.</summary>
        public const int APOCALYPSE_EXTRA_FIRST = 57;

        public static readonly (string pack, string name)[] ApocalypseExtras =
        {
            ("HighRise_Medium_01", "PA HighRise Medium 01"), ("HighRise_Medium_01_Ruin", "PA HighRise Medium Ruin 01"),
            ("HighRise_Large_01", "PA HighRise Large 01"), ("Trailer_02", "PA Trailer 02"),
            ("Trailer_Damaged_01", "PA Trailer Damaged 01"), ("Trailer_Damaged_02", "PA Trailer Damaged 02"),
            ("WaterTower_01", "PA Water Tower 01"), ("WaterTank_01", "PA Water Tank 01")
        };

        private static void UseApocalypseModels(List<Blueprint> list)
        {
            foreach ((int bp, string pack) in ApocalypseModels)
            {
                string name = bp < list.Count ? list[bp].Name : ApocalypseExtras[bp - APOCALYPSE_EXTRA_FIRST].name;
                if (LoadModel(pack, out int4 header, true) == null)
                {
                    // No grid baked: a plain block keeps the indices after it where they are.
                    if (bp >= list.Count)
                        list.Add(new Blueprint(name, 40, 40, 40).Block(2, 38, 2, 38, 1));
                    continue;
                }

                var b = new Blueprint(name, header.x, header.y, header.z) { Model = pack };
                b.Parts.Add(new TownPart
                {
                    Kind = TP_MODEL, C = header.w, Min = int3.zero, Max = new int3(header.x, header.y, header.z)
                });
                if (bp < list.Count)
                    list[bp] = b;
                else
                    list.Add(b);
            }
        }

        /// <summary>
        /// A baked grid: material + 1 per voxel (0 empty, bit 7 bearing), x fastest then y then z; its header is the
        /// grid's size and a storey's height in voxels. Only the header with <paramref name="headerOnly"/>.
        /// </summary>
        private static byte[] LoadModel(string pack, out int4 header, bool headerOnly = false)
        {
            header = default;
            var asset = Resources.Load<TextAsset>(MODELS + pack);
            if (asset == null)
                return null;
            byte[] data = asset.bytes;
            using var r = new BinaryReader(new MemoryStream(data));
            header = new int4(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
            if (headerOnly)
                return data;
            var grid = new byte[header.x * header.y * header.z];
            int at = 0;
            for (int i = 16; i + 1 < data.Length && at < grid.Length; i += 2)
            {
                int n = data[i];
                byte v = data[i + 1];
                for (int k = 0; k < n && at < grid.Length; k++)
                    grid[at++] = v;
            }

            return grid;
        }

        private partial struct BuildVoxelsJob
        {
            /// <summary>A voxel of a baked building: its palette material, bearing where the bake said so.</summary>
            private int TownModel(in TownPart t, int3 p)
            {
                int3 l = p - t.Min;
                int3 s = t.Max - t.Min;
                byte v = Text[t.A + l.x + s.x * (l.y + s.y * l.z)];
                if (v == 0)
                    return NONE;
                int m = (v & 0x7F) - 1;
                return (v & 0x80) != 0 ? Bear(m) : m;
            }
        }
    }
}
