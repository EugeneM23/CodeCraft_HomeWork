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
    /// The test town (the user, 2026-11-24): a whole small town of our voxel buildings and the PolygonApocalypse street
    /// furniture redrawn as TownProps, laid out like a real place. A road network of asphalt (each street its own width,
    /// junctions with rounded kerbs, zebras and stop lines, driveways cut into the kerb), shops on the main street with
    /// their parking lots and bins behind, a supermarket, a gas station, a church and the police, a park with a fountain,
    /// and private houses each on its own plot: fences and a gate, a path to the door, a driveway to a garage or a shed,
    /// lawn and beds, bins and a mailbox at the kerb, a washing line. Lamps, poles and wires, hydrants and signs are put
    /// by rule along the roads (TestTownBuilder.Streets.cs). The apocalypse: barricades at the town's ends, wrecks pushed
    /// to the kerb, a burnt house, debris, broken fences. The plan (Docs/Game/TestTown/town-plan.svg) is drawn from the
    /// same data. The sandbox gives the tank, cameras, contexts, HUD, night and day, the horde and the debug panel.
    /// Prototype: one menu item rebuilds the scene from the sandbox.
    /// </summary>
    public static partial class TestTownBuilder
    {
        public const string SCENE_PATH = "Assets/Game/Scenes/Levels/TestTown/TestTown.unity";
        private const string SANDBOX_SCENE = "Assets/Game/Voxels/Scenes/VoxelSandbox.unity";
        private const string PLAN_PATH = "Docs/Game/TestTown/town-plan.svg";

        private const float MAP = 140f;
        private const float HALF_MAP = MAP * 0.5f;

        /// <summary>The ground's height in voxels: 2.4 m below the street, 1.6 m above (the town is flat).</summary>
        private const int GROUND_HEIGHT = 40;

        private static readonly string[] RemovedRoots = { "<Town>", "<Ramps>", "TargetTank", "<SimplePolyTown>", "<SimplePolyOriginals>" };
        private static readonly string[] CameraRoots = { "[CameraRoot]", "[WoT Camera]" };

        private static readonly Vector3 TankSpawn = new(-62f, 0f, -1.75f);
        private static readonly Vector3 HordeSite = new(6f, 0f, 1.5f);

        // What the build lays down, kept for the ground, the plan, the lamp rule and the report.
        private static Transform s_props, s_houses, s_trees;
        private static readonly List<Vector4> s_paved = new();
        private static readonly List<int> s_pavedKinds = new();
        private static readonly List<Rect> s_keepClear = new();
        private static readonly List<(string name, Rect rect, string kind)> s_footprints = new();
        private static readonly Dictionary<TownPropKind, int> s_count = new();
        private static readonly Dictionary<TownPropKind, int> s_voxels = new();
        private static readonly List<string> s_report = new();
        private static int s_seed;

        [MenuItem("Tools/Town/Build Test Town")]
        public static void Build()
        {
            EnsureFolder(Path.GetDirectoryName(SCENE_PATH)!.Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            {
                File.Copy(SANDBOX_SCENE, SCENE_PATH, true);
                AssetDatabase.ImportAsset(SCENE_PATH, ImportAssetOptions.ForceUpdate);
            }
            else
                AssetDatabase.CopyAsset(SANDBOX_SCENE, SCENE_PATH);

            Scene scene = EditorSceneManager.OpenScene(SCENE_PATH, OpenSceneMode.Single);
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
            s_houses = Group(root, "Buildings");
            s_trees = Group(root, "Trees");
            s_paved.Clear();
            s_pavedKinds.Clear();
            s_keepClear.Clear();
            s_footprints.Clear();
            s_count.Clear();
            s_voxels.Clear();
            s_report.Clear();
            s_seed = 100;
            s_lamps.Clear();
            s_usedHeavy.Clear();

            // Places first (they cut driveways and keep their gates clear), the street furniture by rule after them.
            PlaceCommerce();
            PlacePark();
            PlacePlots();
            PlaceApocalypse(root);
            PlaceStreetFurniture();

            SetGround(ground);

            var hordeSite = new GameObject("HordeSpawnSite");
            hordeSite.transform.SetParent(root, false);
            hordeSite.transform.position = HordeSite;
            hordeSite.AddComponent<HordeSpawnSite>();
            Border(root);

            if (tank != null)
                PlaceTank(scene, tank);
            else
                Debug.LogWarning("[TestTown] No tank found");

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.SaveAssets();
            WritePlan();
            Report(tank);
        }

        private static void SetGround(GameObject ground)
        {
            var settings = ground.GetComponent<VoxelTerrainSettings>();
            var so = new SerializedObject(settings);
            var segments = new List<Vector4>();
            var widths = new List<Vector2>();
            foreach (Street s in Streets)
            {
                segments.Add(new Vector4(s.A.x, s.A.y, s.B.x, s.B.y));
                widths.Add(new Vector2(s.Half, s.Side));
            }

            SetVectors(so.FindProperty("_streets"), segments);
            SerializedProperty w = so.FindProperty("_streetWidths");
            w.arraySize = widths.Count;
            for (int i = 0; i < widths.Count; i++)
                w.GetArrayElementAtIndex(i).vector2Value = widths[i];
            SetVectors(so.FindProperty("_paved"), s_paved);
            SerializedProperty k = so.FindProperty("_pavedKinds");
            k.arraySize = s_pavedKinds.Count;
            for (int i = 0; i < s_pavedKinds.Count; i++)
                k.GetArrayElementAtIndex(i).intValue = s_pavedKinds[i];
            SetVectors(so.FindProperty("_pads"), new List<Vector4> { new(0f, 0f, MAP * 0.75f, 0f) });
            so.FindProperty("_roadHalfWidth").floatValue = 2.5f;
            so.FindProperty("_vergeWidth").floatValue = 1.8f;
            so.FindProperty("_asphalt").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            foreach (VoxelStructure s in ground.GetComponentsInChildren<VoxelStructure>())
            {
                var gso = new SerializedObject(s);
                gso.FindProperty("_size").vector3IntValue = new Vector3Int(Mathf.RoundToInt(MAP / 0.1f), GROUND_HEIGHT, Mathf.RoundToInt(MAP / 0.1f));
                gso.ApplyModifiedPropertiesWithoutUndo();
            }

            Transform bedrock = ground.transform.Find("Bedrock");
            if (bedrock != null)
                bedrock.localScale = new Vector3(MAP + 2f, bedrock.localScale.y, MAP + 2f);
        }

        private static void Border(Transform root)
        {
            Transform border = Group(root, "Border");
            float e = HALF_MAP + 0.25f;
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
        }

        private static void Report(Transform tank)
        {
            int props = 0, voxels = 0;
            var lines = new List<string>();
            foreach (KeyValuePair<TownPropKind, int> pair in s_count)
            {
                props += pair.Value;
                voxels += s_voxels[pair.Key];
                lines.Add($"  {pair.Key} x{pair.Value}: {s_voxels[pair.Key]} voxels");
            }

            // Overlaps between solid things (props, buildings): each is a placing mistake to fix.
            for (int i = 0; i < s_footprints.Count; i++)
            for (int j = i + 1; j < s_footprints.Count; j++)
            {
                Rect a = s_footprints[i].rect, b = s_footprints[j].rect;
                if (!a.Overlaps(b))
                    continue;
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), oz = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                // A power line's box is mostly air: its wires and cross-arms hang over pavements, fences and low roofs.
                if (ox > 0.15f && oz > 0.15f && s_footprints[i].kind != "PowerSpan" && s_footprints[j].kind != "PowerSpan")
                    s_report.Add($"  OVERLAP {s_footprints[i].name} / {s_footprints[j].name} ({ox:F1} x {oz:F1} m)");
            }

            s_report.Insert(0, $"[TestTown] built {SCENE_PATH}: {props} props, {voxels} prop voxels, {s_houses.childCount} buildings, " +
                               $"{s_trees.childCount} trees, {s_paved.Count} paved areas, tank {(tank != null ? tank.name : "none")}");
            s_report.AddRange(lines);
            string text = string.Join("\n", s_report);
            Debug.Log(text);
            Directory.CreateDirectory("Logs");
            File.WriteAllText(Path.Combine("Logs", "test-town.txt"), text);
        }

        // ---------------------------------------------------------------- laying things down

        /// <summary>A paved or planted rectangle of ground (VoxelTerrain.PAVED_*); the first one laid wins where they overlap.</summary>
        private static void Paved(int kind, float x0, float z0, float x1, float z1)
        {
            s_paved.Add(new Vector4(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1)));
            s_pavedKinds.Add(kind);
        }

        /// <summary>Somewhere no lamp, sign or hydrant may stand (a driveway's mouth, a gate).</summary>
        private static void KeepClear(float x0, float z0, float x1, float z1) =>
            s_keepClear.Add(Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1)));

        /// <summary>
        /// One prop, its footprint centre at <paramref name="at"/> on the ground (on a pavement: a voxel up), turned by
        /// quarter turns only so its voxels stay on the world grid.
        /// </summary>
        private static GameObject Prop(TownPropKind kind, Vector3 at, float yaw, float length = 0f, bool pavement = false, int seed = 0)
        {
            if (seed == 0)
                seed = ++s_seed;
            yaw = Mathf.Round(yaw / 90f) * 90f;
            var go = new GameObject($"{kind}_{seed:000}");
            go.transform.SetParent(s_props, false);
            go.transform.SetPositionAndRotation(new Vector3(Snap(at.x), at.y + (pavement ? 0.1f : 0f), Snap(at.z)), Quaternion.Euler(0f, yaw, 0f));
            go.AddComponent<TownProp>().Configure(kind, seed, length);
            TownPropBlueprint bp = TownPropCatalog.Make(kind, (uint)seed, length);
            s_count[kind] = (s_count.TryGetValue(kind, out int n) ? n : 0) + 1;
            s_voxels[kind] = (s_voxels.TryGetValue(kind, out int v) ? v : 0) + bp.SolidCount;
            Footprint(go.name, at, yaw, bp.Size.x * 0.1f, bp.Size.z * 0.1f, kind.ToString());
            return go;
        }

        /// <summary>A town building from the Town blueprints (or a Victorian house), its front (local -Z) turned by <paramref name="yaw"/>.</summary>
        private static void Building(string name, Vector3 centre, float yaw, int seed = 0)
        {
            if (seed == 0)
                seed = ++s_seed;
            name = Resolve(name);
            VoxelStructure.Shape shape = VoxelStructure.Shape.Town;
            if (Heavy.Contains(name))
                s_usedHeavy.Add(name);
            Vector3Int size;
            int blueprint = 0;
            if (name.StartsWith("Victorian"))
            {
                shape = VoxelStructure.Shape.Victorian;
                int storeys = name.EndsWith("3") ? 3 : 2;
                size = new Vector3Int(64, 50 + storeys * 28, 54);
            }
            else
            {
                blueprint = Blueprint(name);
                if (blueprint < 0)
                {
                    s_report.Add($"  NO BLUEPRINT {name}");
                    return;
                }

                size = VoxelStructure.TownSize(blueprint);
            }

            var go = new GameObject(name.Replace(" ", "") + $"_{seed:000}");
            go.transform.SetParent(s_houses, false);
            go.transform.SetPositionAndRotation(new Vector3(Snap(centre.x), 0f, Snap(centre.z)), Quaternion.Euler(0f, yaw, 0f));
            var s = go.AddComponent<VoxelStructure>();
            var so = new SerializedObject(s);
            so.FindProperty("_shape").enumValueIndex = (int)shape;
            so.FindProperty("_size").vector3IntValue = size;
            so.FindProperty("_seed").intValue = seed;
            so.FindProperty("_blueprint").intValue = blueprint;
            so.ApplyModifiedPropertiesWithoutUndo();
            Footprint(go.name, centre, yaw, size.x * 0.1f, size.z * 0.1f, "Building");
            s_report.Add($"  building {name} at ({centre.x:F1}, {centre.z:F1}) {size.x * 0.1f:F1} x {size.z * 0.1f:F1} m");
        }

        /// <summary>A building's footprint (width along its X, depth along its Z), before it is placed.</summary>
        private static Vector2 BuildingSize(string name)
        {
            name = Resolve(name);
            if (name.StartsWith("Victorian"))
                return new Vector2(6.4f, 5.4f);
            int blueprint = Blueprint(name);
            Vector3Int s = blueprint >= 0 ? VoxelStructure.TownSize(blueprint) : Vector3Int.one * 60;
            return new Vector2(s.x * 0.1f, s.z * 0.1f);
        }

        /// <summary>A living tree (VoxelStructure Tree: leafy for even seeds, a pine for odd), its foot sunk a little.</summary>
        private static void Tree(Vector3 at, bool pine = false, int height = 0)
        {
            int seed = ++s_seed * 2 + (pine ? 1 : 0);
            if (height == 0)
                height = 70 + seed % 25;
            var go = new GameObject($"Tree_{seed:000}");
            go.transform.SetParent(s_trees, false);
            go.transform.position = new Vector3(Snap(at.x), -0.2f, Snap(at.z));
            var s = go.AddComponent<VoxelStructure>();
            var so = new SerializedObject(s);
            so.FindProperty("_shape").enumValueIndex = (int)VoxelStructure.Shape.Tree;
            so.FindProperty("_size").vector3IntValue = new Vector3Int(36, height, 36);
            so.FindProperty("_seed").intValue = seed;
            so.ApplyModifiedPropertiesWithoutUndo();
            Footprint(go.name, at, 0f, 0.6f, 0.6f, "Tree");
        }

        private static void Footprint(string name, Vector3 at, float yaw, float w, float d, string kind)
        {
            bool turned = Mathf.Abs(Mathf.DeltaAngle(yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(yaw, 270f)) < 1f;
            if (turned)
                (w, d) = (d, w);
            s_footprints.Add((name, new Rect(at.x - w * 0.5f, at.z - d * 0.5f, w, d), kind));
        }

        /// <summary>
        /// "A|B|..": the first of these that is a blueprint on this branch (or a Victorian). The PolygonApocalypse buildings
        /// of the houses team ("PA ...") come first, today's blueprints after them, so the town takes the new ones as
        /// soon as they are merged and builds with the old ones until then.
        /// </summary>
        private static string Resolve(string names)
        {
            string[] options = names.Split('|');
            foreach (string option in options)
                if (option.StartsWith("Victorian") || Blueprint(option) >= 0)
                    return option;
            return options[^1];
        }

        /// <summary>
        /// Like Resolve, but the first option that also fits its lot: no wider than <paramref name="maxWidth"/>, no deeper
        /// than <paramref name="maxDepth"/> (m). The houses team re-makes blueprints and their footprints change; a building
        /// that outgrew its lot gives way to the next option (the last one is taken in any case).
        /// </summary>
        private static string Fit(string names, float maxWidth, float maxDepth)
        {
            string[] options = names.Split('|');
            for (int i = 0; i < options.Length; i++)
            {
                if (!options[i].StartsWith("Victorian") && Blueprint(options[i]) < 0)
                    continue;
                if (Heavy.Contains(options[i]) && s_usedHeavy.Contains(options[i]) && i < options.Length - 1)
                {
                    s_report.Add($"  {options[i]} is a landmark already on the map: the next option");
                    continue;
                }

                Vector2 s = BuildingSize(options[i]);
                if (s.x <= maxWidth + 0.01f && s.y <= maxDepth + 0.01f)
                    return options[i];
                s_report.Add($"  {options[i]} ({s.x:F1} x {s.y:F1} m) does not fit its lot ({maxWidth:F1} x {maxDepth:F1}): the next option");
            }

            return options[^1];
        }

        /// <summary>
        /// The heaviest PolygonApocalypse blueprints at true scale (200k-600k voxels each, the houses team): each stands at
        /// most once on a map, as a landmark.
        /// </summary>
        private static readonly HashSet<string> Heavy = new()
        {
            "PA Factory 01", "PA Office Tower 01", "PA HighRise Large 01", "PA Office Block 01", "PA Supermarket 01",
            "PA Industrial Block 01", "PA HighRise Medium 01", "PA HighRise Medium Ruin 01", "PA Corner Shop 01", "PA Motel 01"
        };

        private static readonly HashSet<string> s_usedHeavy = new();

        private static int Blueprint(string name)
        {
            for (int i = 0; i < VoxelStructure.TownCount; i++)
                if (VoxelStructure.TownName(i) == name)
                    return i;
            return -1;
        }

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

                if (root.name.StartsWith("Tank_") && root.GetComponentInChildren<Rigidbody>() != null)
                    tank = root.transform;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (VoxelAirStrike strike in root.GetComponentsInChildren<VoxelAirStrike>(true))
                strike.enabled = false;
            return tank;
        }

        /// <summary>The tank inside the west barricade, in the main street's eastbound lane; the cameras keep their pose against it.</summary>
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
