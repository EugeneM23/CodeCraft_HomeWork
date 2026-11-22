using System.Collections.Generic;
using Game.Horde;
using Game.Voxels;
using Ticking;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Life in the cockroach houses (the user): a few roaches crawl about the outside of each house that holds them
    /// (HouseZombies.RoachHouses) - anywhere over its four walls and round the corners, at random, belly to the wall as the
    /// spider climbs; they stop, turn about, crawl on, and now and then go in at a window and come out at another. A
    /// searchlight or headlight beam on one makes it bolt across the wall until it is out of the light. Only a look: the
    /// real ones pour out when the house is broken open. Drawn with the roach's mesh (its run pose), a lit copy of its palette.
    /// </summary>
    public sealed class SandboxHouseRoaches : MonoBehaviour, IUpdateListener
    {
        private const int PER_HOUSE_MIN = 2;
        private const int PER_HOUSE_MAX = 4;
        private const float SCALE = 0.5f;          // a bit smaller than the swarm's
        private const float SIZE_RANGE = 0.32f;    // ± share each is bigger or smaller (the user: more difference; the swarm's _HordeSizeRange too)
        private static readonly RaycastHit[] WallHits = new RaycastHit[128]; // Measure's rays at a house's walls
        // How they go (the user: chaotic, wilful - a sharp dash, a dead stop, a think, off somewhere else): short dashes
        // that bend as they go, sometimes swerve to a new spot or freeze for a blink on the way; between them a pause
        // with the head jerking about, and a quick turn to the new way before it is off.
        private const float SPEED_MIN = 1.1f;      // m/s of a dash
        private const float SPEED_MAX = 2.2f;
        private const float PANIC = 2.2f;          // times the speed when frightened: a bolt
        private const float ACCEL = 14f;           // m/s² up to speed: off at once
        private const float STOP_MIN = 0.25f;      // s it stands and thinks
        private const float STOP_MAX = 2.2f;
        private const float LONG_STOP = 0.2f;      // share of the stops that last longer (up to STOP_LONG)
        private const float STOP_LONG = 4.5f;
        private const float WANDER_MIN = 0.4f;     // m: how far the next spot is
        private const float WANDER = 2.6f;
        private const float SWERVE = 0.45f;        // chance a second that it swerves to a new spot mid-dash
        private const float FREEZE = 0.35f;        // chance a second that it freezes mid-dash a blink
        private const float FREEZE_MIN = 0.08f;    // s
        private const float FREEZE_MAX = 0.35f;
        private const float BEND = 55f;            // deg the dash bends off straight at most, slowly wandering
        private const float LOOK_MIN = 0.2f;       // s between the head's jerks while it stands
        private const float LOOK_MAX = 0.7f;
        private const float AIM = 0.12f;           // s it turns to the new way before it runs

        // Smoothness (the user: jerks at corners and ledges looked like bugs).
        private const float CORNER = 0.22f;        // m either side of a corner the wall's normal is rounded over
        private const float FOLLOW_POS = 22f;      // 1/s the drawn place follows the worked-out one
        private const float FOLLOW_ROT = 16f;      // 1/s the drawn turn follows
        private const float SNAP_EASE = 14f;       // 1/s the depth to the real wall eases
        private const float SNAP_JUMP = 0.6f;      // m: a sudden deeper hit is a gap or a window's recess, not the wall
        private const float DEEP = 0.4f;           // m in from the band past which a corner is not rounded
        private const float SLIDE = 1.2f;          // m/s over its own speed the drawn place may catch up at, at most
        private const float TO_WINDOW = 0.3f;      // share of the walks that end at a window
        private const float GO_IN = 0.5f;          // share of those that go in there
        private const float OFF_WALL = 0.05f;      // m out from the wall's face
        private const float INSIDE_DEPTH = 1.1f;   // m in through the window before it is out of sight
        private const float THROUGH = 0.4f;        // s to climb in or out
        private const float HIDE_MIN = 1.5f;       // s inside before it comes out at some window
        private const float HIDE_MAX = 5f;
        private const float LIGHT_MIN = 5f;        // only real beams frighten (not the dim glow of a brake light)
        private const float WINDOW_JOIN = 0.9f;    // m: glass voxels this close are one window

        /// <summary>The house's outside as a band round it: u along the four walls (it wraps round the corners), v up.</summary>
        private sealed class Surface
        {
            public float XMin, XMax, ZMin, ZMax, Ground, Top;
            public float Lx => XMax - XMin;
            public float Lz => ZMax - ZMin;
            public float Length => 2f * (Lx + Lz);

            // The wall at u: a corner, the way along it and its outward normal.
            private void Wall(float u, out Vector3 start, out Vector3 along, out Vector3 normal, out float s)
            {
                u = Mathf.Repeat(u, Length);
                if (u < Lx) { start = new Vector3(XMin, 0f, ZMin); along = Vector3.right; normal = Vector3.back; s = u; return; }
                u -= Lx;
                if (u < Lz) { start = new Vector3(XMax, 0f, ZMin); along = Vector3.forward; normal = Vector3.right; s = u; return; }
                u -= Lz;
                if (u < Lx) { start = new Vector3(XMax, 0f, ZMax); along = Vector3.left; normal = Vector3.forward; s = u; return; }
                u -= Lx;
                start = new Vector3(XMin, 0f, ZMax); along = Vector3.back; normal = Vector3.left; s = u;
            }

            public Vector3 Point(float u, float v)
            {
                Wall(u, out Vector3 start, out Vector3 along, out _, out float s);
                Vector3 p = start + along * s + SmoothNormal(u) * OFF_WALL;
                p.y = Ground + v;
                return p;
            }

            public Vector3 Normal(float u)
            {
                Wall(u, out _, out _, out Vector3 normal, out _);
                return normal;
            }

            /// <summary>
            /// The wall's normal, rounded over the corners: within <see cref="CORNER"/> of one it turns half-way to the
            /// next wall's at the corner itself, so a roach going round it turns with it instead of flipping 90° in a frame.
            /// </summary>
            public Vector3 SmoothNormal(float u)
            {
                Wall(u, out _, out Vector3 along, out Vector3 normal, out float s);
                float length = Mathf.Abs(along.x) > 0.5f ? Lx : Lz;
                if (s < CORNER)
                    return Vector3.Slerp(normal, Normal(u - s - 0.01f), 0.5f * (1f - s / CORNER));
                if (length - s < CORNER)
                    return Vector3.Slerp(normal, Normal(u + (length - s) + 0.01f), 0.5f * (1f - (length - s) / CORNER));
                return normal;
            }

            public Vector3 Along(float u)
            {
                Wall(u, out _, out Vector3 along, out _, out _);
                return along;
            }

            // The (u, v) of a point on (or near) the band: the wall it faces by its normal.
            public Vector2 Coords(Vector3 p, Vector3 normal)
            {
                float v = p.y - Ground;
                if (normal.z < -0.5f) return new Vector2(Mathf.Clamp(p.x - XMin, 0f, Lx), v);
                if (normal.x > 0.5f) return new Vector2(Lx + Mathf.Clamp(p.z - ZMin, 0f, Lz), v);
                if (normal.z > 0.5f) return new Vector2(Lx + Lz + Mathf.Clamp(XMax - p.x, 0f, Lx), v);
                return new Vector2(2f * Lx + Lz + Mathf.Clamp(ZMax - p.z, 0f, Lz), v);
            }

            // From a to b round the band the short way.
            public float Delta(float a, float b)
            {
                float d = Mathf.Repeat(b - a, Length);
                return d > Length * 0.5f ? d - Length : d;
            }
        }

        private sealed class Window
        {
            public Vector3 Glass;    // the middle of its glass
            public Vector3 Out;      // the way out of the house through it
            public Vector2 Spot;     // its (u, v) on the band
        }

        private sealed class House
        {
            public Transform Root;
            public Vector3 Middle;   // its body's middle (the searchlight knows the houses by it)
            public VoxelBody Body;
            public Surface Surface;
            public List<Window> Windows;
        }

        private enum Doing { Wait, Run, Enter, Inside, Exit }

        private sealed class Runner
        {
            public House House;
            public Doing Doing;
            public float U, V;
            public float TU, TV;
            public int Window = -1;   // the window it heads for, is in, or comes out of
            public float T;
            public float Speed;
            public float WaitUntil;
            public float Phase;
            public bool Scared;
            public bool Hidden;
            public float Size = 1f;   // each bigger or smaller (SIZE_RANGE)
            public int Id;
            public float Depth;      // how far in (+) or out (-) of the band the real wall is under it, eased
            public Vector3 Face = Vector3.up;
            public Matrix4x4 Matrix;
            public float Velocity;   // m/s now (it speeds up to Speed, stops dead)
            public bool Resume;      // the stop is a freeze mid-dash: on to the same spot after it
            public float Look;       // deg the head is turned from Face while it stands
            public float LookAt;     // when the head jerks again
            public float AimUntil;   // turning to the new way before it runs
            public bool Posed;       // has a drawn pose to ease from
            public Vector3 Pos;      // the drawn place and turn, eased after the worked-out ones
            public Quaternion Rot;
        }

        private readonly List<Runner> _runners = new();
        private int _ids;
        private Mesh _mesh;
        private Material _material;
        private bool _built;
        private bool _looped;
        private float _tryAt;

        private void Update() // perf-ok: ticks itself only without the game loop
        {
            if (!_looped)
                OnUpdate(Time.deltaTime);
        }

        // Graphics.DrawMesh lasts one frame: they are drawn every frame, under the pause too, from the last tick's
        // matrices - after every Update, so they are this frame's.
        private void LateUpdate() // perf-ok: draws only (DrawMesh each frame, also under the pause); the crawl ticks from the game loop
        {
            if (!_built || _mesh == null || _material == null)
                return;
            for (int i = 0; i < _runners.Count; i++)
                if (!_runners[i].Hidden)
                    Graphics.DrawMesh(_mesh, _runners[i].Matrix, _material, 0);
            for (int i = 0; i < _pouring.Count; i++)
                if (_pouring[i].Shown)
                    Graphics.DrawMesh(_mesh, _pouring[i].Matrix, _material, 0);
        }

        public void OnUpdate(float deltaTime)
        {
            if (!_built)
            {
                if (Time.time < _tryAt)
                    return;
                _tryAt = Time.time + 1f;
                TryBuild();
                return;
            }

            if (_mesh == null || _material == null)
                return;
            HouseZombies houses = SandboxHorde.Active?.Houses;
            float t = Time.time;
            float dt = deltaTime;
            HouseCrawlers.Visible.Clear();
            for (int i = _runners.Count - 1; i >= 0; i--)
            {
                Runner r = _runners[i];
                // The house is gone or empty (broken open, they poured out): no more of them about it.
                if (r.House.Root == null || (houses != null && !houses.HasStock(r.House.Root)))
                {
                    _runners.RemoveAt(i);
                    continue;
                }
                Step(r, t, dt);
                if (!r.Hidden)
                    HouseCrawlers.Visible.Add(new HouseCrawlers.Crawler { Id = r.Id, Position = r.Matrix.GetColumn(3), House = r.House.Middle });
            }
            Pour(t, dt);
        }

        // ---- A hit on a cockroach house (the user): they pour out of every window and the hole, run down the walls and
        // off over the ground - there each turns into a real one of the swarm (SandboxRoaches' horde) ----

        private const int POUR = 30;                // roaches a hit lets out, at most
        private const float POUR_TIME = 3.5f;       // s they keep coming out after a hit
        private const float POUR_GAP = 4f;          // s before the same house pours again
        private const float DOWN_SPEED = 3.5f;      // m/s down the wall
        private const float OUT_TIME = 0.35f;       // s to climb out of an opening onto the wall

        private sealed class Pourer
        {
            public House House;
            public Vector3 Inside;     // where it comes from (behind the opening)
            public Vector3 Normal;     // the wall's outward normal there
            public float U, V;         // its spot on the band once out
            public float T;
            public bool Out;           // on the wall now, running down
            public float StartAt;
            public float Size;
            public Matrix4x4 Matrix;
            public bool Shown;         // has a matrix: started and drawn
        }

        private readonly List<House> _houses = new();
        private readonly List<Pourer> _pouring = new();
        private readonly Dictionary<House, float> _pouredAt = new();
        private System.Action<Vector3, float, int> _onCarved;

        private void OnEnable()
        {
            _onCarved = OnCarved;
            VoxelSignals.Carved += _onCarved;
            _looped = GameTicks.TryAdd(this);
        }

        private void OnDisable()
        {
            VoxelSignals.Carved -= _onCarved;
            if (_looped)
                GameTicks.Remove(this);
            _looped = false;
        }

        private void OnCarved(Vector3 point, float radius, int voxels)
        {
            if (voxels <= 0 || !_built)
                return;
            HouseZombies zombies = SandboxHorde.Active?.Houses;
            if (zombies == null)
                return;
            float t = Time.time;
            foreach (House h in _houses)
            {
                if (h.Root == null || h.Body == null)
                    continue;
                Bounds b = h.Body.WorldBounds;
                b.Expand(radius * 2f + 0.5f);
                if (!b.Contains(point))
                    continue;
                if (_pouredAt.TryGetValue(h, out float last) && t - last < POUR_GAP)
                    return;
                int n = zombies.TakeRoaches(h.Root, POUR);
                if (n <= 0)
                    return;
                _pouredAt[h] = t;
                // Out of every window, and of the hole the hit made.
                Surface s = h.Surface;
                Vector3 holeNormal = NearestFace(s, point);
                for (int i = 0; i < n; i++)
                {
                    var p = new Pourer { House = h, StartAt = t + Random.Range(0f, POUR_TIME) * (i / (float)n + 0.1f), Size = Random.Range(1f - SIZE_RANGE, 1f + SIZE_RANGE) };
                    if (h.Windows.Count > 0 && Random.value < 0.75f)
                    {
                        Window w = h.Windows[Random.Range(0, h.Windows.Count)];
                        p.Inside = w.Glass - w.Out * INSIDE_DEPTH;
                        p.Normal = w.Out;
                        p.U = w.Spot.x + Random.Range(-0.4f, 0.4f);
                        p.V = w.Spot.y + Random.Range(-0.3f, 0.3f);
                    }
                    else
                    {
                        Vector2 uv = s.Coords(point, holeNormal);
                        p.Inside = point - holeNormal * 0.8f;
                        p.Normal = holeNormal;
                        p.U = uv.x + Random.Range(-0.5f, 0.5f);
                        p.V = Mathf.Max(0.3f, uv.y + Random.Range(-0.4f, 0.4f));
                    }
                    _pouring.Add(p);
                }
                return;
            }
        }

        // Which of the band's four walls a point is nearest to (its outward normal).
        private static Vector3 NearestFace(Surface s, Vector3 p)
        {
            float[] d = { Mathf.Abs(p.x - s.XMin), Mathf.Abs(p.x - s.XMax), Mathf.Abs(p.z - s.ZMin), Mathf.Abs(p.z - s.ZMax) };
            int best = 0;
            for (int i = 1; i < 4; i++)
                if (d[i] < d[best])
                    best = i;
            return best switch { 0 => Vector3.left, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.forward };
        }

        private void Pour(float t, float dt)
        {
            HordeBehaviour swarm = SandboxRoaches.Active?.Horde;
            for (int i = _pouring.Count - 1; i >= 0; i--)
            {
                Pourer p = _pouring[i];
                if (t < p.StartAt)
                    continue;
                Surface s = p.House.Surface;
                Vector3 pos;
                Quaternion rot;
                if (!p.Out)
                {
                    // Squeezing out of the opening onto the wall, turning from level to belly-to-the-wall, head down.
                    p.T += dt / OUT_TIME;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(p.T, 1f));
                    pos = Vector3.Lerp(p.Inside, s.Point(p.U, p.V), k);
                    rot = Quaternion.Slerp(Quaternion.LookRotation(p.Normal, Vector3.up), OnWall(p.Normal, Vector3.down), Mathf.Max(0f, k * 2f - 1f));
                    if (p.T >= 1f)
                        p.Out = true;
                }
                else
                {
                    // Down the wall, wriggling, to the ground.
                    p.V -= DOWN_SPEED * dt;
                    p.U += Mathf.Sin(t * 9f + i) * 0.6f * dt;
                    Vector3 n = s.Normal(p.U);
                    pos = s.Point(p.U, Mathf.Max(p.V, 0.15f));
                    rot = OnWall(n, Vector3.down + s.Along(p.U) * (Mathf.Sin(t * 9f + i) * 0.3f));
                    if (p.V <= 0.15f)
                    {
                        // On the ground: one of the swarm now, off at the tank.
                        if (swarm != null)
                        {
                            Vector3 at = s.Point(p.U, 0f) + n * 0.5f;
                            at.y = s.Ground;
                            swarm.SpawnDropping(at, n * 1.5f + Vector3.up * 0.5f);
                        }
                        _pouring.RemoveAt(i);
                        continue;
                    }
                }
                p.Matrix = Matrix4x4.TRS(pos, rot, Vector3.one * (SCALE * p.Size));
                p.Shown = true; // LateUpdate draws it from here on
            }
        }

        private static bool Lit(Vector3 at)
        {
            // The registered beams (SearchlightBeams) by index: no scene search, no boxed enumerator
            IReadOnlyList<Light> beams = SearchlightBeams.All;
            for (int i = 0; i < beams.Count; i++)
            {
                Light l = beams[i];
                if (l == null || l.type != LightType.Spot || !l.isActiveAndEnabled || l.intensity < LIGHT_MIN)
                    continue;
                Vector3 d = at - l.transform.position;
                float dist = d.magnitude;
                if (dist > l.range || dist < 0.01f)
                    continue;
                if (Vector3.Angle(l.transform.forward, d) < l.spotAngle * 0.5f)
                    return true;
            }
            return false;
        }

        // Somewhere new to crawl to: often a window, else a spot a few metres off; frightened, further and fast.
        private void Choose(Runner r, float t)
        {
            House h = r.House;
            r.Window = -1;
            if (!r.Scared && h.Windows.Count > 0 && Random.value < TO_WINDOW)
            {
                r.Window = Random.Range(0, h.Windows.Count);
                r.TU = h.Windows[r.Window].Spot.x;
                r.TV = h.Windows[r.Window].Spot.y;
            }
            else
            {
                // Any way at all, a short or a longer dash; frightened, further.
                float reach = Random.Range(WANDER_MIN, WANDER) * (r.Scared ? 1.8f : 1f);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                r.TU = Mathf.Repeat(r.U + Mathf.Cos(angle) * reach, h.Surface.Length);
                r.TV = Mathf.Clamp(r.V + Mathf.Sin(angle) * reach, 0.3f, h.Surface.Top);
            }
            r.Speed = Random.Range(SPEED_MIN, SPEED_MAX) * (r.Scared ? PANIC : 1f);
            r.Resume = false;
            r.Doing = Doing.Run;
            // A quick turn to the new way first (not when it bolts from a beam, or swerves mid-dash).
            r.AimUntil = r.Scared || r.Velocity > 0.1f ? t : t + AIM;
        }

        // The way to the spot in (u, v), bent off straight by a slow wander (less as it gets there).
        private static Vector2 Way(Runner r, Surface s, float t, out float left)
        {
            float du = s.Delta(r.U, r.TU);
            float dv = r.TV - r.V;
            left = Mathf.Sqrt(du * du + dv * dv);
            if (left < 1e-4f)
                return Vector2.zero;
            Vector2 way = new(du / left, dv / left);
            float bend = (Mathf.PerlinNoise(t * 1.3f, r.Phase) - 0.5f) * 2f * BEND * Mathf.Clamp01(left / 1.2f);
            return (Vector2)(Quaternion.Euler(0f, 0f, bend) * way);
        }

        // The (u, v) way as a direction on the wall at u.
        private static Vector3 OnBand(Surface s, float u, Vector2 way) => s.Along(u) * way.x + Vector3.up * way.y;

        private void Step(Runner r, float t, float dt)
        {
            Surface s = r.House.Surface;
            r.Hidden = false;
            Vector3 normal = s.SmoothNormal(r.U);
            Vector3 pos = s.Point(r.U, r.V);

            // A beam on it (the user): it does not hide, it bolts - across the wall, fast, till it is out of the light.
            if (!r.Scared && (r.Doing == Doing.Wait || r.Doing == Doing.Run) && Lit(pos))
            {
                r.Scared = true;
                Choose(r, t);
            }

            Quaternion rot;
            switch (r.Doing)
            {
                case Doing.Wait:
                {
                    // Stands and thinks, the head jerking from one way to another now and then (the drawn turn eases
                    // fast, so a jerk reads as a quick look, not a snap).
                    if (!r.Resume && t >= r.LookAt)
                    {
                        r.LookAt = t + Random.Range(LOOK_MIN, LOOK_MAX);
                        r.Look = Random.Range(-70f, 70f);
                    }
                    rot = OnWall(normal, Quaternion.AngleAxis(r.Look, normal) * r.Face);
                    if (t >= r.WaitUntil)
                    {
                        if (r.Resume)
                        {
                            r.Resume = false;
                            r.Doing = Doing.Run;
                            r.AimUntil = t;
                        }
                        else
                            Choose(r, t);
                    }
                    break;
                }
                case Doing.Run:
                {
                    Vector2 way = Way(r, s, t, out float left);
                    Vector3 face = OnBand(s, r.U, way);
                    if (face.sqrMagnitude > 1e-4f)
                        r.Face = face.normalized;
                    if (t < r.AimUntil)
                    {
                        // Turning to the new way on the spot.
                        rot = OnWall(normal, r.Face);
                        break;
                    }

                    // Off at once, stops dead at the spot.
                    r.Velocity = Mathf.MoveTowards(r.Velocity, r.Speed, ACCEL * dt);
                    float step = r.Velocity * dt;
                    if (left <= step)
                    {
                        r.U = r.TU;
                        r.V = r.TV;
                        r.Velocity = 0f;
                        Arrive(r, t);
                    }
                    else
                    {
                        r.U = Mathf.Repeat(r.U + way.x * step, s.Length);
                        r.V = Mathf.Clamp(r.V + way.y * step, 0.2f, s.Top + 0.3f);
                        // Wilful: now and then a swerve to somewhere else, or a freeze for a blink, and on.
                        if (!r.Scared && r.Window < 0)
                        {
                            float roll = Random.value;
                            if (roll < SWERVE * dt)
                                Choose(r, t);
                            else if (roll < (SWERVE + FREEZE) * dt)
                            {
                                r.Velocity = 0f;
                                r.Resume = true;
                                r.Look = 0f;
                                r.Doing = Doing.Wait;
                                r.WaitUntil = t + Random.Range(FREEZE_MIN, FREEZE_MAX);
                            }
                        }
                    }
                    normal = s.SmoothNormal(r.U);
                    Vector3 side = Vector3.Cross(normal, r.Face);
                    float gait = Mathf.Clamp01(r.Velocity / SPEED_MIN); // the wriggle goes with the speed
                    pos = s.Point(r.U, r.V) + side * (Mathf.Sin(t * 16f + r.Phase) * 0.04f * gait)
                          + normal * (Mathf.Abs(Mathf.Sin(t * 24f + r.Phase)) * 0.01f * gait);
                    rot = OnWall(normal, r.Face);
                    break;
                }
                case Doing.Enter:
                {
                    // Over the sill and in: from belly-to-the-wall to level, head in.
                    Window w = r.House.Windows[r.Window];
                    r.T += dt / THROUGH;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(r.T, 1f));
                    // From where it stood on the real wall (the band's point less the depth it had), not the band's box.
                    pos = Vector3.Lerp(s.Point(w.Spot.x, w.Spot.y) - w.Out * (r.Depth - OFF_WALL), w.Glass - w.Out * INSIDE_DEPTH, k);
                    rot = Quaternion.Slerp(OnWall(w.Out, r.Face), Quaternion.LookRotation(-w.Out, Vector3.up), Mathf.Min(1f, k * 2f));
                    if (r.T >= 1f)
                    {
                        r.Doing = Doing.Inside;
                        r.WaitUntil = t + Random.Range(HIDE_MIN, HIDE_MAX);
                    }
                    break;
                }
                case Doing.Inside:
                {
                    r.Hidden = true;
                    rot = Quaternion.identity;
                    if (t >= r.WaitUntil)
                    {
                        // Out at some window of the house, one with no beam on it.
                        int pick = Random.Range(0, r.House.Windows.Count);
                        Window w = r.House.Windows[pick];
                        if (Lit(s.Point(w.Spot.x, w.Spot.y)))
                        {
                            r.WaitUntil = t + 1f;
                            break;
                        }
                        r.Window = pick;
                        r.T = 0f;
                        r.Doing = Doing.Exit;
                        // The real wall's depth at this window, so it comes out onto the bricks, not the band's box.
                        r.Depth = WallDepth(r, s.Point(w.Spot.x, w.Spot.y), w.Out, r.Depth);
                    }
                    break;
                }
                default: // Exit
                {
                    Window w = r.House.Windows[r.Window];
                    r.T += dt / THROUGH;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(r.T, 1f));
                    pos = Vector3.Lerp(w.Glass - w.Out * INSIDE_DEPTH, s.Point(w.Spot.x, w.Spot.y) - w.Out * (r.Depth - OFF_WALL), k);
                    rot = Quaternion.Slerp(Quaternion.LookRotation(w.Out, Vector3.up), OnWall(w.Out, Vector3.up), Mathf.Max(0f, k * 2f - 1f));
                    if (r.T >= 1f)
                    {
                        r.U = w.Spot.x;
                        r.V = w.Spot.y;
                        r.Face = Vector3.up;
                        r.Scared = false;
                        Rest(r, t);
                    }
                    break;
                }
            }
            // On the wall itself (the user: they ran off in the air beside the house): the band is only a box round the
            // house, so a ray in to the real surface puts it on the bricks wherever the wall steps in or out.
            if (r.Doing == Doing.Wait || r.Doing == Doing.Run)
            {
                // The rounded corner only where the wall is near the band: where it is set deep in (an L-shaped house's
                // notch), turning the normal would swing the roach round on that long lever.
                Vector3 snapNormal = Vector3.Slerp(s.Normal(r.U), normal, Mathf.Clamp01(1f - Mathf.Abs(r.Depth) / DEEP));
                pos = Snap(r, pos, snapNormal, dt);
            }

            // The drawn pose eases after the worked-out one: round a corner, over a ledge or a sill it turns and steps
            // in a moment, not in a frame. Out of sight it starts afresh (it comes out at another window).
            if (r.Hidden || !r.Posed)
            {
                r.Pos = pos;
                r.Rot = rot;
                r.Posed = !r.Hidden;
            }
            else
            {
                // Never faster than it runs and a bit: what is left of a jump is a quick slide, not a blink.
                Vector3 eased = Vector3.Lerp(r.Pos, pos, 1f - Mathf.Exp(-FOLLOW_POS * dt));
                float most = (r.Velocity * 1.2f + SLIDE) * dt;
                r.Pos = r.Doing is Doing.Run or Doing.Wait ? Vector3.MoveTowards(r.Pos, eased, most) : eased;
                r.Rot = Quaternion.Slerp(r.Rot, rot, 1f - Mathf.Exp(-FOLLOW_ROT * dt));
            }
            r.Matrix = Matrix4x4.TRS(r.Pos, r.Rot, Vector3.one * (SCALE * r.Size));
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        // The wall's real face under the band's point: the first hit on the house going in from a little outside. Where
        // the house has nothing there (a corner cut in, a gap), it keeps the offset it had.
        // Eased by time (it was half-way each frame: a step at 30 and at 120 frames a second alike); a hit suddenly much
        // deeper is a gap or a window's recess it walks over, not a wall to dive into.
        private static Vector3 Snap(Runner r, Vector3 pos, Vector3 normal, float dt)
        {
            float depth = WallDepth(r, pos, normal, float.NaN);
            if (!float.IsNaN(depth))
            {
                if (r.Posed && depth - r.Depth > SNAP_JUMP)
                    depth = r.Depth;
                r.Depth = r.Posed ? Mathf.Lerp(r.Depth, depth, 1f - Mathf.Exp(-SNAP_EASE * dt)) : depth;
            }
            return pos - normal * (r.Depth - OFF_WALL);
        }

        // How far in from the band's point the house's real face is (the first hit going in), or the fallback.
        private static float WallDepth(Runner r, Vector3 pos, Vector3 normal, float fallback)
        {
            VoxelBody body = r.House.Body;
            if (body == null)
                return fallback;
            Vector3 from = pos + normal * 1.5f;
            int n = Physics.RaycastNonAlloc(from, -normal, Hits, 5f, 1 << body.gameObject.layer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (Hits[i].distance < best && Hits[i].collider.transform.IsChildOf(body.transform))
                    best = Hits[i].distance;
            return best < float.MaxValue ? best - 1.5f : fallback;
        }

        private void Arrive(Runner r, float t)
        {
            // Still in the light: on again at once, as fast. At a window it means to: sometimes in.
            if (r.Scared && Lit(r.House.Surface.Point(r.U, r.V)))
            {
                Choose(r, t);
                return;
            }
            r.Scared = false;
            if (r.Window >= 0 && Random.value < GO_IN)
            {
                r.T = 0f;
                r.Doing = Doing.Enter;
                return;
            }
            Rest(r, t);
        }

        private static void Rest(Runner r, float t)
        {
            r.Doing = Doing.Wait;
            r.Resume = false;
            r.Velocity = 0f;
            r.WaitUntil = t + (Random.value < LONG_STOP ? Random.Range(STOP_MAX, STOP_LONG) : Random.Range(STOP_MIN, STOP_MAX));
            r.LookAt = t + Random.Range(0.05f, LOOK_MAX);
            r.Phase = Random.value * 50f;
        }

        // Belly to the wall, head along the way it goes.
        private static Quaternion OnWall(Vector3 normal, Vector3 face)
        {
            face -= normal * Vector3.Dot(face, normal);
            return Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.up, normal);
        }

        // ------------------------------------------------------------------ the houses

        private void TryBuild()
        {
            HouseZombies houses = SandboxHorde.Active?.Houses;
            HordeArtConfig art = SandboxHorde.Active?.Config?.roachArt;
            if (houses == null || art == null || houses.RoachHouses.Count == 0)
                return;
            _built = true;
            _mesh = art.mesh;
            Texture palette = art.material != null ? art.material.GetTexture("_MainTex") : null;
            _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _material.SetTexture("_BaseMap", palette);
            _material.SetFloat("_Smoothness", 0.5f); // greasy (the user: repulsive)
            _material.enableInstancing = true;

            foreach (VoxelStructure structure in houses.RoachHouses)
            {
                if (structure == null)
                    continue;
                VoxelBody body = structure.GetComponentInChildren<VoxelBody>();
                if (body == null)
                    continue;
                Surface surface = Measure(body);
                if (surface == null)
                    continue;
                var house = new House { Root = structure.transform, Body = body, Middle = body.WorldBounds.center, Surface = surface, Windows = Windows(body, surface) };
                _houses.Add(house);
                float topWindow = 0f;
                foreach (Window w in house.Windows)
                    topWindow = Mathf.Max(topWindow, w.Spot.y);
                surface.Top = Mathf.Max(1.5f, Mathf.Min(surface.Top, topWindow + 1.2f));

                int count = Random.Range(PER_HOUSE_MIN, PER_HOUSE_MAX + 1);
                for (int n = 0; n < count; n++)
                {
                    var r = new Runner
                    {
                        House = house,
                        U = Random.Range(0f, surface.Length),
                        V = Random.Range(0.5f, surface.Top),
                        Phase = Random.value * 50f,
                        Size = Random.Range(1f - SIZE_RANGE, 1f + SIZE_RANGE)
                    };
                    r.WaitUntil = Time.time + Random.Range(0f, STOP_MAX);
                    r.Id = ++_ids;
                    _runners.Add(r);
                }
            }
        }

        // The house's walls, found with rays at them from outside (its bounds hold the roof's overhang and the porch too):
        // each side's face is the middle of what the rays hit.
        private static Surface Measure(VoxelBody body)
        {
            Bounds b = body.WorldBounds;
            float ground = b.min.y;
            var hits = new List<float>(16);
            float Face(Vector3 normal)
            {
                hits.Clear();
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z))));
                float reach = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z))));
                foreach (float f in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f })
                    foreach (float h in new[] { 1f, 2.2f })
                    {
                        Vector3 from = new Vector3(b.center.x, ground + h, b.center.z) + along * (f * half) + normal * (reach + 3f);
                        float outer = float.MinValue;
                        int count = Physics.RaycastNonAlloc(from, -normal, WallHits, reach + 3f, ~0, QueryTriggerInteraction.Ignore);
                        for (int k = 0; k < count; k++)
                            if (WallHits[k].collider.GetComponentInParent<VoxelBody>() == body)
                                outer = Mathf.Max(outer, Vector3.Dot(WallHits[k].point, normal));
                        if (outer > float.MinValue)
                            hits.Add(outer);
                    }
                if (hits.Count == 0)
                    return Vector3.Dot(b.center, normal) + reach - 0.5f;
                // Per ray the outermost hit is the wall (or something in front of it); the middle of them is the wall.
                hits.Sort();
                return hits[hits.Count / 2];
            }

            var s = new Surface
            {
                XMax = Face(Vector3.right),
                XMin = -Face(Vector3.left),
                ZMax = Face(Vector3.forward),
                ZMin = -Face(Vector3.back),
                Ground = ground,
                Top = b.size.y * 0.6f
            };
            return s.Lx > 1f && s.Lz > 1f ? s : null;
        }

        // The glass voxels gathered into windows, each placed on the band.
        private static List<Window> Windows(VoxelBody body, Surface surface)
        {
            var windows = new List<Window>();
            int count = body.GlassCount;
            if (count == 0)
                return windows;
            var clusters = new List<(Vector3 sum, int n)>();
            int step = Mathf.Max(1, count / 2000); // a big house's glass, sampled
            for (int i = 0; i < count; i += step)
            {
                if (!body.TryGetGlassPoint(i, out Vector3 p))
                    continue;
                int best = -1;
                for (int c = 0; c < clusters.Count; c++)
                {
                    Vector3 centre = clusters[c].sum / clusters[c].n;
                    if (Mathf.Abs(centre.x - p.x) < WINDOW_JOIN && Mathf.Abs(centre.z - p.z) < WINDOW_JOIN
                        && Mathf.Abs(centre.y - p.y) < WINDOW_JOIN * 1.4f)
                    {
                        best = c;
                        break;
                    }
                }
                if (best < 0)
                    clusters.Add((p, 1));
                else
                    clusters[best] = (clusters[best].sum + p, clusters[best].n + 1);
            }

            Vector3 middle = body.WorldBounds.center;
            foreach (var c in clusters)
            {
                Vector3 centre = c.sum / c.n;
                Vector3 outward = centre - new Vector3(middle.x, centre.y, middle.z);
                outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z) ? new Vector3(Mathf.Sign(outward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(outward.z));
                windows.Add(new Window { Glass = centre, Out = outward, Spot = surface.Coords(centre, outward) });
            }
            return windows;
        }

        private void OnDestroy()
        {
            HouseCrawlers.Visible.Clear();
            Release();
        }

        private void Release()
        {
            if (_material != null)
                Destroy(_material);
        }
    }
}
