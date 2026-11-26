using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.AIKit.Adapters.EditorTools
{
    /// <summary>
    /// Builds the pile-up test scene (Assets/Game/Scenes/Test/ZombiePileWall.unity): flat ground, a long wall 10 m high
    /// (some 4.8 zombies) across the whole map, open ground behind it with the horde's target, a light, a camera with three
    /// views and the <see cref="ZombiePileWall"/> driver. Menu Tools/Horde/Build Zombie Pile Wall Scene, or
    /// <c>-executeMethod Game.AIKit.Adapters.EditorTools.ZombiePileWallSceneBuilder.Build</c>.
    /// </summary>
    public static class ZombiePileWallSceneBuilder
    {
        public const string SCENE = "Assets/Game/Scenes/Test/ZombiePileWall.unity";
        private const string FOLDER = "Assets/Game/Scenes/Test/ZombiePileWall";
        private const string ART = "Assets/Game/Horde/Art/ZombieHordeArtConfig.asset";

        public const float WALL_HEIGHT = 10f;
        /// <summary>Far past the map both ways, so its ends are out of sight (the user: a wider wall).</summary>
        private const float WALL_LENGTH = 200f;
        private const string ROACH_ART = "Assets/Game/Horde/Art/RoachHordeArtConfig.asset";
        private const float ROACH_X = -20f;
        private const float TOWER_HEIGHT = 6f;
        private const float TOWER_DIAMETER = 6f;
        private static readonly Vector2 TOWER_AT = new(20f, -16f);
        private const float WALL_THICKNESS = 6.5f; // the user made it this thick
        private const float MAP_HALF_X = 50f; // wide of the hordes: at the grid's edge a runner could pop up onto the wall
        private const float MAP_HALF_Z = 42f;
        /// <summary>The map runs this far south of the wall: the cockroaches pour in from far off (the user: run to the wall from afar, as the zombies).</summary>
        private const float MAP_SOUTH = 75f;

        [MenuItem("Tools/Horde/Build Zombie Pile Wall Scene")]
        public static void Build()
        {
            Directory.CreateDirectory(FOLDER);
            Material ground = Lit(FOLDER + "/M_PileGround.mat", new Color(0.33f, 0.31f, 0.27f), 0.15f);
            Material wall = Lit(FOLDER + "/M_PileWall.mat", new Color(0.55f, 0.55f, 0.53f), 0.25f);
            Material beacon = Lit(FOLDER + "/M_PileBeacon.mat", new Color(0.9f, 0.15f, 0.08f), 0.4f, new Color(2.2f, 0.25f, 0.05f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Directional Light");
            Light light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.6f;
            light.color = new Color(1f, 0.93f, 0.82f);
            light.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.52f, 0.58f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.66f, 0.7f);
            RenderSettings.fogStartDistance = 50f;
            RenderSettings.fogEndDistance = 115f; // the wall's far ends fade out

            Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(WALL_LENGTH + 40f, 1f, MAP_SOUTH * 2f + 30f), ground);
            // The wall runs past both edges of the map: no way round it.
            Box("Wall", new Vector3(0f, WALL_HEIGHT * 0.5f, 0f), new Vector3(WALL_LENGTH, WALL_HEIGHT, WALL_THICKNESS), wall);

            var target = new GameObject("Target");
            target.transform.position = new Vector3(0f, 0f, 30f);
            GameObject pole = Box("Beacon", new Vector3(0f, 1.5f, 30f), new Vector3(0.4f, 3f, 0.4f), beacon);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(target.transform, true);

            // The tower (the user: a second horde rings a cylinder and climbs onto it): a flat top (a mesh collider, the
            // primitive's capsule would read as a dome), the second wave's target on it.
            GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tower.name = "Tower";
            tower.transform.position = new Vector3(TOWER_AT.x, TOWER_HEIGHT * 0.5f, TOWER_AT.y);
            tower.transform.localScale = new Vector3(TOWER_DIAMETER, TOWER_HEIGHT * 0.5f, TOWER_DIAMETER);
            tower.GetComponent<MeshRenderer>().sharedMaterial = wall;
            Object.DestroyImmediate(tower.GetComponent<Collider>());
            tower.AddComponent<MeshCollider>().convex = true;
            tower.isStatic = true;
            var towerTarget = new GameObject("Tower Target");
            towerTarget.transform.position = new Vector3(TOWER_AT.x, TOWER_HEIGHT, TOWER_AT.y);
            GameObject towerPole = Box("Tower Beacon", new Vector3(TOWER_AT.x, TOWER_HEIGHT + 1f, TOWER_AT.y), new Vector3(0.3f, 2f, 0.3f), beacon);
            Object.DestroyImmediate(towerPole.GetComponent<Collider>());
            towerPole.transform.SetParent(towerTarget.transform, true);

            // The cockroaches' target behind the wall, left of the zombies' (the user: a roach horde next to them, over the wall the same way).
            var roachTarget = new GameObject("Roach Target");
            roachTarget.transform.position = new Vector3(ROACH_X, 0f, 30f);
            GameObject roachPole = Box("Roach Beacon", new Vector3(ROACH_X, 1.5f, 30f), new Vector3(0.4f, 3f, 0.4f), beacon);
            Object.DestroyImmediate(roachPole.GetComponent<Collider>());
            roachPole.transform.SetParent(roachTarget.transform, true);

            var views = new GameObject("Views");
            Transform side = View(views.transform, "View Side", new Vector3(-19f, 9f, -15f), new Vector3(0f, 5f, 0f));
            View(views.transform, "View Behind Horde", new Vector3(2f, 11f, -28f), new Vector3(0f, 5f, 0f));
            View(views.transform, "View Over Wall", new Vector3(11f, 14f, 12f), new Vector3(0f, 5f, -2f));
            View(views.transform, "View Tower", new Vector3(TOWER_AT.x - 13f, 10f, TOWER_AT.y - 13f), new Vector3(TOWER_AT.x, 3f, TOWER_AT.y));
            View(views.transform, "View Tower Back", new Vector3(TOWER_AT.x + 9f, 11f, TOWER_AT.y + 12f), new Vector3(TOWER_AT.x, 3f, TOWER_AT.y));
            View(views.transform, "View Roaches", new Vector3(ROACH_X - 24f, 28f, -24f), new Vector3(ROACH_X, 2f, 10f)); // high enough to see over the wall

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            camGo.transform.SetPositionAndRotation(side.position, side.rotation);

            var driverGo = new GameObject("ZombiePileWall");
            ZombiePileWall driver = driverGo.AddComponent<ZombiePileWall>();
            var so = new SerializedObject(driver);
            so.FindProperty("art").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(ART);
            SerializedProperty waves = so.FindProperty("waves");
            waves.arraySize = 3;
            Wave(waves.GetArrayElementAtIndex(0), "Wall horde", 1200, 350f, new Vector3(0f, 0f, -30f), new Vector2(18f, 22f), target.transform);
            Wave(waves.GetArrayElementAtIndex(1), "Tower horde", 600, 220f, new Vector3(TOWER_AT.x, 0f, -37f), new Vector2(12f, 8f),
                towerTarget.transform);
            SerializedProperty roaches = waves.GetArrayElementAtIndex(2);
            Wave(roaches, "Roach horde", 3500, 700f, new Vector3(ROACH_X, 0f, -60f), new Vector2(18f, 22f), roachTarget.transform); // far back: they run to the wall (the user saw them appear by it)
            // SandboxRoaches' cockroach (0.7 of its size, quick, light), its body a smaller share of the heap than a zombie's.
            roaches.FindPropertyRelative("art").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Object>(ROACH_ART);
            roaches.FindPropertyRelative("renderScale").floatValue = 0.7f;
            roaches.FindPropertyRelative("speed").floatValue = 6f;
            roaches.FindPropertyRelative("radius").floatValue = 0.28f;
            roaches.FindPropertyRelative("health").floatValue = 12f;
            roaches.FindPropertyRelative("layerHeight").floatValue = 0.7f;
            roaches.FindPropertyRelative("bodiesPerSquareMetre").floatValue = 2.4f; // dense inside (the user: it looked empty within)
            roaches.FindPropertyRelative("tryTime").floatValue = 0.2f; // a fifth of a second up the bare wall, then off it (the user)
            roaches.FindPropertyRelative("swarm").boolValue = true;
            // Their run as in the sandbox (SandboxRoaches): a share snake along, 0.9 m apart, up walls at 4.5 m/s.
            roaches.FindPropertyRelative("weave").floatValue = 0.4f;
            roaches.FindPropertyRelative("separation").floatValue = 0.9f;
            roaches.FindPropertyRelative("scaleSpeed").floatValue = 4.5f;
            // A soft, wide mound (the user), lower: a cockroach runs the last 4 m up the wall from its top.
            roaches.FindPropertyRelative("rampRun").floatValue = 1.0f;
            roaches.FindPropertyRelative("scaleReach").floatValue = 1.5f; // a body length up the wall from the mound's top
            roaches.FindPropertyRelative("heapCell").floatValue = 1f;
            so.FindProperty("viewCamera").objectReferenceValue = cam;
            so.FindProperty("mapMin").vector2Value = new Vector2(-MAP_HALF_X, -MAP_SOUTH);
            so.FindProperty("mapMax").vector2Value = new Vector2(MAP_HALF_X, MAP_HALF_Z);
            SerializedProperty list = so.FindProperty("cameraViews");
            list.arraySize = views.transform.childCount;
            for (int v = 0; v < views.transform.childCount; v++)
                list.GetArrayElementAtIndex(v).objectReferenceValue = views.transform.GetChild(v);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, SCENE);
            AssetDatabase.SaveAssets();
            Debug.Log("ZombiePileWall: scene built at " + SCENE);
        }

        private static void Wave(SerializedProperty wave, string name, int count, float rate, Vector3 spawn, Vector2 size, Transform target)
        {
            wave.FindPropertyRelative("name").stringValue = name;
            wave.FindPropertyRelative("count").intValue = count;
            wave.FindPropertyRelative("spawnRate").floatValue = rate;
            wave.FindPropertyRelative("spawnCenter").vector3Value = spawn;
            wave.FindPropertyRelative("spawnSize").vector2Value = size;
            wave.FindPropertyRelative("target").objectReferenceValue = target;
        }

        private static GameObject Box(string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = at;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        private static Transform View(Transform parent, string name, Vector3 at, Vector3 lookAt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(lookAt - at));
            return go.transform;
        }

        private static Material Lit(string path, Color color, float smoothness, Color emission = default)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
