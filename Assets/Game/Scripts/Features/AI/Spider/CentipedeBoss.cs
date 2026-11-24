using System.Collections.Generic;
using Ticking;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): the scolopendra boss, made the spider's way (<see cref="SpiderBoss"/>) - out of cubes, roaming
    /// the sandbox and over the voxel houses. The head walks any surface as the spider's body does (rays under it, ahead
    /// of it and round an edge, its up turning to the mean normal), winding from side to side like a snake; the body - a
    /// long chain of plated segments - follows exactly in the head's track, so it pours up a wall and over a roof after
    /// it. Each segment has a pair of legs that ripple in a wave from the head to the tail. No fighting yet.
    /// I in the sandbox (EnemyTankSpawner).
    /// </summary>
    public sealed class CentipedeBoss : MonoBehaviour, IUpdateListener, ILateUpdateListener
    {
        private const int SEGMENTS = 14;           // the user: shorter...
        private const float SIZE = 1.7f;           // ...and bigger: the whole beast at this scale (its cubes, legs, gaps, height)
        private const float GAP = 0.55f;            // m between two segments along the track
        private const float HEIGHT = 0.5f;          // m, the body over the surface it walks on
        private const float SPEED = 5f;             // m/s
        private const float TURN_SPEED = 150f;      // deg/s
        private const float WIND = 42f;             // deg the head swings from side to side
        private const float WIND_RATE = 1.6f;       // swings a second
        private const float UP_RATE = 6f;
        private const float HEIGHT_RATE = 10f;
        private const float PROBE_AHEAD = 1.4f;
        private const float PROBE_FORWARD = 1f;
        private const float GRAVITY = 18f;
        private const float ARRIVE = 3f;
        private const float STUCK_TIME = 7f;

        private static readonly Color PLATE = new(0.55f, 0.07f, 0.04f);      // blood-red plates (the user: redder, repulsive)
        private static readonly Color PLATE_DARK = new(0.07f, 0.02f, 0.02f); // the joints between them, near black
        private static readonly Color HEAD = new(0.3f, 0.04f, 0.03f);
        private static readonly Color LEGS = new(0.85f, 0.5f, 0.1f);        // the scolopendra's yellow legs
        private static readonly Color FLESH = new(0.62f, 0.5f, 0.34f);      // the pale soft skin showing between the plates, underneath
        private static readonly Color FANGS = new(0.05f, 0.04f, 0.03f);
        private static readonly Color EYES = new(1f, 0.15f, 0.05f);          // the spider's burning red

        private static readonly RaycastHit[] s_hits = new RaycastHit[24];
        private static readonly List<CentipedeBoss> s_alive = new();

        public static Vector2 MapMin { get; set; } = new(-36f, -36f);
        public static Vector2 MapMax { get; set; } = new(36f, 36f);
        public static int Alive => s_alive.Count;

        private bool _looped;   // ticks from the game loop (GameTicks), else from its own Update/LateUpdate

        private struct Sample
        {
            public Vector3 Position;
            public Vector3 Up;
            public Vector3 Forward;
        }

        private sealed class Segment
        {
            public Transform Root;
            public Transform[] Upper = new Transform[2];
            public Transform[] Lower = new Transform[2];
            public Leg[] Legs = { new(), new() };
            public Vector3 Velocity;
            public Transform Link;   // the soft piece between it and the one ahead (the user: segments in between)
        }

        private sealed class Leg
        {
            public Vector3 Foot;
            public Vector3 From;
            public Vector3 To;
            public Vector3 Up = Vector3.up;
            public float T;
            public bool Stepping;
            public bool Planted;
            public bool Started;
        }

        private readonly List<Material> _materials = new();
        private readonly List<Sample> _track = new();   // newest first
        private Segment[] _segments;
        private Transform _head;

        private Vector3 _up = Vector3.up;
        private Vector3 _forward = Vector3.forward;
        private Vector3 _fall;
        // What its agent wants (AI Kit): where to go; its up for the agent.
        private Atomic.Elements.IReactiveVariable<Vector3> _goalValue;
        private readonly Atomic.Elements.ReactiveVariable<Vector3> _upValue = new(Vector3.up);
        private Vector3 _goal;

        public static CentipedeBoss Spawn(Vector3 at, Vector3 facing)
        {
            facing.y = 0f;
            Atomic.Entities.MonoEntity entity = BossAgent.Create("[CentipedeBoss]", at + Vector3.up * (HEIGHT * SIZE),
                Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward));
            entity.transform.localScale = Vector3.one * SIZE;
            var centipede = entity.gameObject.AddComponent<CentipedeBoss>();
            BossAgent.Attach(entity, centipede._upValue, Graph(), 1.5f, out centipede._goalValue,
                out Atomic.Elements.IReactiveVariable<bool> _, centipede._head);
            return centipede;
        }

        public static void KillAll()
        {
            for (int i = s_alive.Count - 1; i >= 0; i--)
                if (s_alive[i] != null)
                    Destroy(s_alive[i].gameObject);
            s_alive.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_alive.Clear();

        private void Awake()
        {
            s_alive.Add(this);
            _forward = transform.forward;
            Build();
            // The body starts laid out straight behind the head.
            for (int i = 0; i <= SEGMENTS + 2; i++)
                _track.Add(new Sample { Position = transform.position - _forward * (i * GAP * SIZE), Up = Vector3.up, Forward = _forward });
            _goal = _head.position;
            SearchlightTargets.Add(_head);
        }

        private void OnEnable() => _looped = GameTicks.TryAdd(this);

        private void OnDisable()
        {
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void OnDestroy()
        {
            s_alive.Remove(this);
            SearchlightTargets.Remove(_head);
            foreach (Material m in _materials)
                Destroy(m);
        }

        // ---- The cubes ----

        private void Build()
        {
            Material joint = Greasy(PLATE_DARK, 0.97f); // slimy (the user: wet)
            Material flesh = Greasy(FLESH, 1f); // wet through
            Material link = Greasy(new Color(0.3f, 0.07f, 0.05f), 1f); // the soft rings between the plates: dark, slick
            Material head = Greasy(HEAD, 0.95f); // a greasy shine, in smears
            Material legs = NewMaterial(LEGS, 0.25f);
            Material fangs = NewMaterial(FANGS, 0.6f);

            _head = new GameObject("Head").transform;
            _head.SetParent(transform, false);
            Dome(_head, 0f, -0.12f, 0.95f, 0.45f, 0.7f, head);
            Dome(_head, 0.42f, -0.08f, 0.7f, 0.32f, 0.25f, head);
            // The forcipules: two hooked fangs curling in at the front.
            Box(_head, new Vector3(-0.28f, -0.1f, 0.62f), new Vector3(0.12f, 0.12f, 0.45f), fangs);
            Box(_head, new Vector3(0.28f, -0.1f, 0.62f), new Vector3(0.12f, 0.12f, 0.45f), fangs);
            Box(_head, new Vector3(-0.17f, -0.1f, 0.86f), new Vector3(0.22f, 0.1f, 0.1f), fangs);
            Box(_head, new Vector3(0.17f, -0.1f, 0.86f), new Vector3(0.22f, 0.1f, 0.1f), fangs);
            // Burning eyes, as the spider's (the user): glowing red cubes on the front of the head and their glare ahead.
            Material eyes = NewMaterial(EYES, 0.9f);
            eyes.EnableKeyword("_EMISSION");
            eyes.SetColor("_EmissionColor", EYES * 12f);
            Box(_head, new Vector3(-0.19f, 0.1f, 0.56f), Vector3.one * 0.14f, eyes);
            Box(_head, new Vector3(0.19f, 0.1f, 0.56f), Vector3.one * 0.14f, eyes);
            Box(_head, new Vector3(-0.32f, 0.04f, 0.5f), Vector3.one * 0.09f, eyes);
            Box(_head, new Vector3(0.32f, 0.04f, 0.5f), Vector3.one * 0.09f, eyes);
            Light glare = new GameObject("EyeGlow").AddComponent<Light>();
            glare.transform.SetParent(_head, false);
            glare.transform.localPosition = new Vector3(0f, 0.15f, 0.95f);
            glare.type = LightType.Point;
            glare.color = EYES;
            glare.intensity = 5f;
            glare.range = 5f;
            glare.shadows = LightShadows.None;
            // Long feelers, swept forward and out.
            Feeler(_head, -1f, legs);
            Feeler(_head, 1f, legs);

            _segments = new Segment[SEGMENTS];
            for (int i = 0; i < SEGMENTS; i++)
            {
                var s = new Segment { Root = new GameObject("Segment" + i).transform };
                s.Root.SetParent(transform, false);
                float taper = Mathf.Lerp(1f, 0.6f, Mathf.Pow(i / (float)(SEGMENTS - 1), 1.6f));
                // Each plate its own shade of red and its own shine: not a tidy toy (the user: repulsive).
                // Wet things look darker and deeper: the reds a shade darker and richer.
                Color shade = Color.Lerp(new Color(0.45f, 0.04f, 0.03f), new Color(0.3f, 0.03f, 0.03f), Random.value);
                Material plate = Greasy(shade, Random.Range(0.94f, 1f)); // slimy, wet (the user)
                // A dome, not a slab (the user: not so flat, as the roach): layers stepping in as they go up.
                Dome(s.Root, 0f, -0.1f * taper, 1.05f * taper, 0.48f * taper, GAP * 0.92f, plate);
                Box(s.Root, new Vector3(0f, -0.13f * taper, 0f), new Vector3(0.9f * taper, 0.08f * taper, GAP * 1.0f), flesh);
                Box(s.Root, new Vector3(0f, 0.02f, -GAP * 0.48f), new Vector3(0.98f * taper, 0.27f * taper, GAP * 0.12f), joint);
                for (int side = 0; side < 2; side++)
                {
                    float sx = side == 0 ? -1f : 1f;
                    s.Upper[side] = LegPart(s.Root, legs, 0.075f);
                    s.Lower[side] = LegPart(s.Root, legs, 0.06f);
                    s.Upper[side].name = sx < 0f ? "LegL" : "LegR";
                }
                // The soft ring before it, set each frame between it and the one ahead.
                s.Link = new GameObject("Link" + i).transform;
                s.Link.SetParent(transform, false);
                Dome(s.Link, 0f, -0.1f * taper, 0.88f * taper, 0.4f * taper, GAP * 0.55f, link);
                _segments[i] = s;
            }
            // The tail: two long legs trailing behind (the scolopendra's terminal legs).
            Transform tail = _segments[SEGMENTS - 1].Root;
            Box(tail, new Vector3(-0.3f, 0f, -0.75f), new Vector3(0.08f, 0.08f, 1.1f), legs);
            Box(tail, new Vector3(0.3f, 0f, -0.75f), new Vector3(0.08f, 0.08f, 1.1f), legs);
        }

        // A dome of boxes (the roach's recipe): four layers, each narrower and shorter than the one under it.
        private static void Dome(Transform parent, float z, float bottom, float width, float height, float depth, Material material)
        {
            float[] wf = { 1f, 0.86f, 0.64f, 0.36f };
            float[] hf = { 0.48f, 0.24f, 0.17f, 0.11f };
            float[] df = { 1f, 0.97f, 0.92f, 0.84f };
            float y = bottom;
            for (int l = 0; l < wf.Length; l++)
            {
                float h = height * hf[l];
                Box(parent, new Vector3(0f, y + h * 0.5f, z), new Vector3(width * wf[l], h, depth * df[l]), material);
                y += h;
            }
        }

        // Feelers in two joints (the user: they must twitch): a base swinging slowly, a tip flicking nervously.
        private readonly List<(Transform root, Transform tip, float side)> _feelers = new();

        private void Feeler(Transform parent, float side, Material material)
        {
            var f = new GameObject("Feeler").transform;
            f.SetParent(parent, false);
            f.localPosition = new Vector3(0.22f * side, 0.1f, 0.55f);
            f.localRotation = Quaternion.Euler(-12f, 28f * side, 0f);
            Box(f, new Vector3(0f, 0f, 0.35f), new Vector3(0.055f, 0.055f, 0.7f), material);
            var tip = new GameObject("Tip").transform;
            tip.SetParent(f, false);
            tip.localPosition = new Vector3(0f, 0f, 0.7f);
            Box(tip, new Vector3(0f, 0f, 0.4f), new Vector3(0.04f, 0.04f, 0.8f), material);
            _feelers.Add((f, tip, side));
        }

        private void Twitch(float t)
        {
            foreach (var (root, tip, side) in _feelers)
            {
                float seed = side > 0f ? 11.3f : 3.7f;
                float yaw = 28f * side + (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f) * 50f;
                float pitch = -12f + (Mathf.PerlinNoise(seed, t * 1.1f) - 0.5f) * 40f;
                root.localRotation = Quaternion.Euler(pitch, yaw, 0f);
                // The tip: sudden flicks on top of a quick tremble.
                float flick = Mathf.PerlinNoise(t * 4.5f, seed * 2f) > 0.68f ? Mathf.Sin(t * 40f + seed) * 35f : 0f;
                tip.localRotation = Quaternion.Euler(Mathf.Sin(t * 9f + seed) * 8f + flick, (Mathf.PerlinNoise(t * 3f, seed + 5f) - 0.5f) * 60f, 0f);
            }
        }

        private Transform LegPart(Transform parent, Material material, float thickness)
        {
            var pivot = new GameObject("Leg").transform;
            pivot.SetParent(parent, false);
            Box(pivot, new Vector3(0f, 0f, 0.5f), new Vector3(thickness, thickness, 1f), material);
            return pivot;
        }

        private Material NewMaterial(Color color, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit != null ? lit : Shader.Find("Standard")) { color = color };
            m.SetFloat("_Smoothness", smoothness);
            _materials.Add(m);
            return m;
        }

        // Greasy shine in blotches (the user: repulsive, as the roach): the smoothness from a noise map, so each face has
        // wet smears and dull skin rather than an even plastic gloss.
        private static Texture2D s_grease;

        private Material Greasy(Color color, float smoothness)
        {
            Material m = NewMaterial(color, smoothness);
            if (s_grease == null)
            {
                const int size = 32;
                s_grease = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CentipedeGrease", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.17f + 5.3f, y * 0.17f + 1.7f) * 0.7f + Mathf.PerlinNoise(x * 0.43f, y * 0.43f + 9f) * 0.3f;
                        float wet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.6f, n));
                        px[y * size + x] = new Color(0f, 0f, 0f, Mathf.Lerp(0.45f, 1f, wet));
                    }
                s_grease.SetPixels(px);
                s_grease.Apply();
            }
            m.SetTexture("_MetallicGlossMap", s_grease);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", smoothness); // with the map: its alpha times this
            m.SetTextureScale("_BaseMap", new Vector2(Random.Range(0.6f, 1.4f), Random.Range(0.6f, 1.4f)));
            m.SetTextureOffset("_BaseMap", new Vector2(Random.value, Random.value));
            return m;
        }

        private static void Box(Transform parent, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        // ---- The head: the spider's way of walking any surface ----

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        public void OnUpdate(float deltaTime)
        {
            float dt = deltaTime;
            if (dt <= 0f)
                return;
            if (_upValue.Value != _up)
                _upValue.Value = _up;
            if (_goalValue != null)
                _goal = _goalValue.Value;
            Vector3 p = _head.position;

            // Towards the goal on the plane it is on, winding from side to side.
            Vector3 want = Desired(p);
            if (want.sqrMagnitude > 1e-4f)
            {
                // A snake's head (the user: not a toy): a sway that is never quite even - its own drift on a slow sway.
                float t = Time.time;
                // In step with the body's wave (one beat ahead of the first segment), so the bend runs head to tail as one.
                float sway = Mathf.Cos(t * WAVE_RATE + WAVE_LAG) * 1f + (Mathf.PerlinNoise(t * 0.5f, 3.1f) - 0.5f) * 0.8f;
                want = Quaternion.AngleAxis(sway * WIND, _up) * want;
                _forward = Vector3.RotateTowards(_forward, want, TURN_SPEED * Mathf.Deg2Rad * dt, 0f);
            }
            _forward = Vector3.ProjectOnPlane(_forward, _up).normalized;

            Vector3 normals = Vector3.zero;
            bool hasSurface = false;
            Vector3 surface = default;
            float ahead = float.MaxValue;
            if (Cast(p + _up * 0.4f, -_up, HEIGHT * SIZE * 3f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }
            if (Cast(p, _forward, PROBE_AHEAD * SIZE, out hit))
            {
                ahead = hit.distance;
                normals += hit.normal * ((1f - hit.distance / (PROBE_AHEAD * SIZE)) * 3f);
            }
            if (ahead > PROBE_FORWARD * SIZE)
            {
                Vector3 front = p + _forward * (PROBE_FORWARD * SIZE);
                if (Cast(front + _up * 0.4f, -_up, HEIGHT * SIZE * 3f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                else if (Cast(front - _up * (HEIGHT * SIZE + 0.5f), -_forward, PROBE_FORWARD * SIZE * 2f, out hit))
                {
                    normals += hit.normal * 1.5f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
            }

            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                _fall = Vector3.zero;
                Turn(normals.normalized, 1f - Mathf.Exp(-UP_RATE * dt));
                if (ahead > HEIGHT * SIZE * 0.8f)
                    p += _forward * (SPEED * dt); // smooth: no dashes (the user)
                p = Vector3.Lerp(p, surface + _up * (HEIGHT * SIZE), 1f - Mathf.Exp(-HEIGHT_RATE * dt));
            }
            else
            {
                _fall += Vector3.down * (GRAVITY * dt);
                p += _fall * dt;
                Turn(Vector3.up, 1f - Mathf.Exp(-3f * dt));
            }

            _head.SetPositionAndRotation(p, Quaternion.LookRotation(_forward, _up));
            Record(p);
        }

        private void Turn(Vector3 up, float k)
        {
            Vector3 next = Vector3.Slerp(_up, up, k).normalized;
            _forward = Quaternion.FromToRotation(_up, next) * _forward;
            _up = next;
            _forward = Vector3.ProjectOnPlane(_forward, _up).normalized;
            if (_forward.sqrMagnitude < 1e-4f)
                _forward = Vector3.ProjectOnPlane(Vector3.forward, _up).normalized;
        }

        // The head's track: a point every few centimetres, as long as the body.
        private void Record(Vector3 p)
        {
            if (_track.Count > 0 && (p - _track[0].Position).sqrMagnitude < 0.05f * 0.05f)
            {
                _track[0] = new Sample { Position = _track[0].Position, Up = _up, Forward = _forward };
                return;
            }
            _track.Insert(0, new Sample { Position = p, Up = _up, Forward = _forward });
            // Keep just what the body needs (and a little).
            float length = 0f;
            for (int i = 1; i < _track.Count; i++)
            {
                length += Vector3.Distance(_track[i - 1].Position, _track[i].Position);
                if (length > (SEGMENTS + 2) * GAP * SIZE)
                {
                    _track.RemoveRange(i + 1, _track.Count - i - 1);
                    break;
                }
            }
        }

        // ---- The body: each segment where the head was, its distance down the track, and a wave of bending running
        // down it (the user: a snake, not a toy train) ----

        private const float WAVE = 0.6f;            // m (× SIZE) the body swings out to each side (the user: more of a wave)
        private const float WAVE_RATE = 1.8f;       // radians a second (the user: not so frequent)
        private const float WAVE_LAG = 0.3f;        // radians from one segment to the next: a long wave, about two thirds of one down the body

        private void LateUpdate() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnLateUpdate(Time.deltaTime);
        }

        public void OnLateUpdate(float deltaTime)
        {
            if (_segments == null || _track.Count < 2)
                return;
            float t = Time.time;
            float dt = deltaTime;
            int k = 0;
            float walked = 0f;
            for (int s = 0; s < SEGMENTS; s++)
            {
                float want = (s + 1) * GAP * SIZE;
                // Down the track to the sample pair this distance falls between.
                while (k < _track.Count - 2 && walked + Vector3.Distance(_track[k].Position, _track[k + 1].Position) < want)
                {
                    walked += Vector3.Distance(_track[k].Position, _track[k + 1].Position);
                    k++;
                }
                Sample a = _track[k], b = _track[Mathf.Min(k + 1, _track.Count - 1)];
                float span = Vector3.Distance(a.Position, b.Position);
                float f = span > 1e-4f ? Mathf.Clamp01((want - walked) / span) : 0f;
                Vector3 pos = Vector3.Lerp(a.Position, b.Position, f);
                Vector3 up = Vector3.Slerp(a.Up, b.Up, f).normalized;
                Vector3 along = Vector3.Slerp(a.Forward, b.Forward, f);

                // The travelling wave: out to the side, more towards the tail.
                Vector3 side = Vector3.Cross(up, along).normalized;
                float reach = WAVE * SIZE * Mathf.Lerp(0.55f, 1f, s / (float)(SEGMENTS - 1));
                pos += side * (Mathf.Sin(t * WAVE_RATE - s * WAVE_LAG) * reach);

                // Facing the segment ahead of it (the head for the first): the chain bends smoothly.
                Vector3 front = s == 0 ? _head.position : _segments[s - 1].Root.position;
                Vector3 fwd = Vector3.ProjectOnPlane(front - pos, up);
                if (fwd.sqrMagnitude < 1e-4f)
                    fwd = along;
                Segment seg = _segments[s];
                Vector3 last = seg.Root.position;
                seg.Root.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, up));
                seg.Velocity = dt > 0f ? (pos - last) / dt : Vector3.zero;
                // The soft ring halfway to the one ahead: the body is one, no gaps at the bends.
                Vector3 toFront = front - pos;
                seg.Link.SetPositionAndRotation(pos + toFront * 0.5f, Quaternion.LookRotation(toFront.sqrMagnitude > 1e-4f ? toFront.normalized : fwd.normalized, up));
            }

            for (int s = 0; s < SEGMENTS; s++)
                Legs(s, dt);
            Twitch(t);
        }

        // ---- The legs: real steps (the user). A foot stays where it was put while the body slides on; once its spot
        // has drifted too far it steps - lifted in an arc onto a new spot found on the surface. The steps run down the
        // body as a wave: a leg does not step while its neighbour on the same side or its pair across does. ----

        private const float STEP_TIME = 0.16f;      // s a foot is in the air
        private const float STEP_DISTANCE = 0.45f;  // m (× SIZE) a planted foot may lag before it steps
        private const float STEP_HEIGHT = 0.3f;     // m (× SIZE), the arc
        private const float SPREAD = 1.05f;         // the foot's rest spot out from the middle (segment space)

        private void Legs(int index, float dt)
        {
            Segment seg = _segments[index];
            Transform root = seg.Root;
            float taper = Mathf.Lerp(1f, 0.65f, index / (float)(SEGMENTS - 1));
            Vector3 up = root.up;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                Leg leg = seg.Legs[side];
                Vector3 lead = seg.Velocity * (STEP_TIME * 1.5f);
                if (!leg.Started)
                {
                    leg.Foot = Ideal(root, sx, taper, Vector3.zero, out leg.Planted);
                    leg.Started = true;
                }
                if (leg.Stepping)
                {
                    leg.T += dt / STEP_TIME;
                    float k = Mathf.Min(leg.T, 1f);
                    leg.Foot = Vector3.Lerp(leg.From, leg.To, k) + leg.Up * (Mathf.Sin(k * Mathf.PI) * STEP_HEIGHT * SIZE);
                    if (leg.T >= 1f)
                    {
                        leg.Stepping = false;
                        leg.Foot = leg.To;
                    }
                }
                else
                {
                    Vector3 ideal = Ideal(root, sx, taper, lead, out bool found);
                    float far = Vector3.Distance(leg.Foot, ideal);
                    // Stepping in a wave: not with the pair across, nor with the neighbours on this side.
                    bool free = !seg.Legs[1 - side].Stepping
                                && (index == 0 || !_segments[index - 1].Legs[side].Stepping)
                                && (index == SEGMENTS - 1 || !_segments[index + 1].Legs[side].Stepping);
                    if (!leg.Planted || far > STEP_DISTANCE * SIZE * 2.5f || (far > STEP_DISTANCE * SIZE && free))
                    {
                        leg.From = leg.Foot;
                        leg.To = ideal;
                        leg.Up = up;
                        leg.T = 0f;
                        leg.Stepping = true;
                        leg.Planted = found;
                    }
                }

                Vector3 hip = root.TransformPoint(new Vector3(0.45f * sx * taper, 0f, 0f));
                Vector3 mid = (hip + leg.Foot) * 0.5f;
                Vector3 knee = mid + up * (0.35f * SIZE * taper) + (mid - root.position).normalized * (0.1f * SIZE);
                Place(seg.Upper[side], hip, knee, up);
                Place(seg.Lower[side], knee, leg.Foot, up);
            }
        }

        // The spot a foot wants: out at its rest place and down onto the surface there (the wall, on a wall).
        private Vector3 Ideal(Transform root, float sx, float taper, Vector3 lead, out bool found)
        {
            Vector3 rest = root.TransformPoint(new Vector3(SPREAD * sx * taper, 0f, 0f)) + lead;
            Vector3 up = root.up;
            if (Cast(rest + up * (HEIGHT * SIZE), -up, HEIGHT * SIZE * 3f, out RaycastHit hit))
            {
                found = true;
                return hit.point;
            }
            found = false;
            return rest - up * (HEIGHT * SIZE);
        }

        // A leg piece from a to b (its box runs one unit along its local z, scaled to the length).
        private static void Place(Transform part, Vector3 a, Vector3 b, Vector3 up)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f)
                return;
            part.SetPositionAndRotation(a, Quaternion.LookRotation(d / length, up));
            part.localScale = new Vector3(1f, 1f, length / Mathf.Max(part.parent.lossyScale.z, 1e-4f)); // the beast is scaled (SIZE)
        }

        // ---- Where to go is its AI Kit graph's: a wander point on the map, a new one when reached or stuck ----

        /// <summary>
        /// The centipede's graph: <c>Brain ─► Wander (1) → Wander (anywhere on the map, arrive 3 m, stuck 7 s)</c>.
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState wander = g.Decision(new global::AIKit.DailyRoutineReasoner(), 1, "Wander");
            g.Chain(wander, new global::AIKit.WanderTask
            {
                AreaMin = MapMin, AreaMax = MapMax, Arrive = ARRIVE, StuckTime = STUCK_TIME
            });
            return g.Build();
        }

        private static Vector3 Clamp(Vector3 p) =>
            new(Mathf.Clamp(p.x, MapMin.x, MapMax.x), p.y, Mathf.Clamp(p.z, MapMin.y, MapMax.y));

        private Vector3 Desired(Vector3 p)
        {
            Vector3 to = _goal - p;
            Vector3 along = Vector3.ProjectOnPlane(to, _up);
            if (_up.y < 0.6f && Vector3.Dot(Flat(to), Flat(_up)) < 0f)
                along = Vector3.ProjectOnPlane(Vector3.up, _up).normalized * 3f + along.normalized;
            if (p.x < MapMin.x || p.x > MapMax.x || p.z < MapMin.y || p.z > MapMax.y)
                along = Vector3.ProjectOnPlane(Clamp(p) - p, _up) + along.normalized * 0.1f;
            return along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.zero;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private static bool Cast(Vector3 origin, Vector3 dir, float length, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(origin, dir, s_hits, length, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = s_hits[i];
                if (hit.distance >= nearest || hit.distance <= 0f)
                    continue;
                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                    continue;
                nearest = hit.distance;
                best = hit;
            }
            return nearest < float.MaxValue;
        }
    }
}
