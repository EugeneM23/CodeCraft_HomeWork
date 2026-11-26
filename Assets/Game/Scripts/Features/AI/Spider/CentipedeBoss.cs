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
    /// <para>A thin shell over <see cref="SurfaceWalkUseCase"/> (the head, as the spider walks), <see cref="CentipedeBodyUseCase"/>
    /// (the track and the wave), <see cref="LegGaitUseCase"/> (the legs, a stepping-foot gait) and <see cref="CentipedeLookUseCase"/>.</para>
    /// I in the sandbox (EnemyTankSpawner).
    /// </summary>
    public sealed class CentipedeBoss : MonoBehaviour, IUpdateListener, ILateUpdateListener
    {
        private const int SEGMENTS = CentipedeBodyUseCase.SEGMENTS;
        private const float SIZE = CentipedeBodyUseCase.SIZE;
        private const float GAP = CentipedeBodyUseCase.GAP;
        private const float HEIGHT = CentipedeBodyUseCase.HEIGHT;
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

        internal struct Sample
        {
            public Vector3 Position;
            public Vector3 Up;
            public Vector3 Forward;
        }

        internal sealed class Segment
        {
            public Transform Root;
            public Transform[] Upper = new Transform[2];
            public Transform[] Lower = new Transform[2];
            public SteppingFoot[] Legs = { new(), new() };
            public Vector3 Velocity;
            public Transform Link;   // the soft piece between it and the one ahead (the user: segments in between)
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
                float taper = CentipedeBodyUseCase.Taper(i);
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
            float y = bottom;
            for (int l = 0; l < CentipedeLookUseCase.DomeLayers; l++)
            {
                CentipedeLookUseCase.DomeLayer(l, z, width, height, depth, ref y, out Vector3 at, out Vector3 size);
                Box(parent, at, size, material);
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
                CentipedeLookUseCase.FeelerTurns(t, side, out Quaternion rootTurn, out Quaternion tipTurn);
                root.localRotation = rootTurn;
                tip.localRotation = tipTurn;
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
                const int size = CentipedeLookUseCase.GREASE_SIZE;
                s_grease = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "CentipedeGrease", wrapMode = TextureWrapMode.Repeat };
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        px[y * size + x] = new Color(0f, 0f, 0f, CentipedeLookUseCase.GreaseAlpha(x, y));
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
            Vector3 want = SurfaceWalkUseCase.Toward(_goal, p, _up, MapMin, MapMax);
            CentipedeBodyUseCase.Steer(ref _forward, _up, want, Time.time, dt);
            Vector3 normals = SurfaceWalkUseCase.Sense(s_hits, CentipedeBodyUseCase.WALKER, p, _up, _forward, out bool hasSurface, out Vector3 surface, out float ahead);
            SurfaceWalkUseCase.Move(CentipedeBodyUseCase.WALKER, ref p, ref _up, ref _forward, ref _fall, normals, hasSurface, surface, ahead, dt);

            _head.SetPositionAndRotation(p, Quaternion.LookRotation(_forward, _up));
            CentipedeBodyUseCase.Record(_track, p, _up, _forward);
        }

        // ---- The body: each segment where the head was, its distance down the track, and a wave of bending running
        // down it (the user: a snake, not a toy train) ----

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
                CentipedeBodyUseCase.TrackPoint(_track, (s + 1) * GAP * SIZE, ref k, ref walked, out Vector3 pos, out Vector3 up, out Vector3 along);
                pos += CentipedeBodyUseCase.Wave(up, along, s, t);

                Vector3 front = s == 0 ? _head.position : _segments[s - 1].Root.position;
                Vector3 fwd = CentipedeBodyUseCase.Facing(front, pos, up, along);
                Segment seg = _segments[s];
                Vector3 last = seg.Root.position;
                seg.Root.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, up));
                seg.Velocity = dt > 0f ? (pos - last) / dt : Vector3.zero;
                CentipedeBodyUseCase.LinkPose(pos, front, fwd, up, out Vector3 linkAt, out Quaternion linkTurn);
                seg.Link.SetPositionAndRotation(linkAt, linkTurn);
            }

            for (int s = 0; s < SEGMENTS; s++)
                Legs(s, dt);
            Twitch(t);
        }

        // ---- The legs: real steps (LegGaitUseCase, a stepping-foot gait rippling down the body), each put as two pieces
        // hip - knee - foot ----

        private void Legs(int index, float dt)
        {
            Segment seg = _segments[index];
            Transform root = seg.Root;
            float taper = CentipedeBodyUseCase.LegTaper(index);
            Vector3 up = root.up;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                SteppingFoot[] feet = seg.Legs;
                LegGaitUseCase.Step(s_hits, CentipedeBodyUseCase.STRIDE, feet[side], feet[1 - side],
                    index == 0 ? null : _segments[index - 1].Legs[side], index == SEGMENTS - 1 ? null : _segments[index + 1].Legs[side],
                    root, seg.Velocity, sx, taper, dt);
                Vector3 foot = seg.Legs[side].Foot;
                LegGaitUseCase.Joints(CentipedeBodyUseCase.STRIDE, root, sx, taper, foot, out Vector3 hip, out Vector3 knee);
                Place(seg.Upper[side], hip, knee, up);
                Place(seg.Lower[side], knee, foot, up);
            }
        }

        // A leg piece from a to b (its box runs one unit along its local z, scaled to the length).
        private static void Place(Transform part, Vector3 a, Vector3 b, Vector3 up)
        {
            if (!LegGaitUseCase.PartPose(a, b, up, part.parent.lossyScale.z, out Quaternion rotation, out float scaleZ))
                return;
            part.SetPositionAndRotation(a, rotation);
            part.localScale = new Vector3(1f, 1f, scaleZ); // the beast is scaled (SIZE)
        }

        // ---- Where to go is its AI Kit graph's: a wander point on the map, a new one when reached or stuck ----

        /// <summary>
        /// The centipede's graph: <c>Brain â”€â–º Wander (1) â†’ Wander (anywhere on the map, arrive 3 m, stuck 7 s)</c>.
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
    }
}
