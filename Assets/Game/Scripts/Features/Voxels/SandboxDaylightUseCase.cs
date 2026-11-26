using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// The sandbox's day (SandboxDaylight is its shell): when to lay it over the scene and when to put the scene's
    /// lighting back, and what the day looks like - a warm high sun with soft shadows, a sky-blue ambient and
    /// background, a light haze far off, a softer screen-space AO.
    /// </summary>
    public static class SandboxDaylightUseCase
    {
        public static readonly Color Sky = new(0.5f, 0.68f, 0.92f);            // the camera's background, the haze
        public static readonly Color AmbientSky = new(0.56f, 0.64f, 0.78f);    // a little more sky (the user: brighter, cleaner)
        public static readonly Color AmbientEquator = new(0.5f, 0.5f, 0.48f);
        public static readonly Color AmbientGround = new(0.24f, 0.22f, 0.19f);
        public const float HAZE_START = 45f;   // m: the haze only greys the far side of the map
        public const float HAZE_END = 220f;
        public static readonly Color SunColor = new(1f, 0.96f, 0.88f);         // warm, early afternoon
        public const float SUN_INTENSITY = 2.3f;   // the user: a bit more sun
        public static readonly Vector3 SunAngles = new(52f, 140f, 0f);        // high, from the side: shadows read
        public const float SHADOW_STRENGTH = 0.85f;                             // soft: the ambient lifts them
        // The sun's shadows by day (the user: fewer shadow casters, Performance.md's 500). Measured idle: casters are
        // counted per cascade, so one cascade is what cuts them (40 m, 2 cascades: 391; 26 m, 2: 614 - more, the near
        // cascade shrinks; 30 m, 1: 354). Set on the shared URP asset in memory, put back on leaving.
        public const float SHADOW_DISTANCE = 60f;   // the user: at 30 m the day's shadows ended too near
        public const int SHADOW_CASCADES = 2;       // two: sharp near the tank over the longer distance

        // ---- The screen-space AO (PC_Renderer) by day: the night's (1.5, 1.2 m, and full on the direct light) made the
        // sunlit ground grimy (the user). Its live settings are swapped for the day's and put back after; nothing marks
        // the renderer asset dirty, so the file on disk stays as it is. URP keeps the settings internal: by reflection,
        // once per switch. ----
        public const float AO_INTENSITY = 1.6f;    // the user: at 0.5 and at 1.1 too little AO ("оклюжена мало")
        public const float AO_RADIUS = 1.2f;
        public const float AO_DIRECT = 0.6f;    // share of the AO on the sun's light: some on the sunlit faces, not the night's full
        private const string AO_FEATURE = "ScreenSpaceAmbientOcclusion";
        private const System.Reflection.BindingFlags ANY = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        /// <summary>What to do with the day this frame.</summary>
        public enum Step
        {
            None,
            Apply,
            Restore
        }

        /// <summary>What the day found on the scene, to put back.</summary>
        public struct Snapshot
        {
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStart;
            public float FogEnd;
            public AmbientMode AmbientMode;
            public Color AmbientSky;
            public Color AmbientEquator;
            public Color AmbientGround;
            public Light Sun;
            public float SunIntensity;
            public Color SunColor;
            public LightShadows SunShadows;
            public float SunShadowStrength;
            public Quaternion SunRotation;
            public Camera Camera;
            public CameraClearFlags Clear;
            public Color Background;
        }

        /// <summary>The AO settings object of one renderer and what they were before the day.</summary>
        public struct OcclusionSave
        {
            public object Settings;
            public float Intensity;
            public float Radius;
            public float Direct;
        }

        /// <summary>O in the day turns the night on: that ends the day.</summary>
        public static bool EndsDay(bool day, bool nightOn) => day && nightOn;

        /// <summary>
        /// Going to day lays the day over the scene once the night has put its lighting back
        /// (<paramref name="nightGone"/>); going back to night puts the scene's lighting back.
        /// </summary>
        public static Step PickStep(bool day, bool applied, bool nightGone)
        {
            if (day && !applied && nightGone)
                return Step.Apply;
            if (!day && applied)
                return Step.Restore;
            return Step.None;
        }

        /// <summary>The haze far off: linear fog in the sky's colour. The scene's fog goes to <paramref name="saved"/>.</summary>
        public static void LayHaze(ref Snapshot saved)
        {
            saved.Fog = RenderSettings.fog;
            saved.FogMode = RenderSettings.fogMode;
            saved.FogColor = RenderSettings.fogColor;
            saved.FogStart = RenderSettings.fogStartDistance;
            saved.FogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = HAZE_START;
            RenderSettings.fogEndDistance = HAZE_END;
        }

        /// <summary>A sky-blue three-colour ambient. The scene's goes to <paramref name="saved"/>.</summary>
        public static void LayAmbient(ref Snapshot saved)
        {
            saved.AmbientMode = RenderSettings.ambientMode;
            saved.AmbientSky = RenderSettings.ambientSkyColor;
            saved.AmbientEquator = RenderSettings.ambientEquatorColor;
            saved.AmbientGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
        }

        /// <summary>The scene's sun: RenderSettings.sun, else the first directional light; null without one.</summary>
        public static Light FindSun()
        {
            if (RenderSettings.sun != null)
                return RenderSettings.sun;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) // perf-ok: once on switching
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        /// <summary>A warm high sun with soft shadows on <paramref name="sun"/> (may be null). What it was goes to <paramref name="saved"/>.</summary>
        public static void LaySun(Light sun, ref Snapshot saved)
        {
            saved.Sun = sun;
            if (sun == null)
                return;
            saved.SunIntensity = sun.intensity;
            saved.SunColor = sun.color;
            saved.SunShadows = sun.shadows;
            saved.SunShadowStrength = sun.shadowStrength;
            saved.SunRotation = sun.transform.rotation;
            sun.intensity = SUN_INTENSITY;
            sun.color = SunColor;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = SHADOW_STRENGTH;
            sun.transform.rotation = Quaternion.Euler(SunAngles);
        }

        /// <summary>The camera clears to the sky's colour (may be null). What it was goes to <paramref name="saved"/>.</summary>
        public static void LayBackground(Camera camera, ref Snapshot saved)
        {
            saved.Camera = camera;
            if (camera == null)
                return;
            saved.Clear = camera.clearFlags;
            saved.Background = camera.backgroundColor;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Sky;
        }

        /// <summary>The scene's fog, ambient, sun and camera background as they were before the day.</summary>
        public static void PutBack(in Snapshot saved)
        {
            RenderSettings.fog = saved.Fog;
            RenderSettings.fogMode = saved.FogMode;
            RenderSettings.fogColor = saved.FogColor;
            RenderSettings.fogStartDistance = saved.FogStart;
            RenderSettings.fogEndDistance = saved.FogEnd;
            RenderSettings.ambientMode = saved.AmbientMode;
            RenderSettings.ambientSkyColor = saved.AmbientSky;
            RenderSettings.ambientEquatorColor = saved.AmbientEquator;
            RenderSettings.ambientGroundColor = saved.AmbientGround;
            if (saved.Sun != null)
            {
                saved.Sun.intensity = saved.SunIntensity;
                saved.Sun.color = saved.SunColor;
                saved.Sun.shadows = saved.SunShadows;
                saved.Sun.shadowStrength = saved.SunShadowStrength;
                saved.Sun.transform.rotation = saved.SunRotation;
            }
            if (saved.Camera != null)
            {
                saved.Camera.clearFlags = saved.Clear;
                saved.Camera.backgroundColor = saved.Background;
            }
        }

        /// <summary>
        /// The day's AO on a renderer feature, when it is the screen-space AO: its settings are swapped for the day's
        /// and what they were is added to <paramref name="saved"/>. False for any other feature.
        /// </summary>
        public static bool SoftenOcclusion(object feature, List<OcclusionSave> saved)
        {
            if (feature == null || feature.GetType().Name != AO_FEATURE)
                return false;
            object settings = feature.GetType().GetField("m_Settings", ANY)?.GetValue(feature);
            if (settings == null)
                return false;
            saved.Add(new OcclusionSave
            {
                Settings = settings,
                Intensity = ReadSetting(settings, "Intensity"),
                Radius = ReadSetting(settings, "Radius"),
                Direct = ReadSetting(settings, "DirectLightingStrength")
            });
            WriteSetting(settings, "Intensity", AO_INTENSITY);
            WriteSetting(settings, "Radius", AO_RADIUS);
            WriteSetting(settings, "DirectLightingStrength", AO_DIRECT);
            return true;
        }

        /// <summary>The AO settings put back as they were, and <paramref name="saved"/> cleared.</summary>
        public static void RestoreOcclusion(List<OcclusionSave> saved)
        {
            foreach (OcclusionSave save in saved)
            {
                WriteSetting(save.Settings, "Intensity", save.Intensity);
                WriteSetting(save.Settings, "Radius", save.Radius);
                WriteSetting(save.Settings, "DirectLightingStrength", save.Direct);
            }
            saved.Clear();
        }

        /// <summary>A float field of a settings object by name (public or not); 0 when there is none.</summary>
        public static float ReadSetting(object settings, string field) =>
            settings.GetType().GetField(field, ANY)?.GetValue(settings) is float f ? f : 0f;

        /// <summary>Sets a float field of a settings object by name (public or not); nothing when there is none.</summary>
        public static void WriteSetting(object settings, string field, float value) =>
            settings.GetType().GetField(field, ANY)?.SetValue(settings, value);
    }
}
