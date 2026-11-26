using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SettingsApplyUseCaseTests
    {
        private static Resolution Res(int width, int height, uint hz) =>
            new() { width = width, height = height, refreshRateRatio = new RefreshRate { numerator = hz, denominator = 1 } };

        [Test]
        public void AddResolution_KeepsOnePerSize_WithTheHighestRate()
        {
            var list = new List<Resolution>();
            SettingsApplyUseCase.AddResolution(list, Res(1920, 1080, 60));
            SettingsApplyUseCase.AddResolution(list, Res(1920, 1080, 144));
            SettingsApplyUseCase.AddResolution(list, Res(1920, 1080, 75));
            SettingsApplyUseCase.AddResolution(list, Res(1280, 720, 60));
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(144.0, list[0].refreshRateRatio.value, 1e-6);
        }

        [Test]
        public void CollectResolutions_AddsTheSavedOne_WhenTheScreenDoesNotListIt()
        {
            var list = new List<Resolution>();
            var graphics = new GraphicsSettingsData { width = 1600, height = 900 };
            SettingsApplyUseCase.CollectResolutions(new[] { Res(1920, 1080, 60) }, Res(1920, 1080, 60), graphics, list);
            Assert.AreEqual(2, list.Count);
            Assert.AreEqual(1, SettingsApplyUseCase.FindResolution(list, graphics, Res(1920, 1080, 60)));
        }

        [Test]
        public void CollectResolutions_FirstStart_ShowsTheCurrentOne()
        {
            var list = new List<Resolution>();
            var graphics = new GraphicsSettingsData();
            SettingsApplyUseCase.CollectResolutions(new Resolution[0], Res(2560, 1440, 60), graphics, list);
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(2560, list[0].width);
        }

        [Test]
        public void FindResolution_TheSavedSize_OrTheCurrentOnFirstStart_OrMinusOne()
        {
            var list = new List<Resolution> { Res(1280, 720, 60), Res(1920, 1080, 60) };
            Assert.AreEqual(0, SettingsApplyUseCase.FindResolution(list, new GraphicsSettingsData { width = 1280, height = 720 },
                Res(1920, 1080, 60)));
            Assert.AreEqual(1, SettingsApplyUseCase.FindResolution(list, new GraphicsSettingsData(), Res(1920, 1080, 60)));
            Assert.AreEqual(-1, SettingsApplyUseCase.FindResolution(list, new GraphicsSettingsData { width = 800, height = 600 },
                Res(1920, 1080, 60)));
        }

        [Test]
        public void ResolutionNames_AreWidthByHeight()
        {
            var names = new List<string> { "old" };
            SettingsApplyUseCase.ResolutionNames(new List<Resolution> { Res(1920, 1080, 60) }, names);
            CollectionAssert.AreEqual(new[] { "1920 × 1080" }, names);
        }

        [Test]
        public void WindowModeIndex_AnUnlistedModeShowsAsAWindow()
        {
            Assert.AreEqual(0, SettingsApplyUseCase.WindowModeIndex(FullScreenMode.ExclusiveFullScreen));
            Assert.AreEqual(1, SettingsApplyUseCase.WindowModeIndex(FullScreenMode.FullScreenWindow));
            Assert.AreEqual(SettingsApplyUseCase.WINDOWED_INDEX, SettingsApplyUseCase.WindowModeIndex(FullScreenMode.MaximizedWindow));
        }

        [Test]
        public void FrameLimitIndex_AnUnlistedLimitShowsAsNone()
        {
            Assert.AreEqual(1, SettingsApplyUseCase.FrameLimitIndex(60));
            Assert.AreEqual(0, SettingsApplyUseCase.FrameLimitIndex(75));
        }

        [Test]
        public void QualityIndex_SavedOrCurrent_Clamped()
        {
            Assert.AreEqual(2, SettingsApplyUseCase.QualityIndex(2, 0, 4));
            Assert.AreEqual(1, SettingsApplyUseCase.QualityIndex(-1, 1, 4));
            Assert.AreEqual(3, SettingsApplyUseCase.QualityIndex(9, 1, 4));
            Assert.AreEqual(0, SettingsApplyUseCase.QualityIndex(2, 0, 0));
        }

        [Test]
        public void FrameLimitName_TheNumberOrNoLimit()
        {
            Assert.AreEqual("60", SettingsApplyUseCase.FrameLimitName(60, "none"));
            Assert.AreEqual("none", SettingsApplyUseCase.FrameLimitName(0, "none"));
        }

        [Test]
        public void SetResolution_TakesSizeAndRate_IgnoresABadIndex()
        {
            var graphics = new GraphicsSettingsData();
            var list = new List<Resolution> { Res(1920, 1080, 144) };
            Assert.IsTrue(SettingsApplyUseCase.SetResolution(graphics, list, 0));
            Assert.AreEqual(1920, graphics.width);
            Assert.AreEqual(1080, graphics.height);
            Assert.AreEqual(144f, graphics.refreshRateHz, 1e-4f);
            Assert.IsFalse(SettingsApplyUseCase.SetResolution(graphics, list, 1));
            Assert.IsFalse(SettingsApplyUseCase.SetResolution(null, list, 0));
        }

        [Test]
        public void SetWindowMode_TakesTheListedMode()
        {
            var graphics = new GraphicsSettingsData();
            Assert.IsTrue(SettingsApplyUseCase.SetWindowMode(graphics, 2));
            Assert.AreEqual(FullScreenMode.Windowed, graphics.windowMode);
            Assert.IsFalse(SettingsApplyUseCase.SetWindowMode(graphics, 3));
        }

        [Test]
        public void SetQuality_TakesTheLevel()
        {
            var graphics = new GraphicsSettingsData();
            Assert.IsTrue(SettingsApplyUseCase.SetQuality(graphics, 3));
            Assert.AreEqual(3, graphics.qualityLevel);
            Assert.IsFalse(SettingsApplyUseCase.SetQuality(null, 3));
        }

        [Test]
        public void SetVSync_TakesTheToggle()
        {
            var graphics = new GraphicsSettingsData();
            Assert.IsTrue(SettingsApplyUseCase.SetVSync(graphics, false));
            Assert.IsFalse(graphics.vSync);
            Assert.IsFalse(SettingsApplyUseCase.SetVSync(null, true));
        }

        [Test]
        public void SetFrameLimit_TakesTheListedLimit()
        {
            var graphics = new GraphicsSettingsData();
            Assert.IsTrue(SettingsApplyUseCase.SetFrameLimit(graphics, 3));
            Assert.AreEqual(144, graphics.frameRateLimit);
            Assert.IsFalse(SettingsApplyUseCase.SetFrameLimit(graphics, -1));
        }
    }
}
