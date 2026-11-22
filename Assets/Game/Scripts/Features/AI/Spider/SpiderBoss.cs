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
    /// legs walk in two groups (<see cref="SpiderLeg"/>): four planted while the other four swing.</para>
    /// P in the sandbox (EnemyTankSpawner).
    /// </summary>
    public sealed class SpiderBoss : MonoBehaviour
    {
        private const float BODY_HEIGHT = 1.45f;    // m, body centre above the surface it walks on (long legs, high knees)
        private const float SPEED = 3.4f;           // m/s
        private const float TURN_SPEED = 110f;      // deg/s
        private const float UP_RATE = 5f;           // how fast the body's up follows the surface, 1/s
        private const float HEIGHT_RATE = 8f;       // how fast it keeps its height over the surface, 1/s
        private const float PROBE_AHEAD = 2.2f;     // m, the ray that finds a wall in front
        private const float PROBE_FORWARD = 1.5f;   // m, how far ahead the down-ahead and wrap rays start
        private const float STEP_TIME = 0.24f;      // s a foot is in the air
        private const float STEP_DISTANCE = 1.3f;   // m a planted foot may lag behind its ideal spot before it steps (long legs: long strides)
        private const float STEP_HEIGHT = 0.8f;     // m, the arc
        private const float SIDE_ARC = 0.55f;       // m the swing bows out to the side (the user: an arc, not only up)
        private const float JITTER = 0.4f;          // m a foot lands off its rest spot, at most (the user: not always the same spot)
        private const float REST_SETTLE = 0.25f;    // m, standing still it tidies its feet past this
        private const float GRAVITY = 18f;

        private const float ARRIVE = 3f;            // m, a wander point is reached
        private const float CHASE_STOP = 7f;        // m off the player it stops and stares
        private const float CHASE_TIME = 18f;       // s it follows the player before wandering again
        private const float CHASE_SHARE = 0f;      // the user: no chasing for now - it roams the map, over the houses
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

        private readonly PlayerTank _player = new();
        private readonly List<Material> _materials = new();
        private SpiderLeg[] _legs;
        private Transform _look;    // the cubes of the body (bobs a little inside the root)

        private Vector3 _up = Vector3.up;
        private Vector3 _forward = Vector3.forward;
        private Vector3 _velocity;
        private Vector3 _fall;
        private int _lastGroup = 1;
        private float _restTimer;

        private Vector3 _goal;
        private bool _chasing;
        private float _goalTime;
        private float _bestDistance;
        private float _bestTime;

        /// <summary>Where the spider is going now (debug).</summary>
        public Vector3 Goal => _goal;

        /// <summary>The body's up: world up on the ground, the wall's normal on a wall.</summary>
        public Vector3 Up => _up;

        /// <summary>A spider standing on the surface at <paramref name="at"/>, facing along <paramref name="facing"/>.</summary>
        public static SpiderBoss Spawn(Vector3 at, Vector3 facing)
        {
            facing.y = 0f;
            var go = new GameObject("[SpiderBoss]");
            go.transform.SetPositionAndRotation(at + Vector3.up * BODY_HEIGHT,
                Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward));
            return go.AddComponent<SpiderBoss>();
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
            Build();
            PickGoal();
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
            float h = BODY_HEIGHT;
            // Eight legs from the cephalothorax's sides, long (the user: much longer): the first and the last pairs the
            // longest, as a widow's. Two groups of four step in turn: L1, R2, L3, R4, then the others.
            _legs = new[]
            {
                Leg(legs, -1, 0.85f, new Vector3(-2.6f, -h, 3.8f), 0, skin, claws, 2.7f, 3.1f),
                Leg(legs, 1, 0.85f, new Vector3(2.6f, -h, 3.8f), 1, skin, claws, 2.7f, 3.1f),
                Leg(legs, -1, 0.6f, new Vector3(-3.7f, -h, 1.5f), 1, skin, claws, 2.3f, 2.6f),
                Leg(legs, 1, 0.6f, new Vector3(3.7f, -h, 1.5f), 0, skin, claws, 2.3f, 2.6f),
                Leg(legs, -1, 0.3f, new Vector3(-3.6f, -h, -0.9f), 0, skin, claws, 2.2f, 2.5f),
                Leg(legs, 1, 0.3f, new Vector3(3.6f, -h, -0.9f), 1, skin, claws, 2.2f, 2.5f),
                Leg(legs, -1, 0.05f, new Vector3(-2.7f, -h, -3.4f), 1, skin, claws, 2.6f, 3.0f),
                Leg(legs, 1, 0.05f, new Vector3(2.7f, -h, -3.4f), 0, skin, claws, 2.6f, 3.0f),
            };
        }

        // A leg from the cephalothorax's flank at z.
        private static SpiderLeg Leg(Transform parent, int side, float z, Vector3 rest, int group, Material skin, Material claws,
            float femur, float tibia) =>
            new(parent, new Vector3(side * (THORAX_R.x - 0.05f), THORAX_AT.y, z), rest, group, skin, claws, femur, tibia, 0.5f);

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
            Steer(dt);
            Vector3 p = transform.position;

            // Turn the forward towards where it wants to go, on the plane it stands on.
            Vector3 want = Desired(p, out bool stop);
            if (want.sqrMagnitude > 1e-4f)
                _forward = Vector3.RotateTowards(_forward, want, TURN_SPEED * Mathf.Deg2Rad * dt, 0f);
            _forward = Vector3.ProjectOnPlane(_forward, _up).normalized;

            // ---- The surface: what is under it, in front of it, and round an edge ahead ----
            Vector3 normals = Vector3.zero;
            bool hasSurface = false;
            Vector3 surface = default;
            float ahead = float.MaxValue;

            if (Cast(p + _up * 0.5f, -_up, BODY_HEIGHT * 2.5f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }

            // A wall in front: the closer, the more the body turns up onto it (an inner corner).
            if (Cast(p, _forward, PROBE_AHEAD, out hit))
            {
                ahead = hit.distance;
                float w = 1f - hit.distance / PROBE_AHEAD;
                normals += hit.normal * (w * 3f);
            }

            if (ahead > PROBE_FORWARD)
            {
                Vector3 front = p + _forward * PROBE_FORWARD;
                if (Cast(front + _up * 0.5f, -_up, BODY_HEIGHT * 2.5f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                // Nothing under the front: an outer edge (the top of a wall, a roof's eave). Under the edge and back:
                // the face round the corner.
                else if (Cast(front - _up * (BODY_HEIGHT + 0.6f), -_forward, PROBE_FORWARD * 2f, out hit))
                {
                    normals += hit.normal * 1.5f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
            }

            // The planted feet: the body leans by their mean normal too.
            int planted = 0;
            Vector3 feet = Vector3.zero;
            for (int i = 0; i < _legs.Length; i++)
            {
                if (!_legs[i].Planted)
                    continue;
                feet += _legs[i].Normal;
                planted++;
            }
            if (planted > 0)
                normals += feet / planted * 1.2f;

            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                _fall = Vector3.zero;
                Turn(normals.normalized, 1f - Mathf.Exp(-UP_RATE * dt));
                // Along the forward, unless jammed against a wall it is still turning up onto.
                if (!stop && ahead > BODY_HEIGHT * 0.55f)
                    p += _forward * (SPEED * dt);
                // Keep the height over the surface.
                Vector3 target = surface + _up * BODY_HEIGHT;
                p = Vector3.Lerp(p, target, 1f - Mathf.Exp(-HEIGHT_RATE * dt));
            }
            else if (planted >= 3)
            {
                // Clinging on by the feet alone (an odd corner): hold still, the feet will find a way.
                if (normals.sqrMagnitude > 1e-4f)
                    Turn(normals.normalized, 1f - Mathf.Exp(-UP_RATE * dt));
            }
            else
            {
                // Lost the surface: it falls, turning upright.
                _fall += Vector3.down * (GRAVITY * dt);
                p += _fall * dt;
                Turn(Vector3.up, 1f - Mathf.Exp(-3f * dt));
            }

            transform.SetPositionAndRotation(p, Quaternion.LookRotation(_forward, _up));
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

            bool stepping = false;
            for (int i = 0; i < _legs.Length; i++)
            {
                _legs[i].Advance(dt, STEP_TIME, STEP_HEIGHT, SIDE_ARC, _up);
                stepping |= _legs[i].Stepping;
            }

            // A foot left far behind (the body fell, or turned sharply round a corner): it steps at once.
            Vector3 lead = _velocity * (STEP_TIME * 1.2f);
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (!leg.Planted)
                {
                    if (!leg.Stepping)
                        Reseat(leg, lead);
                    continue;
                }
                if (Vector3.Distance(transform.TransformPoint(leg.HipLocal), leg.Foot) > leg.Reach + 0.3f)
                    Reseat(leg, lead);
            }

            if (!stepping)
            {
                // The group whose feet lag the most steps, the two groups taking turns.
                float e0 = GroupError(0, lead), e1 = GroupError(1, lead);
                bool moving = _velocity.sqrMagnitude > 0.25f;
                float threshold = moving ? STEP_DISTANCE : REST_SETTLE;
                if (!moving)
                    _restTimer += dt;
                else
                    _restTimer = 0f;
                if (Mathf.Max(e0, e1) > threshold && (moving || _restTimer > 0.4f))
                {
                    int group = 1 - _lastGroup;
                    if ((group == 0 ? e0 : e1) < 0.1f)
                        group = _lastGroup;
                    for (int i = 0; i < _legs.Length; i++)
                        if (_legs[i].Group == group)
                            Reseat(_legs[i], lead);
                    _lastGroup = group;
                }
            }

            Bob(dt);
            WorkFangs(Time.time);
            for (int i = 0; i < _legs.Length; i++)
                _legs[i].Pose(transform, _up);
        }

        // ---- The body's sway (the user: it should rock up and down a little as it walks) ----
        private const float BOB = 0.11f;        // m it rises mid-step, the stepping legs' push
        private const float BOB_ROLL = 3.5f;    // deg it leans away from the side whose legs are up
        private const float BOB_PITCH = 2.5f;   // deg it noses down while the front legs are up
        private const float BOB_EASE = 10f;     // 1/s
        private float _bob, _roll, _pitch;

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
            _look.localPosition = new Vector3(0f, _bob + breath, 0f);
            _look.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
        }

        private float GroupError(int group, Vector3 lead)
        {
            float worst = 0f;
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (leg.Group != group)
                    continue;
                if (!leg.Planted || !Ideal(leg, lead, out Vector3 at, out _))
                {
                    worst = Mathf.Max(worst, STEP_DISTANCE * 2f);
                    continue;
                }
                worst = Mathf.Max(worst, Vector3.Distance(leg.Foot, at));
            }
            return worst;
        }

        // Starts a step to the leg's ideal spot (or lets it hang when there is no surface in reach).
        private void Reseat(SpiderLeg leg, Vector3 lead)
        {
            // A spot a little off the rest spot each step (the user: not always the same one).
            Vector2 j = Random.insideUnitCircle * JITTER;
            leg.Jitter = new Vector3(j.x, 0f, j.y);
            if (Ideal(leg, lead, out Vector3 at, out Vector3 normal))
            {
                if (Vector3.Distance(leg.Foot, at) > 0.12f || !leg.Planted)
                {
                    // The swing bows out away from the body, on the plane it stands on.
                    Vector3 outward = Vector3.ProjectOnPlane(at - transform.position, _up);
                    leg.Step(at, normal, _up, outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.zero);
                }
            }
            else
                leg.Dangle(transform.TransformPoint(leg.RestLocal) + lead, _up);
        }

        private void PlantAll()
        {
            for (int i = 0; i < _legs.Length; i++)
            {
                SpiderLeg leg = _legs[i];
                if (Ideal(leg, Vector3.zero, out Vector3 at, out Vector3 normal))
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
        /// The spot a foot wants to be on: along the line from the hip out to its rest spot (catches a wall the leg
        /// reaches out to), else straight down from the rest spot, else round the edge under it (back towards the body).
        /// </summary>
        private bool Ideal(SpiderLeg leg, Vector3 lead, out Vector3 at, out Vector3 normal)
        {
            Vector3 hip = transform.TransformPoint(leg.HipLocal) + lead;
            Vector3 rest = transform.TransformPoint(leg.RestLocal + leg.Jitter) + lead;
            Vector3 reach = rest - hip;
            float length = reach.magnitude;
            Vector3 dir = reach / length;
            RaycastHit hit;
            if (Cast(hip, dir, length * 1.35f, out hit)
                || Cast(rest + _up * (BODY_HEIGHT * 0.8f), -_up, BODY_HEIGHT * 1.8f, out hit)
                || Cast(rest - _up * (BODY_HEIGHT * 0.8f), (transform.position - _up * BODY_HEIGHT - rest).normalized, 3f, out hit))
            {
                if ((hit.point - transform.TransformPoint(leg.HipLocal)).magnitude <= leg.Reach + 0.3f)
                {
                    at = hit.point;
                    normal = hit.normal;
                    return true;
                }
            }
            at = rest;
            normal = _up;
            return false;
        }

        // ---- Where to go ----

        private void Steer(float dt)
        {
            _goalTime += dt;
            _player.Refresh();
            Transform player = _player.Transform;
            if (_chasing)
            {
                if (player == null || _goalTime > CHASE_TIME)
                    PickGoal();
                else
                    _goal = Clamp(player.position);
            }

            Vector3 p = transform.position;
            float distance = Flat(_goal - p).magnitude;
            if (!_chasing && distance < ARRIVE && _up.y > 0.6f)
            {
                PickGoal();
                return;
            }
            // No headway for a while (a dead end, a corner it cannot get round): somewhere else.
            if (distance < _bestDistance - 1f)
            {
                _bestDistance = distance;
                _bestTime = 0f;
            }
            else if ((_bestTime += dt) > STUCK_TIME && !(_chasing && distance < CHASE_STOP + 1f))
                PickGoal();
        }

        private void PickGoal()
        {
            _goalTime = 0f;
            _bestTime = 0f;
            _player.Refresh();
            Transform player = _player.Transform;
            _chasing = player != null && Random.value < CHASE_SHARE;
            _goal = _chasing
                ? Clamp(player.position)
                : new Vector3(Random.Range(MapMin.x, MapMax.x), 0f, Random.Range(MapMin.y, MapMax.y));
            _bestDistance = Flat(_goal - transform.position).magnitude;
        }

        private static Vector3 Clamp(Vector3 p) =>
            new(Mathf.Clamp(p.x, MapMin.x, MapMax.x), p.y, Mathf.Clamp(p.z, MapMin.y, MapMax.y));

        // The direction it wants on the plane it stands on. On a wall with the goal beyond it: straight up and over.
        private Vector3 Desired(Vector3 p, out bool stop)
        {
            Vector3 to = _goal - p;
            stop = _chasing && Flat(to).magnitude < CHASE_STOP && _up.y > 0.6f;
            Vector3 along = Vector3.ProjectOnPlane(to, _up);
            if (_up.y < 0.6f && Vector3.Dot(Flat(to), Flat(_up)) < 0f)
                along = Vector3.ProjectOnPlane(Vector3.up, _up).normalized * 3f + along.normalized;
            // Off the map (it climbed out over an edge house): back in.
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
