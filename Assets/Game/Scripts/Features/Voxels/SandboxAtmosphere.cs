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
    /// off puts everything back as it was. The rules live in AtmosphereSkyUseCase, AtmosphereLampsUseCase,
    /// AtmosphereRedWindowsUseCase, TankLampsUseCase and AtmosphereSearchlightUseCase; this builds and
    /// clears the Unity objects.
    /// </summary>
    public sealed class SandboxAtmosphere : MonoBehaviour, IUpdateListener
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>On at the start; O toggles.</summary>
        public static bool On { get; set; } = true;

        /// <summary>The night is on the scene now (the day waits for it to go before it sets itself).</summary>
        public bool Applied => _applied;

        private Vector2 _mapMin = new(-36f, -36f);
        private Vector2 _mapMax = new(36f, 36f);
        private bool _applied;
        private bool _looped;

        // What it found, to put back; the sun and the camera it took over.
        private AtmosphereSkyUseCase.SkySnapshot _sky;
        private bool _moonAt;   // the moon has a direction (it swings from there)

        private GameContext _game;   // the level whose alarm lights the windows red
        private Volume _volume;
        private VolumeProfile _profile;
        private VoxelSparks _sparks;
        private Transform _lamps;
        private GameObject _headlight;      // the tank lamps (MakeHeadlight)
        private float _lampsAt;

        public void Init(Vector2 mapMin, Vector2 mapMax, GameContext game)
        {
            _game = game;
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
            AtmosphereRedWindowsUseCase.StepWindows(_redWindows, Time.time, Time.deltaTime, SandboxAlarm.Attacked(_game));
            AtmosphereSkyUseCase.KeepFog(_sky.Camera, PlayerBody());
            KeepMoon(deltaTime);
            AtmosphereLampsUseCase.FlickerAll(_flicker, Time.time, CombatVfxUseCase.Find(ref _sparks));
            KeepHeadlight();
            KeepSearchlight();
        }

        // The moon ahead of the camera, following it with a lag (AtmosphereSkyUseCase.AimMoon).
        private void KeepMoon(float deltaTime)
        {
            if (_sky.Sun == null)
                return;
            Camera cam = _sky.Camera != null ? _sky.Camera : Camera.main; // perf-ok: cached by Unity since 2020.2
            if (cam == null)
                return;
            Transform sun = _sky.Sun.transform;
            if (!AtmosphereSkyUseCase.AimMoon(cam.transform.forward, sun.rotation, _moonAt, deltaTime, out Quaternion rotation))
                return;
            sun.rotation = rotation;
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
            AtmosphereSkyUseCase.ApplyNight(ref _sky, Camera.main, PlayerBody()); // perf-ok: Camera.main once on toggle
            if (_sky.Sun != null)
                _moonAt = false;
            MakeVolume();
            // The lamps a moment later: on the scene's first frame the ground has no colliders yet to stand them on.
            _lampsAt = Time.time + 1.5f;
            MakeHeadlight();
            MakeSearchlight();
        }

        private void Restore()
        {
            _applied = false;
            AtmosphereSkyUseCase.RestoreScene(in _sky);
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

        // ---- Street lamps over the map: a post, an arm, a glowing head and a warm point light; none in a house. ----

        private static readonly RaycastHit[] GroundHits = new RaycastHit[128];
        private static readonly Collider[] NearColliders = new Collider[128];
        private readonly List<AtmosphereLampsUseCase.SickLamp> _flicker = new();

        private void MakeLamps()
        {
            _lamps = new GameObject("[StreetLamps]").transform;
            _lamps.SetParent(transform, false);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material iron = Made(new Material(lit) { color = new Color(0.12f, 0.12f, 0.12f) });
            Material glow = Made(new Material(lit) { color = AtmosphereLampsUseCase.SODIUM });
            glow.EnableKeyword("_EMISSION");
            glow.SetColor(EmissionColorId, AtmosphereLampsUseCase.SODIUM * 3f);

            // A town (TestTown) has its own lamp posts, laid out along its streets and park paths: light those, put up none.
            if (LightTownLamps())
                return;

            for (float x = _mapMin.x; x <= _mapMax.x; x += AtmosphereLampsUseCase.LAMP_STEP)
            for (float z = _mapMin.y; z <= _mapMax.y; z += AtmosphereLampsUseCase.LAMP_STEP)
                if (AtmosphereLampsUseCase.TryPlaceLamp(x, z, GroundHits, NearColliders, out Vector3 ground, out float yaw))
                    Lamp(ground, yaw, iron, glow);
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
                    Light signal = PointLight("Signal", _lamps, prop.transform.TransformPoint(signals[0]), Color.white, 0f,
                        AtmosphereLampsUseCase.TOWN_SIGNAL_RANGE, false);
                    signal.gameObject.AddComponent<TownLampLight>().Init(signal, prop, AtmosphereLampsUseCase.TOWN_SIGNAL_INTENSITY,
                        TownLampLight.MoodOf(prop.transform.position, true), signals);
                    continue;
                }

                if (!prop.IsLamp)
                    continue;
                any = true;
                Vector3[] heads = TownPropCatalog.LampHeads(prop.Kind);
                AtmosphereLampsUseCase.PlanTownLamp(heads, out Vector3 local, out float intensity, out float range);
                Light light = PointLight("Light", _lamps, prop.transform.TransformPoint(local), AtmosphereLampsUseCase.SODIUM,
                    intensity, range, true);
                // Not all alike (the user): steady, sick, sparking without light, dead — by the lamp's place.
                light.gameObject.AddComponent<TownLampLight>().Init(light, prop, light.intensity,
                    TownLampLight.MoodOf(prop.transform.position, false), heads);
            }

            return any;
        }

        // A point light with no shadows; colour and intensity left as Unity's when not <paramref name="tinted"/>.
        private static Light PointLight(string name, Transform parent, Vector3 at, Color color, float intensity, float range, bool tinted)
        {
            Light light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = at;
            light.type = LightType.Point;
            if (tinted)
            {
                light.color = color;
                light.intensity = intensity;
            }
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private void Lamp(Vector3 foot, float yaw, Material iron, Material glow)
        {
            float h = AtmosphereLampsUseCase.LAMP_HEIGHT;
            Transform lamp = new GameObject("Lamp").transform;
            lamp.SetParent(_lamps, false);
            lamp.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Box(lamp, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.14f, h, 0.14f), iron);
            // The arm and the head are small: no shadow (Performance.md, Render); the pole keeps its own.
            Box(lamp, new Vector3(0f, h - 0.05f, 0.45f), new Vector3(0.08f, 0.08f, 0.9f), iron, false);
            // Each head its own glass: it goes dark with its light (a fit, a death, a tank knocking it down).
            Material head = Made(new Material(glow));
            Box(lamp, new Vector3(0f, h - 0.15f, 0.85f), new Vector3(0.3f, 0.12f, 0.3f), head, false);

            Light light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(lamp, false);
            light.transform.localPosition = new Vector3(0f, h - 0.4f, 0.85f);
            light.type = LightType.Point;
            light.color = AtmosphereLampsUseCase.SODIUM;
            light.intensity = AtmosphereLampsUseCase.LAMP_INTENSITY;
            light.range = AtmosphereLampsUseCase.LAMP_RANGE;
            light.shadows = LightShadows.None;

            // The tank knocks it down (the user).
            LampPost post = lamp.gameObject.AddComponent<LampPost>();
            post.Init(h, light, head, new Vector3(0f, h - 0.25f, 0.85f));

            if (AtmosphereLampsUseCase.RollFlicker())
                _flicker.Add(AtmosphereLampsUseCase.MakeSickLamp(light, head, post,
                    lamp.TransformPoint(new Vector3(0f, h - 0.25f, 0.85f)), Time.time));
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

        // ---- Red windows (AtmosphereRedWindowsUseCase): a red light only in a window of a house that whispers. ----

        private static SandboxAtmosphere s_live;
        private Transform _windows;
        private readonly List<AtmosphereRedWindowsUseCase.RedWindow> _redWindows = new();
        private readonly Dictionary<VoxelBody, AtmosphereRedWindowsUseCase.RedWindow> _windowOf = new();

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
            if (!me._windowOf.TryGetValue(house, out AtmosphereRedWindowsUseCase.RedWindow w) || w.Light == null)
            {
                if (!AtmosphereRedWindowsUseCase.TryOpenWindow(house, out Vector3 glass, out Vector3 lightAt))
                    return false;
                Light red = PointLight("RedWindow", me._windows, lightAt, AtmosphereRedWindowsUseCase.WINDOW_RED, 0f,
                    AtmosphereRedWindowsUseCase.WINDOW_RANGE, true);
                w = AtmosphereRedWindowsUseCase.NewWindow(red, glass);
                me._windowOf[house] = w;
                me._redWindows.Add(w);
            }
            window = AtmosphereRedWindowsUseCase.Hold(w, Time.time, seconds);
            return true;
        }

        // ---- The tank's lamps (TankLampsUseCase): two headlights on the hull's front corners and two brake
        // lights at the back ----

        private Transform _lampsOf;                 // the hull they are on
        private readonly List<Light> _brakeLights = new();
        private readonly List<Material> _lampGlass = new(); // [0] the headlights', then the brake lights'
        private IReactiveVariable<Vector2> _drive;
        private Rigidbody _hullBody;
        private float _braking;
        private readonly ElectricFault _fault = new();
        private float _power = 1f;
        private readonly List<Light> _headBeams = new();
        private static readonly float[] Sides = { -1f, 1f };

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
            if (!AtmosphereSkyUseCase.TryGetPlayer(out _, out IEntity tank) || !tank.TryGetTransform(out Transform body) || body == null)
            {
                _headlight.SetActive(false);
                return;
            }
            _headlight.SetActive(true);
            if (_lampsOf != body)
                Mount(tank, body);
            // The wiring shorts now and then (the user): every lamp of the tank stutters with it (no sparks - the user).
            _power = _fault.Level();
            TankLampsUseCase.ShowHeadlights(_headBeams, _lampGlass, TankLampsUseCase.PLAYER_HEAD_INTENSITY, _power);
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
            TankLampsUseCase.Hull hull = TankLampsUseCase.MeasureHull(body.GetComponents<BoxCollider>());

            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material headGlass = Glass(lit, TankLampsUseCase.HeadColor, 6f);

            foreach (float side in Sides)
            {
                Vector3 front = TankLampsUseCase.HeadLampSpot(hull, side), rear = TankLampsUseCase.TailLampSpot(hull, side);
                Transform lamp = Lamp(front, new Vector3(0.28f, 0.2f, 0.12f), headGlass);
                Light beam = new GameObject("Beam").AddComponent<Light>();
                beam.transform.SetParent(lamp, false);
                beam.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                beam.transform.localRotation = Quaternion.Euler(14f, side * 6f, 0f);
                beam.type = LightType.Spot;
                beam.color = TankLampsUseCase.HeadColor;
                beam.intensity = TankLampsUseCase.PLAYER_HEAD_INTENSITY;
                beam.range = TankLampsUseCase.PLAYER_HEAD_RANGE;
                beam.spotAngle = 70f;
                beam.innerSpotAngle = 35f;
                beam.shadows = LightShadows.None; // new lights in battle cast no shadows (Performance.md, Render)
                _headBeams.Add(beam);
                SearchlightBeams.Add(beam); // the house cockroaches run from it (SandboxHouseRoaches)

                Transform tail = Lamp(rear, new Vector3(0.24f, 0.14f, 0.1f), Glass(lit, TankLampsUseCase.BrakeColor, 1.5f));
                Light red = new GameObject("Glow").AddComponent<Light>();
                red.transform.SetParent(tail, false);
                red.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                red.type = LightType.Point;
                red.color = TankLampsUseCase.BrakeColor;
                red.range = 4f;
                red.intensity = TankLampsUseCase.BRAKE_DIM;
                red.shadows = LightShadows.None;
                _brakeLights.Add(red);
            }
        }

        // A glowing glass for the tank's lamps, kept in _lampGlass (gone with them).
        private Material Glass(Shader lit, Color color, float glow)
        {
            Material glass = new(lit) { color = color };
            glass.EnableKeyword("_EMISSION");
            glass.SetColor(EmissionColorId, color * glow);
            _lampGlass.Add(glass);
            return glass;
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
            r.shadowCastingMode = ShadowCastingMode.Off;
            return lamp;
        }

        // The brake lights flare while the tank brakes or backs.
        private void Brake()
        {
            if (_brakeLights.Count == 0)
                return;
            float stick = _drive != null ? _drive.Value.y : 0f;
            float speed = _lampsOf != null ? TankLampsUseCase.ForwardSpeed(_hullBody, _lampsOf.forward) : 0f;
            _braking = TankLampsUseCase.StepBrakes(_braking, TankLampsUseCase.IsPlayerBraking(stick, speed), Time.deltaTime);
            TankLampsUseCase.ShowBrakes(_brakeLights, _lampGlass, _braking, _power);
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

        // ---- The searchlight on the turret's roof (AtmosphereSearchlightUseCase): it finds the nearest enemy and lights it ----

        private const string BEAM_MATERIAL = "Vfx/LightBeam";
        private static readonly int StrengthId = Shader.PropertyToID("_Strength");
        private readonly AtmosphereSearchlightUseCase.SearchlightState _search = new();
        private readonly List<VoxelBody> _houses = new();
        private Transform _searchlight;
        private Light _searchBeam;
        private Material _beamMaterial;
        private Mesh _beamMesh;
        private float _beamStrength;
        private float _beamPower = -1f;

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
            _searchBeam.intensity = AtmosphereSearchlightUseCase.SEARCH_INTENSITY;
            _searchBeam.range = AtmosphereSearchlightUseCase.SEARCH_LIGHT_RANGE;
            _searchBeam.spotAngle = 32f;
            _searchBeam.innerSpotAngle = 24f; // a sharper edge to the spot
            _searchBeam.shadows = LightShadows.None; // new lights in battle cast no shadows (Performance.md, Render)
            SearchlightBeams.Add(_searchBeam); // the house cockroaches run from it (SandboxHouseRoaches)
            MakeBeamCone();
        }

        // The beam itself in the fog (the user: a soft ray from the searchlight).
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
            _beamMesh = AtmosphereSearchlightUseCase.MakeBeamMesh();

            GameObject cone = new("BeamCone");
            cone.transform.SetParent(_searchlight, false);
            cone.transform.localPosition = new Vector3(0f, 0f, 0.23f);
            cone.AddComponent<MeshFilter>().sharedMesh = _beamMesh;
            MeshRenderer r = cone.AddComponent<MeshRenderer>();
            r.sharedMaterial = _beamMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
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

        /// <summary>The searchlight's beam mesh (AtmosphereSearchlightUseCase.ConeMesh).</summary>
        public static Mesh ConeMesh(float length, float r0, float r1) => AtmosphereSearchlightUseCase.ConeMesh(length, r0, r1);

        private void KeepSearchlight()
        {
            if (_searchlight == null)
                return;
            if (!AtmosphereSkyUseCase.TryGetPlayer(out GameContext game, out IEntity tank)
                || !AtmosphereSearchlightUseCase.TryGetMount(tank, out Transform pivot, out Transform mount))
            {
                _searchlight.gameObject.SetActive(false);
                return;
            }
            _searchlight.gameObject.SetActive(true);
            _searchBeam.intensity = AtmosphereSearchlightUseCase.SEARCH_INTENSITY * _power; // it shorts with the rest of the tank's lamps
            KeepBeamCone();
            // Mounted on the turret (the user: fine if it rocks with the tank): it sits on its roof and leans with it.
            if (_searchlight.parent != mount)
            {
                // Its height worked out once, with the tank at rest: from then on it rides the turret.
                float roof = AtmosphereSearchlightUseCase.RoofOver(_search, tank, pivot, _searchlight);
                _searchlight.SetParent(mount, true);
                _searchlight.localPosition = new Vector3(0f, SearchlightUseCase.RoofLocalY(mount, pivot.position.y + roof), 0f);
            }
            Vector3 look = AtmosphereSearchlightUseCase.PickLook(_search, game, _searchlight, pivot, _lampsOf, _sky.Camera, _houses,
                Time.time, Time.deltaTime);
            if (AtmosphereSearchlightUseCase.HasLook(look))
                _searchlight.rotation = SearchlightUseCase.Aim(_searchlight.rotation, _searchlight.parent.up, look.normalized,
                    AtmosphereSearchlightUseCase.SEARCH_TURN, Time.deltaTime);
        }

        internal static Transform PlayerBody() => AtmosphereSkyUseCase.FindPlayerBody();
    }
}
