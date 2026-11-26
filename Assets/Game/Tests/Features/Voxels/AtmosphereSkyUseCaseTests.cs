using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tests
{
    /// <summary>The night's sky (AtmosphereSkyUseCase): fog reach, taking the scene over and giving it back, the moon.</summary>
    public sealed class AtmosphereSkyUseCaseTests
    {
        private const float EPS = 1e-4f;
        private static readonly int FogNoiseId = Shader.PropertyToID("_FogNoise");
        private static readonly int RoofSheenId = Shader.PropertyToID("_RoofSheen");

        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStart, _fogEnd;
        private AmbientMode _ambientMode;
        private Color _ambient;
        private Light _sun;
        private float _fogNoise;
        private Vector4 _roofSheen;

        [SetUp]
        public void SetUp()
        {
            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            _ambientMode = RenderSettings.ambientMode;
            _ambient = RenderSettings.ambientLight;
            _sun = RenderSettings.sun;
            _fogNoise = Shader.GetGlobalFloat(FogNoiseId);
            _roofSheen = Shader.GetGlobalVector(RoofSheenId);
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
            RenderSettings.ambientLight = _ambient;
            RenderSettings.sun = _sun;
            Shader.SetGlobalFloat(FogNoiseId, _fogNoise);
            Shader.SetGlobalVector(RoofSheenId, _roofSheen);
        }

        [Test]
        public void ComputeFogRange_StartsPastTheTank_AndHidesAllFurtherOn()
        {
            Vector2 range = AtmosphereSkyUseCase.ComputeFogRange(10f);
            Assert.AreEqual(16.4f, range.x, EPS);
            Assert.AreEqual(26f, range.y, EPS);
        }

        [Test]
        public void KeepFog_WithNoTankOrCamera_Takes14Metres()
        {
            AtmosphereSkyUseCase.KeepFog(null, null);
            Assert.AreEqual(20.4f, RenderSettings.fogStartDistance, EPS);
            Assert.AreEqual(30f, RenderSettings.fogEndDistance, EPS);
        }

        [Test]
        public void KeepFog_FromTheCameraToTheTank()
        {
            var cam = new GameObject("Cam").AddComponent<Camera>();
            var tank = new GameObject("Tank").transform;
            try
            {
                cam.transform.position = new Vector3(0f, 6f, -8f); // 10 m from the tank
                AtmosphereSkyUseCase.KeepFog(cam, tank);
                Assert.AreEqual(16.4f, RenderSettings.fogStartDistance, EPS);
                Assert.AreEqual(26f, RenderSettings.fogEndDistance, EPS);
            }
            finally
            {
                Object.DestroyImmediate(cam.gameObject);
                Object.DestroyImmediate(tank.gameObject);
            }
        }

        [Test]
        public void ApplyNight_TakesTheSceneOver_AndRestoreScene_GivesItBack()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            var cam = new GameObject("Cam").AddComponent<Camera>();
            try
            {
                sun.type = LightType.Directional;
                sun.intensity = 2f;
                sun.color = Color.yellow;
                sun.shadows = LightShadows.Soft;
                RenderSettings.sun = sun;
                RenderSettings.fog = false;
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                RenderSettings.fogStartDistance = 1f;
                RenderSettings.fogEndDistance = 2f;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.backgroundColor = Color.blue;

                var sky = new AtmosphereSkyUseCase.SkySnapshot();
                AtmosphereSkyUseCase.ApplyNight(ref sky, cam, null);

                Assert.IsTrue(RenderSettings.fog);
                Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
                AssertColor(new Color(0.52f, 0.53f, 0.51f), RenderSettings.fogColor);
                Assert.AreEqual(20.4f, RenderSettings.fogStartDistance, EPS, "no camera yet: 14 m");
                Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
                AssertColor(new Color(0.23f, 0.24f, 0.24f), RenderSettings.ambientLight);
                Assert.AreSame(sun, sky.Sun);
                Assert.AreEqual(0.52f, sun.intensity, EPS);
                AssertColor(new Color(0.62f, 0.74f, 1f), sun.color);
                Assert.AreEqual(LightShadows.None, sun.shadows);
                Assert.AreSame(cam, sky.Camera);
                Assert.AreEqual(CameraClearFlags.SolidColor, cam.clearFlags);
                AssertColor(new Color(0.52f, 0.53f, 0.51f), cam.backgroundColor);
                Assert.AreEqual(5f, Shader.GetGlobalFloat(FogNoiseId), EPS);
                Assert.AreEqual(new Vector4(2.6f, 0.78f, 0.2f, 1f), Shader.GetGlobalVector(RoofSheenId));

                AtmosphereSkyUseCase.RestoreScene(in sky);

                Assert.IsFalse(RenderSettings.fog);
                Assert.AreEqual(FogMode.Exponential, RenderSettings.fogMode);
                Assert.AreEqual(1f, RenderSettings.fogStartDistance, EPS);
                Assert.AreEqual(2f, RenderSettings.fogEndDistance, EPS);
                Assert.AreEqual(AmbientMode.Skybox, RenderSettings.ambientMode);
                Assert.AreEqual(2f, sun.intensity, EPS);
                AssertColor(Color.yellow, sun.color);
                Assert.AreEqual(LightShadows.Soft, sun.shadows);
                Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags);
                AssertColor(Color.blue, cam.backgroundColor);
                Assert.AreEqual(0f, Shader.GetGlobalFloat(FogNoiseId));
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector(RoofSheenId));
            }
            finally
            {
                RenderSettings.sun = _sun;
                Object.DestroyImmediate(sun.gameObject);
                Object.DestroyImmediate(cam.gameObject);
            }
        }

        [Test]
        public void AimMoon_StandsAheadOfTheCamera_8DegreesUnderItsPitch()
        {
            // The camera looks 30° down along +Z: the moon is 22° up ahead, its light falls back towards the camera.
            Vector3 look = new(0f, -Mathf.Sin(30f * Mathf.Deg2Rad), Mathf.Cos(30f * Mathf.Deg2Rad));
            Assert.IsTrue(AtmosphereSkyUseCase.AimMoon(look, Quaternion.identity, false, 0.1f, out Quaternion rotation));
            Vector3 light = rotation * Vector3.forward;
            Assert.AreEqual(0f, light.x, EPS);
            Assert.AreEqual(-0.374607f, light.y, EPS);
            Assert.AreEqual(-0.927184f, light.z, EPS);
        }

        [Test]
        public void AimMoon_NeverLowerThan15Degrees()
        {
            Assert.IsTrue(AtmosphereSkyUseCase.AimMoon(Vector3.right, Quaternion.identity, false, 0.1f, out Quaternion rotation));
            Vector3 light = rotation * Vector3.forward;
            Assert.AreEqual(-0.965926f, light.x, EPS);
            Assert.AreEqual(-0.258819f, light.y, EPS);
        }

        [Test]
        public void AimMoon_LagsBehind_AndStaysWhenTheCameraLooksStraightDown()
        {
            Quaternion current = Quaternion.Euler(10f, 20f, 0f);
            Assert.IsTrue(AtmosphereSkyUseCase.AimMoon(Vector3.forward, current, true, 0f, out Quaternion lagged));
            Assert.AreEqual(1f, Mathf.Abs(Quaternion.Dot(current, lagged)), EPS, "no time passed: still where it was");

            Assert.IsFalse(AtmosphereSkyUseCase.AimMoon(new Vector3(0.001f, -1f, 0f), current, true, 1f, out Quaternion same));
            Assert.AreEqual(current, same);
        }

        [Test]
        public void FindSun_FindsADirectionalLight()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            try
            {
                sun.type = LightType.Directional;
                Light found = AtmosphereSkyUseCase.FindSun();
                Assert.That(found, Is.Not.Null);
                Assert.AreEqual(LightType.Directional, found.type);
            }
            finally
            {
                Object.DestroyImmediate(sun.gameObject);
            }
        }

        [Test]
        public void TryGetPlayer_AndFindPlayerBody_NothingWithoutAGame()
        {
            if (GameContext.TryGetInstance(out _))
                Assert.Ignore("a game is on the open scene");
            Assert.IsFalse(AtmosphereSkyUseCase.TryGetPlayer(out _, out var tank));
            Assert.IsNull(tank);
            Assert.IsNull(AtmosphereSkyUseCase.FindPlayerBody());
        }

        private static void AssertColor(Color want, Color got)
        {
            Assert.AreEqual(want.r, got.r, EPS);
            Assert.AreEqual(want.g, got.g, EPS);
            Assert.AreEqual(want.b, got.b, EPS);
        }
    }
}
