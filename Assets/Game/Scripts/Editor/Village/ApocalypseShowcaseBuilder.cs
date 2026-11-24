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
    /// A showcase of every PolygonApocalypse building redrawn as our voxel blueprint (the user: «Дома из Полигон
    /// Апокалипсиса нужно переработать в нашем воксельном стиле и сделать разрушаемыми»): the sandbox with its houses
    /// taken out, rows of streets, at each place our voxel house at the street and the pack's original behind it at its
    /// own size, the tank at the start of the first street. The village is full, so they get a scene of their own.
    /// The sandbox's voxel ground stays in the middle; a plain flat ground round it carries the rows. Without the pack
    /// (not in git) the originals are left out.
    /// </summary>
    public static partial class VillageBlockoutBuilder
    {
        public const string SHOWCASE_PATH = "Assets/Game/Scenes/Levels/Village/ApocalypseShowcase.unity";

        private const float ROW_WIDTH = 120f;   // m of street a row runs along
        private const float PAIR_GAP = 3f;      // m between two places along a row
        private const float BACK_GAP = 2.5f;    // m between our house and the original behind it
        private const float STREET = 12f;       // m of street in front of a row

        [MenuItem("Tools/Village/Build Apocalypse Showcase")]
        public static void BuildShowcase()
        {
            EnsureFolder(Path.GetDirectoryName(SHOWCASE_PATH)!.Replace('\\', '/'));
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SHOWCASE_PATH) != null)
            {
                File.Copy(SANDBOX_SCENE, SHOWCASE_PATH, true);
                AssetDatabase.ImportAsset(SHOWCASE_PATH, ImportAssetOptions.ForceUpdate);
            }
            else
                AssetDatabase.CopyAsset(SANDBOX_SCENE, SHOWCASE_PATH);
            Scene scene = EditorSceneManager.OpenScene(SHOWCASE_PATH, OpenSceneMode.Single);
            Transform tank = StripSandbox(scene, TownRemovedRoots);

            // Every other building, wall and tree of the sandbox out: the ground stays.
            foreach (GameObject r in scene.GetRootGameObjects())
            foreach (VoxelStructure s in r.GetComponentsInChildren<VoxelStructure>(true))
                if (s != null && s.Kind != VoxelStructure.Shape.Ground)
                    Object.DestroyImmediate(s.gameObject);

            var root = new GameObject("<ApocalypseShowcase>").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            Transform ours = Group(root, "Voxel");
            Transform originals = Group(root, "Originals");
            var report = new List<string>();

            // Every PolygonApocalypse blueprint (28 on: the baked pack buildings and the high-rise kit put together).
            var items = new List<(int blueprint, string pack)>(VoxelStructure.ApocalypseModels);

            float x0 = -40f, x = x0, z = -30f, rowDepth = 0f, maxX = x0;
            foreach ((int bp, string pack) in items)
            {
                Vector3Int size = VoxelStructure.TownSize(bp);
                var foot = new Vector2(size.x * 0.1f, size.z * 0.1f);

                GameObject original = null;
                Vector2 orig = Vector2.zero;
                Bounds ob = default;
                bool havePieces = true;
                foreach (var (piece, _) in ApocalypseModelBaker.Pieces(pack))
                    havePieces &= AssetDatabase.LoadAssetAtPath<GameObject>(APOCALYPSE_PREFABS + piece + ".prefab") != null;
                if (havePieces)
                {
                    original = new GameObject(pack);
                    SceneManager.MoveGameObjectToScene(original, scene);
                    foreach ((string piece, float py) in ApocalypseModelBaker.Pieces(pack))
                    {
                        var part = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(APOCALYPSE_PREFABS + piece + ".prefab"), scene);
                        part.transform.SetParent(original.transform, false);
                        part.transform.localPosition = new Vector3(0f, py, 0f);
                    }
                    original.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
                    bool first = true;
                    foreach (Renderer r in original.GetComponentsInChildren<Renderer>())
                    {
                        if (first) { ob = r.bounds; first = false; }
                        else ob.Encapsulate(r.bounds);
                    }
                    orig = new Vector2(ob.size.x, ob.size.z);
                }

                float width = Mathf.Max(foot.x, orig.x);
                if (x + width > x0 + ROW_WIDTH)
                {
                    x = x0;
                    z += rowDepth + STREET;
                    rowDepth = 0f;
                }

                float cx = x + width * 0.5f;
                var go = new GameObject(VoxelStructure.TownName(bp).Replace(" ", "") + "_Showcase");
                go.transform.SetParent(ours, false);
                go.transform.position = new Vector3(cx, 0f, z + foot.y * 0.5f);
                var s = go.AddComponent<VoxelStructure>();
                var so = new SerializedObject(s);
                so.FindProperty("_shape").enumValueIndex = (int)VoxelStructure.Shape.Town;
                so.FindProperty("_size").vector3IntValue = size;
                so.FindProperty("_seed").intValue = 100 + bp;
                so.FindProperty("_blueprint").intValue = bp;
                so.ApplyModifiedPropertiesWithoutUndo();

                float depth = foot.y;
                if (original != null)
                {
                    // Behind ours, its front (turned to -Z as ours) toward the street.
                    float oz = z + foot.y + BACK_GAP + orig.y * 0.5f;
                    original.transform.SetParent(originals, true);
                    original.transform.position = new Vector3(cx, 0f, oz) - new Vector3(ob.center.x, 0f, ob.center.z);
                    original.name = pack + "_Original";
                    UrpMaterials(original);
                    depth += BACK_GAP + orig.y;
                }

                report.Add($"{bp} {VoxelStructure.TownName(bp)} ({pack}) at ({cx:F1}, {z + foot.y * 0.5f:F1}) {foot.x:F1} x {foot.y:F1} m"
                           + (original != null ? $", original {orig.x:F1} x {orig.y:F1} m" : ", no original (no pack)"));
                rowDepth = Mathf.Max(rowDepth, depth);
                x += width + PAIR_GAP;
                maxX = Mathf.Max(maxX, x);
            }

            // A plain flat ground under the rows round the sandbox's voxel ground, a hair lower so the voxels show on top.
            float zMax = z + rowDepth + 10f, xMin = x0 - 25f, xMax = maxX + 10f, zMin = -30f - STREET - 10f;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "ShowcaseGround";
            ground.transform.SetParent(root, false);
            ground.transform.position = new Vector3((xMin + xMax) * 0.5f, -0.52f, (zMin + zMax) * 0.5f);
            ground.transform.localScale = new Vector3(xMax - xMin, 1f, zMax - zMin);
            ground.GetComponent<Renderer>().sharedMaterial = GroundMaterial();
            foreach ((string n, Vector3 c, Vector3 sz) in new[]
                     {
                         ("Border_N", new Vector3((xMin + xMax) * 0.5f, 2f, zMax), new Vector3(xMax - xMin, 4f, 0.5f)),
                         ("Border_S", new Vector3((xMin + xMax) * 0.5f, 2f, zMin), new Vector3(xMax - xMin, 4f, 0.5f)),
                         ("Border_E", new Vector3(xMax, 2f, (zMin + zMax) * 0.5f), new Vector3(0.5f, 4f, zMax - zMin)),
                         ("Border_W", new Vector3(xMin, 2f, (zMin + zMax) * 0.5f), new Vector3(0.5f, 4f, zMax - zMin))
                     })
            {
                var b = new GameObject(n);
                b.transform.SetParent(root, false);
                b.transform.position = c;
                b.AddComponent<BoxCollider>().size = sz;
            }

            // The tank at the west end of the first street, facing along it.
            if (tank != null)
                PlaceTankAt(scene, tank, new Vector3(x0 - 12f, 0f, -30f - STREET * 0.5f), 90f);

            EditorSceneManager.SaveScene(scene, SHOWCASE_PATH);
            AssetDatabase.SaveAssets();
            string text = $"[Village] Apocalypse showcase: {items.Count} places, ground x {xMin:F0}..{xMax:F0}, z {zMin:F0}..{zMax:F0}\n  " + string.Join("\n  ", report);
            Debug.Log(text);
            File.WriteAllText(Path.Combine("Logs", "apocalypse-showcase.txt"), text);
        }

        private static Material GroundMaterial()
        {
            string path = APOCALYPSE_MATERIALS + "/MT_ShowcaseGround.mat";
            EnsureFolder(APOCALYPSE_MATERIALS);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.26f));
            m.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>As PlaceTank, at a given spot and heading: the cameras keep their pose against the tank.</summary>
        private static void PlaceTankAt(Scene scene, Transform tank, Vector3 at, float yaw)
        {
            Vector3 oldPosition = tank.position;
            Quaternion turn = Quaternion.Euler(0f, yaw - tank.eulerAngles.y, 0f);
            Vector3 newPosition = new(at.x, oldPosition.y + SPAWN_LIFT, at.z);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (System.Array.IndexOf(CameraRoots, root.name) < 0)
                    continue;
                Transform rig = root.transform;
                rig.SetPositionAndRotation(newPosition + turn * (rig.position - oldPosition), turn * rig.rotation);
            }

            tank.SetPositionAndRotation(newPosition, turn * tank.rotation);
        }
    }
}
