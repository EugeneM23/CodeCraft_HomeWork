using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game
{
    /// <summary>
    /// The debug panel's rules behind <see cref="DebugPanel"/>: where it is allowed, the smoothed frame time, which tab
    /// shows, reading and changing entries without letting a broken entry break the panel, the rows' texts, and
    /// taking the gameplay input and the cursor while the panel is open.
    /// </summary>
    public static class DebugPanelUseCase
    {
        /// <summary>Scenes of the voxel sandbox: a release build allows the panel only there.</summary>
        public static readonly string[] SandboxScenes = { "VoxelSandbox", "VoxelSandbox_Level", "VillageBlockout", "TestTown" };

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

        /// <summary>The texts are due for a refresh.</summary>
        public static bool IsRefreshDue(float now, float nextRefresh) => now >= nextRefresh;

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

        /// <summary>A toggle's state; off when it has no getter or the getter throws.</summary>
        public static bool ReadToggle(DebugEntry entry)
        {
            try
            {
                return entry.GetToggle != null && entry.GetToggle();
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>A slider's value; its minimum when it has no getter or the getter throws.</summary>
        public static float ReadValue(DebugEntry entry)
        {
            try
            {
                return entry.GetValue != null ? entry.GetValue() : entry.Min;
            }
            catch (Exception)
            {
                return entry.Min;
            }
        }

        /// <summary>The row's label; a slider's carries its value.</summary>
        public static string RowLabel(DebugEntry entry)
        {
            string label = entry.ReadLabel();
            return entry.Kind == DebugEntryKind.Slider ? $"{label}: {ReadValue(entry):0.##}" : label;
        }

        /// <summary>A button with no text is hidden.</summary>
        public static bool IsButtonShown(string text) => !string.IsNullOrEmpty(text);

        /// <summary>Presses one of the row's buttons; an exception is logged, not thrown into the UI.</summary>
        public static void Press(DebugEntry entry, int index)
        {
            try
            {
                entry.Pressed?.Invoke(index);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Sets the toggle; an exception is logged, not thrown into the UI.</summary>
        public static void SetToggle(DebugEntry entry, bool value)
        {
            try
            {
                entry.SetToggle?.Invoke(value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Sets the slider's value; an exception is logged, not thrown into the UI.</summary>
        public static void SetValue(DebugEntry entry, float value)
        {
            try
            {
                entry.SetValue?.Invoke(value);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// The panel takes the mouse: the gameplay maps go off (the mouse clicks the panel, not the cannon) and the
        /// cursor is free. Returns true when the gameplay maps were on, i.e. were taken here.
        /// </summary>
        public static bool TakeInput(IGameInput input)
        {
            bool wasOn = input.Controls.Tank.enabled;
            input.SetGameplayEnabled(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return wasOn;
        }

        /// <summary>
        /// The panel gives the input back: the gameplay maps on again when it took them (a menu that took the battle
        /// meanwhile owns them otherwise) and the cursor as it was.
        /// </summary>
        public static void GiveBackInput(IGameInput input, bool gameplayWasOn, CursorLockMode cursorLock, bool cursorVisible)
        {
            if (gameplayWasOn)
                input.SetGameplayEnabled(true);
            Cursor.lockState = cursorLock;
            Cursor.visible = cursorVisible;
        }
    }
}
