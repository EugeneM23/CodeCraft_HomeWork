using System.IO;
using Atomic.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the character sandbox from nothing: materials, configs (only if missing, so tuning survives), input
    /// actions, the character's and the camera's prefabs, and the CharacterSandbox scene of plain boxes.
    /// </summary>
    public static class CharacterSandboxBuilder
    {
        public const string SCENE_PATH = "Assets/Game/Scenes/CharacterSandbox.unity";
        private const string MATERIALS = "Assets/Game/Materials/Sandbox";
        private const string CONFIGS = "Assets/Game/Configs";
        private const string MOTOR_CONFIG_PATH = CONFIGS + "/HeroMotorConfig.asset";
        private const string CAMERA_CONFIG_PATH = CONFIGS + "/HeroCameraConfig.asset";

        [MenuItem("Tools/Character/Build Sandbox")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CharacterSandboxBuilder] Stop Play before building the sandbox.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildAll();
        }

        /// <summary>For -batchmode -executeMethod: no dialogs.</summary>
        public static void BuildBatch() => BuildAll();

        /// <summary>For a script in the live editor: refuses instead of asking, so no modal dialog blocks it.</summary>
        public static string BuildIfClean()
        {
            if (EditorApplication.isPlaying)
                return "refused: playing";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return $"refused: unsaved scene {SceneManager.GetSceneAt(i).path}";

            BuildAll();
            return "built";
        }

        private static void BuildAll()
        {
            foreach (string folder in new[] { MATERIALS, CONFIGS, "Assets/Game/Prefabs/Character", "Assets/Game/Prefabs/Cameras", "Assets/Game/Scenes" })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            SandboxMaterials materials = new(
                MaterialAsset("MT_Ground", new Color(0.55f, 0.56f, 0.58f)),
                MaterialAsset("MT_Ramp", new Color(0.45f, 0.6f, 0.75f)),
                MaterialAsset("MT_Platform", new Color(0.95f, 0.55f, 0.2f)),
                MaterialAsset("MT_Prop", new Color(0.6f, 0.42f, 0.25f)),
                MaterialAsset("MT_Character", new Color(0.2f, 0.45f, 0.95f)));

            LayerMask solid = ~LayerMask.GetMask("Character");
            CharacterMotorConfig motor = ConfigAsset<CharacterMotorConfig>(MOTOR_CONFIG_PATH, config => config.collisionMask = solid);
            ThirdPersonCameraConfig cameraConfig = ConfigAsset<ThirdPersonCameraConfig>(CAMERA_CONFIG_PATH, config => config.collisionMask = solid);
            CameraShakeConfig[] shakePresets = CameraShakePresetBuilder.Build();
            if (cameraConfig.shakePresets == null || cameraConfig.shakePresets.Length == 0)
            {
                cameraConfig.shakePresets = shakePresets;
                EditorUtility.SetDirty(cameraConfig);
            }

            PlayerControlsBuilder.Build();
            RuntimeAnimatorController animation = CharacterAnimationBuilder.Build();
            GameObject characterPrefab = CharacterPrefabBuilder.BuildCharacter(materials.character, motor, animation);
            GameObject cameraPrefab = CharacterPrefabBuilder.BuildCamera(cameraConfig);
            AssetDatabase.SaveAssets();

            BuildScene(materials, characterPrefab, cameraPrefab);
            Debug.Log($"[CharacterSandboxBuilder] Built {SCENE_PATH}.");
        }

        private static void BuildScene(SandboxMaterials materials, GameObject characterPrefab, GameObject cameraPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddSun();
            SandboxGeometryBuilder.Build(materials);

            GameObject character = (GameObject)PrefabUtility.InstantiatePrefab(characterPrefab);
            character.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            GameObject camera = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab);
            camera.transform.position = new Vector3(0.35f, 2.6f, -4f);
            EntityWiring.SetReference(camera.GetComponent<ThirdPersonCameraInstaller>(), "_subject",
                character.GetComponent<MonoEntity>());

            AddInputBridge(character.GetComponent<MonoEntity>(), camera.GetComponent<MonoEntity>());
            AddShakePresetKeys(camera.GetComponent<MonoEntity>());

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE_PATH, true) };
        }

        private static void AddShakePresetKeys(MonoEntity camera)
        {
            GameObject keys = new("CameraShakePresets");
            EntityWiring.SetReference(keys.AddComponent<ShakePresetHotkeysBridge>(), "_camera", camera);
            EntityWiring.SetReference(keys.AddComponent<ShakePresetLabelView>(), "_camera", camera);
        }

        private static void AddSun()
        {
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void AddInputBridge(MonoEntity character, MonoEntity camera)
        {
            PlayerInputBridge bridge = new GameObject("PlayerInput").AddComponent<PlayerInputBridge>();
            EntityWiring.SetReference(bridge, "_character", character);
            EntityWiring.SetReference(bridge, "_camera", camera);
            EntityWiring.SetReference(bridge, "_move", PlayerControlsBuilder.Find("Move"));
            EntityWiring.SetReference(bridge, "_look", PlayerControlsBuilder.Find("Look"));
            EntityWiring.SetReference(bridge, "_jump", PlayerControlsBuilder.Find("Jump"));
            EntityWiring.SetReference(bridge, "_sprint", PlayerControlsBuilder.Find("Sprint"));
            EntityWiring.SetReference(bridge, "_crouch", PlayerControlsBuilder.Find("Crouch"));
            EntityWiring.SetReference(bridge, "_attack", PlayerControlsBuilder.Find("Attack"));
        }

        private static Material MaterialAsset(string name, Color color)
        {
            string path = $"{MATERIALS}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T ConfigAsset<T>(string path, System.Action<T> setUpNew) where T : ScriptableObject
        {
            T config = AssetDatabase.LoadAssetAtPath<T>(path);
            if (config != null)
                return config;

            config = ScriptableObject.CreateInstance<T>();
            setUpNew(config);
            AssetDatabase.CreateAsset(config, path);
            return config;
        }
    }
}
