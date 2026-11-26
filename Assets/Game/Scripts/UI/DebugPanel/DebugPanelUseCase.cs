using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    /// <summary>
    /// The debug panel's rules behind <see cref="DebugPanel"/>: where it is allowed, the smoothed frame time, which tab
    /// shows, reading and changing entries without letting a broken entry break the panel, and the rows' texts. Taking
    /// the gameplay input and the cursor while open is <see cref="ScreenNavigationUseCase"/>.
    /// </summary>
    public static class DebugPanelUseCase
    {
        /// <summary>Scenes of the voxel sandbox: a release build allows the panel only there.</summary>
        private static readonly string[] SandboxScenes = { "VoxelSandbox", "VoxelSandbox_Level", "VillageBlockout", "TestTown" };

        /// <summary>Share of a new frame in the smoothed frame time.</summary>
        public const float FRAME_SMOOTHING = 0.05f;

        /// <summary>The scene is one of the sandbox's.</summary>
        public static bool IsSandboxScene(string scene) => Array.IndexOf(SandboxScenes, scene) >= 0;

        /// <summary>Editor and development builds: everywhere; a release build: only with a sandbox scene loaded.</summary>
        public static bool IsAllowed(bool debugBuild)
        {
            if (debugBuild)
                return true;

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (IsSandboxScene(SceneManager.GetSceneAt(i).name))
                    return true;
            }

            return false;
        }

        /// <summary>The frame time smoothed with the new frame, ms.</summary>
        public static float SmoothFrame(float frameMs, float dtMs) => Mathf.Lerp(frameMs, dtMs, FRAME_SMOOTHING);

        /// <summary>Frames per second of a frame time, ms.</summary>
        public static float Fps(float frameMs) => 1000f / Mathf.Max(0.1f, frameMs);

        /// <summary>The current tab while it still exists, else the first one, else none.</summary>
        public static string PickCategory(string current, IReadOnlyList<string> categories)
        {
            if (current != null)
            {
                for (int i = 0; i < categories.Count; i++)
                {
                    if (categories[i] == current)
                        return current;
                }
            }

            return categories.Count > 0 ? categories[0] : null;
        }

        /// <summary>An entry's value from its getter; <paramref name="fallback"/> when it has none or the getter throws.</summary>
        public static T Read<T>(Func<T> get, T fallback)
        {
            try
            {
                return get != null ? get() : fallback;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        /// <summary>The row's label; a slider's carries its value.</summary>
        public static string RowLabel(DebugEntry entry)
        {
            string label = entry.ReadLabel();
            return entry.Kind == DebugEntryKind.Slider ? $"{label}: {Read(entry.GetValue, entry.Min):0.##}" : label;
        }

        /// <summary>A button with no text is hidden.</summary>
        public static bool IsButtonShown(string text) => !string.IsNullOrEmpty(text);

        /// <summary>Passes a press, a toggle or a slider value to the entry; an exception is logged, not thrown into the UI.</summary>
        public static void Invoke<T>(Action<T> action, T value)
        {
            try
            {
                action?.Invoke(value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
}
