using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// The Graphics tab: resolution, window mode, quality, vSync, FPS limit. Edits the GraphicsSettingsData it
    /// is bound to (the settings screen's copy); nothing takes effect before Apply. The options and the edits are
    /// <see cref="GraphicsSettingsUseCase"/>.
    /// </summary>
    public sealed class GraphicsSettingsTab : MonoBehaviour
    {
        public event Action Changed;

        [SerializeField] private TMP_Dropdown _resolution;
        [SerializeField] private TMP_Dropdown _windowMode;
        [SerializeField] private TMP_Dropdown _quality;
        [SerializeField] private Toggle _vSync;
        [SerializeField] private TMP_Dropdown _frameLimit;

        private readonly List<Resolution> _resolutions = new();
        private readonly List<string> _options = new();
        private string[] _windowModeNames;
        private string[] _frameLimitNames;
        private GraphicsSettingsData _graphics;

        /// <summary>Shows these settings and edits them from now on; option lists are rebuilt here, once per open.</summary>
        public void Bind(GraphicsSettingsData graphics)
        {
            _graphics = graphics;

            Resolution current = Screen.currentResolution;
            GraphicsSettingsUseCase.CollectResolutions(Screen.resolutions, current, graphics, _resolutions);
            GraphicsSettingsUseCase.ResolutionNames(_resolutions, _options);
            _resolution.ClearOptions();
            _resolution.AddOptions(_options);
            Show(_resolution, GraphicsSettingsUseCase.FindResolution(_resolutions, graphics, current));

            EnsureNames();
            Fill(_windowMode, _windowModeNames);
            Show(_windowMode, GraphicsSettingsUseCase.WindowModeIndex(graphics.windowMode));

            Fill(_quality, QualitySettings.names);
            Show(_quality, GraphicsSettingsUseCase.QualityIndex(graphics.qualityLevel, QualitySettings.GetQualityLevel(),
                QualitySettings.names.Length));

            _vSync.SetIsOnWithoutNotify(graphics.vSync);

            Fill(_frameLimit, _frameLimitNames);
            Show(_frameLimit, GraphicsSettingsUseCase.FrameLimitIndex(graphics.frameRateLimit));
        }

        // Option names from UiStrings, once (Bind may come before this tab's Awake: the tab starts switched off)
        private void EnsureNames()
        {
            if (_windowModeNames != null)
                return;

            string[] keys = GraphicsSettingsUseCase.WindowModeKeys;
            _windowModeNames = new string[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                _windowModeNames[i] = UiStrings.Get(keys[i]);

            int[] limits = GraphicsSettingsUseCase.FrameLimits;
            string noLimit = UiStrings.Get("settings.frame_limit_none");
            _frameLimitNames = new string[limits.Length];
            for (int i = 0; i < limits.Length; i++)
                _frameLimitNames[i] = GraphicsSettingsUseCase.FrameLimitName(limits[i], noLimit);
        }

        private void OnEnable()
        {
            _resolution.onValueChanged.AddListener(HandleResolution);
            _windowMode.onValueChanged.AddListener(HandleWindowMode);
            _quality.onValueChanged.AddListener(HandleQuality);
            _vSync.onValueChanged.AddListener(HandleVSync);
            _frameLimit.onValueChanged.AddListener(HandleFrameLimit);
        }

        private void OnDisable()
        {
            _resolution.onValueChanged.RemoveListener(HandleResolution);
            _windowMode.onValueChanged.RemoveListener(HandleWindowMode);
            _quality.onValueChanged.RemoveListener(HandleQuality);
            _vSync.onValueChanged.RemoveListener(HandleVSync);
            _frameLimit.onValueChanged.RemoveListener(HandleFrameLimit);
        }

        private void HandleResolution(int index) => Report(GraphicsSettingsUseCase.SetResolution(_graphics, _resolutions, index));

        private void HandleWindowMode(int index) => Report(GraphicsSettingsUseCase.SetWindowMode(_graphics, index));

        private void HandleQuality(int index) => Report(GraphicsSettingsUseCase.SetQuality(_graphics, index));

        private void HandleVSync(bool isOn) => Report(GraphicsSettingsUseCase.SetVSync(_graphics, isOn));

        private void HandleFrameLimit(int index) => Report(GraphicsSettingsUseCase.SetFrameLimit(_graphics, index));

        private void Report(bool changed)
        {
            if (changed)
                Changed?.Invoke();
        }

        private static void Show(TMP_Dropdown dropdown, int index)
        {
            dropdown.SetValueWithoutNotify(index);
            dropdown.RefreshShownValue();
        }

        private void Fill(TMP_Dropdown dropdown, string[] names)
        {
            _options.Clear();
            for (int i = 0; i < names.Length; i++)
                _options.Add(names[i]);
            dropdown.ClearOptions();
            dropdown.AddOptions(_options);
        }
    }
}
