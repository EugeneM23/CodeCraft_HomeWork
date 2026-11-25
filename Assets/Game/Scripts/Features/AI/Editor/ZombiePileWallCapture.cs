using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Game.AIKit.Adapters.EditorTools
{
    /// <summary>
    /// Runs the pile-up scene in edit mode at a fixed step (no Play, no window: batchmode with graphics) and saves frames
    /// from its views to Logs/PileCapture, logging the phases and the horde's step cost every two seconds. For looking at
    /// the prototype without the user's editor: <c>-executeMethod Game.AIKit.Adapters.EditorTools.ZombiePileWallCapture.Run</c>.
    /// </summary>
    public static class ZombiePileWallCapture
    {
        private const float STEP = 1f / 60f;
        private const float LENGTH = 44f;
        private static readonly float[] Shots = { 5f, 9f, 13f, 17f, 21f, 26f, 32f, 43f };

        public static void Run()
        {
            Capture();
        }

        /// <summary>The same after rebuilding the scene (its builder's latest layout and defaults).</summary>
        public static void RebuildAndRun()
        {
            ZombiePileWallSceneBuilder.Build();
            Capture();
        }

        private static void Capture()
        {
            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "PileCapture");
            Directory.CreateDirectory(folder);
            foreach (string old in Directory.GetFiles(folder, "*.png"))
                File.Delete(old);

            EditorSceneManager.OpenScene(ZombiePileWallSceneBuilder.SCENE);
            ZombiePileWall driver = Object.FindAnyObjectByType<ZombiePileWall>();
            Camera cam = Camera.main;
            driver.Begin();
            driver.Cull = false;
            driver.Drawing = false;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            var watch = new Stopwatch();
            double stepMs = 0;
            int steps = 0, shot = 0;
            float log = 0f;
            try
            {
                for (float t = 0f; t < LENGTH; t += STEP)
                {
                    watch.Restart();
                    driver.Tick(STEP);
                    driver.CompleteStep(); // the step's own cost (in a game frame it overlaps the render)
                    watch.Stop();
                    stepMs += watch.Elapsed.TotalMilliseconds;
                    steps++;

                    if (t >= log)
                    {
                        log += 2f;
                        for (int w = 0; w < driver.WaveCount; w++)
                        {
                            driver.CountPhases(w, out int g, out int c, out int p, out int s, out int o, out int done);
                            Debug.Log($"PileCapture w{w} t={t:0.0} ground={g} climb={c} pin={p} scale={s} over={o} done={done} step={stepMs / steps:0.000}ms");
                        }
                        stepMs = 0;
                        steps = 0;
                    }

                    if (shot < Shots.Length && t >= Shots[shot])
                    {
                        for (int v = 0; v < driver.ViewCount; v++)
                        {
                            driver.View(v);
                            // Draw the completed step for this view (a still step: dt 0).
                            driver.Drawing = true;
                            driver.Tick(0f);
                            driver.Drawing = false;
                            driver.CompleteStep();
                            cam.targetTexture = rt;
                            cam.Render();
                            RenderTexture.active = rt;
                            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                            tex.Apply();
                            File.WriteAllBytes(Path.Combine(folder, $"t{Shots[shot]:00}_v{v}.png"), tex.EncodeToPNG());
                            cam.targetTexture = null;
                            RenderTexture.active = null;
                        }

                        driver.View(0);
                        shot++;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                driver.End();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }

            Debug.Log("PileCapture done: " + folder);
        }
    }
}
