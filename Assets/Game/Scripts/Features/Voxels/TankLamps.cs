using System.Collections.Generic;
using Atomic.Entities;
using Ticking;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Lamps for a tank that is not the player's (the user): headlights and brake lights like the player's (SandboxAtmosphere),
    /// and for an ally a searchlight on the turret's roof that lights where its gun looks. On with the mood (O), no shadows
    /// (the player's lights keep those).
    /// </summary>
    public sealed class TankLamps : MonoBehaviour, ILateUpdateListener
    {
        private const float HEAD_INTENSITY = 12f;
        private const float HEAD_RANGE = 28f;
        private const float BRAKE_DIM = 1.2f;
        private const float BRAKE_BRIGHT = 6f;
        private const float SEARCH_INTENSITY = 160f;
        private const float SEARCH_RANGE = 55f;
        private const float SEARCH_REACH = 22f;     // m ahead of the turret the spot lies on the ground
        private const float SEARCH_TURN = 10f;
        private static readonly Color HEAD = new(1f, 0.93f, 0.8f);
        private static readonly Color BRAKE = new(1f, 0.08f, 0.05f);
        private static readonly Color SEARCH = new(1f, 0.96f, 0.88f);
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

            BoxCollider hull = null;
            float volume = 0f;
            foreach (BoxCollider box in GetComponents<BoxCollider>())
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
            Material headGlass = Glass(lit, HEAD, 6f);
            _headGlass = headGlass;
            _brakeGlass = Glass(lit, BRAKE, 1.5f);
            foreach (float side in new[] { -1f, 1f })
            {
                Transform lamp = Lamp(_root, new Vector3(c.x + x * side, y, c.z + h.z + 0.12f), new Vector3(0.28f, 0.2f, 0.12f), headGlass);
                Light beam = MakeLight(lamp, LightType.Spot, HEAD, HEAD_INTENSITY, HEAD_RANGE);
                _heads.Add(beam);
                beam.transform.localPosition = new Vector3(0f, 0f, 0.1f);
                beam.transform.localRotation = Quaternion.Euler(14f, side * 6f, 0f);
                beam.spotAngle = 70f;
                beam.innerSpotAngle = 35f;

                Transform tail = Lamp(_root, new Vector3(c.x + x * side, y, c.z - h.z - 0.12f), new Vector3(0.24f, 0.14f, 0.1f), _brakeGlass);
                Light red = MakeLight(tail, LightType.Point, BRAKE, BRAKE_DIM, 4f);
                red.transform.localPosition = new Vector3(0f, 0f, -0.3f);
                _brakes.Add(red);
            }

            if (_searchlight)
                SearchlightCues.AddEar(transform);
            if (_searchlight && _turret != null)
            {
                _search = new GameObject("[Searchlight]").transform;
                _search.SetParent(_root, false);
                Material iron = new(lit) { color = new Color(0.1f, 0.1f, 0.11f) };
                _materials.Add(iron);
                Material lens = Glass(lit, SEARCH, 4f);
                Box(_search, Vector3.zero, new Vector3(0.32f, 0.3f, 0.42f), iron);
                Box(_search, new Vector3(0f, 0f, 0.215f), new Vector3(0.26f, 0.24f, 0.02f), lens);
                Light beam = MakeLight(_search, LightType.Spot, SEARCH, SEARCH_INTENSITY, SEARCH_RANGE);
                _searchBeam = beam;
                beam.transform.localPosition = new Vector3(0f, 0f, 0.25f);
                beam.spotAngle = 30f;
                beam.innerSpotAngle = 22f;
            }

            // The beams the house cockroaches run from (SandboxHouseRoaches)
            for (int i = 0; i < _heads.Count; i++)
                SearchlightBeams.Add(_heads[i]);
            SearchlightBeams.Add(_searchBeam);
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

            // Brake lights: slowing down or backing.
            float speed = _body != null ? Vector3.Dot(_body.linearVelocity, transform.forward) : 0f;
            bool braking = speed < -0.3f || (speed > 0.3f && speed < _lastSpeed - 2f * deltaTime);
            _lastSpeed = speed;
            _braking = Mathf.MoveTowards(_braking, braking ? 1f : 0f, deltaTime * 8f);
            // Its wiring shorts now and then too (the user): every lamp stutters.
            float power = _fault.Level();
            foreach (Light l in _brakes)
                l.intensity = Mathf.Lerp(BRAKE_DIM, BRAKE_BRIGHT, _braking) * power;
            _brakeGlass.SetColor(EmissionColorId, BRAKE * (Mathf.Lerp(1.5f, 7f, _braking) * power));
            foreach (Light h in _heads)
                h.intensity = HEAD_INTENSITY * power;
            _headGlass.SetColor(EmissionColorId, HEAD * (6f * power));
            if (_searchBeam != null)
                _searchBeam.intensity = SEARCH_INTENSITY * power;

            if (_search == null || _turret == null)
                return;
            // The roof: the top of the turret's drawn parts once the voxel skin is up (a few frames in).
            if (_roof < 0f && ++_frames > 3)
            {
                float top = float.MinValue;
                foreach (Renderer r in (_turretVisual != null ? _turretVisual : _turret).GetComponentsInChildren<Renderer>())
                    if (r.enabled && r is not ParticleSystemRenderer && !r.transform.IsChildOf(_root) && (_search == null || !r.transform.IsChildOf(_search)))
                        top = Mathf.Max(top, r.bounds.max.y);
                _roof = top > float.MinValue ? top - _turret.position.y + 0.18f : 2.2f;
            }
            // On the visible turret's roof (it rocks on the hull's springs), leaning with it (the user).
            Transform mount = _turretVisual != null ? _turretVisual : _turret;
            if (_search.parent != mount && _roof >= 0f)
            {
                // Its height worked out once the roof is known: from then on it rides the turret.
                float roofY = _turret.position.y + _roof;
                _search.SetParent(mount, true);
                _search.localPosition = new Vector3(0f, mount.InverseTransformPoint(new Vector3(mount.position.x, roofY, mount.position.z)).y, 0f);
            }
            else if (_search.parent != mount)
                _search.position = _turret.position + Vector3.up * 2.2f;
            Vector3 forward = _turret.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : transform.forward;
            // Where our shells go (the user: it backs the player up there), else ahead of its gun.
            Vector3 spot = PlayerShots.TryRecent(3f, out Vector3 shot) ? shot
                : SearchlightCues.TryCurrent(out Vector3 cue) ? cue // a whisper, crows: what one of us heard (the user)
                : _turret.position + forward * SEARCH_REACH;
            float t = Time.time;
            spot += new Vector3(Mathf.PerlinNoise(t * 2f, 1.3f) - 0.5f, 0f, Mathf.PerlinNoise(t * 2f, 8.1f) - 0.5f) * 3f;
            Quaternion want = Quaternion.FromToRotation(Vector3.up, _search.parent.up) * Quaternion.LookRotation(spot - _search.position, Vector3.up);
            _search.rotation = Quaternion.Slerp(_search.rotation, want, 1f - Mathf.Exp(-SEARCH_TURN * deltaTime));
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
