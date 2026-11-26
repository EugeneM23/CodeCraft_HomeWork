using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Puts settings into effect. Graphics is applied by the settings store on Save (the core team's
    /// contract); volumes and keys are applied by the UI side when the store reports a change. Also the Graphics tab's
    /// options and how a choice there edits the settings (the resolution list, window modes, quality, FPS limits).
    /// </summary>
    public static class SettingsApplyUseCase
    {
        public static void ApplyGraphics(GraphicsSettingsData graphics)
        {
            int qualityCount = QualitySettings.names.Length;
            if (graphics.qualityLevel >= 0 && qualityCount > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(graphics.qualityLevel, 0, qualityCount - 1), true);

            // After the quality level: a quality level carries its own vSync count.
            QualitySettings.vSyncCount = graphics.vSync ? 1 : 0;
            Application.targetFrameRate = graphics.frameRateLimit > 0 ? graphics.frameRateLimit : -1;

            // The editor's game view ignores this; a build switches the resolution and the window mode.
            if (!Application.isEditor && graphics.width > 0 && graphics.height > 0)
                Screen.SetResolution(graphics.width, graphics.height, graphics.windowMode, ToRatio(graphics.refreshRateHz));
        }

        public static void ApplyAudio(AudioSettingsData audio, IAudioVolumes volumes)
        {
            if (volumes == null)
                return;

            volumes.SetVolume(AudioChannel.Master, audio.master);
            volumes.SetVolume(AudioChannel.Music, audio.music);
            volumes.SetVolume(AudioChannel.Effects, audio.effects);
            volumes.SetVolume(AudioChannel.Ui, audio.ui);
            volumes.SetVolume(AudioChannel.Ambient, audio.ambient);
        }

        public static void ApplyControls(ControlsSettingsData controls, IGameInput input)
        {
            if (input == null)
                return;

            input.LoadOverrides(controls.bindingOverrides);
            input.LookSensitivity = controls.mouseSensitivity;
        }

        private static RefreshRate ToRatio(float hz)
        {
            if (hz <= 0f)
                return Screen.currentResolution.refreshRateRatio;

            // Hz with three decimals, so 59.94 survives the trip through the save file.
            return new RefreshRate { numerator = (uint)Mathf.RoundToInt(hz * 1000f), denominator = 1000 };
        }

        // ---------- The Graphics tab's options ----------

        private static readonly FullScreenMode[] WindowModeTable =
            { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

        private static readonly string[] WindowModeKeyTable =
            { "settings.window_fullscreen", "settings.window_borderless", "settings.window_windowed" };

        private static readonly int[] FrameLimitTable = { 0, 60, 120, 144 };

        /// <summary>UiStrings keys of the window modes, in the dropdown's order.</summary>
        public static readonly IReadOnlyList<string> WindowModeKeys = System.Array.AsReadOnly(WindowModeKeyTable);

        /// <summary>The FPS limits, in the dropdown's order; 0 is no limit.</summary>
        public static readonly IReadOnlyList<int> FrameLimits = System.Array.AsReadOnly(FrameLimitTable);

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
            int index = System.Array.IndexOf(WindowModeTable, mode);
            return index >= 0 ? index : WINDOWED_INDEX;
        }

        /// <summary>The dropdown index of an FPS limit; the first (no limit) for one not in the list.</summary>
        public static int FrameLimitIndex(int limit)
        {
            int index = System.Array.IndexOf(FrameLimitTable, limit);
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
            if (graphics == null || index < 0 || index >= WindowModeTable.Length)
                return false;

            graphics.windowMode = WindowModeTable[index];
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
            if (graphics == null || index < 0 || index >= FrameLimitTable.Length)
                return false;

            graphics.frameRateLimit = FrameLimitTable[index];
            return true;
        }
    }
}
