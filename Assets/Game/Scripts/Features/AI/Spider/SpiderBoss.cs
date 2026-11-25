using System.Collections.Generic;
using UnityEngine;
using Game.Voxels;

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
    /// P in the sandbox (EnemyTankSpawner).
    /// </summary>
    public sealed class SpiderBoss : MonoBehaviour
    {
        private const float PROBE_AHEAD = 2.2f;     // m, the ray that finds a wall in front
        private const float PROBE_FORWARD = 1.5f;   // m, how far ahead the down-ahead and wrap rays start
        private const float GRAVITY = 18f;

        // ---- The gait: each leg on its own (LateUpdate): a planted foot holds on until strained, then lifts and lands
        // well ahead where its rest spot is going, a little off it each time ----
        private const float STRIDE = 1.9f;          // m, how far ahead a landing spot is foreseen, a share of it
        private const float JITTER_ALONG = 0.3f;    // m a foot lands off its rest spot along the leg, at most (the user: not always the same spot)
        private const float JITTER_ACROSS = 0.12f;  // m across the leg, towards a neighbour: kept small
        private const float SECTOR = 6f;            // deg a landing spot may lie off its rest bearing from the hip
        private const float RETARGET_SPEED = 6f;    // m/s a flying foot's aim may move (the body turned meanwhile)
        private const float HIT_SECTOR = 12f;       // deg more a found spot may lie off the rest bearing than SECTOR
        private const float MIN_SPAN = 0.5f;       // share of a leg's reach a foot stands off its hip at least
        private const float REST_SETTLE = 0.3f;     // m, standing still it tidies feet further off than this

        private const float ARRIVE = 3f;            // m, a wander point is reached
        private const float STUCK_TIME = 7f;        // s with no headway: a new goal

        private static readonly Color SKIN = new(0.035f, 0.03f, 0.035f);   // a widow's black
        private static readonly Color CLAWS = new(0.05f, 0.05f, 0.05f);
        private static readonly Color EYES = new(1f, 0.04f, 0.02f);

        private static readonly RaycastHit[] s_hits = new RaycastHit[24];
        private static readonly List<SpiderBoss> s_alive = new();

        /// <summary>XZ corners of the map it keeps inside (the sandbox's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-36f, -36f);

        public static Vector2 MapMax { get; set; } = new(36f, 36f);

        public static int Alive => s_alive.Count;

        private readonly List<Material> _materials = new();
        private SpiderLeg[] _legs;
        private Transform _look;    // the cubes of the body (bobs a little inside the root)

        private Vector3 _up = Vector3.up;
        private Vector3 _forward = Vector3.forward;
        private Vector3 _velocity;
        private Vector3 _spin;          // rad/s about its axis: the body's turning
        private float _pace = 1f;       // share of SpiderTuning.Speed (it slows down turning hard)
        private float _turnRate;        // deg/s about its up, now
        private float _tilting;         // deg/s its up turned last frame (onto a wall, over an edge)
        private Vector3 _fall;

        // What its agent wants (AI Kit, Docs/AI/AIKit_AllMonsters.md §3): where to go and whether to stand; its up for the agent.
        private Atomic.Elements.IReactiveVariable<Vector3> _goalValue;
        private Atomic.Elements.IReactiveVariable<bool> _haltedValue;
        private readonly Atomic.Elements.ReactiveVariable<Vector3> _upValue = new(Vector3.up);
        private Vector3 _goal;
        private bool _halted;

        /// <summary>Where the spider is going now (debug).</summary>
        public Vector3 Goal => _goal;

        /// <summary>The body's up: world up on the ground, the wall's normal on a wall.</summary>
        public Vector3 Up => _up;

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
            _forward = transform.forward;
            _up = Vector3.up;
            _groundY = transform.position.y - SpiderTuning.BodyHeight;
            Build();
            _goal = transform.position;
            PlantAll();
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
        // own look (VoxelChunkMesh.FromGrid, Game/Voxel: alpha under 255 is wet - the gloss); the legs thin cubes ----

        private const float VOXEL = 0.1f;                  // m, the body's voxels
        private static readonly Vector3 ABDOMEN_AT = new(0f, 0.4f, -1.15f);   // its middle, in the body's space
        private static readonly Vector3 ABDOMEN_R = new(0.8f, 0.68f, 0.92f);  // its half sizes, m (the user: a little smaller)
        private static readonly Vector3 THORAX_AT = new(0f, 0f, 0.45f);
        private static readonly Vector3 THORAX_R = new(0.5f, 0.3f, 0.6f);
        private static readonly Color32 BLACK = new(14, 12, 14, 120);   // glossy: wet 0.53
        private static readonly Color32 BLACK_DULL = new(20, 18, 20, 200);
        private static readonly Color32 RED = new(235, 36, 20, 255);   // dry: the wet darkening dimmed the spots

        // The karakurt's 13 red spots: (across -1..1, along -1..1 back to front) over the abdomen's top and flanks.
        private static readonly Vector2[] SPOTS =
        {
            new(0f, 0.7f), new(-0.45f, 0.55f), new(0.45f, 0.55f),
            new(-0.25f, 0.2f), new(0.25f, 0.2f), new(-0.75f, 0.15f), new(0.75f, 0.15f),
            new(0f, -0.15f), new(-0.5f, -0.3f), new(0.5f, -0.3f),
            new(-0.25f, -0.6f), new(0.25f, -0.6f), new(0f, -0.85f)
        };
        private const float SPOT_RADIUS = 0.13f;           // m: round dots apart, not one smear

        private void Build()
        {
            Material skin = NewMaterial(SKIN, false, 0.75f);   // the legs: glossy black
            Material claws = NewMaterial(CLAWS, false, 0.6f);
            Material eyes = NewMaterial(EYES, true, 0.9f);

            _look = new GameObject("Body").transform;
            _look.SetParent(transform, false);
            Abdomen(_look);
            Cephalothorax(_look);
            Fangs(_look);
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
            new(parent, new Vector3(side * (THORAX_R.x - 0.05f), THORAX_AT.y, z), new Vector3(rest.x * REST_OUT, rest.y, rest.z * REST_OUT),
                phase, skin, claws, femur, tibia, 0.5f);


        // The legs round the body in order (L1 L2 L3 L4 R4 R3 R2 R1).
        private static readonly int[] RING = { 0, 2, 4, 6, 7, 5, 3, 1 };

        private const float REST_OUT = 1.12f;   // the rest spots a little further out (the user: put the feet further)

        // The abdomen: a voxel ellipsoid, glossy black, the red spots on its back.
        private static void Abdomen(Transform parent)
        {
            Color32[,,] grid = Ellipsoid(ABDOMEN_R, out Vector3 origin);
            int nx = grid.GetLength(0), ny = grid.GetLength(1), nz = grid.GetLength(2);
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            for (int z = 0; z < nz; z++)
            {
                if (grid[x, y, z].a == 0)
                    continue;
                Vector3 p = origin + (new Vector3(x, y, z) + Vector3.one * 0.5f) * VOXEL; // from the middle
                if (p.y < -ABDOMEN_R.y * 0.15f)
                    continue; // the spots are on the back and flanks only
                // The spot's centre on the shell: its (across, along) on the top, raised onto the ellipsoid.
                foreach (Vector2 s in SPOTS)
                {
                    float sx = s.x * ABDOMEN_R.x * 0.95f, sz = s.y * ABDOMEN_R.z * 0.95f;
                    float k = 1f - (sx * sx) / (ABDOMEN_R.x * ABDOMEN_R.x) - (sz * sz) / (ABDOMEN_R.z * ABDOMEN_R.z);
                    var centre = new Vector3(sx, ABDOMEN_R.y * Mathf.Sqrt(Mathf.Max(0f, k)), sz);
                    if ((p - centre).sqrMagnitude < SPOT_RADIUS * SPOT_RADIUS)
                    {
                        grid[x, y, z] = RED;
                        break;
                    }
                }
            }
            VoxelChunkMesh.FromGrid("Abdomen", grid, VOXEL, ABDOMEN_AT + origin, parent);
        }

        // The cephalothorax and the head in front of it (one rounded piece), the waist to the abdomen.
        private static void Cephalothorax(Transform parent)
        {
            Color32[,,] grid = Ellipsoid(THORAX_R, out Vector3 origin);
            VoxelChunkMesh.FromGrid("Cephalothorax", grid, VOXEL, THORAX_AT + origin, parent);

            // The waist (pedicel): a short narrow neck between the two.
            var waist = new Color32[2, 2, 3];
            Fill(waist, BLACK_DULL);
            VoxelChunkMesh.FromGrid("Waist", waist, VOXEL, new Vector3(-0.1f, 0f, THORAX_AT.z - THORAX_R.z - 0.25f), parent);

        }

        // ---- The fangs (the user: add fangs - the old stubs hardly showed): two big chelicerae from under the front of
        // the head, going down and forward in steps, each ending in a glossy dark red fang hooked inward. Each hangs from a
        // pivot at its root and works slowly open and shut ----

        private const int FANG_W = 3, FANG_H = 8, FANG_L = 6;   // voxels
        private const float FANG_OPEN = 16f;                    // deg they open at most
        private const float FANG_RATE = 2.6f;                   // 1/s, the working
        private static readonly Color32 FANG_TIP = new(120, 12, 10, 150);
        private Transform _fangL, _fangR;

        private void Fangs(Transform parent)
        {
            _fangL = Fang(parent, -1);
            _fangR = Fang(parent, 1);
        }

        private static Transform Fang(Transform parent, int side)
        {
            var grid = new Color32[FANG_W, FANG_H, FANG_L];
            // The chelicera: a 3x3 column from the root down, a voxel further forward every two layers.
            for (int y = 3; y < FANG_H; y++)
            {
                int z0 = (FANG_H - 1 - y) / 2;
                for (int x = 0; x < FANG_W; x++)
                for (int z = z0; z < z0 + 3 && z < FANG_L; z++)
                    grid[x, y, z] = BLACK;
            }
            // The fang: one voxel thick on the inner side, forward, then hooked back and in.
            int inner = side < 0 ? FANG_W - 1 : 0;
            int across = side < 0 ? FANG_W - 2 : 1;
            grid[inner, 2, 4] = FANG_TIP;
            grid[inner, 2, 5] = FANG_TIP;
            grid[inner, 1, 5] = FANG_TIP;
            grid[inner, 0, 4] = FANG_TIP;
            grid[across, 0, 4] = FANG_TIP;

            var pivot = new GameObject(side < 0 ? "FangL" : "FangR").transform;
            pivot.SetParent(parent, false);
            // The root under the front of the head, a little apart.
            pivot.localPosition = new Vector3(side * 0.17f, THORAX_AT.y - 0.08f, THORAX_AT.z + THORAX_R.z - 0.3f);
            VoxelChunkMesh.FromGrid("Chelicera", grid, VOXEL, new Vector3(-FANG_W * 0.5f, -FANG_H, 0f) * VOXEL, pivot);
            return pivot;
        }

        // Opening and shutting slowly, a little out of step with each other.
        private void WorkFangs(float t)
        {
            if (_fangL == null)
                return;
            float open = (Mathf.Sin(t * FANG_RATE) * 0.5f + 0.5f) * FANG_OPEN;
            float other = (Mathf.Sin(t * FANG_RATE + 0.6f) * 0.5f + 0.5f) * FANG_OPEN;
            _fangL.localRotation = Quaternion.Euler(-open * 0.3f, 0f, -open);
            _fangR.localRotation = Quaternion.Euler(-other * 0.3f, 0f, other);
        }

        // Eight eyes: two rows of four on the front of the head, glowing red, the middle pair the biggest.
        private static void Eyes(Transform parent, Material eyes)
        {
            float front = THORAX_AT.z + THORAX_R.z - 0.12f;
            float top = THORAX_AT.y + THORAX_R.y - 0.02f;
            float[] across = { -0.24f, -0.08f, 0.08f, 0.24f };
            for (int i = 0; i < 4; i++)
            {
                float big = i == 1 || i == 2 ? 0.1f : 0.07f;
                Box(parent, "Eye", new Vector3(across[i], top, front), Vector3.one * big, eyes);
                Box(parent, "Eye", new Vector3(across[i] * 1.15f, top - 0.1f, front + 0.06f), Vector3.one * 0.07f, eyes);
            }
        }

        // A voxel ellipsoid of half sizes r (m), glossy black; origin: its grid's min corner from its middle.
        private static Color32[,,] Ellipsoid(Vector3 r, out Vector3 origin)
        {
            int nx = Mathf.CeilToInt(r.x * 2f / VOXEL), ny = Mathf.CeilToInt(r.y * 2f / VOXEL), nz = Mathf.CeilToInt(r.z * 2f / VOXEL);
            origin = -new Vector3(nx, ny, nz) * (VOXEL * 0.5f);
            var grid = new Color32[nx, ny, nz];
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            for (int z = 0; z < nz; z++)
            {
                Vector3 p = origin + (new Vector3(x, y, z) + Vector3.one * 0.5f) * VOXEL;
                float d = (p.x * p.x) / (r.x * r.x) + (p.y * p.y) / (r.y * r.y) + (p.z * p.z) / (r.z * r.z);
                if (d <= 1f)
                    grid[x, y, z] = y < ny / 3 ? BLACK_DULL : BLACK; // the underside a little duller
            }
            return grid;
        }

        private static void Fill(Color32[,,] grid, Color32 c)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            for (int y = 0; y < grid.GetLength(1); y++)
            for (int z = 0; z < grid.GetLength(2); z++)
                grid[x, y, z] = c;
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

        // ---- The body ----

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            Vector3 start = transform.position;
            ReadIntent();
            Vector3 p = transform.position;

            // Turn the forward towards where it wants to go, on the plane it stands on.
            Vector3 want = Desired(p, out bool stop);
            // It speeds its turning up and down gently (a sudden swing the other way left the feet planted for the old
            // one far out of place); a goal right behind keeps the way it already turns.
            float signed = want.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(_forward, want, _up) : 0f;
            if (Mathf.Abs(signed) > 150f && Mathf.Abs(_turnRate) > 1f)
                signed = Mathf.Abs(signed) * Mathf.Sign(_turnRate);
            float off = Mathf.Abs(signed);
            _turnRate = Mathf.MoveTowards(_turnRate, Mathf.Clamp(signed * 3f, -SpiderTuning.TurnSpeed, SpiderTuning.TurnSpeed), SpiderTuning.TurnAccel * dt);
            _forward = Quaternion.AngleAxis(_turnRate * dt, _up) * _forward;
            _forward = Vector3.ProjectOnPlane(_forward, _up).normalized;
            // Turning hard it slows down (its long legs can only sweep so fast), easing into and out of it.
            // And going over onto a wall or a roof (its body tilting) too: the feet keep up with the tilt.
            float pace = Mathf.Lerp(1f, SpiderTuning.TurnPace, Mathf.Clamp01(off / 60f)) * Mathf.Lerp(1f, SpiderTuning.TiltPace, Mathf.Clamp01(_tilting / 60f))
                         * Mathf.Lerp(SpiderTuning.WallPace, 1f, Mathf.Clamp01((_up.y - 0.3f) / 0.5f)); // a little slower up a wall: the feet keep up
            _pace = Mathf.MoveTowards(_pace, pace, dt * 1.5f);
            Vector3 upBefore = _up;

            // ---- The surface: what is under it, in front of it, and round an edge ahead ----
            Vector3 normals = Vector3.zero;
            bool hasSurface = false;
            Vector3 surface = default;
            float ahead = float.MaxValue;

            _bridge -= dt;
            if (Cast(p + _up * 0.5f, -_up, SpiderTuning.BodyHeight * 2.5f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }
            else if (_bridge > 0f)
            {
                // Over a gap between two roofs (Bridge): nothing under it - it holds its height and keeps level.
                normals += _up;
                surface = p - _up * Height;
                hasSurface = true;
            }

            // A wall in front, looked for further the faster it goes (the user: it should see the house coming, turn its
            // body up onto it in time and set its front feet on it, not run its body into it): the closer, the more the
            // body turns up onto it - more steeply as it nears. Backing up, behind it.
            float probe = Probe;
            _wallDistance = float.MaxValue;
            _stepUpFor -= dt;
            if (Cast(p, _forward * Heading, probe, out hit)
                && (hit.distance <= PROBE_AHEAD || Broad(p, _forward * Heading, Vector3.Cross(_forward, _up).normalized, hit.distance))) // far off: a house's face, not a lamp post
            {
                if (Low(p, hit, out Vector3 top))
                {
                    // A low thing (a chimney, a parapet, a car - the user: it got stuck trying to climb a chimney): it is
                    // not climbed like a wall; the body rises over its top and walks on over it.
                    _stepUp = top;
                    _stepUpFor = STEP_UP_HOLD;
                }
                else
                {
                    ahead = hit.distance;
                    float w = 1f - hit.distance / probe;
                    normals += hit.normal * (w * 3f + w * w * 3f);
                    _wallNormal = hit.normal;
                    _wallPoint = hit.point;
                    _wallDistance = hit.distance;
                }
            }
            // Over its back too: an overhang ahead (a porch's roof, a balcony, an eave) is a wall to climb from outside,
            // not a hole to creep under (the user: by a house it got stuck - it had walked in under a porch roof, a metre
            // over its back, and its legs had no room).
            if (_wallDistance == float.MaxValue && _up.y > 0.6f
                && Cast(p + _up * HEADROOM, _forward * Heading, probe, out RaycastHit eave)
                && Vector3.Dot(eave.normal, _forward * Heading) < -0.5f)
            {
                ahead = Mathf.Min(ahead, eave.distance);
                float w = 1f - eave.distance / probe;
                normals += eave.normal * (w * 3f + w * w * 3f);
                _wallNormal = eave.normal;
                _wallPoint = eave.point;
                _wallDistance = eave.distance;
                _stepUpFor = 0f; // not a low thing to step over: what is low was the gap under it
            }
            // A low ceiling just ahead, over where its back would be (it is about to creep in under a porch roof): it does
            // not go in; it stops and turns its body up the overhang's front instead, to climb onto it from outside.
            else if (_up.y > 0.6f && Cast(p + _forward * (CEILING_AHEAD * Heading), _up, CEILING_CLEAR, out RaycastHit ceiling)
                     && Vector3.Dot(ceiling.normal, _up) < -0.5f)
            {
                ahead = Mathf.Min(ahead, CEILING_AHEAD * 0.5f);
                normals += -_forward * Heading * 2f;
                _wallNormal = -_forward * Heading;
                _wallPoint = ceiling.point;
                _wallDistance = CEILING_AHEAD;
            }

            // A wall beside it (the user: by a house its legs had nowhere to go and folded up): it rolls a little so its
            // underside turns towards the wall - the legs on that side go up the wall, the others down - and keeps off it.
            SideWalls(p, ref normals);

            if (ahead > PROBE_FORWARD)
            {
                // Ahead the way it goes: backing up, behind it (the user: backing off a roof it went over the edge blind).
                Vector3 front = p + _forward * (PROBE_FORWARD * Heading);
                if (Cast(front + _up * 0.5f, -_up, SpiderTuning.BodyHeight * 2.5f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                // Nothing under the front, but a roof (or any flat top) across a narrow gap at about its own height
                // (the user: between two houses it climbed down into the alley though its legs reach across): it goes
                // over the gap level, its feet on both edges, and does not wrap down the wall.
                else if (Bridge(p, out Vector3 across))
                {
                    normals += _up * 1.5f;
                    _bridge = BRIDGE_HOLD;
                    if (!hasSurface)
                    {
                        surface = p - _up * Height;
                        hasSurface = true;
                    }
                }
                // Nothing under the front: an outer edge (the top of a wall, a roof's eave). Under the edge and back:
                // the face round the corner.
                else if (Cast(front - _up * (SpiderTuning.BodyHeight + 0.6f), -_forward * Heading, PROBE_FORWARD * 2f, out hit))
                {
                    normals += hit.normal * 1.5f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
            }

            // The planted feet (the user: the body should follow its footholds, not only the surface under it): the
            // plane through them tilts it - a foot set up a wall pitches the body towards the wall, so the others reach
            // it easily - and their middle sets its height, with the surface under it.
            int planted = 0;
            Vector3 centre = Vector3.zero, feetNormals = Vector3.zero;
            for (int i = 0; i < _legs.Length; i++)
                if (_legs[i].Planted)
                {
                    centre += _legs[i].Foot;
                    feetNormals += _legs[i].Normal;
                    planted++;
                }
            // The surfaces they stand on lean it too (a foot up a wall turns it up the wall).
            if (planted > 0)
                normals += feetNormals / planted * 1.2f;
            Vector3 feetUp = Vector3.zero;
            if (planted >= 3)
            {
                centre /= planted;
                // Newell's normal of the feet taken round the body in order.
                Vector3 first = default, last = default;
                bool any = false;
                foreach (int i in RING)
                {
                    if (!_legs[i].Planted)
                        continue;
                    Vector3 q = _legs[i].Foot - centre;
                    if (any)
                        feetUp += Vector3.Cross(last, q);
                    else
                        first = q;
                    last = q;
                    any = true;
                }
                feetUp += Vector3.Cross(last, first);
                if (Vector3.Dot(feetUp, _up) < 0f)
                    feetUp = -feetUp;
                if (feetUp.sqrMagnitude > 1e-6f)
                {
                    feetUp.Normalize();
                    // Less so right at a wall it is turning up onto: there the wall leads.
                    normals += feetUp * (SpiderTuning.FeetLean * Mathf.Clamp01(ahead / PROBE_AHEAD));
                }
            }
            Vector3 onFeet = centre + (feetUp.sqrMagnitude > 0f ? feetUp : _up) * Height;

            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                _fall = Vector3.zero;
                Turn(normals.normalized, 1f - Mathf.Exp(-SpiderTuning.UpRate * dt));
                // Along the forward, unless jammed against a wall it is still turning up onto.
                if (!stop && ahead > SpiderTuning.BodyHeight * 0.55f)
                    p += _forward * (Heading * SpiderTuning.Speed * _pace * PilotPace * dt);
                // The height: over the surface, and over its feet - only up and down by them (their middle is always
                // behind a walking body: taken whole it held the body back).
                // Over a low thing ahead (Low): the body rises to clear its top - eased up and down at STEP_UP_RATE, as
                // it flickered in and out of sight the body jerked (the user).
                float wantLift = _stepUpFor > 0f ? Mathf.Max(0f, Vector3.Dot(_stepUp - surface, _up)) : 0f;
                _lift = Mathf.MoveTowards(_lift, wantLift, STEP_UP_RATE * dt);
                surface += _up * _lift;
                Vector3 move = surface + _up * Height - p;
                if (planted >= 4)
                {
                    float rise = Mathf.Lerp(Vector3.Dot(move, _up), Vector3.Dot(onFeet - p, _up), SpiderTuning.FeetHeight * Mathf.Clamp01(ahead / PROBE_AHEAD));
                    move += _up * (rise - Vector3.Dot(move, _up));
                }
                // Eased, and no faster than HEIGHT_SPEED along its up: a ray down that slips onto another face of a house
                // moved the body half a metre in a frame (the user: jerks).
                Vector3 heightStep = move * (1f - Mathf.Exp(-SpiderTuning.HeightRate * dt));
                float along = Vector3.Dot(heightStep, _up), most = HEIGHT_SPEED * dt;
                if (Mathf.Abs(along) > most)
                    heightStep += _up * (Mathf.Sign(along) * most - along);
                p += heightStep;
                // Kept off the wall in front: pushed back along its normal, so it turns up onto it instead of pressing its
                // body into it (the user: it ran its body into the house and its feet had nowhere to go).
                float standOff = SpiderTuning.BodyHeight * STAND_OFF;
                if (_wallDistance < standOff && Vector3.Dot(_up, _wallNormal) < 0.5f) // not once it is turning up onto it: that held it stuck
                    p += _wallNormal * ((standOff - _wallDistance) * (1f - Mathf.Exp(-STAND_OFF_RATE * dt))); // gently: at the height's rate it jerked
                // And off a wall beside it, to give the legs on that side room (SideWalls).
                if (_sideFor > 0f)
                    p += _sidePush * (1f - Mathf.Exp(-STAND_OFF_RATE * dt));
            }
            else if (planted >= 3)
            {
                // Clinging on by the feet alone (an edge, an odd corner): it goes on slowly, held up by its feet.
                if (normals.sqrMagnitude > 1e-4f)
                    Turn(normals.normalized, 1f - Mathf.Exp(-SpiderTuning.UpRate * dt));
                if (!stop)
                    p += _forward * (Heading * SpiderTuning.Speed * _pace * PilotPace * 0.5f * dt);
                p += _up * (Vector3.Dot(onFeet - p, _up) * (1f - Mathf.Exp(-SpiderTuning.HeightRate * 0.5f * dt)));
            }
            else
            {
                // Lost the surface: it falls, turning upright.
                _fall += Vector3.down * (GRAVITY * dt);
                p += _fall * dt;
                Turn(Vector3.up, 1f - Mathf.Exp(-3f * dt));
            }

            GapNow = hasSurface ? Vector3.Dot(p - surface, _up) : -1f;
            _tilting = Vector3.Angle(upBefore, _up) / dt;
            Quaternion rotation = Quaternion.LookRotation(_forward, _up);
            (rotation * Quaternion.Inverse(transform.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f)
                angle -= 360f;
            _spin = float.IsFinite(axis.x) && Mathf.Abs(angle) > 1e-3f ? axis * (angle * Mathf.Deg2Rad / dt) : Vector3.zero;
            p = Swept(start, p, rotation);
            transform.SetPositionAndRotation(p, rotation);
            _velocity = (p - start) / dt;
        }

        // The up turns towards the surface's; the forward goes round with it (on the ground into a wall becomes up the wall).
        private void Turn(Vector3 up, float k)
        {
            Vector3 next = Vector3.Slerp(_up, up, k).normalized;
            _forward = Quaternion.FromToRotation(_up, next) * _forward;
            _up = next;
            _forward = Vector3.ProjectOnPlane(_forward, _up).normalized;
            if (_forward.sqrMagnitude < 1e-4f)
                _forward = Vector3.ProjectOnPlane(Vector3.forward, _up).normalized;
        }

        // ---- The legs ----

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _legs == null)
                return;

            // ---- Each leg on its own (the user: reach further, hold on longer, not one set formation): a planted foot
            // stays put until it is strained - left far behind, swept to the edge of its sector, at the end of its
            // reach, or its leg goes through a house - and only then lifts, the most strained first, while few are
            // up and not next to a neighbour in the air; it lands well ahead, where its rest spot is going ----
            int off = 0;
            for (int i = 0; i < _legs.Length; i++)
                if (!_legs[i].Planted)
                    off++;

            bool still = _velocity.sqrMagnitude < 0.09f && Mathf.Abs(_turnRate) < 3f;
            _stillFor = still ? _stillFor + dt : 0f;
            int worst = -1;
            float worstStrain = 1f;
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (leg.Stepping)
                {
                    // In the air: the aim follows where the rest spot is going (the body turned or slowed meanwhile).
                    if (leg.Progress < 0.75f && (Time.frameCount + i) % 3 == 0
                        && Target(leg, Lead(leg, leg.Remaining), out Vector3 at, out Vector3 n))
                        leg.Retarget(at, n, RETARGET_SPEED);
                    continue;
                }
                if (!leg.Planted)
                {
                    // Hanging (no surface was in reach): it grabs one as soon as there is.
                    if (Target(leg, 0f, out Vector3 at, out Vector3 n, (Time.frameCount + i) % 4 == 0))
                    {
                        leg.Step(at, n, _up, Outward(leg, at), Duration(leg.Foot, at));
                        leg.Loose = s_lastLoose;
                    }
                    else
                        leg.Dangle(InTheOpen(leg, Tucked(leg)), _up, dt);
                    continue;
                }
                leg.PlantedFor += dt;
                float strain = Strain(leg, still);
                // Crowding a neighbour (its foot on the neighbour's, its bones against the neighbour's, or its foot swept
                // under the body to the other side) is as urgent as a torn foot: held by the rule of three up at a run, a
                // lagging foot ran into its neighbour and the legs crossed (the user).
                bool urgent = Torn(leg) || leg.Blocked > 0.25f
                              || (leg.PlantedFor >= MIN_STANCE && leg.Crowded(Vector3.Cross(_up, transform.forward).normalized));
                if (urgent)
                    strain += 10f;
                bool neighbourUp = (leg.Ahead != null && leg.Ahead.Stepping) || (leg.Behind != null && leg.Behind.Stepping);
                if (strain >= worstStrain && (urgent || (off < SpiderTuning.MaxOff && !neighbourUp)))
                {
                    worst = i;
                    worstStrain = strain;
                }
            }
            if (worst >= 0)
                Lift(_legs[worst]);

            // Standing about (idling on a house): now and then a foot is shifted a little (the user: idle motions). Not
            // while the player drives it: stopped between keys it looked like a foot feeling about, twitching.
            if (_halted && !Piloted && (_fidget -= dt) <= 0f)
            {
                _fidget = Random.Range(1.2f, 3f);
                SpiderLeg leg = _legs[Random.Range(0, _legs.Length)];
                if (leg.Planted && off < SpiderTuning.MaxOff)
                    Lift(leg);
            }

            for (int i = 0; i < _legs.Length; i++)
                if (_legs[i].Advance(dt, SpiderTuning.StepHeight, SpiderTuning.SideArc, _up))
                    Crumbs(_legs[i]);

            Bob(dt);
            WorkFangs(Time.time);
            for (int i = 0; i < _legs.Length; i++)
                _legs[i].Pose(_look, _up, dt);
        }

        private const float LEAD_SECTOR = 16f;    // deg ahead of its rest bearing a foot may land, the most
        private float _stillFor;                  // s the body has stood still
        private float _fidget;                    // s to the next idle shift of a foot

        // How strained a planted foot is, 1 and over: it should lift.
        private float Strain(SpiderLeg leg, bool still)
        {
            // Just set down: it holds a moment whatever (the user: a foot kept looking for a hold and twitched). Torn
            // off or through a house it still goes at once (LateUpdate adds that).
            if (leg.PlantedFor < MIN_STANCE)
                return 0f;
            Vector3 hip = transform.TransformPoint(leg.HipLocal);
            Vector3 local = transform.InverseTransformPoint(leg.Foot) - leg.HipLocal;
            local.y = 0f;
            float bearing = local.sqrMagnitude > 1e-4f ? Vector3.Angle(local, leg.RestDir) : 0f;
            float behind = Vector3.ProjectOnPlane(transform.TransformPoint(leg.RestLocal + leg.Jitter) - leg.Foot, _up).magnitude;
            // On a hold found far off its bearing (the wide search) it is judged by that search's own bounds, or it
            // lifted the moment it landed, found the same hold again and set it back down.
            float astray = leg.Loose ? LOOSE_SECTOR + 10f : SpiderTuning.Astray;
            float hold = leg.Loose ? SpiderTuning.Hold * 2f : SpiderTuning.Hold;
            float strain = Mathf.Max(behind / hold, bearing / astray, Vector3.Distance(hip, leg.Foot) / (leg.Reach + 0.1f));
            // A wall ahead within its reach (the user: it should set its feet on the house before its body gets there): a
            // front foot not on it yet goes up onto it now.
            if (WallCalls(leg, hip))
            {
                leg.WallTry = Time.time;
                strain = Mathf.Max(strain, 1f);
            }
            // Standing still a while: feet far off their spots are tidied in.
            if (still && _stillFor > 0.6f && !_halted && !leg.Loose && behind > REST_SETTLE * 2f)
                strain = Mathf.Max(strain, 1f);
            return strain;
        }

        private const float MIN_STANCE = 0.3f;   // s a foot stands at least once set down

        // Seconds ahead to aim a foot: it lands SpiderTuning.LandAhead before its rest spot, the swing's time on top.
        private float Lead(SpiderLeg leg, float swing)
        {
            float speed = RestVelocity(leg).magnitude;
            return swing + (speed > 0.3f ? Mathf.Min(SpiderTuning.LandAhead / speed, 1.2f) : 0f);
        }

        private static float Duration(Vector3 from, Vector3 to) => Mathf.Clamp(Vector3.Distance(from, to) / SpiderTuning.FootSpeed, SpiderTuning.StepMin, SpiderTuning.StepMax);

        // Lifts a foot to land well ahead, a little off its rest spot (the user: not always the same spot): along the
        // leg mostly, hardly towards the neighbours; never further ahead round the body than LEAD_SECTOR.
        private void Lift(SpiderLeg leg)
        {
            leg.Jitter = leg.RestDir * Random.Range(-JITTER_ALONG, JITTER_ALONG)
                         + Vector3.Cross(Vector3.up, leg.RestDir) * Random.Range(-JITTER_ACROSS, JITTER_ACROSS);
            float swing = SpiderTuning.StepMax * 0.6f;
            float ahead = Lead(leg, swing);
            Vector3 at = default, normal = default;
            bool found = false;
            for (int tries = 0; tries < 3; tries++, ahead *= 0.5f)
            {
                found = Target(leg, ahead, out at, out normal);
                Vector3 local = transform.InverseTransformPoint(at) - leg.HipLocal;
                local.y = 0f;
                if (!found || local.sqrMagnitude < 1e-4f || Vector3.Angle(local, leg.RestDir) <= LEAD_SECTOR)
                    break;
            }
            if (!found) // nothing round its spot: it feels all round (Target, thorough)
                found = Target(leg, Lead(leg, swing) * 0.5f, out at, out normal, true);
            float duration = Duration(leg.Foot, at);
            if (found)
            {
                if (!leg.Planted || Vector3.Distance(leg.Foot, at) > 0.15f)
                {
                    leg.Step(at, normal, _up, Outward(leg, at), duration);
                    leg.Loose = s_lastLoose;
                }
                else
                {
                    // Its own spot is still the best there is: it stays, and is not asked again for a while.
                    leg.PlantedFor = 0f;
                    leg.Loose = s_lastLoose;
                }
            }
            else if (leg.Planted && !Torn(leg) && leg.Blocked <= 0.25f)
                leg.PlantedFor = 0f; // nothing better: it keeps what it stands on (lifted into the air it hung, looked, stepped back - the twitching)
            else // nothing to stand on: it still swings (no snap), to hang in the air where the spot would be
                leg.Step(InTheOpen(leg, Tucked(leg)), normal, _up, Outward(leg, at), duration, false);
        }

        // Where a foot with nothing to stand on is held: drawn in towards the body and a little down, as a spider curls
        // a leg it does not use (held out at its rest spot it stuck stiffly into the air off a wall).
        private Vector3 Tucked(SpiderLeg leg) => transform.TransformPoint(leg.HipLocal + leg.RestDir * 2f + Vector3.down * 1.6f);

        // A point in the air for a hanging foot, short of any wall between the hip and it (it hung inside the house).
        private Vector3 InTheOpen(SpiderLeg leg, Vector3 at)
        {
            Vector3 hip = transform.TransformPoint(leg.HipLocal);
            Vector3 span = at - hip;
            float length = span.magnitude;
            if (length > 1e-3f && Cast(hip, span / length, length, out RaycastHit hit))
            {
                // A wall right at the hip: the leg is held folded up and out off it instead (it hung under the body).
                if (hit.distance < leg.Reach * MIN_SPAN)
                    return hip + (_up * 1.6f + transform.TransformDirection(leg.RestDir) * 1.2f);
                return hit.point - span / length * 0.4f + hit.normal * 0.2f;
            }
            return at;
        }

        // The swing bows out away from the hip, on the plane it stands on.
        private Vector3 Outward(SpiderLeg leg, Vector3 at)
        {
            Vector3 outward = Vector3.ProjectOnPlane((leg.Foot + at) * 0.5f - transform.TransformPoint(leg.HipLocal), _up);
            return outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.zero;
        }

        // How fast a leg's rest spot moves over the surface (the body walking and turning).
        private Vector3 RestVelocity(SpiderLeg leg)
        {
            Vector3 r = transform.TransformPoint(leg.RestLocal) - transform.position;
            return Vector3.ProjectOnPlane(_velocity + Vector3.Cross(_spin, r), _up);
        }

        // A planted foot past its reach: it goes now, whatever the others do.
        private bool Torn(SpiderLeg leg) => Vector3.Distance(transform.TransformPoint(leg.HipLocal), leg.Foot) > leg.Reach + 0.2f;

        // A planted foot past its reach, or swept far out of its own sector round the body (into a neighbour's).
        private bool Astray(SpiderLeg leg)
        {
            Vector3 hip = transform.TransformPoint(leg.HipLocal);
            if (Vector3.Distance(hip, leg.Foot) > leg.Reach + 0.2f || leg.Blocked > 0.1f) // torn off, or the leg goes through a house
                return true;
            Vector3 local = transform.InverseTransformPoint(leg.Foot) - leg.HipLocal;
            local.y = 0f;
            return local.sqrMagnitude > 1e-4f && Vector3.Angle(local, leg.RestDir) > SpiderTuning.Astray;
        }

        private void PlantAll()
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (Target(leg, 0f, out Vector3 at, out Vector3 normal))
                {
                    leg.Foot = at;
                    leg.Normal = normal;
                    leg.Planted = true;
                }
                else
                {
                    leg.Foot = transform.TransformPoint(leg.RestLocal);
                    leg.Normal = _up;
                }
            }
        }

        /// <summary>
        /// The spot a foot wants to be on <paramref name="ahead"/> s from now: its rest spot (and this step's jitter,
        /// kept within <see cref="SECTOR"/> of the rest bearing from the hip, so the feet keep their order round the
        /// body) on the body as it will be then (walking and turning on). Found along the line from the hip out to it
        /// (catches a wall the leg reaches out to), else straight down from it, else round the edge under it.
        /// </summary>
        private bool Target(SpiderLeg leg, float ahead, out Vector3 at, out Vector3 normal, bool thorough = false)
        {
            s_lastLoose = false;
            s_wallPrefer = _wallDistance < float.MaxValue && leg.RestLocal.z > 1f;
            s_wallPreferNormal = _wallNormal;
            // Where the body will be.
            // Turning on about its up only: a tilt (onto a wall, over a ridge) comes and goes, foreseeing it threw feet
            // under the body.
            float yaw = Vector3.Dot(_spin, _up);
            float turn = Mathf.Clamp(yaw * ahead * Mathf.Rad2Deg, -45f, 45f);
            Quaternion rotation = Quaternion.AngleAxis(turn, _up) * transform.rotation;
            Vector3 position = transform.position + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_velocity, _up) * ahead, STRIDE * 1.5f);

            // The spot in the body's space, kept in its sector.
            Vector3 off = leg.RestLocal + leg.Jitter - leg.HipLocal;
            float y = off.y;
            off.y = 0f;
            float bearing = Vector3.SignedAngle(leg.RestDir, off, Vector3.up);
            if (Mathf.Abs(bearing) > SECTOR)
                off = Quaternion.AngleAxis(Mathf.Clamp(bearing, -SECTOR, SECTOR) - bearing, Vector3.up) * off;
            Vector3 local = leg.HipLocal + off + Vector3.up * y;

            Vector3 hip = position + rotation * leg.HipLocal;
            Vector3 rest = position + rotation * local;
            Vector3 up = rotation * Vector3.up;
            Vector3 legOut = rotation * leg.RestDir;
            leg.SetBodyForward(rotation * Vector3.forward); // its clearance checks go by the body as foreseen
            Vector3 reach = rest - hip;
            float length = reach.magnitude;
            Vector3 dir = reach / length;

            // Every surface in reach round the spot (the user: on a house it stood on 1-2 feet though its legs are 5 m
            // long): rays from the hip in the leg's own upright plane tipped down, level and up in steps (up a wall
            // only onto a broad face, not a lamp post), a little either side; straight down from spots on the bearing
            // nearer and further out (a ridge, an eave); back in under an edge. The nearest to the spot whose leg can
            // reach it without going through the house wins.
            s_found.Clear();
            Vector3 side = Vector3.Cross(dir, up).normalized;
            for (int y0 = 0; y0 < YAWS.Length; y0++)
            {
                Vector3 along = Quaternion.AngleAxis(YAWS[y0], up) * dir;
                for (int t = 0; t < TILTS.Length; t++)
                {
                    float tilt = TILTS[t];
                    Vector3 ray = Vector3.RotateTowards(along, tilt >= 0f ? up : -up, Mathf.Abs(tilt) * Mathf.Deg2Rad, 0f);
                    if (Cast(hip, ray, leg.Reach + 0.6f, out RaycastHit hit)
                        && (tilt <= 0f || Vector3.Dot(hit.normal, up) > 0.5f || Broad(hip, ray, side, hit.distance)))
                        Consider(leg, hip, rotation, rest, hit);
                }
            }
            for (int k = 0; k < SPOTS_OUT.Length; k++)
            {
                Vector3 spot = hip + (rest - hip) * SPOTS_OUT[k] + up * (y * (1f - SPOTS_OUT[k]));
                if (Cast(spot + up * (SpiderTuning.BodyHeight * 1.2f), -up, SpiderTuning.BodyHeight * 4.5f, out RaycastHit down))
                    Consider(leg, hip, rotation, rest, down);
            }
            if (Cast(rest - up * (SpiderTuning.BodyHeight * 0.8f), (position - up * SpiderTuning.BodyHeight - rest).normalized, 3f, out RaycastHit edge))
                Consider(leg, hip, rotation, rest, edge);

            if (Pick(leg, hip, legOut, up, out at, out normal))
                return true;

            // Nothing round its spot (the user: on a small house the feet hung in the air though there was room): it
            // feels all round within reach - rays from the hip fanned wide either side of its bearing and from steeply
            // down to well up (the walls beside and below, both slopes of a roof, an eave, the ground round a small
            // house), and straight down from spots round the hip - and takes the nearest it can stand on, wandering off
            // its bearing if it must. It hangs only when there is truly nothing.
            if (thorough)
            {
                s_found.Clear();
                s_loose = true;
                Vector3 flatOut = Vector3.ProjectOnPlane(legOut, up).normalized;
                for (int a = -WIDE_YAW; a <= WIDE_YAW; a += WIDE_STEP)
                {
                    Vector3 across = Quaternion.AngleAxis(a, up) * flatOut;
                    for (int e = -88; e <= 70; e += 12)
                    {
                        Vector3 ray = Vector3.RotateTowards(across, e >= 0 ? up : -up, Mathf.Abs(e) * Mathf.Deg2Rad, 0f);
                        if (Cast(hip, ray, leg.Reach + 0.3f, out RaycastHit hit))
                            Consider(leg, hip, rotation, rest, hit);
                    }
                    for (float r = 2.2f; r <= leg.Reach; r += 1.1f)
                        if (Cast(hip + across * r + up * 1.5f, -up, leg.Reach + 1.5f, out RaycastHit down))
                            Consider(leg, hip, rotation, rest, down);
                }
                s_loose = false;
                if (Pick(leg, hip, legOut, up, out at, out normal))
                {
                    s_lastLoose = true;
                    return true;
                }
            }
            at = rest;
            normal = up;
            return false;
        }

        private const int WIDE_YAW = 60;    // deg either side of its bearing a leg feels round for a hold
        private const int WIDE_STEP = 10;
        private const float LOOSE_SECTOR = 55f;   // deg off its rest bearing a hold found so may lie
        private const float LOOSE_SPAN = 0.45f;   // share of its reach a hold found so may be off the hip, at least
        private const float RISE = 50f, FRONT_RISE = 70f;   // deg above its hip a foot may stand at most (front legs higher)
        private const float OWN_SIDE = 0.3f;   // m off the body's middle on its own side a foot stands at least
        private static bool s_loose;              // Consider: the wide search's looser bounds
        private static bool s_lastLoose;          // the last Target found its spot only by the wide search
        private static bool s_wallPrefer;         // Consider: a front foot with a wall ahead prefers spots on that wall
        private static Vector3 s_wallPreferNormal;

        // A spot the leg reaches with its plain bend first (a knee swung round a wall comes near its neighbours), then
        // any clear bend; one whose leg keeps off its neighbours' bones first (the user: the legs tangled), then any.
        private static bool Pick(SpiderLeg leg, Vector3 hip, Vector3 legOut, Vector3 up, out Vector3 at, out Vector3 normal)
        {
            s_found.Sort((a, b) => a.Score.CompareTo(b.Score));
            for (int pass = 0; pass < 4; pass++)
            for (int i = 0; i < s_found.Count; i++)
            {
                Found f = s_found[i];
                Vector3 ankle = f.Point + f.Normal * 0.35f;
                if (!(pass % 2 == 0 ? leg.ClearAt(hip, ankle, legOut, up) : leg.CanReach(hip, ankle, legOut, up)))
                    continue;
                if (pass < 2 && Tangles(leg, hip, ankle, legOut, up))
                    continue;
                at = f.Point;
                normal = f.Normal;
                return true;
            }
            at = default;
            normal = default;
            return false;
        }

        private struct Found
        {
            public Vector3 Point, Normal;
            public float Score;
        }

        private static readonly List<Found> s_found = new();
        private static readonly float[] YAWS = { 0f, -10f, 10f };                 // deg off the leg's bearing
        private static readonly float[] TILTS = { 0f, -20f, 25f, -40f, 50f, -60f, 75f, 100f };  // deg up (or down: a roof falling away) off the line to the spot
        private static readonly float[] SPOTS_OUT = { 1f, 1.2f, 0.8f, 0.6f };      // share of the way out to the spot

        private static void Consider(SpiderLeg leg, Vector3 hip, Quaternion body, Vector3 rest, RaycastHit hit)
        {
            if (!Fits(leg, hip, body, hit))
                return;
            float score = (hit.point - rest).sqrMagnitude;
            if (s_wallPrefer && Vector3.Dot(hit.normal, s_wallPreferNormal) > 0.7f)
                score *= 0.15f; // a front foot with a wall ahead: up onto the wall first
            s_found.Add(new Found { Point = hit.point, Normal = hit.normal, Score = score });
        }

        // The leg from hip to a foot at foot (its plain bend) would come near a neighbour's bones on its side - or the
        // foot onto a neighbour's foot (the user: feet ran together and the legs crossed).
        private static bool Tangles(SpiderLeg leg, Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up)
        {
            Vector3 end = leg.PlainKnee(hip, ankle, legOut, up, out Vector3 knee);
            return leg.NearNeighbours(hip, knee, end) || leg.NearNeighbourFeet(ankle);
        }

        // The face a ray hit spans a metre and more across it: the rays either side hit it about as far off.
        private static bool Broad(Vector3 from, Vector3 dir, Vector3 side, float distance)
        {
            for (int s = -1; s <= 1; s += 2)
                if (!Cast(from + side * (s * 0.6f), dir, distance + 1.5f, out RaycastHit hit) || Mathf.Abs(hit.distance - distance) > 0.8f)
                    return false;
            return true;
        }

        // A spot a foot can stand on: in the leg's reach, not tucked in at the hip (the leg would fold up), and on the
        // leg's own bearing from the hip, give or take (not under the body or in a neighbour's way: the legs crossed).
        private static bool Fits(SpiderLeg leg, Vector3 hip, Quaternion body, RaycastHit hit)
        {
            float span = (hit.point - hip).magnitude;
            if (span > leg.Reach + 0.3f || span < leg.Reach * (s_loose ? LOOSE_SPAN : MIN_SPAN))
                return false;
            Vector3 local = Quaternion.Inverse(body) * (hit.point - hip);
            // Not steeply above its hip: from a foot nearly over the hip the knee folds over the body to the other side
            // (the user: the legs crossed). A front leg may reach higher, up a wall ahead.
            float rise = Mathf.Asin(Mathf.Clamp(local.y / Mathf.Max(span, 1e-3f), -1f, 1f)) * Mathf.Rad2Deg;
            // On its own side of the body (the wide search let a front foot land across the middle, ahead).
            if ((leg.HipLocal.x + local.x) * Mathf.Sign(leg.HipLocal.x) < OWN_SIDE)
                return false;
            if (rise > (leg.RestLocal.z > 1f ? FRONT_RISE : RISE))
                return false;
            local.y = 0f;
            return local.sqrMagnitude < 0.25f || Vector3.Angle(local, leg.RestDir) <= (s_loose ? LOOSE_SECTOR : SECTOR + HIT_SECTOR);
        }

        // ---- Crumbs (the user): a foot set down on a house knocks a few tiny bits of it loose - its own colour there -
        // and a little lighter dust; they trickle down to the ground (VoxelDebris crumbs: cheap, they lie a while and
        // go). The house itself is not cut ----

        private const float CRUMB_CHANCE = 0.7f;   // of a footfall on a house
        private static readonly Color32 DUST = new(200, 195, 185, 255);

        private static void Crumbs(SpiderLeg leg)
        {
            if (Random.value > CRUMB_CHANCE)
                return;
            VoxelWorld world = VoxelWorld.Instance;
            VoxelDebris debris = world != null ? world.Debris : null;
            if (debris == null || !Physics.Raycast(leg.Foot + leg.Normal * 0.25f, -leg.Normal, out RaycastHit hit, 0.6f, ~0,
                    QueryTriggerInteraction.Ignore))
                return;
            VoxelBody house = hit.collider.GetComponentInParent<VoxelBody>();
            if (house == null || house.IsTerrain || !house.TryGetColor(hit.point - hit.normal * 0.05f, out Color32 colour))
                return; // the ground, a lamp post: none
            Vector3 at = hit.point + hit.normal * 0.06f;
            int bits = Random.Range(3, 8);
            for (int i = 0; i < bits; i++)
            {
                Vector3 velocity = hit.normal * Random.Range(0.3f, 1.1f) + Random.insideUnitSphere * 0.7f + Vector3.down * 0.4f;
                debris.Spawn(at + Random.insideUnitSphere * 0.1f, velocity, colour, Random.Range(0.06f, 0.12f));
            }
            Color32 dust = Color32.Lerp(colour, DUST, 0.55f);
            for (int i = 0; i < 3; i++)
                debris.Spawn(at + Random.insideUnitSphere * 0.1f, hit.normal * 0.4f + Random.insideUnitSphere * 0.4f, dust, 0.045f);
        }

        // ---- The body's sway (the user: it should rock up and down a little as it walks) ----
        private const float BOB = 0.11f;        // m it rises mid-step, the stepping legs' push
        private const float BOB_ROLL = 3.5f;    // deg it leans away from the side whose legs are up
        private const float BOB_PITCH = 2.5f;   // deg it noses down while the front legs are up
        private const float BOB_EASE = 10f;     // 1/s
        private float _bob, _roll, _pitch, _sway;

        // Rises a little while a group of legs is in the air (the rest push it up), dips as they land; leans off the
        // side lifting more legs and noses down with the front ones; breathing a little on top.
        private void Bob(float dt)
        {
            float lift = 0f, roll = 0f, pitch = 0f;
            int up = 0;
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (!leg.Stepping)
                    continue;
                float s = Mathf.Sin(leg.Progress * Mathf.PI);
                lift += s;
                roll += Mathf.Sign(leg.HipLocal.x) * s;
                pitch += leg.HipLocal.z > 0.5f ? s : 0f;
                up++;
            }
            if (up > 0)
            {
                lift /= up;
                roll /= up;
            }
            float k = 1f - Mathf.Exp(-BOB_EASE * dt);
            _bob = Mathf.Lerp(_bob, lift * BOB - BOB * 0.35f, k); // and sinks a little between steps
            _roll = Mathf.Lerp(_roll, roll * BOB_ROLL, k);
            _pitch = Mathf.Lerp(_pitch, Mathf.Min(pitch, 1f) * BOB_PITCH, k);
            float breath = Mathf.Sin(Time.time * 2.3f) * 0.03f;
            // Standing idle it shifts its weight slowly from side to side and back to front.
            _sway = Mathf.MoveTowards(_sway, _halted ? 1f : 0f, dt * 0.8f);
            float t = Time.time;
            float swayRoll = Mathf.Sin(t * 0.9f) * 3f * _sway, swayPitch = Mathf.Sin(t * 0.55f + 1f) * 2f * _sway;
            float swayDip = (Mathf.Sin(t * 0.7f) * 0.5f - 0.5f) * 0.12f * _sway;
            _look.localPosition = new Vector3(0f, _bob + breath + swayDip, 0f);
            _look.localRotation = Quaternion.Euler(_pitch + swayPitch, 0f, _roll + swayRoll);
        }




        // ---- Across a narrow gap (the user: between two houses its legs reach across - it can walk the roofs) ----

        private const float BRIDGE_FROM = 2.5f, BRIDGE_REACH = 5f;   // m ahead of the body a roof across a gap is looked for
        private const float BRIDGE_HOLD = 0.4f;   // s the body holds level over the gap after it last saw the far roof
        private float _bridge;

        // A flat top (a roof) 2.5-5 m ahead at about its own height, upright as it is: it can go over to it level.
        private bool Bridge(Vector3 p, out Vector3 across)
        {
            across = default;
            if (_up.y < 0.5f)
                return false;
            for (float d = BRIDGE_FROM; d <= BRIDGE_REACH; d += 0.5f)
            {
                Vector3 at = p + _forward * (d * Heading);
                if (Cast(at + _up, -_up, Height + 2.5f, out RaycastHit hit) && Vector3.Dot(hit.normal, _up) > 0.6f)
                {
                    across = hit.point;
                    return true;
                }
            }
            return false;
        }

        // ---- Low things in the way: stepped over, not climbed ----

        private const float LOW_TOP = 1f;        // m over its body's height above its middle: a wall that ends below that is low
        private const float STEP_UP_HOLD = 0.5f; // s the body keeps over a low thing's top after it last saw it
        private const float STEP_UP_RATE = 2.5f; // m/s the body rises or sinks over a low thing at most
        private float _lift;                     // m it is held up over a low thing now, eased
        private Vector3 _stepUp;
        private float _stepUpFor;

        // The face it is heading into ends low (a chimney, a parapet, a car): nothing there a little over its body's
        // height above its middle. Its top, straight down just past the face. Upright only.
        private bool Low(Vector3 p, RaycastHit wall, out Vector3 top)
        {
            top = default;
            if (_up.y < 0.6f)
                return false;
            float over = Height + LOW_TOP;
            Vector3 dir = _forward * Heading;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f)
                return false;
            dir.Normalize();
            if (Cast(p + Vector3.up * over, dir, wall.distance + 1.5f, out _))
                return false; // the face goes on up: a house's wall, climbed
            if (!Cast(wall.point + dir * 0.4f + Vector3.up * (over + 0.5f), Vector3.down, over + 3f, out RaycastHit hit))
                return false;
            top = hit.point;
            return true;
        }

        // ---- The body does not go into houses (the user: it walked into the buildings and was pushed back out) ----

        private const float BODY_RADIUS = 0.6f;  // m, the body's capsule round its cephalothorax and its abdomen
        private const float SWEEP_SKIN = 0.05f;
        private static readonly RaycastHit[] s_sweep = new RaycastHit[16];

        // The frame's move from start to wanted, swept as the body's capsule (cephalothorax to abdomen): what it meets
        // stops it there and it slides along the face (a wall ahead it then turns up onto, as before). Loose debris and
        // anything already overlapped at the start are passed through.
        private Vector3 Swept(Vector3 start, Vector3 wanted, Quaternion rotation)
        {
            Vector3 move = wanted - start;
            for (int pass = 0; pass < 2 && move.sqrMagnitude > 1e-8f; pass++)
            {
                float length = move.magnitude;
                Vector3 dir = move / length;
                Vector3 head = start + rotation * new Vector3(0f, 0f, THORAX_AT.z);
                Vector3 tail = start + rotation * new Vector3(0f, ABDOMEN_AT.y, ABDOMEN_AT.z);
                int count = Physics.CapsuleCastNonAlloc(head, tail, BODY_RADIUS, dir, s_sweep, length + SWEEP_SKIN, ~0, QueryTriggerInteraction.Ignore);
                float nearest = float.MaxValue;
                Vector3 normal = Vector3.zero;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = s_sweep[i];
                    if (hit.distance <= 0f || hit.distance >= nearest)
                        continue; // overlapped at the start: let it go (pushing out of it jerked)
                    Rigidbody body = hit.rigidbody;
                    if (body != null && !body.isKinematic)
                        continue;
                    nearest = hit.distance;
                    normal = hit.normal;
                }
                if (nearest == float.MaxValue)
                    return start + move;
                float free = Mathf.Max(0f, nearest - SWEEP_SKIN);
                start += dir * free;
                // What is left slides along the face it met.
                move = Vector3.ProjectOnPlane(dir * (length - free), normal);
            }
            return start;
        }

        // ---- A wall beside it ----

        private const float SIDE_PROBE = 2.8f;   // m to either side it looks for a wall
        private const float SIDE_ROOM = 2.2f;    // m it keeps its middle off a wall beside it
        private const float SIDE_LEAN = 1.2f;    // how much a wall beside it rolls its body, against the rays' 1
        private Vector3 _sidePush;
        private float _sideFor;

        private void SideWalls(Vector3 p, ref Vector3 normals)
        {
            _sideFor = 0f;
            _sidePush = Vector3.zero;
            if (_up.y < 0.6f)
                return; // up a wall: what is beside it is the ground or a corner, not a wall to keep off
            Vector3 right = Vector3.Cross(_up, _forward).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                if (!Cast(p, right * s, SIDE_PROBE, out RaycastHit hit) || Mathf.Abs(hit.normal.y) > 0.5f)
                    continue; // nothing, or not a house's wall (the ground beside a spider up a wall pushed it off: a jerk)
                float w = 1f - hit.distance / SIDE_PROBE;
                normals += hit.normal * (w * SIDE_LEAN);
                if (hit.distance < SIDE_ROOM)
                {
                    _sidePush += Vector3.ProjectOnPlane(hit.normal, _up).normalized * (SIDE_ROOM - hit.distance);
                    _sideFor = 1f;
                }
            }
        }
        // ---- A wall ahead (Update finds it, the legs use it) ----

        private const float STAND_OFF = 1.1f;     // its body's height, times this: as near as its body comes to a wall in front
        private const float STAND_OFF_RATE = 3f;  // 1/s it is eased back off a wall in front
        private const float HEADROOM = 1.4f;      // m over its middle it also looks ahead for an overhang (a porch roof)
        private const float CEILING_AHEAD = 1.2f, CEILING_CLEAR = 1.8f;   // m: a ceiling this near over a spot this far ahead is too low to go under
        private Vector3 _wallNormal, _wallPoint;
        private float _wallDistance = float.MaxValue;

        // How far ahead it looks for a wall: further the faster it goes (it turns up onto it in time).
        private float Probe => PROBE_AHEAD + Mathf.Min(SpeedNow * 0.45f, 3.5f);

        // A front leg, a wall ahead within its reach and the foot not on that wall yet: it should go up onto it now.
        private bool WallCalls(SpiderLeg leg, Vector3 hip) =>
            _wallDistance < float.MaxValue && leg.RestLocal.z > 1f && Vector3.Dot(leg.Normal, _wallNormal) < 0.6f
            && Vector3.Distance(hip, _wallPoint) < leg.Reach * 0.9f && Time.time - leg.WallTry > 1f;
        // ---- Piloted (the user tunes the walk by driving it himself: SpiderPilot) - the same body, legs, climbing and
        // tilt; only where it goes comes from the keys instead of its agent ----

        /// <summary>The player drives it (SpiderPilot); its agent still runs but the body does not read it.</summary>
        public bool Piloted { get; private set; }

        /// <summary>Where the player pushes it: flat, in the world, length up to 1 (0 — it stands).</summary>
        public Vector3 PilotMove { get; set; }

        /// <summary>Shift: at a run (full Speed); else it walks (WalkPace).</summary>
        public bool PilotRun { get; set; }

        /// <summary>Ctrl: the body held low.</summary>
        public bool PilotCrouch { get; set; }

        /// <summary>S: it backs up — goes the way of <see cref="PilotMove"/> facing the other way, without turning round (the user: no reverse).</summary>
        public bool PilotReverse { get; set; }

        private float _crouch;   // 0..1, eased

        public void SetPiloted(bool on)
        {
            Piloted = on;
            PilotMove = Vector3.zero;
            PilotRun = false;
            PilotCrouch = false;
            PilotReverse = false;
        }

        // Share of Speed the keys give: walking or running, as far as the stick is pushed.
        private float PilotPace => Piloted ? (PilotRun ? 1f : SpiderTuning.WalkPace) * Mathf.Clamp01(PilotMove.magnitude) * (PilotReverse ? SpiderTuning.ReversePace : 1f) : 1f;

        // Forward, or backwards when backing (the body faces the other way).
        private float Heading => Piloted && PilotReverse ? -1f : 1f;

        // Its height over the surface: lower crouching.
        private float Height
        {
            get
            {
                _crouch = Mathf.MoveTowards(_crouch, Piloted && PilotCrouch ? 1f : 0f, Time.deltaTime * 2f);
                return SpiderTuning.BodyHeight * Mathf.Lerp(1f, CROUCH, _crouch);
            }
        }

        private const float CROUCH = 0.6f;   // share of its height crouching
        private const float HEIGHT_SPEED = 4f;   // m/s the body moves up or down to its height at most

        // The keys' way on the plane it stands on. On the ground, a roof, a slope: the push taken straight down onto that
        // plane, so it keeps its heading as seen from above however the body tilts (the user: on a house it turned by
        // itself while one key was held - the stepped voxel roofs, chimneys and walls near by keep swinging its up, and
        // the turn from world up to it swung the way). Up a wall, where that leaves nothing: the push turned from world
        // up to the wall's normal, so pushing towards the wall goes up it and away goes down. Blended between the two.
        private Vector3 PilotWay()
        {
            Vector3 flat = Vector3.ProjectOnPlane(PilotMove, _up);
            Vector3 turned = Vector3.ProjectOnPlane(Quaternion.FromToRotation(Vector3.up, _up) * PilotMove, _up);
            float level = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.55f, _up.y));
            Vector3 way = Vector3.Lerp(turned.normalized, flat.normalized, level);
            return way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.zero;
        }

        // ---- What the readout shows (SpiderPilot) ----

        public float SpeedNow => Vector3.ProjectOnPlane(_velocity, _up).magnitude;

        public float TiltNow => Vector3.Angle(_up, Vector3.up);

        public float GapNow { get; private set; }

        public void CountLegs(out int planted, out int stepping, out int hanging)
        {
            planted = stepping = hanging = 0;
            if (_legs == null)
                return;
            foreach (SpiderLeg leg in _legs)
                if (leg.Planted)
                    planted++;
                else if (leg.Stepping)
                    stepping++;
                else
                    hanging++;
        }

        public float TurnRateNow => _turnRate;

        public bool OnWall => _up.y < 0.6f;
        // ---- What it does is its AI Kit graph's (Graph): wander over the map, and on a house (the user) now and then
        // stop up there and stand a while (shifting its weight, moving a foot, its fangs working), then turn round or crawl
        // over to another side, at most twice a house. The body only walks to the goal its agent sets, or stands ----

        private const float ON_HOUSE = 2.5f;      // m over the ground it started on: it is up on a house
        private float _groundY;

        /// <summary>Up on a house: higher than the ground it started on by <see cref="ON_HOUSE"/>, standing upright.</summary>
        public bool OnHouse => transform.position.y > _groundY + ON_HOUSE && _up.y > 0.6f;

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
            if (_upValue.Value != _up)
                _upValue.Value = _up;
            if (Piloted)
            {
                // Driven by the player (SpiderPilot): its agent's goal is not read; no push on the keys — it stands.
                bool still = PilotMove.sqrMagnitude < 0.01f;
                if (still && !_halted)
                    _fidget = 0.8f;
                _halted = still;
                return;
            }
            if (_goalValue != null)
                _goal = _goalValue.Value;
            bool halted = _haltedValue != null && _haltedValue.Value;
            if (halted && !_halted)
                _fidget = 0.8f;                   // it has just stopped: the first foot shifts soon
            _halted = halted;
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

        private static Vector3 Clamp(Vector3 p) =>
            new(Mathf.Clamp(p.x, MapMin.x, MapMax.x), p.y, Mathf.Clamp(p.z, MapMin.y, MapMax.y));

        // The direction it wants on the plane it stands on. On a wall with the goal beyond it: straight up and over.
        private Vector3 Desired(Vector3 p, out bool stop)
        {
            Vector3 to = _goal - p;
            stop = false;
            if (_halted)
            {
                stop = true; // standing idle: no walking, no turning
                return Vector3.zero;
            }
            Vector3 along = Vector3.ProjectOnPlane(to, _up);
            if (_up.y < 0.6f && Vector3.Dot(Flat(to), Flat(_up)) < 0f)
                along = Vector3.ProjectOnPlane(Vector3.up, _up).normalized * 3f + along.normalized;
            // Off the map (it climbed out over an edge house): back in.
            if (Piloted)
                return PilotReverse ? -PilotWay() : PilotWay(); // backing: it faces away from the way it goes
            if (p.x < MapMin.x || p.x > MapMax.x || p.z < MapMin.y || p.z > MapMax.y)
                along = Vector3.ProjectOnPlane(Clamp(p) - p, _up) + along.normalized * 0.1f;
            return along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.zero;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        // ---- Rays: the voxel world's colliders; tanks, debris and anything loose are passed through ----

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
