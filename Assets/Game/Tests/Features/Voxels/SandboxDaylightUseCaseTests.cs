using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tests
{
    /// <summary>The day's switching rules and its look laid over the scene and put back.</summary>
    public sealed class SandboxDaylightUseCaseTests
    {
        // The open scene's lighting, put back after each test whatever it did.
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStart, _fogEnd;
        private AmbientMode _ambientMode;
        private Color _ambientSky, _ambientEquator, _ambientGround;
        private readonly List<GameObject> _objects = new();

        /// <summary>Named as URP's renderer feature: the day knows its AO by that name.</summary>
        private sealed class ScreenSpaceAmbientOcclusion
        {
            public object m_Settings = new FakeAo();
        }

        private sealed class FakeAo
        {
            public float Intensity = 1.5f;
            public float Radius = 2f;
            public float DirectLightingStrength = 1f;
        }

        private sealed class OtherFeature
        {
            public object m_Settings = new FakeAo();
        }

        [SetUp]
        public void SetUp()
        {
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _ambientMode = RenderSettings.ambientMode;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
        }

        [TearDown]
        public void TearDown()
        {
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        [Test]
        public void EndsDay_OnlyWhenTheNightComesOnByDay()
        {
            Assert.IsTrue(SandboxDaylightUseCase.EndsDay(true, true));
            Assert.IsFalse(SandboxDaylightUseCase.EndsDay(true, false));
            Assert.IsFalse(SandboxDaylightUseCase.EndsDay(false, true));
        }

        [Test]
        public void PickStep_ApplyOnceTheNightIsGone_RestoreWhenNight()
        {
            Assert.AreEqual(SandboxDaylightUseCase.Step.Apply, SandboxDaylightUseCase.PickStep(true, false, true));
            Assert.AreEqual(SandboxDaylightUseCase.Step.None, SandboxDaylightUseCase.PickStep(true, false, false), "the night still on the scene");
            Assert.AreEqual(SandboxDaylightUseCase.Step.None, SandboxDaylightUseCase.PickStep(true, true, true), "already laid");
            Assert.AreEqual(SandboxDaylightUseCase.Step.Restore, SandboxDaylightUseCase.PickStep(false, true, false));
            Assert.AreEqual(SandboxDaylightUseCase.Step.None, SandboxDaylightUseCase.PickStep(false, false, true));
        }

        [Test]
        public void LayHazeAndAmbient_ThenPutBack_AsTheSceneHadThem()
        {
            RenderSettings.fog = false;
            RenderSettings.fogStartDistance = 3f;
            RenderSettings.fogEndDistance = 30f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientSkyColor = Color.black;

            SandboxDaylightUseCase.Snapshot saved = default;
            SandboxDaylightUseCase.LayHaze(ref saved);
            SandboxDaylightUseCase.LayAmbient(ref saved);

            Assert.IsTrue(RenderSettings.fog);
            Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
            Assert.AreEqual(45f, RenderSettings.fogStartDistance);
            Assert.AreEqual(220f, RenderSettings.fogEndDistance);
            Assert.AreEqual(0.68f, RenderSettings.fogColor.g, 1e-5f);
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Assert.AreEqual(0.78f, RenderSettings.ambientSkyColor.b, 1e-5f);

            SandboxDaylightUseCase.PutBack(saved);

            Assert.IsFalse(RenderSettings.fog);
            Assert.AreEqual(3f, RenderSettings.fogStartDistance);
            Assert.AreEqual(30f, RenderSettings.fogEndDistance);
            Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
            Assert.AreEqual(Color.black, RenderSettings.ambientSkyColor);
        }

        [Test]
        public void LaySunAndBackground_ThenPutBack()
        {
            var sunGo = new GameObject("Sun");
            _objects.Add(sunGo);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.3f;
            sun.shadows = LightShadows.None;
            var cameraGo = new GameObject("Camera");
            _objects.Add(cameraGo);
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;

            SandboxDaylightUseCase.Snapshot saved = default;
            SandboxDaylightUseCase.LayHaze(ref saved);
            SandboxDaylightUseCase.LayAmbient(ref saved);
            SandboxDaylightUseCase.LaySun(sun, ref saved);
            SandboxDaylightUseCase.LayBackground(camera, ref saved);

            Assert.AreEqual(2.3f, sun.intensity, 1e-5f);
            Assert.AreEqual(LightShadows.Soft, sun.shadows);
            Assert.AreEqual(0.85f, sun.shadowStrength, 1e-5f);
            Assert.AreEqual(52f, sun.transform.eulerAngles.x, 1e-3f);
            Assert.AreEqual(140f, sun.transform.eulerAngles.y, 1e-3f);
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.AreEqual(0.92f, camera.backgroundColor.b, 1e-5f);

            SandboxDaylightUseCase.PutBack(saved);

            Assert.AreEqual(0.3f, sun.intensity, 1e-5f);
            Assert.AreEqual(LightShadows.None, sun.shadows);
            Assert.AreEqual(Quaternion.identity, sun.transform.rotation);
            Assert.AreEqual(CameraClearFlags.Skybox, camera.clearFlags);
        }

        [Test]
        public void LaySunAndBackground_WithoutThem_DoNothing()
        {
            SandboxDaylightUseCase.Snapshot saved = default;
            Assert.DoesNotThrow(() => SandboxDaylightUseCase.LaySun(null, ref saved));
            Assert.DoesNotThrow(() => SandboxDaylightUseCase.LayBackground(null, ref saved));
            Assert.IsNull(saved.Sun);
            Assert.IsNull(saved.Camera);
        }

        [Test]
        public void FindSun_ADirectionalLight()
        {
            var sunGo = new GameObject("Sun");
            _objects.Add(sunGo);
            sunGo.AddComponent<Light>().type = LightType.Directional;

            Light found = SandboxDaylightUseCase.FindSun();

            Assert.IsNotNull(found);
            if (RenderSettings.sun == null)
                Assert.AreEqual(LightType.Directional, found.type);
        }

        [Test]
        public void SoftenOcclusion_SwapsTheAosSettings_RestoreOcclusion_PutsThemBack()
        {
            var feature = new ScreenSpaceAmbientOcclusion();
            var ao = (FakeAo)feature.m_Settings;
            var saved = new List<SandboxDaylightUseCase.OcclusionSave>();

            Assert.IsTrue(SandboxDaylightUseCase.SoftenOcclusion(feature, saved));
            Assert.IsFalse(SandboxDaylightUseCase.SoftenOcclusion(new OtherFeature(), saved), "not the AO");
            Assert.IsFalse(SandboxDaylightUseCase.SoftenOcclusion(null, saved));
            Assert.AreEqual(1, saved.Count);
            Assert.AreEqual(1.5f, saved[0].Intensity);
            Assert.AreEqual(1.6f, ao.Intensity, 1e-6f);
            Assert.AreEqual(1.2f, ao.Radius, 1e-6f);
            Assert.AreEqual(0.6f, ao.DirectLightingStrength, 1e-6f);

            SandboxDaylightUseCase.RestoreOcclusion(saved);

            Assert.AreEqual(0, saved.Count);
            Assert.AreEqual(1.5f, ao.Intensity);
            Assert.AreEqual(2f, ao.Radius);
            Assert.AreEqual(1f, ao.DirectLightingStrength);
        }

        [Test]
        public void ReadAndWriteSetting_ByName_NothingWhenMissing()
        {
            var ao = new FakeAo();
            Assert.AreEqual(2f, SandboxDaylightUseCase.ReadSetting(ao, "Radius"));
            SandboxDaylightUseCase.WriteSetting(ao, "Radius", 3f);
            Assert.AreEqual(3f, ao.Radius);
            Assert.AreEqual(0f, SandboxDaylightUseCase.ReadSetting(ao, "Missing"));
            Assert.DoesNotThrow(() => SandboxDaylightUseCase.WriteSetting(ao, "Missing", 1f));
        }
    }
}
