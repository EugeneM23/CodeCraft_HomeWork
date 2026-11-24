using Game.Voxels;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The town's public places, at the PolygonApocalypse buildings' true scale (a pack storey is our 28-voxel storey):
    /// north of Main Street a row of shops with their yard and a rear car park off Oak Street, the park, the church, an
    /// office block with its rear car park and the police; south of it the motel behind its car park and a diner with
    /// its lot off Mill Road, the supermarket on its own big plot beside its car park, the gas station with a junk yard
    /// behind it. And what the apocalypse left: barricades at both ends of Main Street, cars across Mill Road's north
    /// end, wrecks pushed to the kerbs, rubbish. Every building is the first of its options that fits its plot
    /// ("PA ...|fallback"), so the houses team's blueprints drop in as they are merged.
    /// </summary>
    public static partial class TestTownBuilder
    {
        private static float MAIN_EDGE => Streets[MAIN].Edge;
        private static float SHOP_FRONT => MAIN_EDGE + 0.3f;

        /// <summary>The blocks between Main Street and Oak / Elm Street end here (their back property lines).</summary>
        private static float NorthBack => Streets[OAK].A.y - Streets[OAK].Edge;
        private static float SouthBack => Streets[ELM].A.y + Streets[ELM].Edge;

        private static float MillWest => Streets[MILL].A.x - Streets[MILL].Edge;
        private static float MillEast => Streets[MILL].A.x + Streets[MILL].Edge;
        private static float StationWest => Streets[STATION].A.x - Streets[STATION].Edge;
        private static float StationEast => Streets[STATION].A.x + Streets[STATION].Edge;

        /// <summary>A shop row's parking lot: a row of bays and its aisle.</summary>
        private const float LOT_WIDTH = 7.6f;

        /// <summary>The deepest a shop on Main Street may be: the rest of the block behind it is its yard and car park.</summary>
        private const float SHOP_DEPTH = 15f;

        private static void PlaceCommerce()
        {
            float back = NorthBack - 0.2f;

            // North of Main Street, west of Mill Road: the shops, their yard behind (bins, pallets) and a car park off Oak Street.
            ShopRow(new[] { "PA Corner Shop 01|General Store", "PA Shop Medium 01|Pizza", "PA Brick Shop 02|Chicken Shop", "General Store" },
                -HALF_MAP + 0.5f, MillWest - 0.4f, true);
            float yardZ = SHOP_FRONT + SHOP_DEPTH + 0.3f;
            Paved(VoxelTerrain.PAVED_LOT, -48f, yardZ, MillWest - 0.3f, back);
            CutZ(-38f, -32f, OAK, -1);
            Prop(TownPropKind.SuvWreck, new Vector3(-44f, 0f, yardZ + 2.6f), 0f);
            Prop(TownPropKind.CarWreck, new Vector3(-28.5f, 0f, yardZ + 2.6f), 180f);
            Paved(VoxelTerrain.PAVED_DRIVEWAY, -HALF_MAP + 0.3f, yardZ, -48.5f, back);
            Prop(TownPropKind.Dumpster, new Vector3(-66f, 0f, yardZ + 2f), 0f);
            Prop(TownPropKind.Dumpster, new Vector3(-62.5f, 0f, yardZ + 2f), 0f);
            Prop(TownPropKind.TrashBags, new Vector3(-59f, 0f, yardZ + 1.4f), 0f);
            Prop(TownPropKind.Pallet, new Vector3(-55.5f, 0f, yardZ + 2f), 0f);
            Prop(TownPropKind.Crate, new Vector3(-53.4f, 0f, yardZ + 1.2f), 0f);
            Prop(TownPropKind.Crate, new Vector3(-52.5f, 0f, yardZ + 1.2f), 0f);
            Prop(TownPropKind.WheelieBin, new Vector3(-50.6f, 0f, yardZ + 1f), 0f);
            Prop(TownPropKind.WheelieBin, new Vector3(-49.9f, 0f, yardZ + 1f), 0f);
            BackFence(-HALF_MAP + 0.3f, -48.6f, back + 0.05f, 0f);

            // North of Main Street, east of the park: the church on its lawn, an office block with its car park behind,
            // the police.
            string churchName = Fit("PA Church 01|Church", 13f, back - SHOP_FRONT);
            Vector2 church = BuildingSize(churchName);
            float churchFront = Mathf.Min(SHOP_FRONT + 1f, back - church.y);
            Building(churchName, new Vector3(23.5f + church.x * 0.5f, 0f, churchFront + church.y * 0.5f), 0f);
            Paved(VoxelTerrain.PAVED_PATH, 23.5f + church.x * 0.5f - 0.7f, MAIN_EDGE, 23.5f + church.x * 0.5f + 0.7f, churchFront);
            Paved(VoxelTerrain.PAVED_LAWN, 23f, MAIN_EDGE, 36.6f, back);
            if (back - (churchFront + church.y) > 4.6f)
            {
                Prop(TownPropKind.DeadTree, new Vector3(33.5f, 0f, back - 2.4f), 0f);
                Prop(TownPropKind.Bush, new Vector3(25f, 0f, back - 1.2f), 0f);
            }

            // Not the PA Office Block on Main Street: its load solve drops most of it after a few hits (houses team).
            string office = Fit("PA Office Small 01|Offices", 25.6f, back - SHOP_FRONT - 4f);
            Vector2 os = BuildingSize(office);
            Building(office, new Vector3(37f + os.x * 0.5f, 0f, SHOP_FRONT + os.y * 0.5f), 0f);
            Paved(VoxelTerrain.PAVED_DRIVEWAY, 37f, MAIN_EDGE, 37f + os.x, SHOP_FRONT);
            // Its car park behind, off Oak Street, where the office leaves room for a row of bays.
            if (back - (SHOP_FRONT + os.y + 0.5f) >= 5f)
            {
                Paved(VoxelTerrain.PAVED_LOT, 37f, SHOP_FRONT + os.y + 0.5f, 62.6f, back);
                CutZ(47f, 52f, OAK, -1);
                Prop(TownPropKind.SuvWreck, new Vector3(41f, 0f, back - 2.6f), 180f);
            }
            else
                Paved(VoxelTerrain.PAVED_LAWN, 37f, SHOP_FRONT + os.y + 0.3f, 62.6f, back);
            Building("Police Station", new Vector3(66.2f, 0f, SHOP_FRONT + 3f), 0f);
            Paved(VoxelTerrain.PAVED_LOT, 63f, SHOP_FRONT + 6.5f, HALF_MAP - 0.3f, back);
            CutZ(64f, 69f, OAK, -1);

            // South of Main Street, west of Mill Road: the motel behind its car park, the diner on the corner with a
            // lot behind it off Mill Road.
            float southBack = SouthBack + 0.2f;
            string motel = Fit("PA Motel 01|Diner", 28f, southBack * -1f - SHOP_FRONT - 8f);
            Vector2 ms = BuildingSize(motel);
            Building(motel, new Vector3(-HALF_MAP + 0.5f + ms.x * 0.5f, 0f, southBack + 0.4f + ms.y * 0.5f), 180f);
            Paved(VoxelTerrain.PAVED_LOT, -HALF_MAP + 0.5f, southBack + 0.4f + ms.y + 0.5f, -HALF_MAP + 0.5f + Mathf.Max(ms.x, 20f), -MAIN_EDGE);
            CutZ(-60f, -54f, MAIN, -1);
            Prop(TownPropKind.CarWreck, new Vector3(-63f, 0f, -12f), 0f);
            Prop(TownPropKind.VanWreck, new Vector3(-50f, 0f, -12f), 180f);
            Prop(TownPropKind.Billboard, new Vector3(-41.2f, 0f, -12f), 90f);

            float dinerX0 = -40f;
            string diner = Fit("PA Diner 01|Diner", MillWest - 0.4f - dinerX0, SHOP_DEPTH);
            Vector2 ds = BuildingSize(diner);
            Shop(diner, dinerX0, false);
            Paved(VoxelTerrain.PAVED_LOT, dinerX0, southBack, MillWest - 0.3f, -SHOP_FRONT - ds.y - 0.5f);
            CutX(southBack + 6f, southBack + 11f, MILL, -1);
            Prop(TownPropKind.Dumpster, new Vector3(dinerX0 + 1.6f, 0f, southBack + 2f), 90f);
            Prop(TownPropKind.TrashBags, new Vector3(dinerX0 + 1.2f, 0f, southBack + 4.6f), 0f);
            BackFence(-HALF_MAP + 0.3f, MillWest - 0.4f, southBack - 0.05f, 180f);

            // Between Mill Road and Station Road: the supermarket on its own plot at the back, its car park beside and before it.
            string market = Fit("PA Supermarket 01|Super Market", StationWest - MillEast - 12f, southBack * -1f - MAIN_EDGE - 1f);
            Vector2 mk = BuildingSize(market);
            float mx1 = StationWest - 0.3f, mx0 = mx1 - mk.x;
            Building(market, new Vector3((mx0 + mx1) * 0.5f, 0f, southBack + 0.4f + mk.y * 0.5f), 180f);
            Paved(VoxelTerrain.PAVED_LOT, MillEast + 0.3f, southBack, mx0 - 0.5f, -MAIN_EDGE);
            if (-MAIN_EDGE - (southBack + 0.4f + mk.y) > 5f)
                Paved(VoxelTerrain.PAVED_LOT, mx0 - 0.5f, southBack + mk.y + 0.8f, mx1, -MAIN_EDGE);
            CutZ(MillEast + 2f, MillEast + 8f, MAIN, -1);
            CutX(-26f, -20f, MILL, 1);
            for (int i = 0; i < 4; i++)
                Prop(i % 2 == 0 ? TownPropKind.CarWreck : TownPropKind.SuvWreck, new Vector3(mx0 - 3.1f, 0f, southBack + 9f + i * 5f), 90f);
            Prop(TownPropKind.TrashBags, new Vector3(mx0 - 1.6f, 0f, southBack + 1f), 0f);
            Prop(TownPropKind.Dumpster, new Vector3(mx0 - 2f, 0f, southBack + 3.6f), 90f);

            // The gas station on the corner of Main Street and Station Road, a fenced junk yard behind it.
            float forecourtBack = -21f;
            Paved(VoxelTerrain.PAVED_DRIVEWAY, StationEast + 0.2f, forecourtBack, HALF_MAP - 0.3f, -MAIN_EDGE);
            CutZ(47f, 53f, MAIN, -1);
            CutZ(57f, 62f, MAIN, -1);
            CutX(-17f, -12f, STATION, 1);
            Vector2 gs = BuildingSize("Gas Station");
            Building("Gas Station", new Vector3(HALF_MAP - 0.5f - gs.x * 0.5f, 0f, forecourtBack + 0.3f + gs.y * 0.5f), 180f);
            Prop(TownPropKind.GasPumps, new Vector3(51.5f, 0f, -10.5f), 0f);
            Prop(TownPropKind.GasPumps, new Vector3(51.5f, 0f, -16f), 0f);
            Prop(TownPropKind.CarWreck, new Vector3(51.5f, 0f, -13.25f), 90f);
            Prop(TownPropKind.Billboard, new Vector3(47.2f, 0f, forecourtBack + 1.2f), 180f);
            Prop(TownPropKind.TirePile, new Vector3(46.8f, 0f, -8.4f), 0f);

            float jy0 = southBack, jy1 = forecourtBack - 0.6f;
            Paved(VoxelTerrain.PAVED_GRAVEL, StationEast + 0.2f, jy0, HALF_MAP - 0.3f, jy1);
            for (float x = StationEast + 0.4f; x < HALF_MAP - 1f; x += 5f)
            {
                float length = Mathf.Min(5f, HALF_MAP - 0.5f - x);
                if (length > 0.8f)
                    Prop(s_seed % 3 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(x + length * 0.5f, 0f, jy1 - 0.3f), 0f, length);
            }

            Building("PA Trailer Damaged 01|PA Trailer 01|Auto Service", new Vector3(StationEast + 5.4f, 0f, jy0 + 5.5f), 90f);
            Prop(TownPropKind.VanWreck, new Vector3(58f, 0f, jy0 + 3f), 90f);
            Prop(TownPropKind.CarWreck, new Vector3(64.5f, 0f, jy0 + 3f), 270f);
            Prop(TownPropKind.TirePile, new Vector3(60f, 0f, jy1 - 2.4f), 0f);
            Prop(TownPropKind.TirePile, new Vector3(66f, 0f, jy1 - 2.6f), 90f);
            Prop(TownPropKind.Rubble, new Vector3(56f, 0f, jy1 - 3f), 0f);
            Prop(TownPropKind.Barrel, new Vector3(68.6f, 0f, jy0 + 6.5f), 0f);
            Prop(TownPropKind.Barrel, new Vector3(68.6f, 0f, jy0 + 7.3f), 0f);
        }

        /// <summary>
        /// Shops side by side along Main Street from <paramref name="x0"/>, a metre apart, each the first of its options
        /// that still fits before <paramref name="limit"/> (and is no deeper than SHOP_DEPTH); one that fits nowhere is
        /// left out. Returns where the row ends.
        /// </summary>
        private static float ShopRow(string[] slots, float x0, float limit, bool north)
        {
            float x = x0;
            foreach (string slot in slots)
            {
                string name = Fit(slot, limit - x, SHOP_DEPTH);
                Vector2 s = BuildingSize(name);
                if (x + s.x > limit + 0.01f || s.y > SHOP_DEPTH + 0.01f)
                {
                    s_report.Add($"  shop {slot}: no room left in its row");
                    continue;
                }

                Shop(name, x, north);
                x += s.x + 1f;
            }

            return x - 1f;
        }

        /// <summary>A shop on Main Street, its left end at <paramref name="left"/>, its front on the pavement (north side faces south).</summary>
        private static void Shop(string name, float left, bool north)
        {
            Vector2 s = BuildingSize(name);
            float z = north ? SHOP_FRONT + s.y * 0.5f : -SHOP_FRONT - s.y * 0.5f;
            Building(name, new Vector3(left + s.x * 0.5f, 0f, z), north ? 0f : 180f);
            Paved(VoxelTerrain.PAVED_DRIVEWAY, left, north ? MAIN_EDGE : -MAIN_EDGE, left + s.x, north ? SHOP_FRONT : -SHOP_FRONT);
        }

        /// <summary>
        /// A driveway mouth from an E-W street's carriageway through its kerb and pavement, between x0 and x1, on the
        /// street's <paramref name="side"/> (+1 north, -1 south): concrete flush with the road; nothing may stand in it.
        /// </summary>
        private static void CutZ(float x0, float x1, int street, int side)
        {
            Street s = Streets[street];
            float a = s.A.y + side * s.Half, b = s.A.y + side * s.Edge;
            Paved(VoxelTerrain.PAVED_DRIVEWAY, x0, a, x1, b);
            KeepClear(x0, a, x1, b);
        }

        /// <summary>The same through a N-S street's kerb and pavement between z0 and z1 (+1 east, -1 west).</summary>
        private static void CutX(float z0, float z1, int street, int side)
        {
            Street s = Streets[street];
            float a = s.A.x + side * s.Half, b = s.A.x + side * s.Edge;
            Paved(VoxelTerrain.PAVED_DRIVEWAY, a, z0, b, z1);
            KeepClear(a, z0, b, z1);
        }

        /// <summary>A chain-link fence along the back of a block (runs of 5 m, some torn).</summary>
        private static void BackFence(float x0, float x1, float z, float yaw)
        {
            for (float x = x0; x < x1 - 1f; x += 5f)
            {
                float length = Mathf.Min(5f, x1 - x);
                Prop(s_seed % 4 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(x + length * 0.5f, 0f, z), yaw, length);
            }
        }

        /// <summary>
        /// The park between Main Street and Oak Street, east of Mill Road: hedged round with gaps where its two paths come
        /// in, a gravel square with the fountain where they cross, park lamps along the paths, benches by them, trees,
        /// swings, picnic tables.
        /// </summary>
        private static void PlacePark()
        {
            float x0 = MillEast + 0.3f, x1 = 22f, z0 = MAIN_EDGE, z1 = NorthBack;
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            Paved(VoxelTerrain.PAVED_GRAVEL, cx - 4.5f, cz - 4.5f, cx + 4.5f, cz + 4.5f);
            Paved(VoxelTerrain.PAVED_PATH, x0, cz - 0.9f, x1, cz + 0.9f);
            Paved(VoxelTerrain.PAVED_PATH, cx - 0.9f, z0, cx + 0.9f, z1);
            Paved(VoxelTerrain.PAVED_LAWN, x0, z0, x1, z1);
            KeepClear(cx - 1.2f, MAIN_EDGE - 3.5f, cx + 1.2f, z0);
            KeepClear(cx - 1.2f, z1, cx + 1.2f, z1 + 3f);
            KeepClear(x0 - 3f, cz - 1.2f, x0, cz + 1.2f);

            Prop(TownPropKind.Fountain, new Vector3(cx, 0f, cz), 0f);

            HedgeRun(x0 + 0.2f, cx - 1.2f, z0 + 0.4f);
            HedgeRun(cx + 1.2f, x1 - 0.2f, z0 + 0.4f);
            HedgeRun(x0 + 0.2f, cx - 1.2f, z1 - 0.45f);
            HedgeRun(cx + 1.2f, x1 - 0.2f, z1 - 0.45f);
            HedgeRunZ(x0 + 0.4f, z0 + 0.8f, cz - 1.2f);
            HedgeRunZ(x0 + 0.4f, cz + 1.2f, z1 - 0.85f);
            HedgeRunZ(x1 - 0.4f, z0 + 0.8f, cz - 1.2f);
            HedgeRunZ(x1 - 0.4f, cz + 1.2f, z1 - 0.85f);

            // Park lamps along both paths every 7 m or so, alternating sides, and at two corners of the square.
            for (float x = x0 + 3f; x < x1 - 2f; x += 7f)
                if (Mathf.Abs(x - cx) > 5.5f)
                    ParkLamp(x, cz + ((int)(x / 7f) % 2 == 0 ? -1.4f : 1.4f));
            for (float z = z0 + 3f; z < z1 - 2f; z += 7f)
                if (Mathf.Abs(z - cz) > 5.5f)
                    ParkLamp(cx + ((int)(z / 7f) % 2 == 0 ? -1.4f : 1.4f), z);
            ParkLamp(cx - 4f, cz + 4f);
            ParkLamp(cx + 4f, cz - 4f);

            Prop(TownPropKind.Bench, new Vector3(cx - 10.5f, 0f, cz - 1.3f), 180f);
            Prop(TownPropKind.Bench, new Vector3(cx + 10.5f, 0f, cz + 1.3f), 0f);
            Prop(TownPropKind.Bench, new Vector3(cx, 0f, cz + 3.8f), 0f);
            Prop(TownPropKind.Bench, new Vector3(cx, 0f, cz - 3.8f), 180f);
            Prop(TownPropKind.TrashCan, new Vector3(cx + 1.6f, 0f, z0 + 1.6f), 0f);
            Prop(TownPropKind.TrashCan, new Vector3(cx - 1.6f, 0f, z1 - 1.6f), 0f);
            Prop(TownPropKind.PicnicTable, new Vector3(x0 + 5f, 0f, z0 + 3.5f), 0f);
            Prop(TownPropKind.PicnicTable, new Vector3(x0 + 9f, 0f, z0 + 3.5f), 0f);
            Prop(TownPropKind.Swing, new Vector3(x1 - 6f, 0f, z1 - 3f), 0f);

            Tree(new Vector3(x0 + 2.5f, 0f, z1 - 3f), true);
            Tree(new Vector3(x0 + 7f, 0f, z1 - 4f));
            Tree(new Vector3(x1 - 2.5f, 0f, z0 + 3f));
            Tree(new Vector3(x1 - 7.5f, 0f, z0 + 3.5f));
            Tree(new Vector3(x1 - 2.5f, 0f, cz + 5f));
            Tree(new Vector3(x0 + 2.5f, 0f, cz - 5f));
        }

        private static void ParkLamp(float x, float z)
        {
            Prop(TownPropKind.ParkLamp, new Vector3(x, 0f, z), 0f);
            s_lamps.Add(new Vector2(x, z));
        }

        private static void HedgeRun(float xa, float xb, float z)
        {
            for (float x = xa; x < xb - 0.8f; x += 8f)
            {
                float e = Mathf.Min(xb, x + 8f);
                if (e - x > 0.8f)
                    Prop(TownPropKind.Hedge, new Vector3((x + e) * 0.5f, 0f, z), 0f, e - x);
            }
        }

        private static void HedgeRunZ(float x, float za, float zb)
        {
            if (zb - za > 0.8f)
                Prop(TownPropKind.Hedge, new Vector3(x, 0f, (za + zb) * 0.5f), 90f, zb - za);
        }

        /// <summary>
        /// Barricades where the town was closed: concrete blocks and sandbags across the west end of Main Street behind
        /// the tank, a checkpoint with a boom at its east end, cars dragged across Mill Road's north end; wrecks pushed to
        /// the kerbs; rubbish bags.
        /// </summary>
        private static void PlaceApocalypse(Transform root)
        {
            float w = -HALF_MAP + 2.5f;
            Prop(TownPropKind.ConcreteBarrier, new Vector3(w, 0f, 1f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(w + 0.6f, 0f, 2.9f), 90f);
            SidewalkProp(TownPropKind.Sandbags, new Vector3(w + 0.6f, 0f, -5.2f), 90f, 3f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(w + 1.4f, 0f, 4.8f), 0f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(w + 2.1f, 0f, 5.2f), 0f);
            Prop(TownPropKind.TirePile, new Vector3(w - 1f, 0f, -1.8f), 90f);

            float e = HALF_MAP - 6.5f;
            Prop(TownPropKind.RoadBarrier, new Vector3(e, 0f, -1.5f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(e + 1.2f, 0f, 1.1f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(e + 1.8f, 0f, 2.9f), 90f);
            SidewalkProp(TownPropKind.Sandbags, new Vector3(e + 0.4f, 0f, 5.2f), 0f, 3f);
            SidewalkProp(TownPropKind.Barricade, new Vector3(e + 3.4f, 0f, -5.2f), 0f);
            foreach ((float x, float z) in new[] { (e - 1.8f, -0.6f), (e - 2.3f, -1.9f), (e - 2.7f, -3f), (e - 1.6f, 0.8f) })
                Prop(TownPropKind.Cone, new Vector3(x, 0f, z), 0f);

            float n = HALF_MAP - 4f, mx = Streets[MILL].A.x;
            Prop(TownPropKind.CarWreck, new Vector3(mx, 0f, n), 90f);
            Prop(TownPropKind.SuvWreck, new Vector3(mx - 0.4f, 0f, n - 3f), 270f);
            SidewalkProp(TownPropKind.TirePile, new Vector3(mx + Streets[MILL].Half + 1.6f, 0f, n - 0.2f), 90f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(mx - Streets[MILL].Half - 1f, 0f, n - 1.2f), 0f);

            Prop(TownPropKind.CarWreck, new Vector3(-40f, 0f, 2.3f), 90f);
            Prop(TownPropKind.SuvWreck, new Vector3(28f, 0f, -2.3f), 270f);
            Prop(TownPropKind.CarWreck, new Vector3(-46f, 0f, Streets[OAK].A.y - 1.7f), 270f);
            Prop(TownPropKind.VanWreck, new Vector3(20f, 0f, Streets[ELM].A.y - 1.6f), 90f);
            Prop(TownPropKind.CarWreck, new Vector3(mx - 1.6f, 0f, -56f), 0f);

            SidewalkProp(TownPropKind.TrashBags, new Vector3(-36f, 0f, MAIN_EDGE - 1f), 0f);
            SidewalkProp(TownPropKind.TrashBags, new Vector3(-30f, 0f, -MAIN_EDGE + 1f), 0f);
        }

        /// <summary>A prop on a pavement, which then keeps the lamps and signs off its spot.</summary>
        private static void SidewalkProp(TownPropKind kind, Vector3 at, float yaw, float length = 0f)
        {
            Prop(kind, at, yaw, length, pavement: true);
            Vector3 f = TownPropCatalog.Footprint(kind, length);
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 1f;
            float fw = turned ? f.z : f.x, fd = turned ? f.x : f.z;
            KeepClear(at.x - fw * 0.5f, at.z - fd * 0.5f, at.x + fw * 0.5f, at.z + fd * 0.5f);
        }
    }
}
