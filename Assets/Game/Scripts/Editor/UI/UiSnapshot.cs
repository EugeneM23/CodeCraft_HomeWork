using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Renders screen-space canvases to PNG without Play and without a window (batch mode works): each canvas is
    /// switched to Screen Space Camera on a temporary camera that renders into a 1920×1080 texture. Animators are
    /// stepped forward so "In" animations show their end state. For looking at UI prefabs and the pack's demo
    /// scenes from a script: -executeMethod Game.EditorTools.UiSnapshot.Run with env UI_SNAPSHOT_JOBS
    /// ("scene-or-prefab-path=>out.png;..." , a prefab can add "#ChildToShow,Other" to switch children on).
    /// </summary>
    public static class UiSnapshot
    {
        private const int WIDTH = 1920;
        private const int HEIGHT = 1080;

        /// <summary>Rebuilds every UI asset (UiAllBuilder) and then renders the jobs: one batch-mode call.</summary>
        public static void BuildAndRun()
        {
            UiAllBuilder.Build();
            Run();
        }

        public static void Run()
        {
            string jobs = System.Environment.GetEnvironmentVariable("UI_SNAPSHOT_JOBS");
            if (string.IsNullOrEmpty(jobs))
            {
                Debug.LogError($"{nameof(UiSnapshot)}: set UI_SNAPSHOT_JOBS");
                return;
            }

            foreach (string job in jobs.Split(';'))
            {
                string[] parts = job.Split(new[] { "=>" }, System.StringSplitOptions.None);
                if (parts.Length != 2)
                    continue;
                string source = parts[0].Trim();
                string show = null;
                int hash = source.IndexOf('#');
                if (hash >= 0)
                {
                    show = source.Substring(hash + 1);
                    source = source.Substring(0, hash);
                }
                try
                {
                    if (source.EndsWith(".unity"))
                        SnapScene(source, parts[1].Trim());
                    else
                        SnapPrefab(source, show, parts[1].Trim());
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        public static void SnapScene(string scenePath, string outPath)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var roots = new List<GameObject>();
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                roots.Add(go);
            Render(roots, outPath);
        }

        public static void SnapPrefab(string prefabPath, string show, string outPath)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (!string.IsNullOrEmpty(show))
            {
                foreach (string name in show.Split(','))
                {
                    Transform child = FindDeep(instance.transform, name.Trim());
                    if (child == null)
                    {
                        Debug.LogWarning($"{nameof(UiSnapshot)}: no {name} in {prefabPath}");
                        continue;
                    }
                    for (Transform t = child; t != null; t = t.parent)
                        t.gameObject.SetActive(true);
                    // Screens wait hidden for their In animation: show them at their end state.
                    foreach (CanvasGroup group in child.GetComponentsInChildren<CanvasGroup>(true))
                        group.alpha = 1f;
                }
            }
            Render(new List<GameObject> { instance }, outPath);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static void Render(List<GameObject> roots, string outPath)
        {
            GameObject camGo = new("SnapshotCamera");
            Camera camera = camGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.27f, 0.3f, 0.27f, 1f);
            camera.orthographic = true;
            RenderTexture rt = new(WIDTH, HEIGHT, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = rt;

            foreach (GameObject root in roots)
            {
                foreach (Animator animator in root.GetComponentsInChildren<Animator>(false))
                {
                    if (animator.runtimeAnimatorController == null)
                        continue;
                    animator.Rebind();
                    animator.Update(0f);
                    animator.Update(3f);
                }
                foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                {
                    if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace)
                        continue;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 10f;
                }
            }

            Canvas.ForceUpdateCanvases();
            camera.Render();
            Canvas.ForceUpdateCanvases();
            camera.Render();

            foreach (GameObject root in roots)
                foreach (TMPro.TMP_Text text in root.GetComponentsInChildren<TMPro.TMP_Text>(false))
                    if (text.isTextTruncated)
                        Debug.LogWarning($"{nameof(UiSnapshot)}: truncated '{text.text}' {text.name} rect {text.rectTransform.rect.size} preferred {text.GetPreferredValues()} lines {text.textInfo.lineCount}");

            RenderTexture.active = rt;
            Texture2D tex = new(WIDTH, HEIGHT, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, WIDTH, HEIGHT), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath))!);
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            camera.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(camGo);
            Debug.Log($"{nameof(UiSnapshot)}: wrote {outPath}");
        }
    }
}
