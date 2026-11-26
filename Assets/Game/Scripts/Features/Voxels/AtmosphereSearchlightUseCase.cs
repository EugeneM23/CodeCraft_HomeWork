using System.Collections.Generic;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The searchlight on the player's turret roof (SandboxAtmosphere, the user): what it lights - the nearest boss or
    /// pack of zombies, where our shells went, a cue, a cockroach on a wall, or nervous glances over the houses about -
    /// how it swings onto it, where on the turret it sits, and the soft beam it shows in the fog.
    /// </summary>
    public static class AtmosphereSearchlightUseCase
    {
        private const float SEARCH_RANGE = 48f;     // m it looks for zombies in
        private const float BOSS_RANGE = 60f;       // m a boss is picked out from: about the edge of the view
        private const float SEARCH_TURN = 22f;      // how fast it swings onto one (1/s)
        private const float SEARCH_MIN = 3.5f;      // m: nearer ones (on the armour, at the tracks) are passed over
        public const float SEARCH_INTENSITY = 220f; // the user: stronger, wider, further
        public const float SEARCH_LIGHT_RANGE = BOSS_RANGE + 12f;
        private const float SHOT_LIGHT = 3f;        // s the light stays on where we shot
        private const float ROOF_GUESS = 2.2f;      // m over the pivot the roof is, with nothing drawn to measure
        private const float ROOF_GAP = 0.18f;       // m the light sits over the roof's top

        // ---- The beam itself in the fog (the user: a soft ray from the searchlight) ----
        private const float BEAM_LENGTH = 26f;     // m it shows for, fading out along it
        private const float BEAM_HALF_ANGLE = 12f; // deg: a little narrower than the light's spot (16°), its edge soft (the user: more blurred)
        private const float BEAM_START = 0.12f;    // m: its radius at the lens
        private const int BEAM_SIDES = 20;
        private const int BEAM_RINGS = 10;         // along it: the fog is worked out per vertex

        // ---- Following monsters (the user: it lost them too easily and flicked to the houses) ----
        private const float HOLD = 2.5f;         // s it keeps on the last place it saw them before it looks about again
        private const float SWITCH = 0.6f;       // another target takes over only once this much nearer (share of the distance)
        private const float FOLLOW = 5f;          // how fast its point slides after the group (1/s): keeps up with a chase
        private const float GROUP_EVERY = 0.2f;  // s between group searches

        private const float CLOSE = 4.5f;        // m from the tank: monsters this near are lit on the tank itself
        private const float CLOSE_RADIUS = 2f;   // m: the patch of them on the hull it centres on
        private const float CLOSE_MIN = 1f;      // m out from under the lamp the spot is put, at least
        private const float FRONT_REACH = 3f;   // m from the nearest monster the spot's middle may move to the bulk of them
        private const float FRONT_RADIUS = 2.5f; // m: the patch the light's spot covers there, about

        private const float HOUSE_RANGE = 40f;
        private const float HOUSES_EVERY = 2f;  // s between looks for the houses about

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
        private const float TREMOR_RATE = 9f;    // 1/s a hand on the light shakes at

        // ---- A cockroach on a wall (the user): lighting a house, the searchlight picks one out and follows it while
        // nothing more important wants the light; a minor target - dropped once it goes in at a window, once the tank has
        // moved on (to another house), or after a while. ----
        private const float ROACH_NEAR = 20f;    // m from the tank it still follows one
        private const float ROACH_HOLD = 12f;    // s at most on one
        private const float ROACH_REST = 4f;     // s before it picks out another
        private const float ROACH_FOLLOW = 8f;   // 1/s its point slides after the cockroach

        /// <summary>What the searchlight is on and has been on: held by the behaviour, stepped here.</summary>
        public sealed class SearchlightState
        {
            public Vector3 TrackPoint;
            public float TrackUntil;
            public bool TrackingBoss;
            public bool Tracking;
            public float GroupNext;
            public bool HaveGroup;
            public Vector3 Group;

            public VoxelBody House;
            public float HousesAt;
            public float HouseUntil;
            public float GlanceUntil;
            public Vector2 Glance;                 // house: share across its face and up it; ground: yaw (deg) and reach (m)
            public VoxelBody GlancedHouse;
            public bool GlanceRoof;

            public int RoachId = -1;
            public float RoachUntil;
            public float RoachAgainAt;
            public Vector3 RoachAt;

            public IEntity RoofOf;
            public float Roof;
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

        /// <summary>The searchlight's beam in the fog: BEAM_LENGTH long, BEAM_HALF_ANGLE wide.</summary>
        public static Mesh MakeBeamMesh() =>
            ConeMesh(BEAM_LENGTH, BEAM_START, BEAM_LENGTH * Mathf.Tan(BEAM_HALF_ANGLE * Mathf.Deg2Rad));

        /// <summary>
        /// What the light turns with (<paramref name="pivot"/>: the turret's pivot, or the tank's body) and rides
        /// (<paramref name="mount"/>: the visible turret, which rocks on the hull's springs - the pivot does not: the light
        /// floated over it). False: the tank has neither.
        /// </summary>
        public static bool TryGetMount(IEntity tank, out Transform pivot, out Transform mount)
        {
            pivot = tank.TryGetTurretPivot(out Transform turret) && turret != null ? turret
                : tank.TryGetTransform(out Transform body) ? body : null;
            mount = null;
            if (pivot == null)
                return false;
            mount = tank.TryGetTurretVisual(out Transform turretVisual) && turretVisual != null ? turretVisual : pivot;
            return true;
        }

        /// <summary>How high over the turret's pivot its roof is: the top of the turret's drawn parts (not the light's own), once per tank.</summary>
        public static float RoofOver(SearchlightState state, IEntity tank, Transform pivot, Transform light)
        {
            if (ReferenceEquals(tank, state.RoofOf))
                return state.Roof;
            state.RoofOf = tank;
            state.Roof = ROOF_GUESS;
            Transform turret = tank.TryGetTurretVisual(out Transform visual) && visual != null ? visual : pivot;
            float top = float.MinValue;
            foreach (Renderer r in turret.GetComponentsInChildren<Renderer>())
                if (r.enabled && r is not ParticleSystemRenderer && (light == null || !r.transform.IsChildOf(light)))
                    top = Mathf.Max(top, r.bounds.max.y);
            if (top > float.MinValue)
                state.Roof = top - pivot.position.y + ROOF_GAP;
            return state.Roof;
        }

        /// <summary>The light's height on <paramref name="mount"/> (its local y) for a roof <paramref name="roofOver"/> m over the pivot.</summary>
        public static float MountHeight(Transform mount, Transform pivot, float roofOver)
        {
            float roofY = pivot.position.y + roofOver;
            return mount.InverseTransformPoint(new Vector3(mount.position.x, roofY, mount.position.z)).y;
        }

        /// <summary>
        /// Where the light at <paramref name="light"/> should look (from it): the nearest enemy in reach, a little over its
        /// feet; no monster - where our shells went, a few seconds after a shot (the user); a cue; a cockroach on the house
        /// it lights; none - a house's walls, swept; no house either - it feels about the ground round the tank as if
        /// hunting for someone (the user). <paramref name="houses"/> is the behaviour's buffer.
        /// </summary>
        public static Vector3 PickLook(SearchlightState state, GameContext game, Transform light, Transform pivot, Transform hull,
            Camera camera, List<VoxelBody> houses, float t, float deltaTime)
        {
            Vector3 from = light.position;
            return Track(state, game, from, hull, t, deltaTime) ? state.TrackPoint - from
                : PlayerShots.TryRecent(SHOT_LIGHT, out Vector3 shot) ? shot - from
                : SearchlightCues.TryCurrent(out Vector3 cue) ? Cue(cue, t) - from
                : FollowRoach(state, light, pivot.position, t, deltaTime, out Vector3 roach) ? roach - from
                : Idle(state, light, pivot, camera, houses, t) - from;
        }

        /// <summary>A cue (SearchlightCues): straight onto it, a hand's tremor on the light.</summary>
        public static Vector3 Cue(Vector3 at, float t) => at + LightFlickerUseCase.Tremor(t, TREMOR_RATE) * 0.15f;

        /// <summary>
        /// The light's rotation swung from <paramref name="current"/> towards <paramref name="look"/>, leaning with its
        /// mount (<paramref name="parentUp"/>). False: nothing to look at.
        /// </summary>
        public static bool TryAim(Quaternion current, Vector3 parentUp, Vector3 look, float deltaTime, out Quaternion rotation)
        {
            rotation = current;
            if (look.sqrMagnitude < 1e-4f)
                return false;
            Quaternion want = Quaternion.FromToRotation(Vector3.up, parentUp) * Quaternion.LookRotation(look.normalized, Vector3.up);
            rotation = Quaternion.Slerp(current, want, AtmosphereLampsUseCase.Follow(SEARCH_TURN, deltaTime));
            return true;
        }

        // The monsters to light: the nearest boss or the nearest zombies (FindGroup), whichever is nearer — the one it is on
        // keeps it until the other is much nearer; its point slides after the group, not from zombie to zombie; and if
        // they are lost a moment it holds on where they were. False: nothing to follow, look about.
        private static bool Track(SearchlightState s, GameContext game, Vector3 at, Transform hull, float t, float deltaTime)
        {
            bool haveBoss = SearchlightTargets.TryNearest(at, BOSS_RANGE, out Transform boss);
            float bossD = haveBoss ? Flat(boss.position - at).magnitude : float.MaxValue;

            // The group search (about 90 counts over the horde) runs GROUP_EVERY s apart, not every frame: its point
            // slides after the group anyway.
            if (TimerUseCase.TryFire(ref s.GroupNext, t, GROUP_EVERY))
                s.HaveGroup = FindGroup(game, at, hull, out s.Group);
            bool haveGroup = s.HaveGroup;
            Vector3 group = s.Group;
            float groupD = haveGroup ? Flat(group - at).magnitude : float.MaxValue;

            if (haveBoss || haveGroup)
            {
                bool boss1 = s.Tracking && s.TrackingBoss
                    ? haveBoss && (!haveGroup || groupD > bossD * SWITCH)
                    : haveBoss && (!haveGroup || bossD < groupD * SWITCH);
                if (s.Tracking && !s.TrackingBoss && !haveGroup)
                    boss1 = true;
                Vector3 target = boss1 ? boss.position : group + Vector3.up * 0.9f;
                bool jump = !s.Tracking || boss1 != s.TrackingBoss;
                s.TrackingBoss = boss1;
                s.Tracking = true;
                s.TrackUntil = t + HOLD;
                s.TrackPoint = jump ? target : Vector3.Lerp(s.TrackPoint, target, AtmosphereLampsUseCase.Follow(FOLLOW, deltaTime));
                return true;
            }

            if (s.Tracking && t < s.TrackUntil)
                return true; // lost them a moment: stay on where they were
            s.Tracking = false;
            return false;
        }

        // The monsters nearest the tank, past the ones on its armour (the user: when they chase it, the light's middle is
        // on the nearest ones). The middle of the crowd round the nearest one, so the spot holds the front of the pack,
        // not one zombie; at the monsters' own height (TryFindDensest answers at the height it is asked from: asked from
        // the light, the point hung metres over their heads and the beam went past them).
        private static bool FindGroup(GameContext game, Vector3 at, Transform hull, out Vector3 group)
        {
            group = default;
            if (game == null || !game.TryGetEnemyTargets(out IEnemyTargets targets) || targets is not EnemyTargets all)
                return false;

            Vector3 tank = hull != null ? hull.position : at;

            // They are at the tank already (the user): the light goes straight onto the tank, where they cling to it.
            if (all.CountInRadius(tank, CLOSE) > 0)
            {
                if (!all.TryFindDensest(tank, CLOSE, CLOSE_RADIUS, out group))
                    group = tank;
                // Not straight under the lamp (no way to aim there): onto the hull before it.
                Vector3 off = Flat(group - at);
                if (off.magnitude < CLOSE_MIN && hull != null)
                    group += Flat(hull.forward).normalized * (CLOSE_MIN - off.magnitude);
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

        private static bool FollowRoach(SearchlightState s, Transform light, Vector3 tank, float t, float deltaTime, out Vector3 at)
        {
            at = default;
            if (s.RoachId >= 0)
            {
                if (t < s.RoachUntil && HouseCrawlers.TryGet(s.RoachId, out HouseCrawlers.Crawler c)
                    && Flat(c.Position - tank).magnitude < ROACH_NEAR)
                {
                    s.RoachAt = Vector3.Lerp(s.RoachAt, c.Position, AtmosphereLampsUseCase.Follow(ROACH_FOLLOW, deltaTime));
                    at = s.RoachAt;
                    return true;
                }
                s.RoachId = -1;
                s.RoachAgainAt = t + ROACH_REST;
                return false;
            }

            // Picked out only on the house the light is sweeping now, the one nearest where it shines.
            if (t < s.RoachAgainAt || s.House == null)
                return false;
            Vector3 middle = s.House.WorldBounds.center;
            float best = float.MaxValue;
            foreach (HouseCrawlers.Crawler c in HouseCrawlers.Visible)
            {
                if (Flat(c.House - middle).magnitude > 1.5f || Flat(c.Position - tank).magnitude > ROACH_NEAR)
                    continue;
                float d = (c.Position - (light.position + light.forward * 10f)).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    s.RoachId = c.Id;
                    s.RoachAt = c.Position;
                }
            }
            if (s.RoachId < 0)
                return false;
            s.RoachUntil = t + ROACH_HOLD;
            at = s.RoachAt;
            return true;
        }

        private static Vector3 Idle(SearchlightState s, Transform light, Transform pivot, Camera camera, List<VoxelBody> houses, float t)
        {
            Vector3 from = light.position;

            // The houses about, looked up now and then; a different one every few seconds, not always the nearest.
            if (TimerUseCase.TryFire(ref s.HousesAt, t, HOUSES_EVERY))
            {
                HousesAbout(from, camera, houses);
                if (s.House != null && !houses.Contains(s.House))
                    s.House = null;
            }
            if (houses.Count > 0 && (s.House == null || t >= s.HouseUntil))
            {
                VoxelBody next = houses[Random.Range(0, houses.Count)];
                if (houses.Count > 1)
                    for (int tries = 0; tries < 4 && next == s.House; tries++)
                        next = houses[Random.Range(0, houses.Count)];
                s.House = next;
                s.HouseUntil = t + Random.Range(5f, 10f); // the user: twice as long on one house
            }
            if (houses.Count == 0)
                s.House = null;

            bool atHouse = s.House != null;
            if (t >= s.GlanceUntil || s.GlancedHouse != s.House)
            {
                s.GlanceUntil = t + Random.Range(GLANCE_MIN, GLANCE_MAX);
                s.GlancedHouse = s.House;
                // House: a share across its face (-1..1), a height share (0 the foot .. 1 the eaves), and on the roof or
                // not. Ground: a yaw and a reach.
                s.Glance = atHouse
                    ? new Vector2(Random.Range(-0.9f, 0.9f), Mathf.Pow(Random.value, GLANCE_LOW))
                    : new Vector2(Random.Range(-80f, 80f), Random.Range(8f, 26f));
                s.GlanceRoof = atHouse && Random.value < GLANCE_ROOF;
            }

            // The tremor of a hand on the light while it holds.
            Vector3 tremor = LightFlickerUseCase.Tremor(t, TREMOR_RATE);

            if (atHouse)
            {
                Bounds b = s.House.WorldBounds;
                Vector3 middle = b.center;
                Vector3 along = Vector3.Cross(Vector3.up, middle - from);
                along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.right;
                float halfWidth = Mathf.Abs(along.x) * b.extents.x + Mathf.Abs(along.z) * b.extents.z;
                Vector3 spot = middle + along * (s.Glance.x * halfWidth);
                // The roof: its top, a little in from the near edge; else somewhere from the foot to the eaves.
                spot.y = s.GlanceRoof ? b.max.y - 0.3f : Mathf.Lerp(b.min.y + 0.4f, b.max.y - 1.5f, s.Glance.y);
                return spot + tremor * 0.3f;
            }

            Vector3 forward = pivot.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.forward;
            Vector3 ground = pivot.position + Quaternion.AngleAxis(s.Glance.x, Vector3.up) * forward * s.Glance.y;
            ground.y = pivot.position.y;
            return ground + tremor * 0.4f;
        }

        // The standing houses (big static voxel bodies, not the ground) within reach.
        private static void HousesAbout(Vector3 from, Camera camera, List<VoxelBody> into)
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
                if (d.sqrMagnitude < HOUSE_RANGE * HOUSE_RANGE && InSight(camera, near))
                    into.Add(b);
            }
        }

        // Seen (the user: not the houses past the edge of the view): on screen, and nearer the camera than where the
        // fog has mostly closed in.
        private static bool InSight(Camera camera, Vector3 point)
        {
            if (camera == null)
                return true;
            Vector3 view = camera.WorldToViewportPoint(point);
            if (view.z <= 0f || view.x < 0.02f || view.x > 0.98f || view.y < 0.02f || view.y > 0.98f)
                return false;
            float clear = RenderSettings.fogStartDistance + (RenderSettings.fogEndDistance - RenderSettings.fogStartDistance) * 0.4f;
            return view.z < clear;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
