using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): the spider boss, a karakurt - a voxel body (glossy black, red spots on the abdomen) on eight
    /// long thin legs, walking about the sandbox and over the
    /// voxel houses (up a wall, over the roof, down the far side). No fighting yet: only the walk and the legs.
    /// <para>The body follows the surface under it: a few rays (down, ahead, down-ahead and one wrapping round an outer
    /// edge) plus the planted feet give the mean normal its up turns to; it moves along its forward on that plane. The
    /// legs (<see cref="SpiderLeg"/>) walk an alternating tetrapod on a gait clock, each foot kept in its own sector round
    /// the body so the legs never cross (the user: they tangled and twitched).</para>
    /// <para>A thin shell over its UseCases: <see cref="SpiderSteerUseCase"/> (where it goes), <see cref="SpiderSurfaceUseCase"/>
    /// (what it feels round it), <see cref="SpiderBodyUseCase"/> (how the body moves and sways),
    /// <see cref="SpiderGaitUseCase"/> and <see cref="SpiderFootholdUseCase"/> (the legs), <see cref="SpiderLookUseCase"/>
    /// (its voxel shapes), <see cref="SpiderCrumbsUseCase"/> (footfalls on houses). Its state is <see cref="SpiderBodyState"/>.</para>
    /// P in the sandbox (EnemyTankSpawner).
    /// </summary>
    public sealed class SpiderBoss : MonoBehaviour
    {
        private const float ARRIVE = 3f;            // m, a wander point is reached
        private const float STUCK_TIME = 7f;        // s with no headway: a new goal

        private static readonly Color SKIN = new(0.035f, 0.03f, 0.035f);   // a widow's black
        private static readonly Color CLAWS = new(0.05f, 0.05f, 0.05f);
        private static readonly Color EYES = new(1f, 0.04f, 0.02f);

        private static readonly RaycastHit[] s_hits = new RaycastHit[24];
        private static readonly RaycastHit[] s_sweep = new RaycastHit[16];
        private static readonly List<SpiderBoss> s_alive = new();

        // The legs round the body in order (L1 L2 L3 L4 R4 R3 R2 R1).
        private static readonly int[] RING = { 0, 2, 4, 6, 7, 5, 3, 1 };

        private const float REST_OUT = 1.12f;   // the rest spots a little further out (the user: put the feet further)

        /// <summary>XZ corners of the map it keeps inside (the sandbox's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-36f, -36f);

        public static Vector2 MapMax { get; set; } = new(36f, 36f);

        public static int Alive => s_alive.Count;

        private readonly List<Material> _materials = new();
        private readonly SpiderBodyState _s = new() { hits = s_hits, sweep = s_sweep };
        private readonly SpiderFootholdSearch _search = new();
        private SpiderLeg[] _legs;
        private Transform _look;    // the cubes of the body (bobs a little inside the root)
        private Transform _fangL, _fangR;

        // What its agent wants (AI Kit, Docs/AI/AIKit_AllMonsters.md §3): where to go and whether to stand; its up for the agent.
        private Atomic.Elements.IReactiveVariable<Vector3> _goalValue;
        private Atomic.Elements.IReactiveVariable<bool> _haltedValue;
        private readonly Atomic.Elements.ReactiveVariable<Vector3> _upValue = new(Vector3.up);
        private Vector3 _goal;

        /// <summary>Where the spider is going now (debug).</summary>
        public Vector3 Goal => _goal;

        /// <summary>The body's up: world up on the ground, the wall's normal on a wall.</summary>
        public Vector3 Up => _s.up;

        /// <summary>A spider standing on the surface at <paramref name="at"/>, facing along <paramref name="facing"/>.</summary>
        public static SpiderBoss Spawn(Vector3 at, Vector3 facing)
        {
            facing.y = 0f;
            Atomic.Entities.MonoEntity entity = BossAgent.Create("[SpiderBoss]", at + Vector3.up * SpiderTuning.BodyHeight,
                Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward));
            var spider = entity.gameObject.AddComponent<SpiderBoss>();
            BossAgent.Attach(entity, spider.UpValue, Graph(), 2f,
                out Atomic.Elements.IReactiveVariable<Vector3> goal, out Atomic.Elements.IReactiveVariable<bool> halted);
            spider.Bind(goal, halted);
            return spider;
        }

        /// <summary>Removes every spider (the debug panel).</summary>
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
            _s.root = transform;
            _s.forward = transform.forward;
            _s.up = Vector3.up;
            _s.groundY = transform.position.y - SpiderTuning.BodyHeight;
            Build();
            _goal = transform.position;
            SpiderGaitUseCase.PlantAll(_s, _search, _legs);
            // The tank's searchlight picks a boss out from far off (the user).
            SearchlightTargets.Add(_look != null ? _look : transform);
        }

        private void OnDestroy()
        {
            s_alive.Remove(this);
            SearchlightTargets.Remove(_look != null ? _look : transform);
            foreach (Material m in _materials)
                Destroy(m);
        }

        // ---- The look (the user: like a karakurt - a widow): a small rounded cephalothorax with fangs and eight eyes, a
        // big round glossy black abdomen with red spots, eight long thin hairless legs. The body is voxels in the game's
        // own look (SpiderLookUseCase's grids); the legs thin cubes ----

        private void Build()
        {
            Material skin = NewMaterial(SKIN, false, 0.75f);   // the legs: glossy black
            Material claws = NewMaterial(CLAWS, false, 0.6f);
            Material eyes = NewMaterial(EYES, true, 0.9f);

            _look = new GameObject("Body").transform;
            _look.SetParent(transform, false);
            Color32[,,] abdomen = SpiderLookUseCase.Abdomen(out Vector3 abdomenOrigin);
            VoxelChunkMesh.FromGrid("Abdomen", abdomen, SpiderLookUseCase.VOXEL, SpiderLookUseCase.ABDOMEN_AT + abdomenOrigin, _look);
            Cephalothorax(_look);
            _fangL = Fang(_look, -1);
            _fangR = Fang(_look, 1);
            Eyes(_look, eyes);
            // Their glow on what is in front of it (the user: brighter, bigger eyes).
            Light glare = new GameObject("EyeGlow").AddComponent<Light>();
            glare.transform.SetParent(_look, false);
            glare.transform.localPosition = new Vector3(0f, 0.25f, 2.3f); // ahead, off its own body
            glare.type = LightType.Point;
            glare.color = EYES;
            glare.intensity = 2.5f;
            glare.range = 3.5f;
            glare.shadows = LightShadows.None;

            var legs = new GameObject("Legs").transform;
            legs.SetParent(transform, false);
            float h = SpiderTuning.BodyHeight;
            // Eight legs from the cephalothorax's sides, long (the user: much longer): the first and the last pairs the
            // longest, as a widow's. The rest spots fan out round the body ~30-50 deg apart as seen from the hips, so the
            // feet's sweeps never meet. A wave gait (the user: on a house it stood on 1-2 feet): one leg lifts every eighth
            // of the cycle, each side back to front (L4 L3 L2 L1, the right half a cycle and a beat on), so at most three
            // are up and five or more stand: the phase in the gait cycle each foot lifts at.
            _legs = new[]
            {
                Leg(legs, -1, 0.85f, new Vector3(-2.6f, -h, 3.8f), 0.75f, skin, claws, 2.7f, 3.1f),
                Leg(legs, 1, 0.85f, new Vector3(2.6f, -h, 3.8f), 0.375f, skin, claws, 2.7f, 3.1f),
                Leg(legs, -1, 0.6f, new Vector3(-3.7f, -h, 1.6f), 0.5f, skin, claws, 2.3f, 2.6f),
                Leg(legs, 1, 0.6f, new Vector3(3.7f, -h, 1.6f), 0.125f, skin, claws, 2.3f, 2.6f),
                Leg(legs, -1, 0.3f, new Vector3(-3.5f, -h, -1.4f), 0.25f, skin, claws, 2.2f, 2.5f),
                Leg(legs, 1, 0.3f, new Vector3(3.5f, -h, -1.4f), 0.875f, skin, claws, 2.2f, 2.5f),
                Leg(legs, -1, 0.05f, new Vector3(-2.5f, -h, -3.6f), 0f, skin, claws, 2.6f, 3.0f),
                Leg(legs, 1, 0.05f, new Vector3(2.5f, -h, -3.6f), 0.625f, skin, claws, 2.6f, 3.0f),
            };
            // Each knows the legs either side of it on its side, to keep off them.
            for (int i = 0; i < _legs.Length; i++)
            {
                _legs[i].Ahead = i >= 2 ? _legs[i - 2] : null;
                _legs[i].Behind = i + 2 < _legs.Length ? _legs[i + 2] : null;
            }
        }

        // A leg from the cephalothorax's flank at z.
        private static SpiderLeg Leg(Transform parent, int side, float z, Vector3 rest, float phase, Material skin, Material claws,
            float femur, float tibia) =>
            new(parent, new Vector3(side * (SpiderLookUseCase.THORAX_R.x - 0.05f), SpiderLookUseCase.THORAX_AT.y, z),
                new Vector3(rest.x * REST_OUT, rest.y, rest.z * REST_OUT), phase, skin, claws, femur, tibia, 0.5f);

        // The cephalothorax and the head in front of it (one rounded piece), the waist to the abdomen.
        private static void Cephalothorax(Transform parent)
        {
            Color32[,,] grid = SpiderLookUseCase.Ellipsoid(SpiderLookUseCase.THORAX_R, out Vector3 origin);
            VoxelChunkMesh.FromGrid("Cephalothorax", grid, SpiderLookUseCase.VOXEL, SpiderLookUseCase.THORAX_AT + origin, parent);

            // The waist (pedicel): a short narrow neck between the two.
            var waist = new Color32[2, 2, 3];
            SpiderLookUseCase.Fill(waist, SpiderLookUseCase.BLACK_DULL);
            VoxelChunkMesh.FromGrid("Waist", waist, SpiderLookUseCase.VOXEL,
                new Vector3(-0.1f, 0f, SpiderLookUseCase.THORAX_AT.z - SpiderLookUseCase.THORAX_R.z - 0.25f), parent);
        }

        // A chelicera hangs from a pivot at its root under the front of the head, a little apart, and works slowly open
        // and shut (LateUpdate).
        private static Transform Fang(Transform parent, int side)
        {
            Color32[,,] grid = SpiderLookUseCase.Fang(side);
            var pivot = new GameObject(side < 0 ? "FangL" : "FangR").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.17f, SpiderLookUseCase.THORAX_AT.y - 0.08f,
                SpiderLookUseCase.THORAX_AT.z + SpiderLookUseCase.THORAX_R.z - 0.3f);
            VoxelChunkMesh.FromGrid("Chelicera", grid, SpiderLookUseCase.VOXEL,
                new Vector3(-SpiderLookUseCase.FANG_W * 0.5f, -SpiderLookUseCase.FANG_H, 0f) * SpiderLookUseCase.VOXEL, pivot);
            return pivot;
        }

        // Eight eyes: two rows of four on the front of the head, glowing red, the middle pair the biggest.
        private static void Eyes(Transform parent, Material eyes)
        {
            float front = SpiderLookUseCase.THORAX_AT.z + SpiderLookUseCase.THORAX_R.z - 0.12f;
            float top = SpiderLookUseCase.THORAX_AT.y + SpiderLookUseCase.THORAX_R.y - 0.02f;
            float[] across = { -0.24f, -0.08f, 0.08f, 0.24f };
            for (int i = 0; i < 4; i++)
            {
                float big = i == 1 || i == 2 ? 0.1f : 0.07f;
                Box(parent, "Eye", new Vector3(across[i], top, front), Vector3.one * big, eyes);
                Box(parent, "Eye", new Vector3(across[i] * 1.15f, top - 0.1f, front + 0.06f), Vector3.one * 0.07f, eyes);
            }
        }

        private Material NewMaterial(Color color, bool glow, float smoothness)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(lit != null ? lit : Shader.Find("Standard")) { color = color };
            m.SetFloat("_Smoothness", smoothness);
            if (glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 3f); // bright, still red (at 12 the bloom washed them white)
            }
            _materials.Add(m);
            return m;
        }

        private static void Box(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        // ---- The body: where it wants to go, what it feels round it, its planted feet, then the move ----

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            Vector3 start = transform.position;
            ReadIntent();
            Vector3 p = transform.position;

            Vector3 want = SpiderSteerUseCase.Desired(_s, _goal, p, MapMin, MapMax, out bool stop);
            SpiderBodyUseCase.Steer(_s, want, dt);
            Vector3 upBefore = _s.up;

            Vector3 normals = SpiderSurfaceUseCase.Sense(_s, p, dt, out bool hasSurface, out Vector3 surface, out float ahead);
            SpiderBodyUseCase.LeanOnFeet(_s, _legs, RING, ahead, dt, ref normals, out int planted, out Vector3 onFeet);
            SpiderBodyUseCase.Move(_s, ref p, normals, hasSurface, surface, ahead, planted, onFeet, stop, dt);

            Quaternion rotation = SpiderBodyUseCase.Rotate(_s, upBefore, transform.rotation, dt);
            p = SpiderBodyUseCase.Swept(_s.sweep, start, p, rotation);
            transform.SetPositionAndRotation(p, rotation);
            _s.velocity = (p - start) / dt;
        }

        // ---- The legs ----

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _legs == null)
                return;

            SpiderGaitUseCase.Walk(_s, _search, _legs, dt, Time.frameCount, Time.time);

            for (int i = 0; i < _legs.Length; i++)
                if (_legs[i].Advance(dt, SpiderTuning.StepHeight, SpiderTuning.SideArc, _s.up))
                    SpiderCrumbsUseCase.Shed(_legs[i].Foot, _legs[i].Normal);

            SpiderBodyUseCase.Bob(_s, _legs, dt, Time.time, out Vector3 bobAt, out Quaternion bobTurn);
            _look.localPosition = bobAt;
            _look.localRotation = bobTurn;
            if (_fangL != null)
            {
                SpiderLookUseCase.FangTurns(Time.time, out Quaternion left, out Quaternion right);
                _fangL.localRotation = left;
                _fangR.localRotation = right;
            }
            for (int i = 0; i < _legs.Length; i++)
                _legs[i].Pose(_look, _s.up, dt);
        }

        // ---- Piloted (the user tunes the walk by driving it himself: SpiderPilot) - the same body, legs, climbing and
        // tilt; only where it goes comes from the keys instead of its agent ----

        /// <summary>The player drives it (SpiderPilot); its agent still runs but the body does not read it.</summary>
        public bool Piloted => _s.piloted;

        /// <summary>Where the player pushes it: flat, in the world, length up to 1 (0 — it stands).</summary>
        public Vector3 PilotMove
        {
            get => _s.pilotMove;
            set => _s.pilotMove = value;
        }

        /// <summary>Shift: at a run (full Speed); else it walks (WalkPace).</summary>
        public bool PilotRun
        {
            get => _s.pilotRun;
            set => _s.pilotRun = value;
        }

        /// <summary>Ctrl: the body held low.</summary>
        public bool PilotCrouch
        {
            get => _s.pilotCrouch;
            set => _s.pilotCrouch = value;
        }

        /// <summary>S: it backs up — goes the way of <see cref="PilotMove"/> facing the other way, without turning round (the user: no reverse).</summary>
        public bool PilotReverse
        {
            get => _s.pilotReverse;
            set => _s.pilotReverse = value;
        }

        public void SetPiloted(bool on) => SpiderSteerUseCase.SetPiloted(_s, on);

        // ---- What the readout shows (SpiderPilot) ----

        public float SpeedNow => SpiderBodyUseCase.Speed(_s);

        public float TiltNow => Vector3.Angle(_s.up, Vector3.up);

        public float GapNow => _s.gap;

        public void CountLegs(out int planted, out int stepping, out int hanging) =>
            SpiderGaitUseCase.CountLegs(_legs, out planted, out stepping, out hanging);

        public float TurnRateNow => _s.turnRate;

        public bool OnWall => _s.up.y < 0.6f;

        // ---- What it does is its AI Kit graph's (Graph): wander over the map, and on a house (the user) now and then
        // stop up there and stand a while (shifting its weight, moving a foot, its fangs working), then turn round or crawl
        // over to another side, at most twice a house. The body only walks to the goal its agent sets, or stands ----

        /// <summary>Up on a house: higher than the ground it started on by <see cref="SpiderSteerUseCase.ON_HOUSE"/>, standing upright.</summary>
        public bool OnHouse => SpiderSteerUseCase.OnHouse(transform.position.y, _s.groundY, _s.up);

        /// <summary>The body's up for its agent (a wall's normal on a wall).</summary>
        public Atomic.Elements.IValue<Vector3> UpValue => _upValue;

        /// <summary>Its agent's intent: the entity's AgentGoal and AgentHalted (null — it stands where it was put).</summary>
        public void Bind(Atomic.Elements.IReactiveVariable<Vector3> goal, Atomic.Elements.IReactiveVariable<bool> halted)
        {
            _goalValue = goal;
            _haltedValue = halted;
        }

        private void ReadIntent()
        {
            if (_upValue.Value != _s.up)
                _upValue.Value = _s.up;
            if (_s.piloted)
            {
                // Driven by the player (SpiderPilot): its agent's goal is not read; no push on the keys — it stands.
                SpiderSteerUseCase.Halt(_s, _s.pilotMove.sqrMagnitude < 0.01f);
                return;
            }
            if (_goalValue != null)
                _goal = _goalValue.Value;
            SpiderSteerUseCase.Halt(_s, _haltedValue != null && _haltedValue.Value);
        }

        /// <summary>
        /// The spider's graph:
        /// <code>
        /// Brain ─► Rest On Roof (1)  up on a house, ≤ 2 stops there, now and then  → Stand 3–6 s → Wander near (6–9 m, half the time back)
        ///       ─► Wander (2)                                                       → Wander (anywhere on the map, arrive 3 m, stuck 7 s)
        /// </code>
        /// It does not chase the player (the user: it roams the map, over the houses).
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState rest = g.Decision(new RestOnRoofReasoner(), 1, "Rest On Roof");
            g.Chain(rest,
                new global::AIKit.StandTask { Time = 3f, TimeMax = 6f },
                new global::AIKit.WanderTask
                {
                    AreaMin = MapMin, AreaMax = MapMax, NearMin = 6f, NearMax = 9f, BackChance = 0.5f, Arrive = ARRIVE,
                    StuckTime = STUCK_TIME
                });
            global::AIKit.AgentState wander = g.Decision(new global::AIKit.DailyRoutineReasoner(), 2, "Wander");
            g.Chain(wander, new global::AIKit.WanderTask
            {
                AreaMin = MapMin, AreaMax = MapMax, Arrive = ARRIVE, StuckTime = STUCK_TIME
            });
            return g.Build();
        }
    }
}
