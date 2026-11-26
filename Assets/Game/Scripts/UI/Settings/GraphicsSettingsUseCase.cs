using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The Graphics tab's options and how a choice edits <see cref="GraphicsSettingsData"/>: the resolution list
    /// (one per width × height, the highest refresh rate), window modes, quality and the FPS limits. Applying the
    /// settings to the screen is <see cref="SettingsApplyUseCase"/>.
    /// </summary>
    public static class GraphicsSettingsUseCase
    {
        public static readonly FullScreenMode[] WindowModes =
            { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

        public static readonly string[] WindowModeKeys =
            { "settings.window_fullscreen", "settings.window_borderless", "settings.window_windowed" };

        public static readonly int[] FrameLimits = { 0, 60, 120, 144 };

        /// <summary>Index shown for a mode the list does not have (MaximizedWindow): a window.</summary>
        public const int WINDOWED_INDEX = 2;

        /// <summary>
        /// The screen's resolutions without duplicates by width × height, each with its highest refresh rate. The
        /// editor or an odd monitor may not list the current one (the saved one, or the screen's on first start):
        /// it is added so the dropdown can show it.
        /// </summary>
        public static void CollectResolutions(Resolution[] all, Resolution current, GraphicsSettingsData graphics,
            List<Resolution> into)
        {
            into.Clear();
            for (int i = 0; i < all.Length; i++)
                AddResolution(into, all[i]);

            if (FindResolution(into, graphics, current) >= 0)
                return;

            if (graphics.width > 0 && graphics.height > 0)
            {
                current.width = graphics.width;
                current.height = graphics.height;
            }
            AddResolution(into, current);
        }

        /// <summary>Adds the resolution, or raises the refresh rate of the one of its size already there.</summary>
        public static void AddResolution(List<Resolution> resolutions, Resolution resolution)
        {
            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].width != resolution.width || resolutions[i].height != resolution.height)
                    continue;

                if (resolution.refreshRateRatio.value > resolutions[i].refreshRateRatio.value)
                    resolutions[i] = resolution;
                return;
            }
            resolutions.Add(resolution);
        }

        /// <summary>Index of the saved resolution (0 × 0 = the current one, first start); -1 when absent.</summary>
        public static int FindResolution(List<Resolution> resolutions, GraphicsSettingsData graphics, Resolution current)
        {
            int width = graphics.width > 0 ? graphics.width : current.width;
            int height = graphics.height > 0 ? graphics.height : current.height;
            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].width == width && resolutions[i].height == height)
                    return i;
            }
            return -1;
        }

        /// <summary>The dropdown's lines: «width × height».</summary>
        public static void ResolutionNames(List<Resolution> resolutions, List<string> into)
        {
            into.Clear();
            for (int i = 0; i < resolutions.Count; i++)
                into.Add($"{resolutions[i].width} × {resolutions[i].height}");
        }

        /// <summary>The dropdown index of a window mode.</summary>
        public static int WindowModeIndex(FullScreenMode mode)
        {
            int index = System.Array.IndexOf(WindowModes, mode);
            return index >= 0 ? index : WINDOWED_INDEX;
        }

        /// <summary>The dropdown index of an FPS limit; the first (no limit) for one not in the list.</summary>
        public static int FrameLimitIndex(int limit)
        {
            int index = System.Array.IndexOf(FrameLimits, limit);
            return index >= 0 ? index : 0;
        }

        /// <summary>The quality to show: the saved level, else the project's current, clamped to the levels there are.</summary>
        public static int QualityIndex(int saved, int current, int levelCount) =>
            Mathf.Clamp(saved >= 0 ? saved : current, 0, Mathf.Max(0, levelCount - 1));

        /// <summary>The frame-limit line: the number, or «no limit» for 0.</summary>
        public static string FrameLimitName(int limit, string noLimit) => limit > 0 ? limit.ToString() : noLimit;

        /// <summary>Takes the chosen resolution into the settings; false (nothing changed) for a bad index.</summary>
        public static bool SetResolution(GraphicsSettingsData graphics, List<Resolution> resolutions, int index)
        {
            if (graphics == null || index < 0 || index >= resolutions.Count)
                return false;

            Resolution resolution = resolutions[index];
            graphics.width = resolution.width;
            graphics.height = resolution.height;
            graphics.refreshRateHz = (float)resolution.refreshRateRatio.value;
            return true;
        }

        /// <summary>Takes the chosen window mode into the settings; false for a bad index.</summary>
        public static bool SetWindowMode(GraphicsSettingsData graphics, int index)
        {
            if (graphics == null || index < 0 || index >= WindowModes.Length)
                return false;

            graphics.windowMode = WindowModes[index];
            return true;
        }

        /// <summary>Takes the chosen quality level into the settings.</summary>
        public static bool SetQuality(GraphicsSettingsData graphics, int index)
        {
            if (graphics == null)
                return false;

            graphics.qualityLevel = index;
            return true;
        }

        /// <summary>Takes vSync into the settings.</summary>
        public static bool SetVSync(GraphicsSettingsData graphics, bool isOn)
        {
            if (graphics == null)
                return false;

            graphics.vSync = isOn;
            return true;
        }

        /// <summary>Takes the chosen FPS limit into the settings; false for a bad index.</summary>
        public static bool SetFrameLimit(GraphicsSettingsData graphics, int index)
        {
            if (graphics == null || index < 0 || index >= FrameLimits.Length)
                return false;

            graphics.frameRateLimit = FrameLimits[index];
            return true;
        }
    }
}
