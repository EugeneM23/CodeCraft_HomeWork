using System.Globalization;
using System.IO;
using System.Text;
using Game.Voxels;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The town's plan as a picture (Docs/Game/TestTown/town-plan.svg), drawn from what the build laid down: the
    /// streets with their pavements, every paved and planted area, the buildings, the props (fences as lines, lamps as
    /// yellow dots, cars, trees). North is up, 8 px a metre.
    /// </summary>
    public static partial class TestTownBuilder
    {
        private const float PX = 8f;
        private const int LEGEND = 230;

        private static string F(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        private static float Sx(float x) => (x + HALF_MAP) * PX;
        private static float Sy(float z) => (HALF_MAP - z) * PX;

        private static void SvgRect(StringBuilder sb, float x0, float z0, float x1, float z1, string fill, string extra = "")
        {
            float ax = Sx(Mathf.Min(x0, x1)), ay = Sy(Mathf.Max(z0, z1));
            sb.Append($"<rect x=\"{F(ax)}\" y=\"{F(ay)}\" width=\"{F(Mathf.Abs(x1 - x0) * PX)}\" height=\"{F(Mathf.Abs(z1 - z0) * PX)}\" fill=\"{fill}\" {extra}/>\n");
        }

        private static string PavedColour(int kind) => kind switch
        {
            VoxelTerrain.PAVED_DRIVEWAY => "#b9b4a8",
            VoxelTerrain.PAVED_PATH => "#cfc7ab",
            VoxelTerrain.PAVED_LOT => "#4b4b4b",
            VoxelTerrain.PAVED_LAWN => "#76804a",
            VoxelTerrain.PAVED_BED => "#5c4430",
            VoxelTerrain.PAVED_GRAVEL => "#9a9890",
            _ => "#888"
        };

        private static string PropColour(string kind) => kind switch
        {
            "StreetLamp" or "ParkLamp" => "#f2c14e",
            "CarWreck" or "SuvWreck" or "VanWreck" => "#a03c30",
            "Building" => "#7b4434",
            "Tree" or "DeadTree" or "Bush" or "Hedge" => "#3f5a2a",
            "Garage" or "Shed" or "Kennel" => "#6a5a48",
            "PowerSpan" or "PowerPole" or "PowerPoleBroken" => "#2b2b2b",
            "ConcreteBarrier" or "Sandbags" or "RoadBarrier" or "Barricade" or "Cone" => "#d0622a",
            _ when kind.StartsWith("Fence") || kind == "Gate" => "#4a3626",
            _ => "#5f6b78"
        };

        private static void WritePlan()
        {
            int size = (int)(MAP * PX);
            var sb = new StringBuilder();
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{size + LEGEND}\" height=\"{size}\" viewBox=\"0 0 {size + LEGEND} {size}\" font-family=\"sans-serif\">\n");
            sb.Append($"<rect width=\"{size + LEGEND}\" height=\"{size}\" fill=\"#22252a\"/>\n");
            SvgRect(sb, -HALF_MAP, -HALF_MAP, HALF_MAP, HALF_MAP, "#5e5d45");

            // Streets: pavement, carriageway, centre line.
            foreach (Street s in Streets)
            {
                float e = s.Edge, h = s.Half;
                if (s.AlongX)
                {
                    SvgRect(sb, s.A.x, s.A.y - e, s.B.x, s.A.y + e, "#a29e95");
                    SvgRect(sb, s.A.x, s.A.y - h, s.B.x, s.A.y + h, "#3a3a3c");
                }
                else
                {
                    SvgRect(sb, s.A.x - e, s.A.y, s.A.x + e, s.B.y, "#a29e95");
                    SvgRect(sb, s.A.x - h, s.A.y, s.A.x + h, s.B.y, "#3a3a3c");
                }
            }

            foreach (Street s in Streets)
            {
                string colour = s.Rank >= 3 ? "#d6b545" : "#e8e4da";
                sb.Append($"<line x1=\"{F(Sx(s.A.x))}\" y1=\"{F(Sy(s.A.y))}\" x2=\"{F(Sx(s.B.x))}\" y2=\"{F(Sy(s.B.y))}\" stroke=\"{colour}\" stroke-width=\"1\" stroke-dasharray=\"{(s.Rank >= 3 ? "0" : "6 6")}\"/>\n");
                Vector2 mid = s.AlongX ? new Vector2(s.A.x + 6f, s.A.y) : new Vector2(s.A.x, s.B.y - 6f);
                string rotate = s.AlongX ? "" : $" transform=\"rotate(-90 {F(Sx(mid.x))} {F(Sy(mid.y))})\"";
                sb.Append($"<text x=\"{F(Sx(mid.x))}\" y=\"{F(Sy(mid.y) + 4f)}\" font-size=\"12\" fill=\"#f0ede4\"{rotate}>{s.Name}</text>\n");
            }

            // Paved and planted areas, the first laid on top (it wins on the ground too).
            for (int i = s_paved.Count - 1; i >= 0; i--)
            {
                Vector4 r = s_paved[i];
                SvgRect(sb, r.x, r.y, r.z, r.w, PavedColour(s_pavedKinds[i]));
            }

            // Buildings and props.
            foreach ((string name, Rect rect, string kind) in s_footprints)
            {
                if (kind is "StreetLamp" or "ParkLamp" or "Tree")
                    continue;
                if (kind == "PowerSpan")
                {
                    // The wires, from its pole to the next, and the pole itself.
                    sb.Append($"<line x1=\"{F(Sx(rect.xMin))}\" y1=\"{F(Sy(rect.center.y))}\" x2=\"{F(Sx(rect.xMax))}\" y2=\"{F(Sy(rect.center.y))}\" stroke=\"#111\" stroke-width=\"1.5\"/>\n");
                    sb.Append($"<circle cx=\"{F(Sx(rect.xMin + 0.2f))}\" cy=\"{F(Sy(rect.center.y))}\" r=\"3\" fill=\"#2b2b2b\"/>\n");
                    continue;
                }

                string extra = kind == "Building" ? "stroke=\"#e0c9a6\" stroke-width=\"1\"" : "";
                SvgRect(sb, rect.xMin, rect.yMin, rect.xMax, rect.yMax, PropColour(kind), extra);
                if (kind == "Building")
                {
                    string label = name.Substring(0, name.LastIndexOf('_'));
                    sb.Append($"<text x=\"{F(Sx(rect.center.x))}\" y=\"{F(Sy(rect.center.y) + 4f)}\" font-size=\"10\" fill=\"#fff\" text-anchor=\"middle\">{label}</text>\n");
                }
            }

            foreach ((string _, Rect rect, string kind) in s_footprints)
                if (kind == "Tree")
                    sb.Append($"<circle cx=\"{F(Sx(rect.center.x))}\" cy=\"{F(Sy(rect.center.y))}\" r=\"12\" fill=\"#4d6b33\" fill-opacity=\"0.8\"/>\n");
            foreach (Vector2 l in s_lamps)
                sb.Append($"<circle cx=\"{F(Sx(l.x))}\" cy=\"{F(Sy(l.y))}\" r=\"4\" fill=\"#f2c14e\" stroke=\"#000\" stroke-width=\"0.8\"/>\n");

            // Legend.
            float lx = size + 14f, ly = 24f;
            sb.Append($"<text x=\"{F(lx)}\" y=\"{F(ly)}\" font-size=\"15\" fill=\"#fff\">Test town, {MAP:0} x {MAP:0} m</text>\n");
            ly += 22f;
            (string, string)[] keys =
            {
                ("#3a3a3c", "carriageway"), ("#a29e95", "pavement, kerb"), ("#b9b4a8", "driveway, forecourt"), ("#4b4b4b", "parking lot"),
                ("#cfc7ab", "path"), ("#76804a", "lawn"), ("#5c4430", "bed"), ("#9a9890", "gravel"), ("#7b4434", "building"),
                ("#4a3626", "fence, gate"), ("#3f5a2a", "hedge, bush"), ("#4d6b33", "tree"), ("#f2c14e", "street / park lamp"),
                ("#2b2b2b", "power line"), ("#a03c30", "wrecked car"), ("#d0622a", "barricade"), ("#6a5a48", "garage, shed"), ("#5f6b78", "other props")
            };
            foreach ((string colour, string text) in keys)
            {
                sb.Append($"<rect x=\"{F(lx)}\" y=\"{F(ly - 10f)}\" width=\"14\" height=\"12\" fill=\"{colour}\"/>\n");
                sb.Append($"<text x=\"{F(lx + 22f)}\" y=\"{F(ly)}\" font-size=\"12\" fill=\"#ddd\">{text}</text>\n");
                ly += 20f;
            }

            sb.Append("</svg>\n");
            Directory.CreateDirectory(Path.GetDirectoryName(PLAN_PATH)!);
            File.WriteAllText(PLAN_PATH, sb.ToString());
        }
    }
}
