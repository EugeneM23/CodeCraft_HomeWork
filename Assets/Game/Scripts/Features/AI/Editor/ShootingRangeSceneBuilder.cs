using System.Collections.Generic;
using System.Text;
using Game.Voxels;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.AIKit.Adapters.EditorTools
{
    /// <summary>
    /// Builds the shooting range (Assets/Game/Scenes/Test/ShootingRange.unity) from the voxel sandbox: the same tank,
    /// camera, HUD and voxel ground, but flat (no streets, no house pads), with no houses, towers, ramps or dummies; the
    /// tank at the south edge looking north and a <see cref="ShootingRange"/> ahead of it with standing zombies.
    /// Menu Tools/Horde/Build Shooting Range Scene, or
    /// <c>-executeMethod Game.AIKit.Adapters.EditorTools.ShootingRangeSceneBuilder.Build</c>.
    /// </summary>
    public static class ShootingRangeSceneBuilder
    {
        public const string SCENE = "Assets/Game/Scenes/Test/ShootingRange.unity";
        private const string SOURCE = "Assets/Game/Voxels/Scenes/VoxelSandbox.unity";

        /// <summary>Where the tank stands (XZ), looking along +Z.</summary>
        private static readonly Vector2 TANK_AT = new(0f, -30f);

        /// <summary>Roots of the sandbox's town and props, gone on the range.</summary>
        private static readonly string[] DropRoots =
        {
            "<Town>", "<SimplePolyTown>", "<SimplePolyOriginals>", "<Ramps>", "Pools", "Pool_AudioSource", "Tower_A", "Tower_B"
        };

        [MenuItem("Tools/Horde/Build Shooting Range Scene")]
        public static void Build()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE) != null)
                AssetDatabase.DeleteAsset(SCENE);
            if (!AssetDatabase.CopyAsset(SOURCE, SCENE))
            {
                Debug.LogError($"ShootingRange: could not copy {SOURCE} to {SCENE}.");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

            foreach (GameObject root in scene.GetRootGameObjects())
                if (System.Array.IndexOf(DropRoots, root.name) >= 0)
                    Object.DestroyImmediate(root);

            // Houses, towers and anything else voxel-built (the ground is a VoxelTerrain, not a VoxelStructure).
            foreach (VoxelStructure structure in Object.FindObjectsByType<VoxelStructure>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (structure != null && structure.GetComponentInParent<VoxelTerrainSettings>(true) == null)
                    Object.DestroyImmediate(Root(structure.gameObject));

            // Tank dummies (targets of the sandbox).
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                if (!string.IsNullOrEmpty(path) && path.Contains("TankDummy"))
                    Object.DestroyImmediate(root);
            }

            FlattenGround();

            TankInstaller tank = Object.FindFirstObjectByType<TankInstaller>();
            Vector3 tankAt = new(TANK_AT.x, 0f, TANK_AT.y);
            if (tank != null)
            {
                Transform t = tank.transform.root;
                Vector3 oldAt = t.position;
                Quaternion oldTurn = t.rotation;
                tankAt.y = oldAt.y;
                t.SetPositionAndRotation(tankAt, Quaternion.identity);

                // The camera rigs keep their pose to the tank as the sandbox had it (the orbit takes it from the scene).
                Quaternion turn = Quaternion.Inverse(oldTurn);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentInChildren<Camera>(true) == null || root.transform == t)
                        continue;
                    Transform r = root.transform;
                    r.SetPositionAndRotation(tankAt + turn * (r.position - oldAt), turn * r.rotation);

                    // Then round the tank so the view looks down the range (+Z), from behind.
                    Camera view = root.GetComponentInChildren<Camera>(true);
                    Vector3 flat = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up);
                    if (flat.sqrMagnitude > 1e-4f)
                        r.RotateAround(tankAt, Vector3.up, Vector3.SignedAngle(flat, Vector3.forward, Vector3.up));
                }
            }
            else
            {
                Debug.LogWarning("ShootingRange: no tank in the copied sandbox.");
            }

            var range = new GameObject("[ShootingRange]");
            range.transform.SetPositionAndRotation(new Vector3(tankAt.x, 0f, tankAt.z), Quaternion.identity);
            range.AddComponent<ShootingRange>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            var roots = new StringBuilder("ShootingRange: built ").Append(SCENE).Append(". Roots:");
            foreach (GameObject root in scene.GetRootGameObjects())
                roots.Append(' ').Append(root.name).Append(';');
            Debug.Log(roots.ToString());
        }

        private static GameObject Root(GameObject go)
        {
            // The outermost object that holds only this structure (a house prefab's root), not a shared parent like <Town>.
            Transform t = go.transform;
            while (t.parent != null && t.parent.GetComponentsInChildren<VoxelStructure>(true).Length == 1 && !t.parent.name.StartsWith("<"))
                t = t.parent;
            return t.gameObject;
        }

        private static void FlattenGround()
        {
            foreach (VoxelTerrainSettings settings in Object.FindObjectsByType<VoxelTerrainSettings>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(settings);
                Clear(so, "_streets");
                Clear(so, "_streetWidths");
                Clear(so, "_paved");
                Clear(so, "_pavedKinds");
                Clear(so, "_pads");
                SerializedProperty amplitude = so.FindProperty("_shape.Amplitude");
                if (amplitude != null)
                    amplitude.floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void Clear(SerializedObject so, string name)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null && p.isArray)
                p.ClearArray();
        }
    }
}
