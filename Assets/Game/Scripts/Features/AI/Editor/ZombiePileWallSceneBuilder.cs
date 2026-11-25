using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Game.AIKit.Adapters.EditorTools
{
    /// <summary>
    /// Builds the pile-up test scene (Assets/Game/Scenes/Test/ZombiePileWall.unity): flat ground, a long wall 7 m high
    /// (some 3.4 zombies) across the whole map, open ground behind it with the horde's target, a light, a camera with three
    /// views and the <see cref="ZombiePileWall"/> driver. Menu Tools/Horde/Build Zombie Pile Wall Scene, or
    /// <c>-executeMethod Game.AIKit.Adapters.EditorTools.ZombiePileWallSceneBuilder.Build</c>.
    /// </summary>
    public static class ZombiePileWallSceneBuilder
    {
        public const string SCENE = "Assets/Game/Scenes/Test/ZombiePileWall.unity";
        private const string FOLDER = "Assets/Game/Scenes/Test/ZombiePileWall";
        private const string ART = "Assets/Game/Horde/Art/ZombieHordeArtConfig.asset";

        public const float WALL_HEIGHT = 7f;
        private const float WALL_THICKNESS = 1.2f;
        private const float MAP_HALF_X = 30f;
        private const float MAP_HALF_Z = 42f;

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
            RenderSettings.fogStartDistance = 60f;
            RenderSettings.fogEndDistance = 160f;

            Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(MAP_HALF_X * 2f + 40f, 1f, MAP_HALF_Z * 2f + 40f), ground);
            // The wall runs past both edges of the map: no way round it.
            Box("Wall", new Vector3(0f, WALL_HEIGHT * 0.5f, 0f), new Vector3(MAP_HALF_X * 2f + 20f, WALL_HEIGHT, WALL_THICKNESS), wall);

            var target = new GameObject("Target");
            target.transform.position = new Vector3(0f, 0f, 30f);
            GameObject pole = Box("Beacon", new Vector3(0f, 1.5f, 30f), new Vector3(0.4f, 3f, 0.4f), beacon);
            Object.DestroyImmediate(pole.GetComponent<Collider>());
            pole.transform.SetParent(target.transform, true);

            var views = new GameObject("Views");
            Transform side = View(views.transform, "View Side", new Vector3(-15f, 6.5f, -11f), new Vector3(0f, 3.2f, 0f));
            View(views.transform, "View Behind Horde", new Vector3(2f, 9f, -25f), new Vector3(0f, 3.5f, 0f));
            View(views.transform, "View Over Wall", new Vector3(10f, 10f, 10f), new Vector3(0f, 4f, -2f));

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
            so.FindProperty("target").objectReferenceValue = target.transform;
            so.FindProperty("viewCamera").objectReferenceValue = cam;
            so.FindProperty("mapMin").vector2Value = new Vector2(-MAP_HALF_X, -MAP_HALF_Z);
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
