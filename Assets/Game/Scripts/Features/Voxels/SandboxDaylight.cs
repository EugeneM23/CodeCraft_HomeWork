using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game
{
    /// <summary>
    /// Daytime in the sandbox (the user): a warm high sun with soft shadows, a sky-blue ambient and background, a light
    /// haze far off - and none of the night: no searchlight, no lamps, no rain, no wet roofs. L (or the debug panel's
    /// «Мир» tab) switches between the night (SandboxAtmosphere) and the day. Going to day turns the night off first and
    /// lays the day over the scene's own lighting once the night has put it back; going back puts the scene's lighting
    /// back and turns the night on, which then sets itself up afresh. O in the day goes to the night as well.
    /// </summary>
    public sealed class SandboxDaylight : MonoBehaviour
    {
        private static readonly Color SKY = new(0.5f, 0.68f, 0.92f);            // the camera's background, the haze
        private static readonly Color AMBIENT_SKY = new(0.56f, 0.64f, 0.78f);   // a little more sky (the user: brighter, cleaner)
        private static readonly Color AMBIENT_EQUATOR = new(0.5f, 0.5f, 0.48f);
        private static readonly Color AMBIENT_GROUND = new(0.24f, 0.22f, 0.19f);
        private const float HAZE_START = 45f;   // m: the haze only greys the far side of the map
        private const float HAZE_END = 220f;
        private static readonly Color SUN_COLOR = new(1f, 0.96f, 0.88f);         // warm, early afternoon
        private const float SUN_INTENSITY = 2.3f;   // the user: a bit more sun
        private static readonly Vector3 SUN_ANGLES = new(52f, 140f, 0f);        // high, from the side: shadows read
        private const float SHADOW_STRENGTH = 0.85f;                             // soft: the ambient lifts them
        // The sun's shadows by day (the user: fewer shadow casters, Performance.md's 500). Measured idle: casters are
        // counted per cascade, so one cascade is what cuts them (40 m, 2 cascades: 391; 26 m, 2: 614 - more, the near
        // cascade shrinks; 30 m, 1: 354). Set on the shared URP asset in memory, put back on leaving.
        private const float SHADOW_DISTANCE = 60f;   // the user: at 30 m the day's shadows ended too near
        private const int SHADOW_CASCADES = 2;       // two: sharp near the tank over the longer distance

        /// <summary>Day on. Off at the start; L, the debug panel or <see cref="SetDay"/> switch it.</summary>
        public static bool Day { get; private set; }

        private static SandboxDaylight s_live;
        private static bool s_registered;

        private SandboxAtmosphere _night;
        private bool _applied;

        // What it found, to put back.
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStart, _fogEnd;
        private AmbientMode _ambientMode;
        private Color _ambientSky, _ambientEquator, _ambientGround;
        private Light _sun;
        private float _sunIntensity;
        private Color _sunColor;
        private LightShadows _sunShadows;
        private float _sunShadowStrength;
        private Quaternion _sunRotation;
        private Camera _camera;
        private CameraClearFlags _clear;
        private Color _background;
        private Volume _volume;
        private VolumeProfile _profile;
        private UniversalRenderPipelineAsset _pipeline;
        private float _shadowDistance;
        private int _shadowCascades;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Day = false;
            s_live = null;
            s_registered = false;
        }

        /// <summary>Day or night: the night's own switch (SandboxAtmosphere.On) goes off for the day and on after it.</summary>
        public static void SetDay(bool day)
        {
            if (day == Day)
                return;
            Day = day;
            SandboxAtmosphere.On = !day;
        }

        /// <summary>The day's look is on the scene now (the night has gone and the day is laid over).</summary>
        public bool Applied => _applied;

        /// <summary>A day is on the scene now: the night waits for it to put the scene's lighting back.</summary>
        public static bool Lit => s_live != null && s_live._applied;

        private void Awake() => _night = GetComponent<SandboxAtmosphere>();

        private void OnEnable()
        {
            s_live = this;
            Register();
        }

        // The L key under the pause too; the day sets itself once and has no work of its own per frame.
        private void Update() // perf-ok: the L key and the switch; no per-frame work by day
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.lKey.wasPressedThisFrame)
                SetDay(!Day);
            // O in the day turns the night on: that ends the day.
            if (Day && SandboxAtmosphere.On)
                Day = false;

            if (Day && !_applied && (_night == null || !_night.Applied))
                Apply();
            else if (!Day && _applied)
                Restore();
        }

        private void OnDisable()
        {
            if (_applied)
                Restore();
            if (s_live == this)
                s_live = null;
        }

        private void Apply()
        {
            _applied = true;

            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SKY;
            RenderSettings.fogStartDistance = HAZE_START;
            RenderSettings.fogEndDistance = HAZE_END;

            _ambientMode = RenderSettings.ambientMode;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AMBIENT_SKY;
            RenderSettings.ambientEquatorColor = AMBIENT_EQUATOR;
            RenderSettings.ambientGroundColor = AMBIENT_GROUND;

            _sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            if (_sun != null)
            {
                _sunIntensity = _sun.intensity;
                _sunColor = _sun.color;
                _sunShadows = _sun.shadows;
                _sunShadowStrength = _sun.shadowStrength;
                _sunRotation = _sun.transform.rotation;
                _sun.intensity = SUN_INTENSITY;
                _sun.color = SUN_COLOR;
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = SHADOW_STRENGTH;
                _sun.transform.rotation = Quaternion.Euler(SUN_ANGLES);
            }

            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null)
            {
                _shadowDistance = _pipeline.shadowDistance;
                _shadowCascades = _pipeline.shadowCascadeCount;
                _pipeline.shadowDistance = SHADOW_DISTANCE;
                _pipeline.shadowCascadeCount = SHADOW_CASCADES;
            }

            _camera = Camera.main; // perf-ok: once on switching
            if (_camera != null)
            {
                _clear = _camera.clearFlags;
                _background = _camera.backgroundColor;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = SKY;
            }

            MakeVolume();
            SoftenOcclusion();
            // Shells and bullets glow brighter and thicker by day: against the sunlit ground their bloom was lost and the
            // machine gun's tracers looked like thin threads, not the night's lasers (the user, 2026-11-25).
            ShellGlowView.Glow = DayGlow;
            ShellGlowView.Thickness = DayThickness;
        }

        /// <summary>Shells' and bullets' glow by day, times the night's (ShellGlowView.Glow). The «Мир» tab (F2).</summary>
        public static float DayGlow = 3f;

        /// <summary>Their thickness by day, times the night's (ShellGlowView.Thickness).</summary>
        public static float DayThickness = 2f;

        private void Restore()
        {
            _applied = false;
            ShellGlowView.Glow = 1f;
            ShellGlowView.Thickness = 1f;
            RenderSettings.fog = _fog;
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            if (_sun != null)
            {
                _sun.intensity = _sunIntensity;
                _sun.color = _sunColor;
                _sun.shadows = _sunShadows;
                _sun.shadowStrength = _sunShadowStrength;
                _sun.transform.rotation = _sunRotation;
            }
            if (_pipeline != null)
            {
                _pipeline.shadowDistance = _shadowDistance;
                _pipeline.shadowCascadeCount = _shadowCascades;
            }
            _pipeline = null;
            if (_camera != null)
            {
                _camera.clearFlags = _clear;
                _camera.backgroundColor = _background;
            }
            if (_volume != null)
                Destroy(_volume.gameObject);
            if (_profile != null)
                Destroy(_profile);
            _volume = null;
            RestoreOcclusion();
            _profile = null;
        }

        // A light grade over the camera's own volume (layer 9, the one its mask takes): a touch more colour and contrast.
        private void MakeVolume()
        {
            GameObject go = new("[DaylightVolume]") { layer = 9 };
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = _profile;

            ColorAdjustments grade = _profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(4f);
            grade.contrast.Override(-4f); // the sun brings its own contrast: a flatter grade reads cleaner (the user: dirty)
            grade.postExposure.Override(0f);

            // The camera profile's colour fringes and its bloom from 1.0 smeared the sunlit ground (the user: dirty):
            // no fringes by day, and only what outshines the sun (flashes, fire) blooms.
            ChromaticAberration fringes = _profile.Add<ChromaticAberration>(true);
            fringes.intensity.Override(0f);
            Bloom bloom = _profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f); // at 1.4 the tracers and shells lost their glow and looked thin (the user)
        }

        // ---- The screen-space AO (PC_Renderer) by day: the night's (1.5, 1.2 m, and full on the direct light) made the
        // sunlit ground grimy (the user). Its live settings are swapped for the day's and put back after; nothing marks
        // the renderer asset dirty, so the file on disk stays as it is. URP keeps the settings internal: by reflection,
        // once per switch. ----

        private const float AO_INTENSITY = 1.6f;    // the user: at 0.5 and at 1.1 too little AO ("оклюжена мало")
        private const float AO_RADIUS = 1.2f;
        private const float AO_DIRECT = 0.6f;    // share of the AO on the sun's light: some on the sunlit faces, not the night's full
        private const System.Reflection.BindingFlags ANY = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        private readonly System.Collections.Generic.List<(object settings, float intensity, float radius, float direct)> _occlusion = new();

        private void SoftenOcclusion()
        {
            _occlusion.Clear();
            if (_pipeline == null)
                return;
            foreach (ScriptableRendererData data in _pipeline.rendererDataList)
            {
                if (data == null)
                    continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                {
                    if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion")
                        continue;
                    object settings = feature.GetType().GetField("m_Settings", ANY)?.GetValue(feature);
                    if (settings == null)
                        continue;
                    _occlusion.Add((settings, Get(settings, "Intensity"), Get(settings, "Radius"), Get(settings, "DirectLightingStrength")));
                    Set(settings, "Intensity", AO_INTENSITY);
                    Set(settings, "Radius", AO_RADIUS);
                    Set(settings, "DirectLightingStrength", AO_DIRECT);
                }
            }
        }

        private void RestoreOcclusion()
        {
            foreach ((object settings, float intensity, float radius, float direct) in _occlusion)
            {
                Set(settings, "Intensity", intensity);
                Set(settings, "Radius", radius);
                Set(settings, "DirectLightingStrength", direct);
            }
            _occlusion.Clear();
        }

        private static float Get(object settings, string field) =>
            settings.GetType().GetField(field, ANY)?.GetValue(settings) is float f ? f : 0f;

        private static void Set(object settings, string field, float value) =>
            settings.GetType().GetField(field, ANY)?.SetValue(settings, value);

        private static Light FindSun()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) // perf-ok: once on switching
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        private static void Register()
        {
            if (s_registered)
                return;
            s_registered = true;
            DebugEntry toggle = DebugPanelRegistry.AddToggle(WorldDebugCommands.CATEGORY, "День (L), иначе ночь", () => Day, SetDay);
            toggle.Visible = () => s_live != null;
        }
    }
}
