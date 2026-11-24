using Game.Voxels;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The town's public places: shops along the main street with a parking lot and their bins behind a back fence,
    /// a church on its lawn, the police with its lot, a supermarket behind its car park, a gas station with pump islands;
    /// the park with a fountain, paths, lamps, benches, trees and swings; and what the apocalypse left: barricades at
    /// both ends of the main street, cars across the north end of Mill Road, wrecks pushed to the kerbs, rubbish.
    /// </summary>
    public static partial class TestTownBuilder
    {
        /// <summary>Main Street's pavement edge and the setback of a shop front behind it.</summary>
        private const float MAIN_EDGE = 6.25f;
        private const float SHOP_FRONT = MAIN_EDGE + 0.3f;

        private static float MainLaneCarriageway => Streets[MAIN].Half;

        private static void PlaceCommerce()
        {
            // North of Main Street, west of Mill Road: a general store, a pizzeria, a chicken shop, their lot on the corner.
            // The shops stand side by side as wide as they are; the lot takes the rest of the row (at least LOT_WIDTH).
            float right = ShopRow(new[] { "General Store", "PA Shop Medium 02|Pizza", "PA Brick Shop 02|Chicken Shop" }, -47.5f, -13.3f - LOT_WIDTH - 0.6f, true);
            float lot0 = right + 0.6f;
            Lot(lot0, MAIN_EDGE, -13.3f, 19.2f, lot0 + 1.4f, lot0 + 6.4f, true);
            Prop(TownPropKind.SuvWreck, new Vector3(lot0 + 2.6f, 0f, 10f), 90f);
            Prop(TownPropKind.CarWreck, new Vector3(lot0 + 2.6f, 0f, 15f), 270f);
            Prop(TownPropKind.Dumpster, new Vector3(-44f, 0f, 17.9f), 0f);
            Prop(TownPropKind.TrashBags, new Vector3(-40.6f, 0f, 18.2f), 0f);
            Prop(TownPropKind.Pallet, new Vector3(-35.2f, 0f, 17.9f), 0f);
            Prop(TownPropKind.Crate, new Vector3(-33.2f, 0f, 18.3f), 0f);
            Prop(TownPropKind.Crate, new Vector3(-32.3f, 0f, 18.3f), 0f);
            Prop(TownPropKind.WheelieBin, new Vector3(-27.4f, 0f, 18.4f), 0f);
            Prop(TownPropKind.WheelieBin, new Vector3(-26.7f, 0f, 18.4f), 0f);
            Prop(TownPropKind.Rubble, new Vector3(-15f, 0f, 17.6f), 0f);
            BackFence(-47.8f, -13.4f, 19.25f, 0f);

            // North of Main Street, east of the park: the church on its lawn, the police and their lot.
            // Set back a metre, less if the church is deep; a church too long for that stands right on the pavement.
            string churchName = Fit("PA Church 01|Church", 9.8f, 19.2f - MAIN_EDGE);
            Vector2 church = BuildingSize(churchName);
            float churchFront = Mathf.Min(SHOP_FRONT, 19.2f - church.y);
            float setback = Mathf.Clamp(19.2f - churchFront - church.y, 0f, 1f);
            Building(churchName, new Vector3(29.5f, 0f, churchFront + setback + church.y * 0.5f), 0f);
            Paved(VoxelTerrain.PAVED_PATH, 28.8f, MAIN_EDGE, 30.2f, churchFront + setback);
            Paved(VoxelTerrain.PAVED_LAWN, 24.4f, MAIN_EDGE, 34.8f, 19.2f);
            // A dead tree and a bush in the churchyard behind it, when the church leaves room.
            if (19.2f - (churchFront + setback + church.y) > 4.6f)
            {
                Prop(TownPropKind.DeadTree, new Vector3(32.4f, 0f, 16.6f), 0f);
                Prop(TownPropKind.Bush, new Vector3(26f, 0f, 17.6f), 0f);
            }
            Building("Police Station", new Vector3(38.8f, 0f, SHOP_FRONT + 3f), 0f);
            Lot(42.6f, MAIN_EDGE, 47.8f, 19.2f, 43.6f, 47.4f, true);
            Prop(TownPropKind.SuvWreck, new Vector3(45.2f, 0f, 13f), 0f);

            // South of Main Street, west of Mill Road: a diner and a coffee shop, their lot between them.
            float dinerEnd = ShopRow(new[] { "PA Diner 01|Diner" }, -47.5f, -13.4f - LOT_WIDTH - 1.2f - 6f, false);
            float lotS = dinerEnd + 0.6f;
            Lot(lotS, -19.2f, lotS + LOT_WIDTH, -MAIN_EDGE, lotS + 1.6f, lotS + 6.6f, false);
            Prop(TownPropKind.CarWreck, new Vector3(lotS + 2.6f, 0f, -14f), 90f);
            ShopRow(new[] { "PA Cafe 01|Coffee Shop" }, lotS + LOT_WIDTH + 0.6f, -13.4f, false);
            Prop(TownPropKind.Dumpster, new Vector3(-42f, 0f, -17.9f), 0f);
            Prop(TownPropKind.TrashBags, new Vector3(-38.2f, 0f, -18.2f), 0f);
            Prop(TownPropKind.WheelieBin, new Vector3(-22f, 0f, -18.4f), 180f);
            Prop(TownPropKind.WheelieBin, new Vector3(-21.3f, 0f, -18.4f), 180f);
            Prop(TownPropKind.Crate, new Vector3(-17f, 0f, -18.3f), 0f);
            BackFence(-47.8f, -13.4f, -19.25f, 180f);

            // South of Main Street between Mill Road and Station Road: the supermarket behind its car park.
            Building("Super Market", new Vector3(8f, 0f, -19.2f + 3.7f), 180f);
            Paved(VoxelTerrain.PAVED_LOT, -2.6f, -11.6f, 21f, -MAIN_EDGE);
            Cut(-1.8f, 2.2f, false);
            Cut(16.5f, 20.5f, false);
            Prop(TownPropKind.CarWreck, new Vector3(5.4f, 0f, -8.9f), 180f);
            Prop(TownPropKind.VanWreck, new Vector3(12.9f, 0f, -8.9f), 0f);
            Paved(VoxelTerrain.PAVED_DRIVEWAY, 15f, -19.2f, 21f, -11.8f);
            Prop(TownPropKind.Dumpster, new Vector3(17f, 0f, -18f), 0f);
            Prop(TownPropKind.Dumpster, new Vector3(19.7f, 0f, -18f), 0f);
            Prop(TownPropKind.Pallet, new Vector3(17.2f, 0f, -14f), 0f);
            Prop(TownPropKind.Crate, new Vector3(19.8f, 0f, -13.6f), 0f);
            Paved(VoxelTerrain.PAVED_LAWN, -2.6f, -19.2f, 1.6f, -11.8f);
            Prop(TownPropKind.Billboard, new Vector3(-1.2f, 0f, -15.5f), 90f);

            // The gas station on the corner of Main Street and Station Road: a concrete forecourt, two pump islands.
            Paved(VoxelTerrain.PAVED_DRIVEWAY, 30.6f, -19.2f, 47.8f, -MAIN_EDGE);
            Cut(32f, 38f, false);
            Cut(41f, 46f, false);
            Paved(VoxelTerrain.PAVED_DRIVEWAY, 28.5f, -16.5f, 30.6f, -11.5f);
            KeepClear(28.5f, -16.5f, 30.6f, -11.5f);
            Building("Gas Station", new Vector3(43.4f, 0f, -13.7f), 180f);
            Prop(TownPropKind.GasPumps, new Vector3(34.6f, 0f, -10.2f), 0f);
            Prop(TownPropKind.GasPumps, new Vector3(34.6f, 0f, -14.8f), 0f);
            Prop(TownPropKind.CarWreck, new Vector3(34.6f, 0f, -12.5f), 90f);
            Prop(TownPropKind.Billboard, new Vector3(32.2f, 0f, -18.4f), 180f);
            Prop(TownPropKind.TirePile, new Vector3(31.8f, 0f, -7.6f), 0f);
            Prop(TownPropKind.Barrel, new Vector3(38f, 0f, -18.4f), 0f);
            Prop(TownPropKind.Barrel, new Vector3(38.8f, 0f, -18.4f), 0f);
        }

        /// <summary>A shop row's parking lot: a row of bays and the aisle need about 7.6 m.</summary>
        private const float LOT_WIDTH = 7.6f;

        /// <summary>The deepest a shop may be: the rest of the block behind it is its yard.</summary>
        private const float SHOP_DEPTH = 9.3f;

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

        /// <summary>A parking lot with its entrance cut through Main Street's kerb and pavement between <paramref name="cutX0"/> and <paramref name="cutX1"/>.</summary>
        private static void Lot(float x0, float z0, float x1, float z1, float cutX0, float cutX1, bool north)
        {
            Paved(VoxelTerrain.PAVED_LOT, x0, z0, x1, z1);
            Cut(cutX0, cutX1, north);
        }

        /// <summary>A driveway mouth through Main Street's kerb and pavement: concrete flush with the road; nothing may stand in it.</summary>
        private static void Cut(float x0, float x1, bool north)
        {
            float a = north ? MainLaneCarriageway : -MainLaneCarriageway, b = north ? MAIN_EDGE : -MAIN_EDGE;
            Paved(VoxelTerrain.PAVED_DRIVEWAY, x0, a, x1, b);
            KeepClear(x0, a, x1, b);
        }

        /// <summary>A chain-link fence along the back of a row of shops (runs of 5 m, some torn).</summary>
        private static void BackFence(float x0, float x1, float z, float yaw)
        {
            for (float x = x0; x < x1 - 1f; x += 5f)
            {
                float length = Mathf.Min(5f, x1 - x);
                Prop(s_seed % 4 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(x + length * 0.5f, 0f, z), yaw, length);
            }
        }

        /// <summary>
        /// The park between Main Street and Oak Street: hedged round with gaps where its two paths come in, a gravel square
        /// with the fountain where the paths cross, park lamps along the paths, benches by them, trees, swings and a table.
        /// </summary>
        private static void PlacePark()
        {
            const float x0 = -3f, x1 = 23.8f, z0 = MAIN_EDGE, z1 = 19.45f;
            const float cx = 9.5f, cz = 12.85f;
            Paved(VoxelTerrain.PAVED_GRAVEL, cx - 3.5f, cz - 3.5f, cx + 3.5f, cz + 3.5f);
            Paved(VoxelTerrain.PAVED_PATH, x0, cz - 0.75f, x1, cz + 0.75f);
            Paved(VoxelTerrain.PAVED_PATH, cx - 0.75f, z0, cx + 0.75f, z1);
            Paved(VoxelTerrain.PAVED_LAWN, x0, z0, x1, z1);
            KeepClear(cx - 1f, 3.5f, cx + 1f, z0);
            KeepClear(cx - 1f, z1, cx + 1f, z1 + 2.5f);

            Prop(TownPropKind.Fountain, new Vector3(cx, 0f, cz), 0f);

            // Hedges along all four sides, open where the paths come in.
            HedgeRun(x0 + 0.2f, cx - 1f, z0 + 0.4f);
            HedgeRun(cx + 1f, x1 - 0.2f, z0 + 0.4f);
            HedgeRun(x0 + 0.2f, cx - 1f, z1 - 0.45f);
            HedgeRun(cx + 1f, x1 - 0.2f, z1 - 0.45f);
            HedgeRunZ(x0 + 0.4f, z0 + 0.8f, cz - 1f);
            HedgeRunZ(x0 + 0.4f, cz + 1f, z1 - 0.85f);
            HedgeRunZ(x1 - 0.4f, z0 + 0.8f, cz - 1f);
            HedgeRunZ(x1 - 0.4f, cz + 1f, z1 - 0.85f);

            // Park lamps along the paths, alternating sides, and at two corners of the square.
            foreach ((float x, float z) in new[] { (1.5f, cz - 1.25f), (5.2f, cz + 1.25f), (14.2f, cz - 1.25f), (19f, cz + 1.25f),
                         (cx - 1.25f, 8f), (cx + 1.25f, 17.6f), (cx - 3.1f, cz + 3.1f), (cx + 3.1f, cz - 3.1f) })
            {
                Prop(TownPropKind.ParkLamp, new Vector3(x, 0f, z), 0f);
                s_lamps.Add(new Vector2(x, z));
            }

            Prop(TownPropKind.Bench, new Vector3(3.2f, 0f, cz - 1.15f), 180f);
            Prop(TownPropKind.Bench, new Vector3(16.6f, 0f, cz + 1.15f), 0f);
            Prop(TownPropKind.Bench, new Vector3(cx, 0f, cz + 2.95f), 0f);
            Prop(TownPropKind.Bench, new Vector3(cx, 0f, cz - 2.95f), 180f);
            Prop(TownPropKind.TrashCan, new Vector3(cx + 1.4f, 0f, z0 + 1.6f), 0f);
            Prop(TownPropKind.TrashCan, new Vector3(cx - 1.4f, 0f, z1 - 1.6f), 0f);
            Prop(TownPropKind.PicnicTable, new Vector3(4f, 0f, 8.9f), 0f);
            Prop(TownPropKind.Swing, new Vector3(16.2f, 0f, 17.2f), 0f);

            Tree(new Vector3(0.6f, 0f, 9f));
            Tree(new Vector3(21.4f, 0f, 9.2f));
            Tree(new Vector3(0.4f, 0f, 16.8f), true);
            Tree(new Vector3(21.6f, 0f, 16.4f));
            Tree(new Vector3(14.6f, 0f, 8.6f));
        }

        private static void HedgeRun(float xa, float xb, float z)
        {
            if (xb - xa > 0.8f)
                Prop(TownPropKind.Hedge, new Vector3((xa + xb) * 0.5f, 0f, z), 0f, xb - xa);
        }

        private static void HedgeRunZ(float x, float za, float zb)
        {
            if (zb - za > 0.8f)
                Prop(TownPropKind.Hedge, new Vector3(x, 0f, (za + zb) * 0.5f), 90f, zb - za);
        }

        /// <summary>
        /// Barricades where the town was closed: concrete blocks and sandbags across the west end of Main Street behind
        /// the tank, a checkpoint with a boom at its east end, cars dragged across Mill Road's north end; wrecks pushed to
        /// the kerbs; rubbish bags and debris.
        /// </summary>
        private static void PlaceApocalypse(Transform root)
        {
            // West end: the north lane blocked, sandbags on the south pavement; the tank starts just inside.
            Prop(TownPropKind.ConcreteBarrier, new Vector3(-45.6f, 0f, 1f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(-45f, 0f, 2.9f), 90f);
            SidewalkProp(TownPropKind.Sandbags, new Vector3(-45f, 0f, -5f), 90f, 3f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(-44.2f, 0f, 4.6f), 0f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(-43.5f, 0f, 4.9f), 0f);
            Prop(TownPropKind.TirePile, new Vector3(-46.6f, 0f, -1.8f), 90f);

            // East end: the checkpoint.
            Prop(TownPropKind.RoadBarrier, new Vector3(41.2f, 0f, -1.5f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(42.4f, 0f, 1.1f), 90f);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(43f, 0f, 2.9f), 90f);
            SidewalkProp(TownPropKind.Sandbags, new Vector3(41.6f, 0f, 4.9f), 0f, 3f);
            SidewalkProp(TownPropKind.Barricade, new Vector3(44.6f, 0f, -5f), 0f);
            foreach ((float x, float z) in new[] { (39.4f, -0.6f), (38.9f, -1.9f), (38.5f, -3f), (39.6f, 0.8f) })
                Prop(TownPropKind.Cone, new Vector3(x, 0f, z), 0f);

            // Mill Road's north end: two cars dragged across, tyres and barrels by them.
            Prop(TownPropKind.CarWreck, new Vector3(-8f, 0f, 44.6f), 90f);
            Prop(TownPropKind.SuvWreck, new Vector3(-8.4f, 0f, 41.6f), 270f);
            SidewalkProp(TownPropKind.TirePile, new Vector3(-4.7f, 0f, 44.4f), 90f);
            SidewalkProp(TownPropKind.Barrel, new Vector3(-11.6f, 0f, 43.4f), 0f);

            // Wrecks pushed to the kerb.
            Prop(TownPropKind.CarWreck, new Vector3(-28f, 0f, 2.3f), 90f);
            Prop(TownPropKind.SuvWreck, new Vector3(17.5f, 0f, -2.3f), 270f);
            Prop(TownPropKind.CarWreck, new Vector3(-30f, 0f, 22.5f), 270f);
            Prop(TownPropKind.VanWreck, new Vector3(14f, 0f, -25.4f), 90f);
            Prop(TownPropKind.CarWreck, new Vector3(-9.6f, 0f, -36f), 0f);

            // Rubbish bags by the shops.
            SidewalkProp(TownPropKind.TrashBags, new Vector3(-31.2f, 0f, 5.4f), 0f);
            SidewalkProp(TownPropKind.TrashBags, new Vector3(-16.4f, 0f, -5.4f), 0f);
        }

        /// <summary>A prop on a pavement, which then keeps the lamps and signs off its spot.</summary>
        private static void SidewalkProp(TownPropKind kind, Vector3 at, float yaw, float length = 0f)
        {
            Prop(kind, at, yaw, length, pavement: true);
            Vector3 f = TownPropCatalog.Footprint(kind, length);
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 1f;
            float w = turned ? f.z : f.x, d = turned ? f.x : f.z;
            KeepClear(at.x - w * 0.5f, at.z - d * 0.5f, at.x + w * 0.5f, at.z + d * 0.5f);
        }
    }
}
