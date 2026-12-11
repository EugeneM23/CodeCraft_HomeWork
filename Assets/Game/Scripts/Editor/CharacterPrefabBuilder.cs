using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Builds the character's and the camera's prefabs.</summary>
    public static class CharacterPrefabBuilder
    {
        public const string CHARACTER_PATH = "Assets/Game/Prefabs/Character/Character_01.prefab";
        public const string CAMERA_PATH = "Assets/Game/Prefabs/Cameras/ThirdPersonCamera_01.prefab";

        /// <summary>
        /// The character. With an animator controller it wears the humanoid model (CharacterAnimationBuilder) and
        /// hides the capsule look; without one it is the capsule.
        /// </summary>
        public static GameObject BuildCharacter(Material material, CharacterMotorConfig config, RuntimeAnimatorController animation)
        {
            int layer = LayerMask.NameToLayer("Character");
            GameObject root = new("Character_01") { layer = layer };

            Rigidbody body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = config.radius;
            capsule.height = config.standHeight;
            capsule.center = new Vector3(0f, config.standHeight * 0.5f, 0f);

            Transform visual = new GameObject("Visual") { layer = layer }.transform;
            visual.SetParent(root.transform, false);
            AddLook(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, config.standHeight * 0.5f, 0f),
                new Vector3(config.radius * 2f, config.standHeight * 0.5f, config.radius * 2f), material, layer);
            AddLook(visual, PrimitiveType.Cube, "Nose", new Vector3(0f, config.standHeight - 0.35f, config.radius),
                new Vector3(0.15f, 0.15f, 0.3f), material, layer);

            Transform pivot = new GameObject("CameraPivot") { layer = layer }.transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, config.standHeight - config.pivotBelowTop, 0f);

            CharacterInstaller installer = root.AddComponent<CharacterInstaller>();
            EntityWiring.SetReference(installer, "_body", body);
            EntityWiring.SetReference(installer, "_capsule", capsule);
            EntityWiring.SetReference(installer, "_cameraPivot", pivot);
            EntityWiring.SetReference(installer, "_visual", visual);
            EntityWiring.SetReference(installer, "_config", config);

            if (animation == null)
            {
                EntityWiring.AddEntity(root, installer);
            }
            else
            {
                visual.gameObject.SetActive(false);
                Animator animator = AddModel(root.transform, animation, layer);
                CharacterAnimationInstaller animationInstaller = root.AddComponent<CharacterAnimationInstaller>();
                EntityWiring.SetReference(animationInstaller, "_animator", animator);
                EntityWiring.SetFloat(animationInstaller, "_runClipSpeed", CharacterAnimationBuilder.RUN_CLIP_SPEED);
                EntityWiring.AddEntity(root, installer, animationInstaller);
            }

            return Save(root, CHARACTER_PATH);
        }

        // The humanoid model as the character's look: plays in place, never culled, on the Character layer.
        private static Animator AddModel(Transform root, RuntimeAnimatorController animation, int layer)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterAnimationBuilder.MODEL_PATH);
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source, root);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = layer;

            Animator animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = animation;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimationBuilder.MODEL_PATH).OfType<Avatar>().First();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return animator;
        }

        public static GameObject BuildCamera(ThirdPersonCameraConfig config)
        {
            GameObject root = new("ThirdPersonCamera_01") { tag = "MainCamera" };
            Camera camera = root.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.fieldOfView = 60f;
            root.AddComponent<AudioListener>();

            ThirdPersonCameraInstaller installer = root.AddComponent<ThirdPersonCameraInstaller>();
            EntityWiring.SetReference(installer, "_lens", camera);
            EntityWiring.SetReference(installer, "_config", config);
            EntityWiring.AddEntity(root, installer);

            return Save(root, CAMERA_PATH);
        }

        private static void AddLook(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale,
            Material material, int layer)
        {
            GameObject look = GameObject.CreatePrimitive(shape);
            look.name = name;
            look.layer = layer;
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(parent, false);
            look.transform.localPosition = position;
            look.transform.localScale = scale;
            look.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
