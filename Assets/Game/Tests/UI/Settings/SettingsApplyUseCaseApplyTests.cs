using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SettingsApplyUseCaseApplyTests
    {
        /// <summary>Remembers what the settings put into it: no GameControls is made.</summary>
        private sealed class FakeGameInput : IGameInput
        {
            public readonly List<string> Loaded = new();

            public GameControls Controls => null;
            public float LookSensitivity { get; set; } = 1f;
            public void LoadOverrides(string json) => Loaded.Add(json);
            public string SaveOverrides() => "";
            public void SetGameplayEnabled(bool enabled) { }
        }

        // ApplyGraphics changes the editor's quality level, the vSync of that level and the frame rate: keep them all.
        private int _qualityLevel;
        private int[] _vSyncPerLevel;
        private int _targetFrameRate;

        [SetUp]
        public void SetUp()
        {
            _qualityLevel = QualitySettings.GetQualityLevel();
            _targetFrameRate = Application.targetFrameRate;
            _vSyncPerLevel = new int[QualitySettings.names.Length];
            for (int i = 0; i < _vSyncPerLevel.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                _vSyncPerLevel[i] = QualitySettings.vSyncCount;
            }
            QualitySettings.SetQualityLevel(_qualityLevel, false);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _vSyncPerLevel.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.vSyncCount = _vSyncPerLevel[i];
            }
            QualitySettings.SetQualityLevel(_qualityLevel, true);
            Application.targetFrameRate = _targetFrameRate;
        }

        // ---------------------------------------------------------------- ApplyGraphics

        [Test]
        public void ApplyGraphics_NoQualityLevel_KeepsTheCurrentOne()
        {
            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = -1 });

            Assert.AreEqual(_qualityLevel, QualitySettings.GetQualityLevel());
        }

        [Test]
        public void ApplyGraphics_QualityLevel_IsSet()
        {
            int count = QualitySettings.names.Length;
            Assume.That(count, Is.GreaterThan(1), "the project needs two quality levels");
            int other = (_qualityLevel + 1) % count;

            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = other });

            Assert.AreEqual(other, QualitySettings.GetQualityLevel());
        }

        [Test]
        public void ApplyGraphics_QualityLevelZero_IsSet()
        {
            Assume.That(QualitySettings.names.Length, Is.GreaterThan(0));

            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = 0 });

            Assert.AreEqual(0, QualitySettings.GetQualityLevel());
        }

        [Test]
        public void ApplyGraphics_QualityLevelPastTheLast_IsTheLast()
        {
            int count = QualitySettings.names.Length;
            Assume.That(count, Is.GreaterThan(0));

            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = count + 5 });

            Assert.AreEqual(count - 1, QualitySettings.GetQualityLevel());
        }

        [TestCase(-2)]
        [TestCase(int.MinValue)]
        public void ApplyGraphics_NegativeQualityLevel_KeepsTheCurrentOne(int level)
        {
            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = level });

            Assert.AreEqual(_qualityLevel, QualitySettings.GetQualityLevel());
        }

        [TestCase(true, 1)]
        [TestCase(false, 0)]
        public void ApplyGraphics_VSync(bool vSync, int expected)
        {
            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { vSync = vSync });

            Assert.AreEqual(expected, QualitySettings.vSyncCount);
        }

        [Test]
        public void ApplyGraphics_VSyncOff_WinsOverTheQualityLevelsOwn()
        {
            int count = QualitySettings.names.Length;
            Assume.That(count, Is.GreaterThan(0));
            int level = count - 1;
            QualitySettings.SetQualityLevel(level, false);
            QualitySettings.vSyncCount = 1;
            QualitySettings.SetQualityLevel(_qualityLevel, false);

            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { qualityLevel = level, vSync = false });

            Assert.AreEqual(level, QualitySettings.GetQualityLevel());
            Assert.AreEqual(0, QualitySettings.vSyncCount);
        }

        [TestCase(60, 60)]
        [TestCase(144, 144)]
        [TestCase(1, 1)]
        public void ApplyGraphics_FrameRateLimit_IsTheTarget(int limit, int expected)
        {
            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { frameRateLimit = limit });

            Assert.AreEqual(expected, Application.targetFrameRate);
        }

        [TestCase(0)]
        [TestCase(-30)]
        public void ApplyGraphics_NoFrameRateLimit_IsUnlimited(int limit)
        {
            Application.targetFrameRate = 30;

            SettingsApplyUseCase.ApplyGraphics(new GraphicsSettingsData { frameRateLimit = limit });

            Assert.AreEqual(-1, Application.targetFrameRate);
        }

        [Test]
        public void ApplyGraphics_ResolutionInTheEditor_DoesNotThrow()
        {
            // The editor skips Screen.SetResolution: only that the call goes through can be checked here.
            var graphics = new GraphicsSettingsData
            {
                width = 1280, height = 720, refreshRateHz = 59.94f, windowMode = FullScreenMode.Windowed
            };

            Assert.DoesNotThrow(() => SettingsApplyUseCase.ApplyGraphics(graphics));
        }

        // ---------------------------------------------------------------- ApplyAudio

        [Test]
        public void ApplyAudio_SetsEveryChannelOnceWithItsOwnVolume()
        {
            var audio = new AudioSettingsData { master = 0.5f, music = 0.25f, effects = 0.75f, ui = 0.1f, ambient = 0f };
            var volumes = new FakeAudioVolumes();

            SettingsApplyUseCase.ApplyAudio(audio, volumes);

            Assert.AreEqual(5, volumes.Calls.Count);
            Assert.AreEqual(0.5f, volumes.GetVolume(AudioChannel.Master));
            Assert.AreEqual(0.25f, volumes.GetVolume(AudioChannel.Music));
            Assert.AreEqual(0.75f, volumes.GetVolume(AudioChannel.Effects));
            Assert.AreEqual(0.1f, volumes.GetVolume(AudioChannel.Ui));
            Assert.AreEqual(0f, volumes.GetVolume(AudioChannel.Ambient));
        }

        [Test]
        public void ApplyAudio_Defaults_AreFullVolume()
        {
            var volumes = new FakeAudioVolumes();

            SettingsApplyUseCase.ApplyAudio(new AudioSettingsData(), volumes);

            Assert.AreEqual(5, volumes.Calls.Count);
            foreach ((AudioChannel channel, float volume) in volumes.Calls)
                Assert.AreEqual(1f, volume, 0f, channel.ToString());
        }

        [Test]
        public void ApplyAudio_SameAsTheSettingsScreensApplyAll()
        {
            var audio = new AudioSettingsData { master = 0.9f, music = 0.8f, effects = 0.7f, ui = 0.6f, ambient = 0.5f };
            var fromStore = new FakeAudioVolumes();
            var fromScreen = new FakeAudioVolumes();

            SettingsApplyUseCase.ApplyAudio(audio, fromStore);
            AudioSettingsUseCase.ApplyAll(audio, fromScreen);

            CollectionAssert.AreEqual(fromScreen.Calls, fromStore.Calls);
        }

        [Test]
        public void ApplyAudio_NoVolumes_DoesNothing() =>
            Assert.DoesNotThrow(() => SettingsApplyUseCase.ApplyAudio(new AudioSettingsData(), null));

        // ---------------------------------------------------------------- ApplyControls

        [Test]
        public void ApplyControls_LoadsTheOverridesAndSetsTheSensitivity()
        {
            const string json = "{\"bindings\":[{\"action\":\"Tank/Boost\",\"path\":\"<Keyboard>/q\"}]}";
            var controls = new ControlsSettingsData { mouseSensitivity = 2.5f, bindingOverrides = json };
            var input = new FakeGameInput();

            SettingsApplyUseCase.ApplyControls(controls, input);

            CollectionAssert.AreEqual(new[] { json }, input.Loaded);
            Assert.AreEqual(2.5f, input.LookSensitivity);
        }

        [Test]
        public void ApplyControls_Defaults_ResetTheKeysAndSensitivityOne()
        {
            var input = new FakeGameInput { LookSensitivity = 3f };

            SettingsApplyUseCase.ApplyControls(new ControlsSettingsData(), input);

            CollectionAssert.AreEqual(new[] { "" }, input.Loaded, "empty overrides: the default keys");
            Assert.AreEqual(1f, input.LookSensitivity);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void ApplyControls_ZeroOrNegativeSensitivity_IsPassedAsItIs(float sensitivity)
        {
            var input = new FakeGameInput();

            SettingsApplyUseCase.ApplyControls(new ControlsSettingsData { mouseSensitivity = sensitivity }, input);

            Assert.AreEqual(sensitivity, input.LookSensitivity);
        }

        [Test]
        public void ApplyControls_NullOverrides_ArePassedOn()
        {
            var input = new FakeGameInput();

            SettingsApplyUseCase.ApplyControls(new ControlsSettingsData { bindingOverrides = null }, input);

            Assert.AreEqual(1, input.Loaded.Count);
            Assert.IsNull(input.Loaded[0]);
        }

        [Test]
        public void ApplyControls_NoInput_DoesNothing() =>
            Assert.DoesNotThrow(() => SettingsApplyUseCase.ApplyControls(new ControlsSettingsData(), null));
    }
}
