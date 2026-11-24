using Game.Voxels;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Private houses, each on its own plot facing its street (Oak Street on the north edge of town, Elm Street on the
    /// south): a picket fence or a hedge along the front with a gate and a flagstone path to the door, beds under the
    /// front windows, a lawn; a concrete driveway from a dropped kerb to a garage at the back (or to the house's side,
    /// with a shed in the back corner); wooden fences down the sides and across the back; wheelie bins and a mailbox
    /// at the kerb; a washing line and a vegetable bed out back; a tree or two; on some a car, a kennel. One house has
    /// burnt: its fences broken, a dead tree, rubble, a van wreck in the drive.
    /// </summary>
    public static partial class TestTownBuilder
    {
        /// <summary>A plot: its stretch of frontage (world X, set by the row's layout), the house on it ("A|B": options) and what it has.</summary>
        private readonly struct PlotDef
        {
            public readonly float X0, X1;
            public readonly string House;
            public readonly bool Garage, Car, Hedge, Burnt, Kennel;

            public PlotDef(string house, bool garage, bool car, bool hedge = false, bool burnt = false, bool kennel = false,
                float x0 = 0f, float x1 = 0f)
            {
                X0 = x0;
                X1 = x1;
                House = house;
                Garage = garage;
                Car = car;
                Hedge = hedge;
                Burnt = burnt;
                Kennel = kennel;
            }

            public PlotDef With(string house, float x0, float x1) => new(house, Garage, Car, Hedge, Burnt, Kennel, x0, x1);
        }

        /// <summary>A plot is its house's width and this much more (a side yard, the driveway); never narrower than PLOT_MIN.</summary>
        private const float PLOT_SPARE = 5.4f;
        private const float PLOT_MIN = 13.5f;

        /// <summary>The plots of the row being laid: from the front line to the map's edge.</summary>
        private static float s_plotDepth = 25f;

        /// <summary>The deepest a house may be on a plot: 4 m of front garden before it, ~10 m of back yard (garage, washing line).</summary>
        private static float HouseDepth => s_plotDepth - 9.8f;

        private static void PlacePlots()
        {
            float north = Streets[OAK].A.y + Streets[OAK].Edge, south = Streets[ELM].A.y - Streets[ELM].Edge;
            float apronOak = KERB + Streets[OAK].Side, apronElm = KERB + Streets[ELM].Side;
            float birchWest = Streets[BIRCH].A.x - Streets[BIRCH].Edge, birchEast = Streets[BIRCH].A.x + Streets[BIRCH].Edge;

            s_plotDepth = HALF_MAP - north - 0.3f;
            Row(new[] { new PlotDef("Brick House|House 04", true, true, kennel: true), new PlotDef("Cottage|House 03", false, false, hedge: true),
                    new PlotDef("Victorian2", true, true) },
                -HALF_MAP, MillWest, north, true, apronOak);
            Row(new[] { new PlotDef("House 04", true, false), new PlotDef("Victorian2", true, true, kennel: true) },
                MillEast, birchWest, north, true, apronOak);
            Row(new[] { new PlotDef("PA House 02|Villa", false, true, hedge: true), new PlotDef("Cottage|House 03", true, false) },
                birchEast, HALF_MAP, north, true, apronOak);

            s_plotDepth = south + HALF_MAP - 0.3f;
            Row(new[] { new PlotDef("Villa", true, true), new PlotDef("Brick House|House 04", false, false, kennel: true) },
                -HALF_MAP, MillWest, south, false, apronElm);
            Row(new[] { new PlotDef("Burnt House|House 01", false, true, burnt: true), new PlotDef("Cottage|House 03", true, true, hedge: true),
                    new PlotDef("PA House 02|House 01", false, false, kennel: true), new PlotDef("Victorian3", true, true) },
                MillEast, HALF_MAP, south, false, apronElm);
        }
        /// <summary>
        /// A row of plots along a street between <paramref name="x0"/> and <paramref name="x1"/>: each house the first of its
        /// options that exists and is no deeper than HouseDepth, a larger one giving way to its next option while the row
        /// is too short; each plot as wide as its house needs, the spare frontage shared out. North of its street a plot's
        /// local frame is the world's; south of it, turned half round (its frontage then runs from east to west). Each plot
        /// fences its own left side and the back; the row's last plot its right side as well.
        /// </summary>
        private static void Row(PlotDef[] plots, float x0, float x1, float front, bool north, float apron)
        {
            int n = plots.Length;
            var options = new System.Collections.Generic.List<string>[n];
            var pick = new int[n];
            for (int i = 0; i < n; i++)
            {
                options[i] = new System.Collections.Generic.List<string>();
                foreach (string o in plots[i].House.Split('|'))
                    if ((o.StartsWith("Victorian") || Blueprint(o) >= 0) && BuildingSize(o).y <= HouseDepth)
                        options[i].Add(o);
                if (options[i].Count == 0)
                    options[i].Add(plots[i].House.Split('|')[^1]);
            }

            float Need(int i) => Mathf.Max(PLOT_MIN, BuildingSize(options[i][pick[i]]).x + PLOT_SPARE);
            float total = x1 - x0;
            while (true)
            {
                float sum = 0f;
                for (int i = 0; i < n; i++)
                    sum += Need(i);
                if (sum <= total)
                    break;
                int widest = -1;
                for (int i = 0; i < n; i++)
                    if (pick[i] < options[i].Count - 1 && (widest < 0 || Need(i) > Need(widest)))
                        widest = i;
                if (widest < 0)
                {
                    s_report.Add($"  plots at x {x0:F0}..{x1:F0}: the houses need {sum:F1} m, the row has {total:F1}");
                    break;
                }

                pick[widest]++;
            }

            float needs = 0f;
            for (int i = 0; i < n; i++)
                needs += Need(i);
            float x = x0;
            for (int i = 0; i < n; i++)
            {
                float w = Need(i) * total / needs;
                PlotDef p = plots[i].With(options[i][pick[i]], x, i == n - 1 ? x1 : x + w);
                x += w;
                bool last = north ? i == n - 1 : i == 0;
                PlotAt(p, front, north, apron, last);
            }
        }

        private static void PlotAt(PlotDef p, float front, bool north, float apron, bool drawRight)
        {
            s_plotX0 = p.X0;
            s_plotX1 = p.X1;
            s_plotFront = front;
            s_plotNorth = north;
            float w = p.X1 - p.X0, d = s_plotDepth;
            float baseYaw = north ? 0f : 180f;
            Vector3 W(float u, float v) => north ? new Vector3(p.X0 + u, 0f, front + v) : new Vector3(p.X1 - u, 0f, front - v);
            void Rect(int kind, float u0, float v0, float u1, float v1)
            {
                Vector3 a = W(u0, v0), b = W(u1, v1);
                Paved(kind, a.x, a.z, b.x, b.z);
            }

            void Clear(float u0, float v0, float u1, float v1)
            {
                Vector3 a = W(u0, v0), b = W(u1, v1);
                KeepClear(a.x, a.z, b.x, b.z);
            }

            // The house, centred in what the driveway leaves, its front 4 m back from the fence.
            string house = p.House;
            Vector2 hs = BuildingSize(house);
            float hu0 = 0.8f + Mathf.Max(0f, (w - 4.5f - 0.8f - hs.x) * 0.5f), hv0 = 4f;
            float hc = hu0 + hs.x * 0.5f, hBack = hv0 + hs.y;
            Building(house, W(hc, hv0 + hs.y * 0.5f), baseYaw);

            // The driveway: from the road through the dropped kerb to the garage at the back, or to beside the house.
            float du0 = w - 3.5f, du1 = w - 0.5f;
            float dEnd = p.Garage ? d - 6.3f : hBack;
            Rect(VoxelTerrain.PAVED_DRIVEWAY, du0, -apron, du1, dEnd);
            Clear(du0 - 0.2f, -apron, du1 + 0.2f, 0f);
            if (p.Garage)
                Prop(TownPropKind.Garage, W(w - 2f, d - 3.3f), baseYaw);
            else if (!p.Burnt)
                Prop(TownPropKind.Shed, W(2.4f, d - 1.6f), baseYaw);
            if (p.Car)
                Prop(p.Burnt ? TownPropKind.VanWreck : (p.X0 > 0f ? TownPropKind.SuvWreck : TownPropKind.CarWreck), W(w - 2f, hv0 + 3f), baseYaw);

            // The path from the gate to the door, the beds either side of it under the windows, then the lawn over the rest.
            Rect(VoxelTerrain.PAVED_PATH, hc - 0.6f, 0f, hc + 0.6f, hv0);
            if (!p.Burnt)
            {
                Rect(VoxelTerrain.PAVED_BED, hu0 + 0.2f, hv0 - 1f, hc - 1f, hv0 - 0.2f);
                Rect(VoxelTerrain.PAVED_BED, hc + 1f, hv0 - 1f, hu0 + hs.x - 0.2f, hv0 - 0.2f);
                Rect(VoxelTerrain.PAVED_BED, 5.6f, hBack + 0.8f, 9.4f, hBack + 2.6f);
            }

            Rect(p.Burnt ? VoxelTerrain.PAVED_GRAVEL : VoxelTerrain.PAVED_LAWN, 0f, 0f, w, d);

            // The front: a picket fence (or a hedge) either side of the gate, open over the driveway.
            Prop(TownPropKind.Gate, W(hc, 0.85f), baseYaw, 1.6f);
            Clear(hc - 1f, -apron, hc + 1f, 0f);
            TownPropKind frontKind = p.Burnt ? TownPropKind.FenceWoodBroken : p.Hedge ? TownPropKind.Hedge : TownPropKind.FencePicket;
            Along(frontKind, 0.1f, hc - 0.8f, 0.2f, baseYaw);
            Along(frontKind, hc + 0.8f, du0 - 0.2f, 0.2f, baseYaw);

            // The sides and the back: low picket in front of the house, a tall board fence behind it.
            Across(TownPropKind.FencePicket, 0.15f, 0.4f, hv0, baseYaw);
            Across(p.Burnt ? TownPropKind.FenceWoodBroken : TownPropKind.FenceWood, 0.15f, hv0, d - 0.3f, baseYaw);
            if (drawRight)
                Across(p.Burnt ? TownPropKind.FenceWoodBroken : TownPropKind.FenceWood, w - 0.15f, 0.4f, d - 0.3f, baseYaw);
            Along(p.Burnt ? TownPropKind.FenceWoodBroken : TownPropKind.FenceWood, 0.3f, w - 0.3f, d - 0.15f, baseYaw);

            // At the kerb: the bins out by the driveway and the mailbox by the gate.
            if (!p.Burnt)
            {
                Prop(TownPropKind.WheelieBin, W(du0 - 0.7f, -0.6f), baseYaw, pavement: true);
                Prop(TownPropKind.WheelieBin, W(du0 - 1.4f, -0.6f), baseYaw, pavement: true);
                Clear(du0 - 1.8f, -1f, du0 - 0.3f, 0f);
            }

            Prop(TownPropKind.LetterBox, W(hc - 1.4f, -0.4f), baseYaw, pavement: true);
            Clear(hc - 1.7f, -0.8f, hc - 1.1f, 0f);

            // The yard: a tree in front, a washing line and a tree out back, a kennel by the house.
            if (p.Burnt)
            {
                Prop(TownPropKind.DeadTree, W(2.3f, 1.6f), baseYaw);
                Prop(TownPropKind.Rubble, W(hu0 + 2f, hBack + 2.6f), baseYaw);
                Prop(TownPropKind.TrashBags, W(hu0 + 6f, hBack + 1.2f), baseYaw);
                Prop(TownPropKind.DeadTree, W(w - 6f, d - 2.6f), baseYaw);
                return;
            }

            Tree(W(1.8f, 1.9f), height: 60 + Mathf.Abs((int)(p.X0 * 7f)) % 20);
            Prop(TownPropKind.WashingLine, W(3.1f, d - 3.6f), baseYaw);
            if (w - 6f > 10f || !p.Garage)
                Tree(W(p.Garage ? w - 6.2f : w - 2.4f, d - 2.2f), pine: p.X0 < 0f);
            // A kennel by the back door, if the house leaves room before the washing line.
            if (p.Kennel && d - 4.1f - (hBack + 0.7f) > 1.1f)
                Prop(TownPropKind.Kennel, W(hu0 + 0.6f, hBack + 1.2f), baseYaw + 180f);
        }

        /// <summary>A fence (or hedge) run along a plot's frontage direction (local u) at depth <paramref name="v"/>.</summary>
        private static void AlongRun(TownPropKind kind, Vector3 a, Vector3 b, float yaw)
        {
            float length = (b - a).magnitude;
            if (length < 0.8f)
                return;
            Prop(kind, (a + b) * 0.5f, yaw, length);
        }

        /// <summary>The plot being laid (PlotAt sets it): Along and Across work in its local frame.</summary>
        private static float s_plotX0, s_plotX1, s_plotFront;
        private static bool s_plotNorth;

        private static void Along(TownPropKind kind, float u0, float u1, float v, float baseYaw)
        {
            // Runs along local u: yaw as the plot; split long ones into 6 m panels (each its own body).
            int panels = Mathf.Max(1, Mathf.CeilToInt((u1 - u0) / 6f));
            float step = (u1 - u0) / panels;
            for (int i = 0; i < panels; i++)
                AlongRun(kind, Local(u0 + i * step, v), Local(u0 + (i + 1) * step, v), baseYaw);
        }

        private static void Across(TownPropKind kind, float u, float v0, float v1, float baseYaw)
        {
            int panels = Mathf.Max(1, Mathf.CeilToInt((v1 - v0) / 6f));
            float step = (v1 - v0) / panels;
            for (int i = 0; i < panels; i++)
                AlongRun(kind, Local(u, v0 + i * step), Local(u, v0 + (i + 1) * step), baseYaw + 90f);
        }

        private static Vector3 Local(float u, float v) =>
            s_plotNorth ? new Vector3(s_plotX0 + u, 0f, s_plotFront + v) : new Vector3(s_plotX1 - u, 0f, s_plotFront - v);
    }
}
