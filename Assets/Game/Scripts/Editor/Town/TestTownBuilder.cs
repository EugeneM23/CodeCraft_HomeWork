using System;
using System.Collections.Generic;
using System.IO;
using Game.Voxels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// The test town (the user, 2026-11-24: "make voxel versions of the PolygonApocalypse road and environment prefabs
    /// and lay out a test map"): a 64 m district on the sandbox's voxel ground — a main street, a cross street and a
    /// back lane of asphalt with pavements, our voxel town houses facing the streets, and the pack's street furniture
    /// redrawn as TownProps: lamps, power lines, signs, hydrants, bins, wrecked cars, a checkpoint of barriers and
    /// sandbags, fences of every kind round the yards and an empty lot with a bog pond, dead trees, bushes, rubble.
    /// The sandbox gives the tank, cameras, contexts, HUD, night and day, the horde and the debug panel (SandboxHorde
    /// and DebugPanel list this scene). Prototype: one menu item rebuilds the scene from the sandbox.
    /// </summary>
    public static class TestTownBuilder
    {
        public const string SCENE_PATH = "Assets/Game/Scenes/Levels/TestTown/TestTown.unity";
        private const string SANDBOX_SCENE = "Assets/Game/Voxels/Scenes/VoxelSandbox.unity";

        private const float MAP = 64f;
        private const float ROAD_HALF = 2.6f;
        private const float PAVEMENT = 2f;

        /// <summary>From a street's centre line to the outer edge of its pavement.</summary>
        private const float STREET_EDGE = ROAD_HALF + VoxelTerrain.KERB + PAVEMENT;

        /// <summary>Where a house front stands: just behind the pavement.</summary>
        private const float FRONT_LINE = STREET_EDGE + 0.4f;

        /// <summary>A pavement's middle, for lamps, hydrants and bins.</summary>
        private const float KERBSIDE = ROAD_HALF + VoxelTerrain.KERB + 0.5f;

        private const float MAIN_Z = 0f;
        private const float CROSS_X = 6f;
        private const float LANE_Z = -22f;

        private static readonly string[] RemovedRoots = { "<Town>", "<Ramps>", "TargetTank", "<SimplePolyTown>", "<SimplePolyOriginals>" };
        private static readonly string[] CameraRoots = { "[CameraRoot]", "[WoT Camera]" };

        private static readonly Vector3 TankSpawn = new(-27f, 0f, -1.3f);
        private static readonly Vector3 HordeSite = new(-3f, 0f, 0f);

        private static Transform s_props;
        private static readonly Dictionary<TownPropKind, int> s_count = new();
        private static readonly Dictionary<TownPropKind, int> s_voxels = new();

        [MenuItem("Tools/Town/Build Test Town")]
        public static void Build()
        {
            EnsureFolder(Path.GetDirectoryName(SCENE_PATH)!.Replace('\\', '/'));
            // Over the old file, not delete-and-copy: the scene keeps its GUID from one build to the next.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                File.Copy(SANDBOX_SCENE, SCENE_PATH, true);
                AssetDatabase.ImportAsset(SCENE_PATH, ImportAssetOptions.ForceUpdate);
            }
            else
                AssetDatabase.CopyAsset(SANDBOX_SCENE, SCENE_PATH);

            Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
            var roots = new List<string>();
            foreach (GameObject r in scene.GetRootGameObjects())
                roots.Add(r.name);
            Debug.Log("[TestTown] sandbox roots: " + string.Join(", ", roots));

            Transform tank = Strip(scene);
            GameObject ground = null;
            foreach (GameObject r in scene.GetRootGameObjects())
                if (r.name == "<Ground>")
                    ground = r;
            if (ground == null)
            {
                Debug.LogError("[TestTown] the sandbox has no <Ground>");
                return;
            }

            var root = new GameObject("<TestTown>").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            s_props = Group(root, "Props");
            s_count.Clear();
            s_voxels.Clear();

            // The streets: one straight segment each, so a junction reads as two streets crossing (zebras, no paint inside).
            var streets = new List<Vector4>
            {
                new(-MAP * 0.5f, MAIN_Z, MAP * 0.5f, MAIN_Z),
                new(CROSS_X, -MAP * 0.5f, CROSS_X, MAP * 0.5f),
                new(-MAP * 0.5f, LANE_Z, CROSS_X, LANE_Z)
            };

            var report = new List<string>();
            Transform houses = Group(root, "Houses");
            PlaceHouses(houses, report);
            PlaceStreetFurniture();
            PlaceYards();
            PlaceLot(root);
            PlaceCheckpoint();
            PlaceWrecks();

            // The ground: the sandbox's voxel terrain, flat over the whole map, the map's size, these streets in asphalt.
            var settings = ground.GetComponent<VoxelTerrainSettings>();
            var so = new SerializedObject(settings);
            SetVectors(so.FindProperty("_streets"), streets);
            SetVectors(so.FindProperty("_pads"), new List<Vector4> { new(0f, 0f, MAP * 0.75f, 0f) });
            so.FindProperty("_roadHalfWidth").floatValue = ROAD_HALF;
            so.FindProperty("_vergeWidth").floatValue = PAVEMENT;
            so.FindProperty("_asphalt").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (VoxelStructure s in ground.GetComponentsInChildren<VoxelStructure>())
            {
                var gso = new SerializedObject(s);
                Vector3Int size = gso.FindProperty("_size").vector3IntValue;
                gso.FindProperty("_size").vector3IntValue = new Vector3Int(Mathf.RoundToInt(MAP / 0.1f), size.y, Mathf.RoundToInt(MAP / 0.1f));
                gso.ApplyModifiedPropertiesWithoutUndo();
            }

            Transform bedrock = ground.transform.Find("Bedrock");
            if (bedrock != null)
                bedrock.localScale = new Vector3(MAP + 2f, bedrock.localScale.y, MAP + 2f);

            var hordeSite = new GameObject("HordeSpawnSite");
            hordeSite.transform.SetParent(root, false);
            hordeSite.transform.position = HordeSite;
            hordeSite.AddComponent<HordeSpawnSite>();

            Transform border = Group(root, "Border");
            float e = MAP * 0.5f + 0.25f;
            foreach ((string n, Vector3 c, Vector3 size) in new[]
                     {
                         ("Border_N", new Vector3(0f, 2f, e), new Vector3(MAP + 1f, 4f, 0.5f)),
                         ("Border_S", new Vector3(0f, 2f, -e), new Vector3(MAP + 1f, 4f, 0.5f)),
                         ("Border_E", new Vector3(e, 2f, 0f), new Vector3(0.5f, 4f, MAP + 1f)),
                         ("Border_W", new Vector3(-e, 2f, 0f), new Vector3(0.5f, 4f, MAP + 1f))
                     })
            {
                var go = new GameObject(n);
                go.transform.SetParent(border, false);
                go.transform.position = c;
                go.AddComponent<BoxCollider>().size = size;
            }

            if (tank != null)
                PlaceTank(scene, tank);
            else
                Debug.LogWarning("[TestTown] No tank found (VoxelSandboxStart.Vehicle)");

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();

            int props = 0, voxels = 0;
            foreach (KeyValuePair<TownPropKind, int> pair in s_count)
            {
                props += pair.Value;
                voxels += s_voxels[pair.Key];
                report.Add($"  {pair.Key} x{pair.Value}: {s_voxels[pair.Key]} voxels");
            }

            report.Insert(0, $"[TestTown] built {SCENE_PATH}: {props} props, {voxels} prop voxels, tank {(tank != null ? tank.name : "none")}");
            string text = string.Join("\n", report);
            Debug.Log(text);
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "test-town.txt"), text);
        }

        // ---------------------------------------------------------------- houses

        /// <summary>
        /// Rows of town houses along the street fronts, fronts on the pavement's edge, a metre and a half between them:
        /// the north side of the main street either side of the cross street, the south side west of it (one row deep,
        /// its back yards on the lane).
        /// </summary>
        private static void PlaceHouses(Transform parent, List<string> report)
        {
            for (int i = 0; i < VoxelStructure.TownCount; i++)
            {
                Vector3Int s = VoxelStructure.TownSize(i);
                report.Add($"  blueprint {VoxelStructure.TownName(i)}: {s.x * 0.1f:F1} x {s.z * 0.1f:F1} m, {s.y * 0.1f:F1} high");
            }

            // Shops on the main street first, then whatever else fits; no landmark blocks (factory, stadium, church...).
            var pool = new List<string>
            {
                "Drug Store", "Bar", "Pizza", "Gift Shop", "Restaurant", "Music Store", "Coffee Shop", "Books Shop", "Fruits Shop",
                "Shoes Shop", "Chicken Shop", "Fast Food", "Clothing", "Diner", "House 01", "House 03", "House 04", "Residential",
                "Apartments", "Offices", "Police Station"
            };
            Row(parent, report, pool, -25f, CROSS_X - STREET_EDGE - 0.4f, true, 22f);
            Row(parent, report, pool, CROSS_X + STREET_EDGE + 0.4f, MAP * 0.5f - 0.3f, true, 22f);
            Row(parent, report, pool, -23f, CROSS_X - STREET_EDGE - 0.4f, false, -LANE_Z - STREET_EDGE - FRONT_LINE - 1.4f);
        }

        /// <summary>Houses from the pool, in its order, each that still fits the row and the block's depth (and is then taken).</summary>
        private static void Row(Transform parent, List<string> report, List<string> pool, float x0, float x1, bool north, float maxDepth)
        {
            float x = x0;
            for (int k = 0; k < pool.Count; k++)
            {
                string name = pool[k];
                int blueprint = Blueprint(name);
                if (blueprint < 0)
                {
                    report.Add($"  house {name}: no blueprint");
                    pool.RemoveAt(k--);
                    continue;
                }

                Vector3Int size = VoxelStructure.TownSize(blueprint);
                float width = size.x * 0.1f, depth = size.z * 0.1f;
                if (depth > maxDepth || x + width > x1)
                    continue;
                pool.RemoveAt(k--);
                float cx = Snap(x + width * 0.5f + (size.x % 2) * 0.05f);
                float cz = north ? FRONT_LINE + depth * 0.5f : -FRONT_LINE - depth * 0.5f;
                cz = Snap(cz + (size.z % 2) * 0.05f);
                var go = new GameObject(name.Replace(" ", "") + "_Town");
                go.transform.SetParent(parent, false);
                // The front is local -Z: north of the street it faces south (yaw 0), south of it north (yaw 180).
                go.transform.SetPositionAndRotation(new Vector3(cx, 0f, cz), Quaternion.Euler(0f, north ? 0f : 180f, 0f));
                var s = go.AddComponent<VoxelStructure>();
                var so = new SerializedObject(s);
                so.FindProperty("_shape").enumValueIndex = (int)VoxelStructure.Shape.Town;
                so.FindProperty("_size").vector3IntValue = size;
                so.FindProperty("_seed").intValue = 3 + blueprint * 7;
                so.FindProperty("_blueprint").intValue = blueprint;
                so.ApplyModifiedPropertiesWithoutUndo();
                report.Add($"  house {name} at ({cx:F1}, {cz:F1}) {width:F1} x {depth:F1} m");
                x += width + 1.2f;
            }
        }

        private static int Blueprint(string name)
        {
            for (int i = 0; i < VoxelStructure.TownCount; i++)
                if (VoxelStructure.TownName(i) == name)
                    return i;
            return -1;
        }

        // ---------------------------------------------------------------- props

        /// <summary>Lamps on both pavements of the main street, a power line along the lane, signs, hydrants, bins, a bench.</summary>
        private static void PlaceStreetFurniture()
        {
            // Lamps by the kerb, every 13 m, staggered across the street.
            foreach (float x in new[] { -19f, -6f, 15f, 28f })
                Prop(TownPropKind.StreetLamp, new Vector3(x, 0f, KERBSIDE), 0f, 1, pavement: true);
            foreach (float x in new[] { -25f, -12.5f, 1f, 21f })
                Prop(TownPropKind.StreetLamp, new Vector3(x, 0f, -KERBSIDE), 0f, 2, pavement: true);
            foreach (float z in new[] { 14f, 27f })
                Prop(TownPropKind.StreetLamp, new Vector3(CROSS_X - KERBSIDE, 0f, z), 90f, 3, pavement: true);

            // The power line along the north side of the lane, a lone pole at its east end with a transformer.
            Prop(TownPropKind.PowerLine, new Vector3(-16.5f, 0f, LANE_Z + KERBSIDE + 0.4f), 0f, 4, 27f, pavement: true);
            Prop(TownPropKind.PowerPoleBroken, new Vector3(17.5f, 0f, -15.2f), 0f, 5);

            // At the junction: traffic lights on two corners, a stop sign where the lane meets the cross street.
            Prop(TownPropKind.TrafficLight, new Vector3(CROSS_X - KERBSIDE - 0.3f, 0f, KERBSIDE + 0.3f), 0f, 6, pavement: true);
            Prop(TownPropKind.TrafficLight, new Vector3(CROSS_X + KERBSIDE + 0.3f, 0f, -KERBSIDE - 0.3f), 180f, 7, pavement: true);
            Prop(TownPropKind.StopSign, new Vector3(CROSS_X - KERBSIDE - 1f, 0f, LANE_Z - KERBSIDE), 270f, 8, pavement: true);

            foreach (Vector3 p in new[] { new Vector3(-15f, 0f, KERBSIDE + 0.6f), new Vector3(18f, 0f, -KERBSIDE - 0.6f), new Vector3(CROSS_X + KERBSIDE + 0.6f, 0f, 19f) })
                Prop(TownPropKind.Hydrant, p, 0f, 9, pavement: true);
            Prop(TownPropKind.Mailbox, new Vector3(-9f, 0f, STREET_EDGE - 0.6f), 0f, 10, pavement: true);
            foreach (Vector3 p in new[] { new Vector3(-10.5f, 0f, STREET_EDGE - 0.5f), new Vector3(24f, 0f, STREET_EDGE - 0.5f), new Vector3(-3f, 0f, -STREET_EDGE + 0.5f) })
                Prop(TownPropKind.TrashCan, p, 0f, 11, pavement: true);
            Prop(TownPropKind.Bench, new Vector3(-1.5f, 0f, STREET_EDGE - 0.5f), 0f, 12, pavement: true);
            Prop(TownPropKind.Bench, new Vector3(12f, 0f, STREET_EDGE - 0.5f), 0f, 13, pavement: true);
            Prop(TownPropKind.DeadTree, new Vector3(-27.6f, 0f, STREET_EDGE + 2.6f), 0f, 14);
            Prop(TownPropKind.DeadTree, new Vector3(CROSS_X + STREET_EDGE + 2.5f, 0f, 29f), 90f, 15);
            Prop(TownPropKind.Bush, new Vector3(-30f, 0f, STREET_EDGE + 6f), 0f, 16);
            Prop(TownPropKind.Bush, new Vector3(-26f, 0f, -STREET_EDGE - 2.5f), 90f, 17);
        }

        /// <summary>
        /// The back yards between the south row's backs and the lane: wooden fences, whole and broken; the gardens across
        /// the lane behind picket and chain-link, with dead trees, bushes, stumps and a heap of rubble.
        /// </summary>
        private static void PlaceYards()
        {
            float fenceZ = LANE_Z + STREET_EDGE + 0.3f;
            int seed = 20;
            for (float x = -31f; x < CROSS_X - STREET_EDGE - 2.5f; x += 5f)
                Prop(seed % 3 == 0 ? TownPropKind.FenceWoodBroken : TownPropKind.FenceWood, new Vector3(x + 2.5f, 0f, fenceZ), 180f, seed++, 5f);

            float gardenZ = LANE_Z - STREET_EDGE - 0.3f;
            for (float x = -31f; x < -15f; x += 4f)
                Prop(TownPropKind.FencePicket, new Vector3(x + 2f, 0f, gardenZ), 0f, seed++, 4f);
            for (float x = -15f; x < CROSS_X - STREET_EDGE - 2f; x += 5f)
                Prop(seed % 2 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(x + 2.5f, 0f, gardenZ), 0f, seed++, 5f);

            Prop(TownPropKind.DeadTree, new Vector3(-25f, 0f, -30f), 180f, 40);
            Prop(TownPropKind.Bush, new Vector3(-19f, 0f, -30.3f), 0f, 41);
            Prop(TownPropKind.TreeStump, new Vector3(-29f, 0f, -29.5f), 0f, 42);
            Prop(TownPropKind.Rubble, new Vector3(-8f, 0f, -30f), 0f, 43);
            Prop(TownPropKind.Bush, new Vector3(-3f, 0f, -30.3f), 90f, 44);
            Prop(TownPropKind.TirePile, new Vector3(-12f, 0f, -29.5f), 0f, 45);
        }

        /// <summary>
        /// The lot east of the cross street, south of the main street: chain-link along both street sides (a gap for a
        /// gate), a bog pond, a dumpster, a van wreck, a rubble heap, a tyre pile, crates, pallets and barrels.
        /// </summary>
        private static void PlaceLot(Transform root)
        {
            float westX = CROSS_X + STREET_EDGE + 0.3f, northZ = -STREET_EDGE - 0.3f;
            int seed = 50;
            for (float z = -31f; z < northZ - 1f; z += 5f)
            {
                if (z is > -16f and < -10f)
                    continue;
                Prop(seed % 3 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(westX, 0f, z + 2.5f), 90f, seed++, 5f);
            }

            for (float x = westX + 1f; x < MAP * 0.5f - 1f; x += 5f)
                Prop(seed % 2 == 0 ? TownPropKind.FenceChainBroken : TownPropKind.FenceChain, new Vector3(x + 2.5f, 0f, northZ), 0f, seed++, 5f);

            var pond = new GameObject("PondSite");
            pond.transform.SetParent(root, false);
            pond.transform.position = new Vector3(24f, 0f, -24f);
            pond.AddComponent<PondSite>().Configure(new Vector2(10f, 7f));

            Prop(TownPropKind.Dumpster, new Vector3(29.5f, 0f, -10f), 90f, 60);
            Prop(TownPropKind.VanWreck, new Vector3(18f, 0f, -12f), 0f, 61);
            Prop(TownPropKind.Rubble, new Vector3(27f, 0f, -15.5f), 0f, 62);
            Prop(TownPropKind.TirePile, new Vector3(14.5f, 0f, -26f), 90f, 63);
            Prop(TownPropKind.DeadTree, new Vector3(14f, 0f, -23f), 270f, 64);
            Prop(TownPropKind.Bush, new Vector3(30f, 0f, -30.8f), 0f, 65);
            Prop(TownPropKind.Bush, new Vector3(18f, 0f, -30.5f), 90f, 66);
            Prop(TownPropKind.Crate, new Vector3(23f, 0f, -9f), 0f, 67);
            Prop(TownPropKind.Crate, new Vector3(23.9f, 0f, -9f), 0f, 68);
            Prop(TownPropKind.Crate, new Vector3(23.4f, 0.8f, -9f), 0f, 69);
            Prop(TownPropKind.Pallet, new Vector3(25.5f, 0f, -9.5f), 0f, 70);
            Prop(TownPropKind.Barrel, new Vector3(21.3f, 0f, -8.5f), 0f, 71);
            Prop(TownPropKind.Barrel, new Vector3(21.3f, 0f, -9.3f), 0f, 72);
            Prop(TownPropKind.TreeStump, new Vector3(31f, 0f, -13.5f), 0f, 73);
        }

        /// <summary>
        /// A checkpoint across the east end of the main street: concrete blocks over the north lane, a boom barrier over
        /// the south one, sandbags at its post, cones, barrels and a wooden barricade.
        /// </summary>
        private static void PlaceCheckpoint()
        {
            const float x = 26f;
            Prop(TownPropKind.ConcreteBarrier, new Vector3(x, 0f, 1.3f), 90f, 80);
            Prop(TownPropKind.ConcreteBarrier, new Vector3(x + 1.5f, 0f, 2f), 0f, 81);
            Prop(TownPropKind.RoadBarrier, new Vector3(x - 0.5f, 0f, -1.3f), 90f, 82);
            Prop(TownPropKind.Sandbags, new Vector3(x + 1.2f, 0f, -KERBSIDE - 0.2f), 0f, 83, 3f, pavement: true);
            Prop(TownPropKind.Barricade, new Vector3(x - 3f, 0f, 2f), 90f, 84);
            foreach ((float cx, float cz) in new[] { (x - 2f, -0.5f), (x - 2.8f, -1.6f), (x - 3.4f, -2.2f), (x - 2f, 0.6f) })
                Prop(TownPropKind.Cone, new Vector3(cx, 0f, cz), 0f, 85);
            Prop(TownPropKind.Barrel, new Vector3(x + 2f, 0f, 2.1f), 0f, 86);
            Prop(TownPropKind.Barrel, new Vector3(x + 2.8f, 0f, 2.1f), 0f, 87);
            Prop(TownPropKind.Crate, new Vector3(x + 3.5f, 0f, -3.6f), 0f, 88, pavement: true);
        }

        /// <summary>Abandoned cars: in the main street's lanes, at the kerb of the cross street, one on the lane.</summary>
        private static void PlaceWrecks()
        {
            Prop(TownPropKind.CarWreck, new Vector3(-9f, 0f, 1.3f), 90f, 90);
            Prop(TownPropKind.SuvWreck, new Vector3(12.5f, 0f, -1.4f), 270f, 91);
            Prop(TownPropKind.CarWreck, new Vector3(CROSS_X + 1.4f, 0f, 13f), 180f, 92);
            Prop(TownPropKind.SuvWreck, new Vector3(-17f, 0f, LANE_Z + 1.2f), 90f, 93);
            Prop(TownPropKind.CarWreck, new Vector3(CROSS_X - 1.3f, 0f, -12f), 0f, 94);
        }

        /// <summary>
        /// One prop: its footprint centre on the ground (on the pavement: a voxel up), turned by quarter turns only so
        /// its voxels stay on the world grid.
        /// </summary>
        private static void Prop(TownPropKind kind, Vector3 at, float yaw, int seed, float length = 0f, bool pavement = false)
        {
            yaw = Mathf.Round(yaw / 90f) * 90f;
            var go = new GameObject($"{kind}_{seed:00}");
            go.transform.SetParent(s_props, false);
            go.transform.SetPositionAndRotation(new Vector3(Snap(at.x), at.y + (pavement ? 0.1f : 0f), Snap(at.z)), Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<TownProp>().Configure(kind, seed, length);
            s_count[kind] = (s_count.TryGetValue(kind, out int n) ? n : 0) + 1;
            s_voxels[kind] = (s_voxels.TryGetValue(kind, out int v) ? v : 0) + TownPropCatalog.Make(kind, (uint)seed, length).SolidCount;
        }

        /// <summary>To the 10 cm grid.</summary>
        private static float Snap(float v) => Mathf.Round(v * 10f) / 10f;

        // ---------------------------------------------------------------- the sandbox's parts

        private static Transform Strip(Scene scene)
        {
            Transform tank = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (Array.IndexOf(RemovedRoots, root.name) >= 0 || root.name.StartsWith("Regax_"))
                {
                    Object.DestroyImmediate(root);
                    continue;
                }

                VoxelSandboxStart start = root.GetComponentInChildren<VoxelSandboxStart>(true);
                if (start != null && start.Vehicle != null)
                {
                    Rigidbody body = start.Vehicle.GetComponentInParent<Rigidbody>();
                    if (body == null)
                        body = start.Vehicle.GetComponentInChildren<Rigidbody>();
                    if (body != null)
                        tank = body.transform;
                }
            }

            // In the editor the start may not hold its vehicle yet: the sandbox's tank is the root Tank_NN with a Rigidbody.
            if (tank == null)
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (root.name.StartsWith("Tank_") && root.GetComponentInChildren<Rigidbody>() != null)
                        tank = root.transform;

            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (VoxelAirStrike strike in root.GetComponentsInChildren<VoxelAirStrike>(true))
                strike.enabled = false;
            return tank;
        }

        /// <summary>The tank at the west end of the main street, in its south lane, facing east; the cameras keep their pose against it.</summary>
        private static void PlaceTank(Scene scene, Transform tank)
        {
            Vector3 oldPosition = tank.position;
            Quaternion turn = Quaternion.Euler(0f, 90f - tank.eulerAngles.y, 0f);
            Vector3 newPosition = new(TankSpawn.x, oldPosition.y + 0.3f, TankSpawn.z);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (Array.IndexOf(CameraRoots, root.name) < 0)
                    continue;
                Transform rig = root.transform;
                rig.SetPositionAndRotation(newPosition + turn * (rig.position - oldPosition), turn * rig.rotation);
            }

            tank.SetPositionAndRotation(newPosition, turn * tank.rotation);
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void SetVectors(SerializedProperty array, List<Vector4> values)
        {
            array.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                array.GetArrayElementAtIndex(i).vector4Value = values[i];
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            string parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
