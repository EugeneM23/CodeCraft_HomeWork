using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using Ticking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game
{
    /// <summary>
    /// Experiment (the user): a Silent Hill mood for the sandbox. Milky fog closes in at the edges of the view and the
    /// camera's background takes its colour, so the map's edges drown in it; the sun is dim and cold, the ambient grey;
    /// a volume drains the colour, darkens it a touch, tints it rusty-green, vignettes and grains it. Sodium street lamps
    /// stand about the map, a few flickering, and the player's tank carries a headlight. O switches it all on and off;
    /// off puts everything back as it was.
    /// </summary>
    public sealed class SandboxAtmosphere : MonoBehaviour, IUpdateListener
    {
        private static readonly Color FOG = new(0.52f, 0.53f, 0.51f);
        private const float FOG_CLEAR = 6.4f;   // m past the tank the fog starts: the camera's circle stays clear (the user)
        private const float FOG_DEPTH = 9.6f;  // m from where it starts to where it hides everything
        private const float FOG_NOISE = 5f;          // m the fog's edge strays in and out
        private const float FOG_NOISE_SCALE = 0.09f; // 1/m: tongues about 10 m across
        private static readonly int FogNoiseId = Shader.PropertyToID("_FogNoise");
        private static readonly int FogNoiseScaleId = Shader.PropertyToID("_FogNoiseScale");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        // A foggy dusk has no sharp shadows (the user): the sun casts none, the light is mostly the sky's, and the
        // screen-space AO (PC_Renderer) darkens the ground round houses and tanks instead.
        private const float SUN = 0.26f;                       // share of the sun's intensity: the moon's light
        private static readonly Color SUN_TINT = new(0.62f, 0.74f, 1f); // moonlight, cold (the user)
        // The moon stands ahead of the camera, as high as the camera looks down (a little lower): its light glances off
        // the wet roofs towards the eye (the user: glints on the roofs). It turns with the camera, slowly.
        private const float MOON_DROP = 8f;                    // deg below the camera's own pitch
        private const float MOON_FOLLOW = 1.5f;                // 1/s it swings after the camera
        private static readonly int RoofSheenId = Shader.PropertyToID("_RoofSheen");
        private static readonly Vector4 ROOF_SHEEN = new(2.6f, 0.78f, 0.2f, 1f); // over 2.6 m, smoothness, darker, on
        private static readonly int RoofGlintId = Shader.PropertyToID("_RoofGlint");
        private static readonly Vector4 ROOF_GLINT = new(220f, 5f, 0.3f, 0f); // the moon's glint: sharpness, strength, the ground puddles' share
        // Puddles on the grass (the user): up to 0.25 m over the ground, noise 0.33/m (patches of 2-3 m), 22 % of the grass.
        private static readonly int GroundPuddlesId = Shader.PropertyToID("_GroundPuddles");
        private static readonly Vector4 GROUND_PUDDLES = new(0.25f, 0.33f, 0.22f, 1f);
        private static readonly Color AMBIENT = new(0.23f, 0.24f, 0.24f); // the sky's light, up from the old 0.176 for the sun's share; not the exposure: flashes keep their brightness

        private const float LAMP_STEP = 14f;                   // m between lamps, about
        private const float LAMP_HEIGHT = 3.6f;
        private static readonly Color SODIUM = new(1f, 0.72f, 0.42f);
        private const float LAMP_INTENSITY = 6f;
        private const float LAMP_RANGE = 10f;

        // The town's own lamps (TownProp): street lamps on 4.5 m posts, park lamps on 3.3 m ones.
        private const float TOWN_LAMP_INTENSITY = 45f;
        private const float TOWN_LAMP_RANGE = 28f;
        private const float TOWN_PARK_LAMP_INTENSITY = 20f;
        private const float TOWN_PARK_LAMP_RANGE = 18f;
        private const float TOWN_SIGNAL_INTENSITY = 4f;
        private const float TOWN_SIGNAL_RANGE = 7f;
        private const float FLICKER_SHARE = 0.25f;

        /// <summary>On at the start; O toggles.</summary>
        public static bool On { get; set; } = true;

        /// <summary>The night is on the scene now (the day waits for it to go before it sets itself).</summary>
        public bool Applied => _applied;

        private Vector2 _mapMin = new(-36f, -36f);
        private Vector2 _mapMax = new(36f, 36f);
        private bool _applied;
        private bool _looped;

        // What it found, to put back.
        private bool _fog;
        private FogMode _fogMode;
        private Color _fogColor;
        private float _fogStart, _fogEnd;
        private AmbientMode _ambientMode;
        private Color _ambientLight;
        private Light _sun;
        private float _sunIntensity;
        private Color _sunColor;
        private LightShadows _sunShadows;
        private Quaternion _sunRotation;
        private Camera _camera;
        private CameraClearFlags _clear;
        private Color _background;

        private Volume _volume;
        private VolumeProfile _profile;
        private Transform _lamps;
        private GameObject _headlight;      // the tank lamps (MakeHeadlight)
        private float _lampsAt;

        public void Init(Vector2 mapMin, Vector2 mapMax)
        {
            _mapMin = mapMin + Vector2.one * 3f;
            _mapMax = mapMax - Vector2.one * 3f;
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        // The O key and switching the mood on and off work under the pause too; the mood's own work ticks from the game loop.
        private void Update() // perf-ok: the O key reads input every frame (also under the pause); the mood ticks from the game loop
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.oKey.wasPressedThisFrame)
                On = !On;

            // Not over the day (SandboxDaylight): it puts the scene's lighting back first, then the night takes it.
            if (On && !_applied && !SandboxDaylight.Lit)
                Apply();
            else if (!On && _applied)
                Restore();

            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        public void OnUpdate(float deltaTime)
        {
            if (!_applied)
                return;
            if (_lamps == null && Time.time >= _lampsAt)
            {
                MakeLamps();
                if (_lamps != null && _windows == null)
                    MakeWindows();
            }
            RedWindows();
            KeepFog();
            KeepMoon(deltaTime);
            Flicker();
            KeepHeadlight();
            KeepSearchlight();
        }

        private bool _moonAt;   // the moon has a direction (it swings from there)

        // The moon ahead of the camera, its light falling back towards it off level faces: the camera's yaw, and the
        // camera's pitch less MOON_DROP for its height. Follows the camera with a lag (no light jumping with every turn).
        private void KeepMoon(float deltaTime)
        {
            if (_sun == null)
                return;
            Camera cam = _camera != null ? _camera : Camera.main; // perf-ok: cached by Unity since 2020.2
            if (cam == null)
                return;
            Vector3 look = cam.transform.forward;
            Vector3 flat = new(look.x, 0f, look.z);
            if (flat.sqrMagnitude < 1e-4f)
                return;
            flat.Normalize();
            float pitch = Mathf.Asin(Mathf.Clamp(-look.y, -1f, 1f)) * Mathf.Rad2Deg;
            float elevation = Mathf.Clamp(pitch - MOON_DROP, 15f, 80f);
            // The light comes from the moon (ahead and up) towards the camera's side.
            Vector3 toMoon = flat * Mathf.Cos(elevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevation * Mathf.Deg2Rad);
            Quaternion want = Quaternion.LookRotation(-toMoon, Vector3.up);
            Transform sun = _sun.transform;
            sun.rotation = _moonAt ? Quaternion.Slerp(sun.rotation, want, 1f - Mathf.Exp(-MOON_FOLLOW * deltaTime)) : want;
            _moonAt = true;
        }

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
            if (_applied)
                Restore();
        }

        private void Apply()
        {
            _applied = true;
            s_live = this;

            _fog = RenderSettings.fog;
            _fogMode = RenderSettings.fogMode;
            _fogColor = RenderSettings.fogColor;
            _fogStart = RenderSettings.fogStartDistance;
            _fogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FOG;
            KeepFog();

            _ambientMode = RenderSettings.ambientMode;
            _ambientLight = RenderSettings.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AMBIENT;

            _sun = RenderSettings.sun != null ? RenderSettings.sun : FindSun();
            if (_sun != null)
            {
                _sunIntensity = _sun.intensity;
                _sunColor = _sun.color;
                _sunShadows = _sun.shadows;
                _sunRotation = _sun.transform.rotation;
                _sun.intensity *= SUN;
                _sun.color = SUN_TINT;
                _sun.shadows = LightShadows.None;
                _moonAt = false;
            }

            _camera = Camera.main; // perf-ok: once on toggle
            if (_camera != null)
            {
                _clear = _camera.clearFlags;
                _background = _camera.backgroundColor;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = FOG;
            }

            // A ragged edge to the fog (Game/Voxel): its depth strays up to this many metres in tongues this big.
            Shader.SetGlobalFloat(FogNoiseId, FOG_NOISE);
            Shader.SetGlobalFloat(FogNoiseScaleId, FOG_NOISE_SCALE);
            Shader.SetGlobalVector(RoofSheenId, ROOF_SHEEN);
            Shader.SetGlobalVector(RoofGlintId, ROOF_GLINT);
            Shader.SetGlobalVector(GroundPuddlesId, GROUND_PUDDLES);
            MakeVolume();
            // The lamps a moment later: on the scene's first frame the ground has no colliders yet to stand them on.
            _lampsAt = Time.time + 1.5f;
            MakeHeadlight();
            MakeSearchlight();
        }

        private void Restore()
        {
            _applied = false;
            RenderSettings.fog = _fog;
            Shader.SetGlobalFloat(FogNoiseId, 0f);
            RenderSettings.fogMode = _fogMode;
            RenderSettings.fogColor = _fogColor;
            RenderSettings.fogStartDistance = _fogStart;
            RenderSettings.fogEndDistance = _fogEnd;
            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientLight = _ambientLight;
            if (_sun != null)
            {
                _sun.intensity = _sunIntensity;
                _sun.color = _sunColor;
                _sun.shadows = _sunShadows;
                _sun.transform.rotation = _sunRotation;
            }
            Shader.SetGlobalVector(RoofSheenId, Vector4.zero);
            Shader.SetGlobalVector(RoofGlintId, Vector4.zero);
            Shader.SetGlobalVector(GroundPuddlesId, Vector4.zero);
            if (_camera != null)
            {
                _camera.clearFlags = _clear;
                _camera.backgroundColor = _background;
            }
            if (_volume != null)
                Destroy(_volume.gameObject);
            if (_profile != null)
                Destroy(_profile);
            if (_lamps != null)
                Destroy(_lamps.gameObject);
            if (_windows != null)
                Destroy(_windows.gameObject);
            _windows = null;
            _redWindows.Clear();
            _windowOf.Clear();
            if (_headlight != null)
                Destroy(_headlight);
            ClearGlass();
            _lampsOf = null;
            SearchlightBeams.Remove(_searchBeam);
            if (_searchlight != null)
                Destroy(_searchlight.gameObject);
            ClearBeamCone();
            _flicker.Clear();
            foreach (Material m in _made)
                if (m != null)
                    Destroy(m);
            _made.Clear();
        }

        // The lamps' and the searchlight's materials: gone with them, or every O (or day) left them behind.
        private readonly List<Material> _made = new();

        private Material Made(Material material)
        {
            _made.Add(material);
            return material;
        }

        // The fog from the camera's distance to the tank on (the user): zoomed out or in, round the tank it is clear and
        // only the edges of the view drown.
        private void KeepFog()
        {
            Transform body = PlayerBody();
            float near = body != null && _camera != null ? Vector3.Distance(_camera.transform.position, body.position) : 14f;
            RenderSettings.fogStartDistance = near + FOG_CLEAR;
            RenderSettings.fogEndDistance = near + FOG_CLEAR + FOG_DEPTH;
        }

        private static Light FindSun()
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) // perf-ok: once on toggle
                if (l.type == LightType.Directional)
                    return l;
            return null;
        }

        // A global volume over the camera's own: on layer 9, the one the camera's volume mask takes.
        private void MakeVolume()
        {
            GameObject go = new("[AtmosphereVolume]") { layer = 9 };
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 10f;
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _volume.sharedProfile = _profile;

            ColorAdjustments grade = _profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(-20f);
            grade.postExposure.Override(0f); // shot flashes and blasts as bright as ever (the user)
            grade.contrast.Override(4f);
            grade.colorFilter.Override(new Color(0.95f, 0.97f, 0.88f));

            Vignette vignette = _profile.Add<Vignette>(true);
            vignette.intensity.Override(0.22f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.08f, 0.07f, 0.06f));

            FilmGrain grain = _profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.2f);
            grain.response.Override(0.7f);
        }

        // Street lamps over the map: a post, an arm, a glowing head and a warm point light; none in a house.
        private void MakeLamps()
        {
            _lamps = new GameObject("[StreetLamps]").transform;
            _lamps.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material iron = Made(new Material(lit) { color = new Color(0.12f, 0.12f, 0.12f) });
            Material glow = Made(new Material(lit) { color = SODIUM });
            glow.EnableKeyword("_EMISSION");
            glow.SetColor(EmissionColorId, SODIUM * 3f);

            // A town (TestTown) has its own lamp posts, laid out along its streets and park paths: light those, put up none.
            if (LightTownLamps())
                return;

            for (float x = _mapMin.x; x <= _mapMax.x; x += LAMP_STEP)
            for (float z = _mapMin.y; z <= _mapMax.y; z += LAMP_STEP)
            {
                Vector3 at = new(x + Random.Range(-4f, 4f), 0f, z + Random.Range(-4f, 4f));
                if (!Ground(at, out Vector3 ground))
                    continue;
                Lamp(ground, Random.value * 360f, iron, glow);
            }
            if (_lamps.childCount == 0)
            {
                // No ground under any of them yet: once more in a second.
                Destroy(_lamps.gameObject);
                _lamps = null;
                _lampsAt = Time.time + 1f;
            }
        }

        /// <summary>A warm light in the glass of every town lamp (TownProp); false when the map has none.</summary>
        private bool LightTownLamps()
        {
            bool any = false;
            foreach (TownProp prop in FindObjectsByType<TownProp>(FindObjectsSortMode.None)) // perf-ok: once, when the night comes
            {
                if (prop.Kind == TownPropKind.TrafficLight)
                {
                    // A traffic light: one small light that moves between its red, amber and green glass.
                    Vector3[] signals = TownPropCatalog.TrafficLamps;
                    Light signal = new GameObject("Signal").AddComponent<Light>();
                    signal.transform.SetParent(_lamps, false);
                    signal.transform.position = prop.transform.TransformPoint(signals[0]);
                    signal.type = LightType.Point;
                    signal.range = TOWN_SIGNAL_RANGE;
                    signal.shadows = LightShadows.None;
                    signal.gameObject.AddComponent<TownLampLight>().Init(signal, prop, TOWN_SIGNAL_INTENSITY,
                        TownLampLight.MoodOf(prop.transform.position, true), signals);
                    continue;
                }

                if (!prop.IsLamp)
                    continue;
                any = true;
                Vector3[] heads = TownPropCatalog.LampHeads(prop.Kind);
                Vector3 head = Vector3.zero;
                foreach (Vector3 h in heads)
                    head += h;
                head /= heads.Length;
                Light light = new GameObject("Light").AddComponent<Light>();
                light.transform.SetParent(_lamps, false);
                light.transform.position = prop.transform.TransformPoint(head + Vector3.down * 0.3f);
                light.type = LightType.Point;
                light.color = SODIUM;
                // The user: much stronger and much further — pools of light that meet between neighbouring lamps (street
                // lamps stand 24-26 m apart). Forward+ lights them in clusters, no per-object limit; no shadows.
                bool street = heads.Length > 1;
                light.intensity = street ? TOWN_LAMP_INTENSITY : TOWN_PARK_LAMP_INTENSITY;
                light.range = street ? TOWN_LAMP_RANGE : TOWN_PARK_LAMP_RANGE;
                light.shadows = LightShadows.None;
                // Not all alike (the user): steady, sick, sparking without light, dead — by the lamp's place.
                light.gameObject.AddComponent<TownLampLight>().Init(light, prop, light.intensity,
                    TownLampLight.MoodOf(prop.transform.position, false), heads);
            }

            return any;
        }

        private void Lamp(Vector3 foot, float yaw, Material iron, Material glow)
        {
            Transform lamp = new GameObject("Lamp").transform;
            lamp.SetParent(_lamps, false);
            lamp.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Box(lamp, new Vector3(0f, LAMP_HEIGHT * 0.5f, 0f), new Vector3(0.14f, LAMP_HEIGHT, 0.14f), iron);
            // The arm and the head are small: no shadow (Performance.md, Render); the pole keeps its own.
            Box(lamp, new Vector3(0f, LAMP_HEIGHT - 0.05f, 0.45f), new Vector3(0.08f, 0.08f, 0.9f), iron, false);
            // Each head its own glass: it goes dark with its light (a fit, a death, a tank knocking it down).
            Material head = Made(new Material(glow));
            Box(lamp, new Vector3(0f, LAMP_HEIGHT - 0.15f, 0.85f), new Vector3(0.3f, 0.12f, 0.3f), head, false);

            Light light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp, false);
            light.transform.localPosition = new Vector3(0f, LAMP_HEIGHT - 0.4f, 0.85f);
            light.type = LightType.Point;
            light.color = SODIUM;
            light.intensity = LAMP_INTENSITY;
            light.range = LAMP_RANGE;
            light.shadows = LightShadows.None;

            // The tank knocks it down (the user).
            LampPost post = lamp.gameObject.AddComponent<LampPost>();
            post.Init(LAMP_HEIGHT, light, head, new Vector3(0f, LAMP_HEIGHT - 0.25f, 0.85f));

            if (Random.value < FLICKER_SHARE)
                _flicker.Add(SickLamp.Random(light, head, post, lamp.TransformPoint(new Vector3(0f, LAMP_HEIGHT - 0.25f, 0.85f))));
        }

        private static void Box(Transform parent, Vector3 local, Vector3 size, Material material, bool castShadow = true)
        {
            Transform box = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(box.GetComponent<Collider>());
            box.SetParent(parent, false);
            box.localPosition = local;
            box.localScale = size;
            Renderer r = box.GetComponent<Renderer>();
            r.sharedMaterial = material;
            if (!castShadow)
                r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---- A horror-film lamp (the user): steady, then now and then a fit - it stutters, dies, flares, sparks fly.
        // Each its own way (how long and how often its fits, how hard it snaps, how bright it flares, its hum), and some
        // after a fit go out and stay dark a while before they come back. ----

        private sealed class SickLamp
        {
            public Light Light;
            public Material Glass;
            public LampPost Post;
            public Vector3 Head;
            public float NextFit;
            public float FitUntil;
            public float DeadUntil;
            public float Level = 1f;

            // Its own character.
            public float FitMin, FitMax, GapMin, GapMax, Snap, Flare, Hum, HumDepth, Die;

            public static SickLamp Random(Light light, Material glass, LampPost post, Vector3 head) => new()
            {
                Light = light,
                Glass = glass,
                Post = post,
                Head = head,
                NextFit = Time.time + UnityEngine.Random.Range(0.5f, 6f),
                FitMin = UnityEngine.Random.Range(0.3f, 0.9f),
                FitMax = UnityEngine.Random.Range(1f, 2.4f),
                GapMin = UnityEngine.Random.Range(1.5f, 4f),
                GapMax = UnityEngine.Random.Range(5f, 14f),
                Snap = UnityEngine.Random.Range(0.15f, 0.5f),
                Flare = UnityEngine.Random.Range(1.1f, 1.9f),
                Hum = UnityEngine.Random.Range(1.5f, 6f),
                HumDepth = UnityEngine.Random.Range(0.05f, 0.25f),
                Die = UnityEngine.Random.Range(0f, 0.6f)
            };
        }

        private readonly List<SickLamp> _flicker = new();

        private void Flicker()
        {
            float t = Time.time;
            foreach (SickLamp lamp in _flicker)
            {
                if (lamp.Light == null || (lamp.Post != null && lamp.Post.Broken))
                    continue;

                if (t < lamp.DeadUntil)
                {
                    lamp.Level = 0f; // gone out; it comes back on its own later
                }
                else
                {
                    if (t >= lamp.NextFit && t >= lamp.FitUntil)
                    {
                        lamp.FitUntil = t + Random.Range(lamp.FitMin, lamp.FitMax);
                        lamp.NextFit = lamp.FitUntil + Random.Range(lamp.GapMin, lamp.GapMax);
                        // Some fits end in the dark: it dies and stays out a while.
                        if (Random.value < lamp.Die)
                        {
                            lamp.DeadUntil = lamp.FitUntil + Random.Range(8f, 25f);
                            lamp.NextFit = lamp.DeadUntil + Random.Range(0.5f, 3f);
                        }
                    }

                    if (t < lamp.FitUntil)
                    {
                        // Snaps between dead, a brownout and a flare; sparks off the head as it does.
                        if (Random.value < lamp.Snap)
                        {
                            float roll = Random.value;
                            lamp.Level = roll < 0.45f ? 0f : roll < 0.75f ? Random.Range(0.15f, 0.4f) : Random.Range(1.05f, lamp.Flare);
                            if (lamp.Level > 1f || Random.value < 0.25f)
                                VoxelSparks.Emit(lamp.Head, Vector3.down, Vector3.down + Random.insideUnitSphere * 0.6f,
                                    Random.Range(5, 12), 0.5f);
                        }
                    }
                    else
                    {
                        // Between fits: on, with its own hum in it.
                        lamp.Level = 1f - lamp.HumDepth * Mathf.PerlinNoise(lamp.Head.x * 3.1f, t * lamp.Hum);
                    }
                }

                lamp.Light.intensity = LAMP_INTENSITY * lamp.Level;
                lamp.Glass.SetColor(EmissionColorId, SODIUM * (3f * lamp.Level));
            }
        }

        // ---- Red windows (the user): the rule - a red light only in a window of a house that whispers
        // (SandboxHouseSounds): it comes on with the whisper, blinks and flickers while it lasts, then dies away. ----

        private static readonly Color WINDOW_RED = new(1f, 0.05f, 0.02f);
        private const float WINDOW_INTENSITY = 7f;
        private const float WINDOW_FADE = 1.2f;     // s it takes to die away after the whisper
        private static SandboxAtmosphere s_live;
        private Transform _windows;
        private readonly List<RedWindow> _redWindows = new();
        private readonly Dictionary<VoxelBody, RedWindow> _windowOf = new();

        private sealed class RedWindow
        {
            public Light Light;
            public float Phase;
            public float Until;
            public float Level;
            public Vector3 Glass;   // the opening, for the searchlight
        }

        private void MakeWindows()
        {
            _windows = new GameObject("[RedWindows]").transform;
            _windows.SetParent(transform, false);
            _windowOf.Clear();
        }

        /// <summary>
        /// A house whispers for <paramref name="seconds"/>: one of its windows goes red meanwhile (the same one every
        /// time, opened the first time). False - the mood is off or the house has no window; the point is the window's.
        /// </summary>
        public static bool Whisper(VoxelBody house, float seconds, out Vector3 window)
        {
            window = default;
            SandboxAtmosphere me = s_live;
            if (me == null || !me._applied || me._windows == null || house == null)
                return false;
            if (!me._windowOf.TryGetValue(house, out RedWindow w) || w.Light == null)
            {
                if (house.GlassCount == 0 || !house.TryGetGlassPoint(Random.Range(0, house.GlassCount), out Vector3 glass))
                    return false;
                // The window open (the user: no pane in the way): its glass taken out quietly, no shards; the light in
                // the room behind it, so the red comes out of the dark opening.
                Vector3 middle = house.WorldBounds.center;
                Vector3 outward = glass - new Vector3(middle.x, glass.y, middle.z);
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
                house.ShatterGlass(glass, 1f, 1.1f, 0, true);
                Light red = new GameObject("RedWindow").AddComponent<Light>();
                red.transform.SetParent(me._windows, false);
                red.transform.position = glass - outward * 0.6f;
                red.type = LightType.Point;
                red.color = WINDOW_RED;
                red.range = 4f;
                red.intensity = 0f;
                red.shadows = LightShadows.None;
                w = new RedWindow { Light = red, Phase = Random.value * 20f, Glass = glass };
                me._windowOf[house] = w;
                me._redWindows.Add(w);
            }
            w.Until = Time.time + seconds;
            // Every searchlight looks a few seconds (a 40 s whisper froze it - the user), if a tank of ours hears it.
            SearchlightCues.Notice(w.Glass, Mathf.Min(seconds, Random.Range(3f, 4f)));
            window = w.Light.transform.position;
            return true;
        }

        // While its house whispers: up, swelling and blinking; after, it dies away and stays dark.
        private void RedWindows()
        {
            bool fight = SandboxAlarm.Attacked;
            RedWindowsStep(fight);
        }

        private void RedWindowsStep(bool fight)
        {
            float t = Time.time;
            float dt = Time.deltaTime;
            foreach (RedWindow w in _redWindows)
            {
                if (w.Light == null)
                    continue;
                bool on = t < w.Until && !fight; // a fight hushes the whisper, its window goes dark with it
                w.Level = Mathf.MoveTowards(w.Level, on ? 1f : 0f, dt / (on ? 0.4f : WINDOW_FADE));
                if (w.Level <= 0f)
                {
                    w.Light.intensity = 0f;
                    continue;
                }
                float swell = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(w.Phase, t * 1.5f));
                bool blink = on && Mathf.PerlinNoise(w.Phase + 7f, t * 6f) < 0.3f;
                w.Light.intensity = WINDOW_INTENSITY * w.Level * swell * (blink ? 0.08f : 1f);
            }
        }

        // ---- The tank's lamps (the user): two headlights on the hull's front corners and two brake lights at the back ----

        private const float HEAD_INTENSITY = 16f;
        private const float HEAD_RANGE = 32f;
        private const float BRAKE_DIM = 1.2f;       // the rear lamps' light, cruising
        private const float BRAKE_BRIGHT = 6f;      // braking or backing
        private static readonly Color HEAD = new(1f, 0.93f, 0.8f);
        private static readonly Color BRAKE = new(1f, 0.08f, 0.05f);

        private Transform _lampsOf;                 // the hull they are on
        private readonly List<Light> _brakeLights = new();
        private readonly List<Material> _lampGlass = new(); // [0] the headlights', then the brake lights'
        private IReactiveVariable<Vector2> _drive;
        private Rigidbody _hullBody;
        private float _braking;
        private readonly ElectricFault _fault = new();
        private float _power = 1f;
        private readonly List<Light> _headBeams = new();

        private void MakeHeadlight()
        {
            _headlight = new GameObject("[TankLamps]");
            _headlight.transform.SetParent(transform, false);
            KeepHeadlight();
        }

        private void KeepHeadlight()
        {
            if (_headlight == null)
                return;
            if (!GameContext.TryGetInstance(out GameContext game) || !game.TryGetPlayerContext(out PlayerContext player)
                || !player.TryGetCharacter(out IReactiveVariable<IEntity> character) || character.Value == null
                || !character.Value.TryGetTransform(out Transform body) || body == null)
            {
                _headlight.SetActive(false);
                return;
            }
            _headlight.SetActive(true);
            if (_lampsOf != body)
                Mount(character.Value, body);
            // The wiring shorts now and then (the user): every lamp of the tank stutters with it (no sparks - the user).
            _power = _fault.Level();
            foreach (Light beam in _headBeams)
                if (beam != null)
                    beam.intensity = HEAD_INTENSITY * _power;
            if (_lampGlass.Count > 0 && _lampGlass[0] != null)
                _lampGlass[0].SetColor(EmissionColorId, HEAD * (6f * _power));
            Brake();
        }

        // Builds the lamps on this hull: at its box's front and rear corners, a little proud of it.
        private void Mount(IEntity tank, Transform body)
        {
            _lampsOf = body;
            foreach (Transform child in _headlight.transform)
                Destroy(child.gameObject);
            ClearGlass();
            _headlight.transform.SetParent(body, false);
            _headlight.transform.localPosition = Vector3.zero;
            _headlight.transform.localRotation = Quaternion.identity;
            tank.TryGetDriveInput(out _drive);
            _hullBody = body.GetComponent<Rigidbody>();

            BoxCollider hull = null;
            float volume = 0f;
            foreach (BoxCollider box in body.GetComponents<BoxCollider>())
            {
                if (box.isTrigger)
                    continue;
                float v = box.size.x * box.size.y * box.size.z;
                if (v > volume)
                {
                    volume = v;
                    hull = box;
                }
            }
            Vector3 c = hull != null ? hull.center : new Vector3(0f, 1f, 0f);
            Vector3 h = hull != null ? hull.size * 0.5f : new Vector3(1.6f, 0.6f, 3f);
            float y = c.y + h.y * 0.35f;
            float x = h.x * 0.72f;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material headGlass = new(lit) { color = HEAD };
            headGlass.EnableKeyword("_EMISSION");
            headGlass.SetColor(EmissionColorId, HEAD * 6f);
            _lampGlass.Add(headGlass);

            foreach (float side in new[] { -1f, 1f })
            {
                Transform lamp = Lamp(new Vector3(c.x + x * side, y, c.z + h.z + 0.12f), new Vector3(0.28f, 0.2f, 0.12f), headGlass);
                Light beam = new GameObject("Beam").AddComponent<Light>();
                beam.transform.SetParent(lamp, false);
                beam.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                beam.transform.localRotation = Quaternion.Euler(14f, side * 6f, 0f);
                beam.type = LightType.Spot;
                beam.color = HEAD;
                beam.intensity = HEAD_INTENSITY;
                beam.range = HEAD_RANGE;
                beam.spotAngle = 70f;
                beam.innerSpotAngle = 35f;
                beam.shadows = LightShadows.None; // new lights in battle cast no shadows (Performance.md, Render)
                _headBeams.Add(beam);
                SearchlightBeams.Add(beam); // the house cockroaches run from it (SandboxHouseRoaches)

                Material glass = new(lit) { color = BRAKE };
                glass.EnableKeyword("_EMISSION");
                glass.SetColor(EmissionColorId, BRAKE * 1.5f);
                _lampGlass.Add(glass);
                Transform tail = Lamp(new Vector3(c.x + x * side, y, c.z - h.z - 0.12f), new Vector3(0.24f, 0.14f, 0.1f), glass);
                Light red = new GameObject("Glow").AddComponent<Light>();
                red.transform.SetParent(tail, false);
                red.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                red.type = LightType.Point;
                red.color = BRAKE;
                red.range = 4f;
                red.intensity = BRAKE_DIM;
                red.shadows = LightShadows.None;
                _brakeLights.Add(red);
            }
        }

        // A lamp: an empty at the spot (its light hangs on it at unit scale) with the glass box under it.
        private Transform Lamp(Vector3 local, Vector3 size, Material glass)
        {
            Transform lamp = new GameObject("Lamp").transform;
            lamp.SetParent(_headlight.transform, false);
            lamp.localPosition = local;
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(lamp, false);
            shape.transform.localScale = size;
            Renderer r = shape.GetComponent<Renderer>();
            r.sharedMaterial = glass;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return lamp;
        }

        // The brake lights flare while the tank brakes or backs: the stick back, or let off while it still rolls on.
        private void Brake()
        {
            if (_brakeLights.Count == 0)
                return;
            float stick = _drive != null ? _drive.Value.y : 0f;
            float speed = _hullBody != null && _lampsOf != null ? Vector3.Dot(_hullBody.linearVelocity, _lampsOf.forward) : 0f;
            bool braking = stick < -0.05f || (stick < 0.05f && speed > 0.6f);
            _braking = Mathf.MoveTowards(_braking, braking ? 1f : 0f, Time.deltaTime * 8f);
            foreach (Light l in _brakeLights)
                if (l != null)
                    l.intensity = Mathf.Lerp(BRAKE_DIM, BRAKE_BRIGHT, _braking) * _power;
            for (int i = 1; i < _lampGlass.Count; i++)
                _lampGlass[i].SetColor(EmissionColorId, BRAKE * (Mathf.Lerp(1.5f, 7f, _braking) * _power));
        }

        private void ClearGlass()
        {
            foreach (Material m in _lampGlass)
                if (m != null)
                    Destroy(m);
            _lampGlass.Clear();
            _brakeLights.Clear();
            for (int i = 0; i < _headBeams.Count; i++)
                SearchlightBeams.Remove(_headBeams[i]);
            _headBeams.Clear();
        }

        // ---- The searchlight on the turret's roof (the user): it finds the nearest enemy and lights it ----
        private const float SEARCH_RANGE = 48f;     // m it looks for zombies in
        private const float BOSS_RANGE = 60f;       // m a boss is picked out from: about the edge of the view
        private const float SEARCH_TURN = 22f;      // how fast it swings onto one (1/s)
        private const float SEARCH_MIN = 3.5f;      // m: nearer ones (on the armour, at the tracks) are passed over
        private const float SEARCH_INTENSITY = 220f; // the user: stronger, wider, further
        private const float SHOT_LIGHT = 3f;        // s the light stays on where we shot
        private IEntity _roofOf;
        private float _roof;
        private Transform _searchlight;
        private Light _searchBeam;

        private void MakeSearchlight()
        {
            _searchlight = new GameObject("[Searchlight]").transform;
            _searchlight.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material iron = Made(new Material(lit) { color = new Color(0.1f, 0.1f, 0.11f) });
            Material lens = Made(new Material(lit) { color = new Color(1f, 0.97f, 0.9f) });
            lens.EnableKeyword("_EMISSION");
            lens.SetColor(EmissionColorId, new Color(1f, 0.97f, 0.9f) * 4f);
            Box(_searchlight, new Vector3(0f, 0f, 0f), new Vector3(0.32f, 0.3f, 0.42f), iron);
            Box(_searchlight, new Vector3(0f, 0f, 0.215f), new Vector3(0.26f, 0.24f, 0.02f), lens);

            _searchBeam = new GameObject("Beam").AddComponent<Light>();
            _searchBeam.transform.SetParent(_searchlight, false);
            _searchBeam.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            _searchBeam.type = LightType.Spot;
            _searchBeam.color = new Color(1f, 0.96f, 0.88f);
            _searchBeam.intensity = SEARCH_INTENSITY;
            _searchBeam.range = BOSS_RANGE + 12f;
            _searchBeam.spotAngle = 32f;
            _searchBeam.innerSpotAngle = 24f; // a sharper edge to the spot
            _searchBeam.shadows = LightShadows.None; // new lights in battle cast no shadows (Performance.md, Render)
            SearchlightBeams.Add(_searchBeam); // the house cockroaches run from it (SandboxHouseRoaches)
            MakeBeamCone();
        }

        // ---- The beam itself in the fog (the user: a soft ray from the searchlight) ----
        private const float BEAM_LENGTH = 26f;     // m it shows for, fading out along it
        private const float BEAM_HALF_ANGLE = 12f; // deg: a little narrower than the light's spot (16°), its edge soft (the user: more blurred)
        private const float BEAM_START = 0.12f;    // m: its radius at the lens
        private const int BEAM_SIDES = 20;
        private const int BEAM_RINGS = 10;         // along it: the fog is worked out per vertex
        private const string BEAM_MATERIAL = "Vfx/LightBeam";
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private Material _beamMaterial;
        private Mesh _beamMesh;
        private float _beamStrength;
        private float _beamPower = -1f;

        private void MakeBeamCone()
        {
            Material shared = Resources.Load<Material>(BEAM_MATERIAL);
            if (shared == null)
            {
                Shader shader = Shader.Find("Game/LightBeam");
                if (shader == null)
                    return;
                shared = new Material(shader);
            }
            _beamMaterial = new Material(shared); // its strength follows the tank's power
            _beamStrength = _beamMaterial.GetFloat(StrengthId);
            _beamMesh = ConeMesh(BEAM_LENGTH, BEAM_START, BEAM_LENGTH * Mathf.Tan(BEAM_HALF_ANGLE * Mathf.Deg2Rad));

            GameObject cone = new("BeamCone");
            cone.transform.SetParent(_searchlight, false);
            cone.transform.localPosition = new Vector3(0f, 0f, 0.23f);
            cone.AddComponent<MeshFilter>().sharedMesh = _beamMesh;
            MeshRenderer r = cone.AddComponent<MeshRenderer>();
            r.sharedMaterial = _beamMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        private void KeepBeamCone()
        {
            if (_beamMaterial == null || Mathf.Approximately(_beamPower, _power))
                return;
            _beamPower = _power;
            _beamMaterial.SetFloat(StrengthId, _beamStrength * _power);
        }

        private void ClearBeamCone()
        {
            if (_beamMaterial != null)
                Destroy(_beamMaterial);
            if (_beamMesh != null)
                Destroy(_beamMesh);
            _beamMaterial = null;
            _beamMesh = null;
            _beamPower = -1f;
        }

        /// <summary>
        /// An open cone along +Z from radius <paramref name="r0"/> at 0 to <paramref name="r1"/> at
        /// <paramref name="length"/>: uv.x round it, uv.y along it (0 at the lamp), normals out from its axis.
        /// </summary>
        public static Mesh ConeMesh(float length, float r0, float r1)
        {
            int ring = BEAM_SIDES + 1;
            var vertices = new Vector3[ring * (BEAM_RINGS + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            for (int j = 0; j <= BEAM_RINGS; j++)
            {
                float v = j / (float)BEAM_RINGS;
                float radius = Mathf.Lerp(r0, r1, v);
                for (int i = 0; i < ring; i++)
                {
                    float u = i / (float)BEAM_SIDES;
                    float a = u * Mathf.PI * 2f;
                    Vector3 round = new(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    int k = j * ring + i;
                    vertices[k] = round * radius + new Vector3(0f, 0f, v * length);
                    normals[k] = round;
                    uvs[k] = new Vector2(u, v);
                }
            }

            var triangles = new int[BEAM_SIDES * BEAM_RINGS * 6];
            int t = 0;
            for (int j = 0; j < BEAM_RINGS; j++)
            for (int i = 0; i < BEAM_SIDES; i++)
            {
                int a = j * ring + i;
                int b = a + ring;
                triangles[t++] = a;
                triangles[t++] = b;
                triangles[t++] = a + 1;
                triangles[t++] = a + 1;
                triangles[t++] = b;
                triangles[t++] = b + 1;
            }

            var mesh = new Mesh { name = "SearchlightBeam", vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            mesh.bounds = new Bounds(new Vector3(0f, 0f, length * 0.5f), new Vector3(r1 * 2f, r1 * 2f, length));
            return mesh;
        }

        private void KeepSearchlight()
        {
            if (_searchlight == null)
                return;
            if (!GameContext.TryGetInstance(out GameContext game) || !game.TryGetPlayerContext(out PlayerContext player)
                || !player.TryGetCharacter(out IReactiveVariable<IEntity> character) || character.Value == null)
            {
                _searchlight.gameObject.SetActive(false);
                return;
            }
            IEntity tank = character.Value;
            Transform pivot = tank.TryGetTurretPivot(out Transform turret) && turret != null ? turret
                : tank.TryGetTransform(out Transform body) ? body : null;
            if (pivot == null)
            {
                _searchlight.gameObject.SetActive(false);
                return;
            }
            _searchlight.gameObject.SetActive(true);
            _searchBeam.intensity = SEARCH_INTENSITY * _power; // it shorts with the rest of the tank's lamps
            KeepBeamCone();
            // Mounted on the turret (the user: fine if it rocks with the tank): it sits on its roof and leans with it.
            // The visible turret, which rocks on the hull's springs (the pivot does not: the light floated over it).
            Transform mount = tank.TryGetTurretVisual(out Transform turretVisual) && turretVisual != null ? turretVisual : pivot;
            if (_searchlight.parent != mount)
            {
                // Its height worked out once, with the tank at rest: from then on it rides the turret.
                float roofY = pivot.position.y + RoofOver(tank, pivot);
                _searchlight.SetParent(mount, true);
                _searchlight.localPosition = new Vector3(0f, mount.InverseTransformPoint(new Vector3(mount.position.x, roofY, mount.position.z)).y, 0f);
            }

            // The nearest enemy in reach, a little over its feet; none — a house's walls, swept; no house either — it
            // feels about the ground round the tank as if hunting for someone (the user).
            // No monster: where our shells went, a few seconds after a shot (the user).
            Vector3 look = Track(game) ? _trackPoint - _searchlight.position
                : PlayerShots.TryRecent(SHOT_LIGHT, out Vector3 shot) ? shot - _searchlight.position
                : SearchlightCues.TryCurrent(out Vector3 cue) ? Cue(cue) - _searchlight.position
                : FollowRoach(pivot.position, out Vector3 roach) ? roach - _searchlight.position
                : Idle(pivot) - _searchlight.position;
            if (look.sqrMagnitude < 1e-4f)
                return;
            Quaternion want = Quaternion.FromToRotation(Vector3.up, _searchlight.parent.up) * Quaternion.LookRotation(look.normalized, Vector3.up);
            _searchlight.rotation = Quaternion.Slerp(_searchlight.rotation, want, 1f - Mathf.Exp(-SEARCH_TURN * Time.deltaTime));
        }

        // ---- Following monsters (the user: it lost them too easily and flicked to the houses) ----

        private const float HOLD = 2.5f;         // s it keeps on the last place it saw them before it looks about again
        private const float SWITCH = 0.6f;       // another target takes over only once this much nearer (share of the distance)
        private const float FOLLOW = 5f;          // how fast its point slides after the group (1/s): keeps up with a chase
        private Vector3 _trackPoint;
        private float _trackUntil;
        private bool _trackingBoss;
        private bool _tracking;

        // The monsters to light: the nearest boss or the nearest zombies (FindGroup), whichever is nearer — the one it is on
        // keeps it until the other is much nearer; its point slides after the group, not from zombie to zombie; and if
        // they are lost a moment it holds on where they were. False: nothing to follow, look about.
        private bool Track(GameContext game)
        {
            float t = Time.time;
            Vector3 at = _searchlight.position;
            bool haveBoss = SearchlightTargets.TryNearest(at, BOSS_RANGE, out Transform boss);
            float bossD = haveBoss ? Flat(boss.position - at).magnitude : float.MaxValue;

            // The group search (about 90 counts over the horde) runs GROUP_EVERY s apart, not every frame: its point
            // slides after the group anyway.
            if (t >= _groupNext)
            {
                _groupNext = t + GROUP_EVERY;
                _haveGroup = FindGroup(game, at, out _group);
            }
            bool haveGroup = _haveGroup;
            Vector3 group = _group;
            float groupD = haveGroup ? Flat(group - at).magnitude : float.MaxValue;

            if (haveBoss || haveGroup)
            {
                bool boss1 = _tracking && _trackingBoss
                    ? haveBoss && (!haveGroup || groupD > bossD * SWITCH)
                    : haveBoss && (!haveGroup || bossD < groupD * SWITCH);
                if (_tracking && !_trackingBoss && !haveGroup)
                    boss1 = true;
                Vector3 target = boss1 ? boss.position : group + Vector3.up * 0.9f;
                bool jump = !_tracking || boss1 != _trackingBoss;
                _trackingBoss = boss1;
                _tracking = true;
                _trackUntil = t + HOLD;
                _trackPoint = jump ? target : Vector3.Lerp(_trackPoint, target, 1f - Mathf.Exp(-FOLLOW * Time.deltaTime));
                return true;
            }

            if (_tracking && t < _trackUntil)
                return true; // lost them a moment: stay on where they were
            _tracking = false;
            return false;
        }

        private const float GROUP_EVERY = 0.2f;  // s between group searches
        private float _groupNext;
        private bool _haveGroup;
        private Vector3 _group;

        // The monsters nearest the tank, past the ones on its armour (the user: when they chase it, the light's middle is
        // on the nearest ones). The middle of the crowd round the nearest one, so the spot holds the front of the pack,
        // not one zombie; at the monsters' own height (TryFindDensest answers at the height it is asked from: asked from
        // the light, the point hung metres over their heads and the beam went past them).
        private bool FindGroup(GameContext game, Vector3 at, out Vector3 group)
        {
            group = default;
            if (!game.TryGetEnemyTargets(out IEnemyTargets targets) || targets is not EnemyTargets all)
                return false;

            Vector3 tank = _lampsOf != null ? _lampsOf.position : at;

            // They are at the tank already (the user): the light goes straight onto the tank, where they cling to it.
            if (all.CountInRadius(tank, CLOSE) > 0)
            {
                if (!all.TryFindDensest(tank, CLOSE, CLOSE_RADIUS, out group))
                    group = tank;
                // Not straight under the lamp (no way to aim there): onto the hull before it.
                Vector3 off = Flat(group - at);
                if (off.magnitude < CLOSE_MIN && _lampsOf != null)
                    group += Flat(_lampsOf.forward).normalized * (CLOSE_MIN - off.magnitude);
                return true;
            }

            if (!all.TryFindNearestBeyond(tank, SEARCH_MIN, SEARCH_RANGE, out EnemyRef _, out Vector3 nearest))
                return false;

            group = nearest;
            if (all.TryFindDensest(nearest, FRONT_REACH, FRONT_RADIUS, out Vector3 front) &&
                Flat(front - tank).magnitude > SEARCH_MIN)
                group = front; // at nearest.y
            return true;
        }

        private const float CLOSE = 4.5f;        // m from the tank: monsters this near are lit on the tank itself
        private const float CLOSE_RADIUS = 2f;   // m: the patch of them on the hull it centres on
        private const float CLOSE_MIN = 1f;      // m out from under the lamp the spot is put, at least
        private const float FRONT_REACH = 3f;   // m from the nearest monster the spot's middle may move to the bulk of them
        private const float FRONT_RADIUS = 2.5f; // m: the patch the light's spot covers there, about

        private const float HOUSE_RANGE = 40f;
        private VoxelBody _house;

        // No enemy (the user: nervous, like someone looking about): glances — the light jumps to a spot, holds it a moment
        // with a tremor, then jerks to the next. Over the houses about, a different one every few seconds, from the foot
        // to the eaves and the roof (the user); with no house, about the ground before the turret. Monsters come first.
        private const float GLANCE_MIN = 0.3f;   // s a glance holds, at least
        private const float GLANCE_MAX = 1f;
        // Mostly the ground floor, the upper storeys now and then, the roof rarely (the user: the other way round from
        // before, when it was even up the wall and a quarter on the roof). Height share = value^GLANCE_LOW: about 60 %
        // of the glances in the lower third of the wall.
        private const float GLANCE_LOW = 2.2f;
        private const float GLANCE_ROOF = 0.07f;
        private float _glanceUntil;
        private Vector2 _glance;                 // house: share across its face and up it; ground: yaw (deg) and reach (m)
        private VoxelBody _glancedHouse;

        // ---- A cockroach on a wall (the user): lighting a house, the searchlight picks one out and follows it while
        // nothing more important wants the light; a minor target - dropped once it goes in at a window, once the tank has
        // moved on (to another house), or after a while. ----
        private const float ROACH_NEAR = 20f;    // m from the tank it still follows one
        private const float ROACH_HOLD = 12f;    // s at most on one
        private const float ROACH_REST = 4f;     // s before it picks out another
        private int _roachId = -1;
        private float _roachUntil;
        private float _roachAgainAt;
        private Vector3 _roachAt;

        private bool FollowRoach(Vector3 tank, out Vector3 at)
        {
            float t = Time.time;
            at = default;
            if (_roachId >= 0)
            {
                if (t < _roachUntil && HouseCrawlers.TryGet(_roachId, out HouseCrawlers.Crawler c)
                    && Flat(c.Position - tank).magnitude < ROACH_NEAR)
                {
                    _roachAt = Vector3.Lerp(_roachAt, c.Position, 1f - Mathf.Exp(-8f * Time.deltaTime));
                    at = _roachAt;
                    return true;
                }
                _roachId = -1;
                _roachAgainAt = t + ROACH_REST;
                return false;
            }

            // Picked out only on the house the light is sweeping now, the one nearest where it shines.
            if (t < _roachAgainAt || _house == null)
                return false;
            Vector3 middle = _house.WorldBounds.center;
            float best = float.MaxValue;
            foreach (HouseCrawlers.Crawler c in HouseCrawlers.Visible)
            {
                if (Flat(c.House - middle).magnitude > 1.5f || Flat(c.Position - tank).magnitude > ROACH_NEAR)
                    continue;
                float d = (c.Position - (_searchlight.position + _searchlight.forward * 10f)).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    _roachId = c.Id;
                    _roachAt = c.Position;
                }
            }
            if (_roachId < 0)
                return false;
            _roachUntil = t + ROACH_HOLD;
            at = _roachAt;
            return true;
        }

        // A cue (SearchlightCues): straight onto it, a hand's tremor on the light.
        private static Vector3 Cue(Vector3 at)
        {
            float t = Time.time;
            return at + new Vector3(Mathf.PerlinNoise(t * 9f, 1.3f) - 0.5f, Mathf.PerlinNoise(t * 9f, 4.7f) - 0.5f,
                Mathf.PerlinNoise(t * 9f, 8.1f) - 0.5f) * 0.15f;
        }

        private Vector3 Idle(Transform pivot)
        {
            float t = Time.time;
            Vector3 from = _searchlight.position;

            // The houses about, looked up now and then; a different one every few seconds, not always the nearest.
            if (t >= _housesAt)
            {
                _housesAt = t + 2f;
                HousesAbout(from, _houses);
                if (_house != null && !_houses.Contains(_house))
                    _house = null;
            }
            if (_houses.Count > 0 && (_house == null || t >= _houseUntil))
            {
                VoxelBody next = _houses[Random.Range(0, _houses.Count)];
                if (_houses.Count > 1)
                    for (int tries = 0; tries < 4 && next == _house; tries++)
                        next = _houses[Random.Range(0, _houses.Count)];
                _house = next;
                _houseUntil = t + Random.Range(5f, 10f); // the user: twice as long on one house
            }
            if (_houses.Count == 0)
                _house = null;

            bool atHouse = _house != null;
            if (t >= _glanceUntil || _glancedHouse != _house)
            {
                _glanceUntil = t + Random.Range(GLANCE_MIN, GLANCE_MAX);
                _glancedHouse = _house;
                // House: a share across its face (-1..1), a height share (0 the foot .. 1 the eaves), and on the roof or
                // not. Ground: a yaw and a reach.
                _glance = atHouse
                    ? new Vector2(Random.Range(-0.9f, 0.9f), Mathf.Pow(Random.value, GLANCE_LOW))
                    : new Vector2(Random.Range(-80f, 80f), Random.Range(8f, 26f));
                _glanceRoof = atHouse && Random.value < GLANCE_ROOF;
            }

            // The tremor of a hand on the light while it holds.
            Vector3 tremor = new(Mathf.PerlinNoise(t * 9f, 1.3f) - 0.5f, Mathf.PerlinNoise(t * 9f, 4.7f) - 0.5f,
                Mathf.PerlinNoise(t * 9f, 8.1f) - 0.5f);

            if (atHouse)
            {
                Bounds b = _house.WorldBounds;
                Vector3 middle = b.center;
                Vector3 along = Vector3.Cross(Vector3.up, middle - from);
                along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right;
                float halfWidth = Mathf.Abs(along.x) * b.extents.x + Mathf.Abs(along.z) * b.extents.z;
                Vector3 spot = middle + along * (_glance.x * halfWidth);
                // The roof: its top, a little in from the near edge; else somewhere from the foot to the eaves.
                spot.y = _glanceRoof ? b.max.y - 0.3f : Mathf.Lerp(b.min.y + 0.4f, b.max.y - 1.5f, _glance.y);
                return spot + tremor * 0.3f;
            }

            Vector3 forward = pivot.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 ground = pivot.position + Quaternion.AngleAxis(_glance.x, Vector3.up) * forward * _glance.y;
            ground.y = pivot.position.y;
            return ground + tremor * 0.4f;
        }

        private readonly List<VoxelBody> _houses = new();
        private float _housesAt;
        private float _houseUntil;
        private bool _glanceRoof;

        // The standing houses (big static voxel bodies, not the ground) within reach.
        // Seen (the user: not the houses past the edge of the view): on screen, and nearer the camera than where the
        // fog has mostly closed in.
        private bool InSight(Vector3 point)
        {
            if (_camera == null)
                return true;
            Vector3 view = _camera.WorldToViewportPoint(point);
            if (view.z <= 0f || view.x < 0.02f || view.x > 0.98f || view.y < 0.02f || view.y > 0.98f)
                return false;
            float clear = RenderSettings.fogStartDistance + (RenderSettings.fogEndDistance - RenderSettings.fogStartDistance) * 0.4f;
            return view.z < clear;
        }

        private void HousesAbout(Vector3 from, List<VoxelBody> into)
        {
            into.Clear();
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody b = bodies[i];
                if (b == null || !b.IsCreated || b.IsTerrain || !b.IsStatic || b.SolidCount < 2000)
                    continue;
                Vector3 near = b.WorldBounds.ClosestPoint(from);
                Vector3 d = near - from;
                d.y = 0f;
                if (d.sqrMagnitude < HOUSE_RANGE * HOUSE_RANGE && InSight(near))
                    into.Add(b);
            }
        }

        // How high over the turret's pivot its roof is: the top of the turret's drawn parts, once per tank.
        private float RoofOver(IEntity tank, Transform pivot)
        {
            if (ReferenceEquals(tank, _roofOf))
                return _roof;
            _roofOf = tank;
            _roof = 2.2f;
            Transform turret = tank.TryGetTurretVisual(out Transform visual) && visual != null ? visual : pivot;
            float top = float.MinValue;
            foreach (Renderer r in turret.GetComponentsInChildren<Renderer>())
                if (r.enabled && r is not ParticleSystemRenderer && (_searchlight == null || !r.transform.IsChildOf(_searchlight)))
                    top = Mathf.Max(top, r.bounds.max.y);
            if (top > float.MinValue)
                _roof = top - pivot.position.y + 0.18f;
            return _roof;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        internal static Transform PlayerBody()
        {
            if (!GameContext.TryGetInstance(out GameContext game) || !game.TryGetPlayerContext(out PlayerContext player)
                || !player.TryGetCharacter(out IReactiveVariable<IEntity> character) || character.Value == null)
                return null;
            return character.Value.TryGetTransform(out Transform t) ? t : null;
        }

        // The voxel ground under a point, with no house or wall standing on it.
        private static bool Ground(Vector3 at, out Vector3 point)
        {
            point = at;
            // Shared buffers: the lamps are set out in one frame, dozens of calls (no array per call).
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, 60f, at.z), Vector3.down, GroundHits, 120f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                VoxelBody body = hit.collider.GetComponentInParent<VoxelBody>();
                if (body != null && body.IsTerrain && hit.distance < best)
                {
                    best = hit.distance;
                    point = hit.point;
                }
            }
            if (best == float.MaxValue)
                return false;
            // Something solid standing over the ground there (a house): no lamp. The bedrock under the ground does not count.
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                if (hit.distance >= best || (hit.rigidbody != null && !hit.rigidbody.isKinematic))
                    continue;
                VoxelBody body = hit.collider.GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            // Not hard against a house (the user): nothing but the ground within a couple of metres round it.
            int nearCount = Physics.OverlapSphereNonAlloc(point + Vector3.up * 1.5f, LAMP_CLEAR, NearColliders, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearCount; i++)
            {
                Collider near = NearColliders[i];
                if (near.attachedRigidbody != null && !near.attachedRigidbody.isKinematic)
                    continue;
                VoxelBody body = near.GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            return true;
        }

        private const float LAMP_CLEAR = 2.5f; // m a lamp stands off the houses
        private static readonly RaycastHit[] GroundHits = new RaycastHit[128];
        private static readonly Collider[] NearColliders = new Collider[128];
    }
}
