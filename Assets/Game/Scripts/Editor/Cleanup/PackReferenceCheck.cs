using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// The project tidy-up check (the user, 2026-11-25: the game works only with its own copies of pack assets):
    /// opens every scene of the game and every prefab under Assets/Game and lists missing scripts, missing prefabs,
    /// missing object references, renderers without a material and materials drawn pink (a broken or unsupported
    /// shader). Writes Logs/pack-reference-check.txt. GUID references into the packs are found by
    /// Tools/Cleanup/check-pack-refs.sh outside Unity.
    /// Batch: Unity.exe -batchmode -projectPath . -executeMethod Game.EditorTools.PackReferenceCheck.RunBatch
    /// </summary>
    public static class PackReferenceCheck
    {
        private const string REPORT = "Logs/pack-reference-check.txt";

        [MenuItem("Tools/Cleanup/Check Scenes And Prefabs")]
        public static void Run() => Check(out _);

        public static void RunBatch()
        {
            int problems;
            try
            {
                ReimportStaleScripts();
                Check(out problems);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                problems = -1;
            }
            EditorApplication.Exit(problems == 0 ? 0 : 1);
        }

        /// <summary>
        /// A Library copied from another checkout can keep scripts whose class Unity no longer resolves (they show
        /// as missing scripts though the code compiles): each such script is imported again.
        /// </summary>
        public static void ReimportStaleScripts()
        {
            int n = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".cs"))
                    continue;
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script == null || script.GetClass() != null)
                    continue;
                string text = script.text;
                if (!text.Contains("MonoBehaviour") && !text.Contains("ScriptableObject") && !text.Contains("MonoEntity"))
                    continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                n++;
            }
            Debug.Log($"[PackReferenceCheck] re-imported {n} scripts without a class");
        }

        /// <summary>The pack originals placed for comparison, taken out of the scenes (one-off, re-runnable).</summary>
        public static void RemovePackOriginals()
        {
            RemoveIn("Assets/Game/Scenes/Levels/Village/ApocalypseShowcase.unity", "<ApocalypseShowcase>/Originals");
            RemoveIn("Assets/Game/Voxels/Scenes/VoxelSandbox.unity", "<SimplePolyOriginals>");
        }

        public static void RemovePackOriginalsBatch()
        {
            RemovePackOriginals();
            EditorApplication.Exit(0);
        }

        private static void RemoveIn(string scenePath, string objectPath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int removed = 0;
            string[] parts = objectPath.Split('/');
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != parts[0])
                    continue;
                Transform t = root.transform;
                for (int i = 1; i < parts.Length && t != null; i++)
                    t = t.Find(parts[i]);
                if (t == null)
                    continue;
                Object.DestroyImmediate(t.gameObject);
                removed++;
            }
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[PackReferenceCheck] {scenePath}: removed {removed} x {objectPath}");
        }

        private static void Check(out int problems)
        {
            var report = new StringBuilder();
            problems = 0;

            var scenes = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains("/Tests/"))
                    scenes.Add(path);
            }

            foreach (string path in scenes)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var found = new List<string>();
                foreach (GameObject root in scene.GetRootGameObjects())
                    CheckTree(root, found);
                problems += Report(report, path, found);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = PrefabUtility.LoadPrefabContents(path);
                var found = new List<string>();
                CheckTree(prefab, found);
                PrefabUtility.UnloadPrefabContents(prefab);
                problems += Report(report, path, found);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                string why = Pink(m);
                if (why != null)
                    problems += Report(report, path, new List<string> { why });
            }

            report.Insert(0, $"[PackReferenceCheck] {scenes.Count} scenes, prefabs and materials under Assets/Game: {problems} problems\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText(REPORT, report.ToString());
            Debug.Log(report.ToString());
        }

        private static int Report(StringBuilder report, string path, List<string> found)
        {
            if (found.Count == 0)
                return 0;
            report.AppendLine(path);
            foreach (string f in found)
                report.AppendLine("  " + f);
            return found.Count;
        }

        private static void CheckTree(GameObject root, List<string> found)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject go = t.gameObject;
                string name = Path(t);
                if (PrefabUtility.IsPrefabAssetMissing(go))
                    found.Add($"{name}: missing prefab");
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (missing > 0)
                    found.Add($"{name}: {missing} missing script(s)");

                foreach (Component c in go.GetComponents<Component>())
                {
                    if (c == null)
                        continue;
                    var so = new SerializedObject(c);
                    SerializedProperty p = so.GetIterator();
                    while (p.Next(true))
                    {
                        if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue != null)
                            continue;
#pragma warning disable CS0618
                        if (p.objectReferenceInstanceIDValue != 0)
#pragma warning restore CS0618
                            found.Add($"{name}: {c.GetType().Name}.{p.propertyPath} is missing");
                    }

                    if (c is Renderer r && !(c is ParticleSystemRenderer { enabled: false }))
                        foreach (Material m in r.sharedMaterials)
                        {
                            string why = m == null ? (r is ParticleSystemRenderer ? null : "no material") : Pink(m);
                            if (why != null)
                                found.Add($"{name}: {r.GetType().Name} {why}");
                        }
                }
            }
        }

        private static string Pink(Material m)
        {
            if (m == null)
                return null;
            Shader s = m.shader;
            if (s == null || s.name == "Hidden/InternalErrorShader")
                return $"material {m.name}: broken shader (pink)";
            if (!s.isSupported)
                return $"material {m.name}: shader {s.name} not supported (pink)";
            return null;
        }

        private static string Path(Transform t)
        {
            string p = t.name;
            for (Transform a = t.parent; a != null; a = a.parent)
                p = a.name + "/" + p;
            return p;
        }
    }
}
