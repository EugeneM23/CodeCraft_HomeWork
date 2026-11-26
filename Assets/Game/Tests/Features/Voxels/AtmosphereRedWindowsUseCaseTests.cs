using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Red windows (AtmosphereRedWindowsUseCase): opening one, holding it, its light swelling, blinking and dying away.</summary>
    public sealed class AtmosphereRedWindowsUseCaseTests
    {
        private const float EPS = 1e-4f;

        private Random.State _random;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            Random.InitState(99);
        }

        [TearDown]
        public void TearDown() => Random.state = _random;

        [Test]
        public void TryOpenWindow_AHouseWithNoGlass_False()
        {
            var house = new GameObject("House").AddComponent<VoxelBody>();
            try
            {
                Assert.IsFalse(AtmosphereRedWindowsUseCase.TryOpenWindow(house, out _, out _));
            }
            finally
            {
                Object.DestroyImmediate(house.gameObject);
            }
        }

        [Test]
        public void OutwardOf_LevelFromTheMiddle_ForwardWhenAtIt()
        {
            Vector3 outward = AtmosphereRedWindowsUseCase.OutwardOf(new Vector3(3f, 1f, 0f), new Vector3(0f, 5f, 0f));
            Assert.AreEqual(1f, outward.x, EPS);
            Assert.AreEqual(0f, outward.y, EPS);
            Assert.AreEqual(0f, outward.z, EPS);
            Assert.AreEqual(Vector3.forward, AtmosphereRedWindowsUseCase.OutwardOf(new Vector3(0f, 2f, 0f), Vector3.zero));
        }

        [Test]
        public void NewWindow_ItsLightAndGlass_APhaseUnder20()
        {
            var light = new GameObject("Red").AddComponent<Light>();
            try
            {
                AtmosphereRedWindowsUseCase.RedWindow w = AtmosphereRedWindowsUseCase.NewWindow(light, Vector3.one);
                Assert.AreSame(light, w.Light);
                Assert.AreEqual(Vector3.one, w.Glass);
                Assert.That(w.Phase, Is.InRange(0f, 20f));
                Assert.AreEqual(0f, w.Level);
            }
            finally
            {
                Object.DestroyImmediate(light.gameObject);
            }
        }

        [Test]
        public void Hold_RedUntilTheWhisperEnds_AnswersTheLight()
        {
            var light = new GameObject("Red").AddComponent<Light>();
            try
            {
                light.transform.position = new Vector3(1f, 2f, 3f);
                var w = new AtmosphereRedWindowsUseCase.RedWindow { Light = light, Glass = new Vector3(9000f, 0f, 9000f) };
                Vector3 at = AtmosphereRedWindowsUseCase.Hold(w, 10f, 5f);
                Assert.AreEqual(15f, w.Until, EPS);
                Assert.AreEqual(new Vector3(1f, 2f, 3f), at);
            }
            finally
            {
                Object.DestroyImmediate(light.gameObject);
            }
        }

        [Test]
        public void StepWindow_ComesOnIn04Seconds_SwellingAndBlinking()
        {
            var w = new AtmosphereRedWindowsUseCase.RedWindow { Phase = 3f, Until = 10f };
            float got = AtmosphereRedWindowsUseCase.StepWindow(w, 0f, 0.2f, false);
            Assert.AreEqual(0.5f, w.Level, EPS);
            float swell = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(3f, 0f));
            bool blink = Mathf.PerlinNoise(10f, 0f) < 0.3f;
            Assert.AreEqual(7f * 0.5f * swell * (blink ? 0.08f : 1f), got, EPS);
        }

        [Test]
        public void StepWindow_AFightHushesIt_ItDiesAwayIn12Seconds()
        {
            var w = new AtmosphereRedWindowsUseCase.RedWindow { Phase = 3f, Until = 10f, Level = 1f };
            float got = AtmosphereRedWindowsUseCase.StepWindow(w, 0f, 0.2f, true);
            Assert.AreEqual(1f - 0.2f / 1.2f, w.Level, EPS);
            float swell = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(3f, 0f));
            Assert.AreEqual(7f * w.Level * swell, got, EPS, "off: no blink");

            var dark = new AtmosphereRedWindowsUseCase.RedWindow { Phase = 3f, Until = 0f, Level = 0f };
            Assert.AreEqual(0f, AtmosphereRedWindowsUseCase.StepWindow(dark, 5f, 0.2f, false));
        }

        [Test]
        public void StepWindows_SetsEachLight_SkipsTheGone()
        {
            var light = new GameObject("Red").AddComponent<Light>();
            try
            {
                light.intensity = 3f;
                var windows = new List<AtmosphereRedWindowsUseCase.RedWindow>
                {
                    new() { Light = null, Until = 10f },
                    new() { Light = light, Until = 0f, Level = 0f },
                };
                AtmosphereRedWindowsUseCase.StepWindows(windows, 5f, 0.1f, false);
                Assert.AreEqual(0f, light.intensity, "over and dark");
                Assert.AreEqual(0f, windows[0].Level, "a window with no light is left alone");
            }
            finally
            {
                Object.DestroyImmediate(light.gameObject);
            }
        }
    }
}
