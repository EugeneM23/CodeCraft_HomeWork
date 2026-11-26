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
    /// <see cref="SettingsApplyUseCase"/>.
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
            SettingsApplyUseCase.CollectResolutions(Screen.resolutions, current, graphics, _resolutions);
            SettingsApplyUseCase.ResolutionNames(_resolutions, _options);
            _resolution.ClearOptions();
            _resolution.AddOptions(_options);
            Show(_resolution, SettingsApplyUseCase.FindResolution(_resolutions, graphics, current));

            EnsureNames();
            Fill(_windowMode, _windowModeNames);
            Show(_windowMode, SettingsApplyUseCase.WindowModeIndex(graphics.windowMode));

            Fill(_quality, QualitySettings.names);
            Show(_quality, SettingsApplyUseCase.QualityIndex(graphics.qualityLevel, QualitySettings.GetQualityLevel(),
                QualitySettings.names.Length));

            _vSync.SetIsOnWithoutNotify(graphics.vSync);

            Fill(_frameLimit, _frameLimitNames);
            Show(_frameLimit, SettingsApplyUseCase.FrameLimitIndex(graphics.frameRateLimit));
        }

        // Option names from UiStrings, once (Bind may come before this tab's Awake: the tab starts switched off)
        private void EnsureNames()
        {
            if (_windowModeNames != null)
                return;

            IReadOnlyList<string> keys = SettingsApplyUseCase.WindowModeKeys;
            _windowModeNames = new string[keys.Count];
            for (int i = 0; i < keys.Count; i++)
                _windowModeNames[i] = UiStrings.Get(keys[i]);

            IReadOnlyList<int> limits = SettingsApplyUseCase.FrameLimits;
            string noLimit = UiStrings.Get("settings.frame_limit_none");
            _frameLimitNames = new string[limits.Count];
            for (int i = 0; i < limits.Count; i++)
                _frameLimitNames[i] = SettingsApplyUseCase.FrameLimitName(limits[i], noLimit);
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

        private void HandleResolution(int index) => Report(SettingsApplyUseCase.SetResolution(_graphics, _resolutions, index));

        private void HandleWindowMode(int index) => Report(SettingsApplyUseCase.SetWindowMode(_graphics, index));

        private void HandleQuality(int index) => Report(SettingsApplyUseCase.SetQuality(_graphics, index));

        private void HandleVSync(bool isOn) => Report(SettingsApplyUseCase.SetVSync(_graphics, isOn));

        private void HandleFrameLimit(int index) => Report(SettingsApplyUseCase.SetFrameLimit(_graphics, index));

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
