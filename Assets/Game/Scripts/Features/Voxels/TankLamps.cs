using System.Collections.Generic;
using Atomic.Entities;
using Ticking;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Lamps for a tank that is not the player's (the user): headlights and brake lights like the player's (SandboxAtmosphere),
    /// and for an ally a searchlight on the turret's roof that lights where its gun looks. On with the mood (O), no shadows
    /// (the player's lights keep those). The rules live in <see cref="TankLampsUseCase"/>.
    /// </summary>
    public sealed class TankLamps : MonoBehaviour, ILateUpdateListener
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private bool _searchlight;
        private Transform _root;
        private Transform _turret;
        private Transform _turretVisual;
        private Transform _search;
        private Rigidbody _body;
        private readonly List<Light> _brakes = new();
        private readonly List<Material> _materials = new();
        private Material _brakeGlass;
        private float _braking;
        private readonly ElectricFault _fault = new();
        private readonly List<Light> _heads = new();
        private Material _headGlass;
        private Light _searchBeam;
        private float _lastSpeed;
        private float _roof = -1f;
        private int _frames;
        private bool _looped;

        public void Init(bool searchlight) => _searchlight = searchlight;

        private void Start()
        {
            _body = GetComponent<Rigidbody>();
            MonoEntity entity = GetComponent<MonoEntity>();
            if (entity != null && entity.TryGetTurretPivot(out Transform pivot))
                _turret = pivot;
            if (entity != null && entity.TryGetTurretVisual(out Transform visual))
                _turretVisual = visual;

            _root = new GameObject("[Lamps]").transform;
            _root.SetParent(transform, false);

            TankLampsUseCase.Hull hull = TankLampsUseCase.MeasureHull(GetComponents<BoxCollider>());
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material headGlass = Glass(lit, TankLampsUseCase.HeadColor, 6f);
            _headGlass = headGlass;
            _brakeGlass = Glass(lit, TankLampsUseCase.BrakeColor, 1.5f);
            foreach (float side in new[] { -1f, 1f })
            {
                Transform lamp = Lamp(_root, TankLampsUseCase.HeadLampSpot(hull, side), new Vector3(0.28f, 0.2f, 0.12f), headGlass);
                Light beam = MakeLight(lamp, LightType.Spot, TankLampsUseCase.HeadColor, TankLampsUseCase.HEAD_INTENSITY, TankLampsUseCase.HEAD_RANGE);
                _heads.Add(beam);
                beam.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                beam.transform.localRotation = Quaternion.Euler(14f, side * 6f, 0f);
                beam.spotAngle = 70f;
                beam.innerSpotAngle = 35f;

                Transform tail = Lamp(_root, TankLampsUseCase.TailLampSpot(hull, side), new Vector3(0.24f, 0.14f, 0.1f), _brakeGlass);
                Light red = MakeLight(tail, LightType.Point, TankLampsUseCase.BrakeColor, TankLampsUseCase.BRAKE_DIM, 4f);
                red.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                _brakes.Add(red);
            }

            if (_searchlight)
                SearchlightCues.AddEar(transform);
            if (_searchlight && _turret != null)
                MakeSearchlight(lit);

            // The beams the house cockroaches run from (SandboxHouseRoaches)
            for (int i = 0; i < _heads.Count; i++)
                SearchlightBeams.Add(_heads[i]);
            SearchlightBeams.Add(_searchBeam);
        }

        private void MakeSearchlight(Shader lit)
        {
            _search = new GameObject("[Searchlight]").transform;
            _search.SetParent(_root, false);
            Material iron = new(lit) { color = new Color(0.1f, 0.1f, 0.11f) };
            _materials.Add(iron);
            Material lens = Glass(lit, TankLampsUseCase.SearchColor, 4f);
            Box(_search, Vector3.zero, new Vector3(0.32f, 0.3f, 0.42f), iron);
            Box(_search, new Vector3(0f, 0f, 0.215f), new Vector3(0.26f, 0.24f, 0.02f), lens);
            Light beam = MakeLight(_search, LightType.Spot, TankLampsUseCase.SearchColor, TankLampsUseCase.SEARCH_INTENSITY, TankLampsUseCase.SEARCH_RANGE);
            _searchBeam = beam;
            beam.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            beam.spotAngle = 30f;
            beam.innerSpotAngle = 22f;
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void LateUpdate() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnLateUpdate(Time.deltaTime);
        }

        public void OnLateUpdate(float deltaTime)
        {
            if (_root == null)
                return;
            bool on = SandboxAtmosphere.On;
            if (_root.gameObject.activeSelf != on)
                _root.gameObject.SetActive(on);
            if (_search != null && _search.gameObject.activeSelf != on)
                _search.gameObject.SetActive(on); // it sits on the turret, outside the lamps' root
            if (!on)
                return;

            // Brake lights: slowing down or backing. Its wiring shorts now and then too (the user): every lamp stutters.
            _braking = TankLampsUseCase.StepBrakes(_braking,
                TankLampsUseCase.IsSlowing(TankLampsUseCase.ForwardSpeed(_body, transform.forward), deltaTime, ref _lastSpeed), deltaTime);
            ShowLevels(TankLampsUseCase.ComputeLevels(_braking, _fault.Level()));

            if (_search != null && _turret != null)
                AimSearchlight(deltaTime);
        }

        private void ShowLevels(in TankLampsUseCase.Levels levels)
        {
            foreach (Light l in _brakes)
                l.intensity = levels.Brake;
            _brakeGlass.SetColor(EmissionColorId, levels.BrakeGlow);
            foreach (Light h in _heads)
                h.intensity = levels.Head;
            _headGlass.SetColor(EmissionColorId, levels.HeadGlow);
            if (_searchBeam != null)
                _searchBeam.intensity = levels.Search;
        }

        private void AimSearchlight(float deltaTime)
        {
            // The roof: the top of the turret's drawn parts once the voxel skin is up (a few frames in).
            if (_roof < 0f && ++_frames > 3)
                _roof = SearchlightUseCase.MeasureRoof(_turretVisual != null ? _turretVisual : _turret, _root, _search, _turret.position.y);
            // On the visible turret's roof (it rocks on the hull's springs), leaning with it (the user).
            Transform mount = _turretVisual != null ? _turretVisual : _turret;
            if (_search.parent != mount && _roof >= 0f)
            {
                // Its height worked out once the roof is known: from then on it rides the turret.
                float roofY = _turret.position.y + _roof;
                _search.SetParent(mount, true);
                _search.localPosition = new Vector3(0f, SearchlightUseCase.RoofLocalY(mount, roofY), 0f);
            }
            else if (_search.parent != mount)
                _search.position = _turret.position + Vector3.up * SearchlightUseCase.ROOF_FALLBACK;
            Vector3 forward = TankLampsUseCase.FlatForward(_turret.forward, transform.forward);
            PlayerShot shot = GameContext.TryGetInstance(out GameContext game) ? PlayerShotsUseCase.Of(game) : null;
            Vector3 spot = TankLampsUseCase.PickSpot(_turret.position, forward, Time.time, shot);
            _search.rotation = SearchlightUseCase.Aim(_search.rotation, _search.parent.up, spot - _search.position, TankLampsUseCase.SEARCH_TURN, deltaTime);
        }

        private void OnDestroy()
        {
            SearchlightCues.RemoveEar(transform);
            for (int i = 0; i < _heads.Count; i++)
                SearchlightBeams.Remove(_heads[i]);
            SearchlightBeams.Remove(_searchBeam);
            Materials();
        }

        private void Materials()
        {
            foreach (Material m in _materials)
                if (m != null)
                    Destroy(m);
        }

        private Material Glass(Shader lit, Color color, float glow)
        {
            Material m = new(lit) { color = color };
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * glow);
            _materials.Add(m);
            return m;
        }

        private static Light MakeLight(Transform parent, LightType type, Color color, float intensity, float range)
        {
            Light light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        private static Transform Lamp(Transform parent, Vector3 local, Vector3 size, Material glass)
        {
            Transform lamp = new GameObject("Lamp").transform;
            lamp.SetParent(parent, false);
            lamp.localPosition = local;
            Box(lamp, Vector3.zero, size, glass);
            return lamp;
        }

        private static void Box(Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = local;
            shape.transform.localScale = size;
            Renderer r = shape.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
