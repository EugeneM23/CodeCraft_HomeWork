using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>
    /// The sandbox's day and night (SandboxDaylight, SandboxAtmosphere): by day no searchlight, lamps, rain or wet-roof
    /// globals and the sun casts soft shadows; back to night everything is as it was, and switching back and forth leaks
    /// no volumes, profiles, beam meshes or materials. Saves the same view by night and by day to Logs/daylight/.
    /// No WaitForEndOfFrame: runs in batchmode with graphics.
    /// </summary>
    public sealed class SandboxDaylightSceneTests
    {
        private const int SHOT_WIDTH = 1280;
        private const int SHOT_HEIGHT = 720;
        private const int CYCLES = 6;

        private static readonly int FogNoiseId = Shader.PropertyToID("_FogNoise");
        private static readonly int RoofSheenId = Shader.PropertyToID("_RoofSheen");
        private static readonly int RoofGlintId = Shader.PropertyToID("_RoofGlint");
        private static readonly int GroundPuddlesId = Shader.PropertyToID("_GroundPuddles");

        [TearDown]
        public void TearDown()
        {
            SandboxDaylight.SetDay(false);
            SandboxAtmosphere.On = true;
            SandboxSceneRig.CleanUp();
        }

        [UnityTest]
        [Timeout(300000)]
        public IEnumerator DayAndNight_SwitchCleanly_BothWays()
        {
            yield return SandboxSceneRig.Load();
            var night = Object.FindFirstObjectByType<SandboxAtmosphere>();
            var day = Object.FindFirstObjectByType<SandboxDaylight>();
            var rain = Object.FindFirstObjectByType<SandboxRain>();
            Assert.That(night, Is.Not.Null, "the sandbox has its night (SandboxAtmosphere)");
            Assert.That(day, Is.Not.Null, "the sandbox has its day (SandboxDaylight)");
            Assert.That(rain, Is.Not.Null, "the sandbox has its rain");

            // The night as it starts, lamps and all.
            yield return SandboxSceneRig.Wait(3f, "the night's lamps");
            Assert.IsTrue(night.Applied && !day.Applied, "night at the start");
            Snapshot before = Snapshot.Take(night);
            Assert.IsTrue(before.Searchlight, "the searchlight by night");
            Assert.IsTrue(before.Raining, "rain by night");
            Assert.That(before.RoofSheen.w, Is.GreaterThan(0f), "wet roofs by night");
            Shot("night");
            Shot("night_town", TownFrom, TownAt);
            int leakBase = Leaky();

            // Day.
            yield return SwitchTo(true, night, day);
            yield return SandboxSceneRig.Wait(1f, "the day settling");
            AssertDay(night, day);
            Shot("day");
            Shot("day_town", TownFrom, TownAt);

            // Back to night.
            yield return SwitchTo(false, night, day);
            yield return SandboxSceneRig.Wait(3f, "the night's lamps again");
            Snapshot.Take(night).AssertSame(before, "back to night");

            // Back and forth: nothing piles up, and each side is itself every time.
            for (int i = 0; i < CYCLES; i++)
            {
                yield return SwitchTo(true, night, day);
                AssertDay(night, day);
                yield return SwitchTo(false, night, day);
                yield return SandboxSceneRig.Wait(2.5f, "the lamps");
                Snapshot.Take(night).AssertSame(before, $"night after cycle {i + 1}");
            }
            int leakAfter = Leaky();
            Debug.Log($"[DaylightTest] leak-prone objects: {leakBase} at first, {leakAfter} after {CYCLES + 1} cycles");
            Assert.That(leakAfter, Is.LessThanOrEqualTo(leakBase + 2), "volumes, profiles, beam meshes and materials after switching");

            // O in the day goes to the night as well.
            yield return SwitchTo(true, night, day);
            SandboxAtmosphere.On = true;
            float deadline = SandboxSceneRig.Deadline();
            while (!night.Applied)
            {
                SandboxSceneRig.Within(deadline, "O going from day to night");
                yield return null;
            }
            Assert.IsFalse(SandboxDaylight.Day || day.Applied, "O ends the day");
        }

        private static IEnumerator SwitchTo(bool toDay, SandboxAtmosphere night, SandboxDaylight day)
        {
            SandboxDaylight.SetDay(toDay);
            float deadline = SandboxSceneRig.Deadline();
            while (toDay ? !day.Applied : !night.Applied)
            {
                SandboxSceneRig.Within(deadline, toDay ? "switching to day" : "switching to night");
                yield return null;
            }
            yield return null;
        }

        private static void AssertDay(SandboxAtmosphere night, SandboxDaylight day)
        {
            Assert.IsTrue(day.Applied && !night.Applied, "day on, night off");
            Assert.IsFalse(SandboxAtmosphere.On, "the night's switch is off by day");
            Assert.That(Shader.GetGlobalFloat(FogNoiseId), Is.EqualTo(0f), "_FogNoise by day");
            Assert.That(Shader.GetGlobalVector(RoofSheenId), Is.EqualTo(Vector4.zero), "_RoofSheen by day");
            Assert.That(Shader.GetGlobalVector(RoofGlintId), Is.EqualTo(Vector4.zero), "_RoofGlint by day");
            Assert.That(Shader.GetGlobalVector(GroundPuddlesId), Is.EqualTo(Vector4.zero), "_GroundPuddles by day");
            Assert.That(Named("[Searchlight]"), Is.EqualTo(0), "no searchlight by day");
            Assert.That(Named("BeamCone"), Is.EqualTo(0), "no beam cone by day");
            Assert.That(Named("[StreetLamps]"), Is.EqualTo(0), "no street lamps by day");
            Assert.That(Named("[TankLamps]"), Is.EqualTo(0), "no tank lamps by day");
            Assert.That(Named("[AtmosphereVolume]"), Is.EqualTo(0), "no night volume by day");
            Assert.That(Named("[DaylightVolume]"), Is.EqualTo(1), "the day's volume");
            Assert.IsFalse(Object.FindFirstObjectByType<SandboxRain>().Raining, "no rain by day");
            Light sun = Sun();
            Assert.That(sun, Is.Not.Null, "a sun");
            Assert.That(sun.shadows, Is.EqualTo(LightShadows.Soft), "soft sun shadows by day");
            Assert.That(RenderSettings.ambientMode, Is.EqualTo(AmbientMode.Trilight), "sky ambient by day");
            Assert.That(ShadowDistance(), Is.LessThanOrEqualTo(SandboxSceneRig.Const<float>(typeof(SandboxDaylightUseCase), "SHADOW_DISTANCE") + 1e-3f), "the day's shadow distance");
            Assert.That(Pipeline<int>("shadowCascadeCount"), Is.EqualTo(SandboxSceneRig.Const<int>(typeof(SandboxDaylightUseCase), "SHADOW_CASCADES")), "one shadow cascade by day");
            Assert.That(Occlusion("Intensity"), Is.EqualTo(SandboxSceneRig.Const<float>(typeof(SandboxDaylightUseCase), "AO_INTENSITY")), "softer SSAO by day");
            Assert.That(Occlusion("DirectLightingStrength"), Is.EqualTo(SandboxSceneRig.Const<float>(typeof(SandboxDaylightUseCase), "AO_DIRECT")), "SSAO off the sunlight by day");
        }

        // Objects that would pile up if a switch forgot to destroy them; the street lamps' own glass (one material a
        // lamp, a random number of lamps) taken out.
        private static int Leaky()
        {
            int materials = Resources.FindObjectsOfTypeAll<Material>().Length - Named("Lamp", "[StreetLamps]");
            // By type name: this assembly does not reference URP.
            int profiles = 0;
            foreach (ScriptableObject so in Resources.FindObjectsOfTypeAll<ScriptableObject>())
                if (so.GetType().Name == "VolumeProfile")
                    profiles++;
            int volumes = 0;
            foreach (MonoBehaviour b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b.GetType().Name == "Volume")
                    volumes++;
            int meshes = 0;
            foreach (Mesh m in Resources.FindObjectsOfTypeAll<Mesh>())
                if (m.name == "SearchlightBeam")
                    meshes++;
            Debug.Log($"[DaylightTest] materials {materials}, profiles {profiles}, volumes {volumes}, beam meshes {meshes}");
            return materials + profiles + volumes + meshes;
        }

        private static int Named(string name, string parent = null)
        {
            int n = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == name && (parent == null || (t.parent != null && t.parent.name == parent)))
                    n++;
            return n;
        }

        // The pipeline asset's shadow distance (by name: this assembly does not reference URP).
        private static float ShadowDistance() => Pipeline<float>("shadowDistance");

        // A field of the current renderer's SSAO settings (URP keeps them internal; the first renderer is the one in use here).
        private static float Occlusion(string field)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            Object pipeline = GraphicsSettings.currentRenderPipeline;
            var renderers = (System.Array)pipeline.GetType().GetField("m_RendererDataList", any).GetValue(pipeline);
            foreach (object data in renderers)
            {
                if (data == null)
                    continue;
                foreach (object feature in (System.Collections.IEnumerable)data.GetType().GetProperty("rendererFeatures").GetValue(data))
                {
                    if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
                        continue;
                    object settings = feature.GetType().GetField("m_Settings", any).GetValue(feature);
                    return (float)settings.GetType().GetField(field, any).GetValue(settings);
                }
            }
            Assert.Fail("no SSAO feature on the renderer");
            return 0f;
        }

        private static T Pipeline<T>(string property)
        {
            Object pipeline = GraphicsSettings.currentRenderPipeline;
            Assert.That(pipeline, Is.Not.Null, "a render pipeline");
            return (T)pipeline.GetType().GetProperty(property).GetValue(pipeline);
        }

        private static Light Sun()
        {
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        private sealed class Snapshot
        {
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public AmbientMode AmbientMode;
            public Color Ambient;
            public float SunIntensity;
            public Color SunColor;
            public LightShadows SunShadows;
            public Quaternion SunRotation;
            public CameraClearFlags Clear;
            public Color Background;
            public float FogNoise;
            public Vector4 RoofSheen, RoofGlint, Puddles;
            public float ShadowDistance;
            public int ShadowCascades;
            public float AoIntensity, AoRadius, AoDirect;
            public bool Searchlight, Raining, Headlights, Volume;

            public static Snapshot Take(SandboxAtmosphere night)
            {
                Light sun = Sun();
                Camera cam = Camera.main;
                return new Snapshot
                {
                    Fog = RenderSettings.fog,
                    FogMode = RenderSettings.fogMode,
                    FogColor = RenderSettings.fogColor,
                    AmbientMode = RenderSettings.ambientMode,
                    Ambient = RenderSettings.ambientLight,
                    ShadowDistance = SandboxDaylightSceneTests.ShadowDistance(),
                    ShadowCascades = Pipeline<int>("shadowCascadeCount"),
                    AoIntensity = Occlusion("Intensity"),
                    AoRadius = Occlusion("Radius"),
                    AoDirect = Occlusion("DirectLightingStrength"),
                    SunIntensity = sun != null ? sun.intensity : -1f,
                    SunColor = sun != null ? sun.color : Color.clear,
                    SunShadows = sun != null ? sun.shadows : LightShadows.None,
                    SunRotation = sun != null ? sun.transform.rotation : Quaternion.identity,
                    Clear = cam != null ? cam.clearFlags : CameraClearFlags.Nothing,
                    Background = cam != null ? cam.backgroundColor : Color.clear,
                    FogNoise = Shader.GetGlobalFloat(FogNoiseId),
                    RoofSheen = Shader.GetGlobalVector(RoofSheenId),
                    RoofGlint = Shader.GetGlobalVector(RoofGlintId),
                    Puddles = Shader.GetGlobalVector(GroundPuddlesId),
                    Searchlight = Named("[Searchlight]") == 1 && Named("BeamCone") == 1,
                    Raining = Object.FindFirstObjectByType<SandboxRain>().Raining,
                    Headlights = Named("[TankLamps]") == 1,
                    Volume = Named("[AtmosphereVolume]") == 1 && Named("[DaylightVolume]") == 0,
                };
            }

            public void AssertSame(Snapshot was, string when)
            {
                Assert.AreEqual(was.Fog, Fog, $"{when}: fog");
                Assert.AreEqual(was.FogMode, FogMode, $"{when}: fog mode");
                Assert.AreEqual(was.FogColor, FogColor, $"{when}: fog colour");
                Assert.AreEqual(was.AmbientMode, AmbientMode, $"{when}: ambient mode");
                Assert.AreEqual(was.Ambient, Ambient, $"{when}: ambient");
                Assert.AreEqual(was.ShadowDistance, ShadowDistance, $"{when}: the pipeline's shadow distance");
                Assert.AreEqual(was.ShadowCascades, ShadowCascades, $"{when}: the pipeline's shadow cascades");
                Assert.AreEqual(was.AoIntensity, AoIntensity, $"{when}: SSAO intensity");
                Assert.AreEqual(was.AoRadius, AoRadius, $"{when}: SSAO radius");
                Assert.AreEqual(was.AoDirect, AoDirect, $"{when}: SSAO on direct light");
                Assert.That(SunIntensity, Is.EqualTo(was.SunIntensity).Within(1e-4f), $"{when}: sun intensity");
                Assert.AreEqual(was.SunColor, SunColor, $"{when}: sun colour");
                Assert.AreEqual(was.SunShadows, SunShadows, $"{when}: sun shadows");
                Assert.That(Quaternion.Angle(was.SunRotation, SunRotation), Is.LessThan(2f), $"{when}: the moon's direction");
                Assert.AreEqual(was.Clear, Clear, $"{when}: camera clear");
                Assert.AreEqual(was.Background, Background, $"{when}: camera background");
                Assert.AreEqual(was.FogNoise, FogNoise, $"{when}: _FogNoise");
                Assert.AreEqual(was.RoofSheen, RoofSheen, $"{when}: _RoofSheen");
                Assert.AreEqual(was.RoofGlint, RoofGlint, $"{when}: _RoofGlint");
                Assert.AreEqual(was.Puddles, Puddles, $"{when}: _GroundPuddles");
                Assert.AreEqual(was.Searchlight, Searchlight, $"{when}: searchlight and beam");
                Assert.AreEqual(was.Raining, Raining, $"{when}: rain");
                Assert.AreEqual(was.Headlights, Headlights, $"{when}: tank lamps");
                Assert.AreEqual(was.Volume, Volume, $"{when}: the night's volume alone");
            }
        }

        // ---------- Screenshots ----------

        // A view over the town towards the map's middle (the game camera, moved for the one render).
        private static readonly Vector3 TownFrom = new(-22f, 16f, -22f);
        private static readonly Vector3 TownAt = new(2f, 0f, 2f);

        /// <summary>The game camera's view (or one from <paramref name="from"/> to <paramref name="at"/>) into a PNG at Logs/daylight/&lt;name&gt;.png.</summary>
        private static void Shot(string name, Vector3? from = null, Vector3? at = null)
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;
            Transform camTransform = cam.transform;
            camTransform.GetPositionAndRotation(out Vector3 oldPosition, out Quaternion oldRotation);
            if (from.HasValue && at.HasValue)
                camTransform.SetPositionAndRotation(from.Value, Quaternion.LookRotation(at.Value - from.Value, Vector3.up));
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "daylight"));
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(SHOT_WIDTH, SHOT_HEIGHT, 24);
            RenderTexture oldTarget = cam.targetTexture;
            RenderTexture oldActive = RenderTexture.active;
            Texture2D texture = null;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(SHOT_WIDTH, SHOT_HEIGHT, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, SHOT_WIDTH, SHOT_HEIGHT), 0, 0);
                texture.Apply();
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), texture.EncodeToPNG());
            }
            finally
            {
                camTransform.SetPositionAndRotation(oldPosition, oldRotation);
                cam.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                rt.Release();
                Object.Destroy(rt);
                if (texture != null)
                    Object.Destroy(texture);
            }
        }
    }
}
