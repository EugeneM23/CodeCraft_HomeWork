using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The worm's rift: where it opens, how it runs at the player, its jagged bites, its side branches, the splits round
    /// where the worm bursts out and the burst and dive holes themselves. The ray buffer is the caller's.
    /// </summary>
    public static class WormCrackUseCase
    {
        public const float START_DISTANCE = 30f;   // the crack opens this far from the player, m
        public const float ERUPT_DISTANCE = 8f;    // and bursts this far short of it, m
        public const float CRACK_SPEED = 7f;       // m/s the crack runs
        public const float CRACK_STEP = 0.45f;     // a bite every this many metres
        public const float CRACK_BITE = 0.4f;      // m, the crack's bites
        public const float CRACK_WIGGLE = 1.2f;    // m, the crack winds side to side
        public const float BURST_RADIUS = 2.2f;
        public const float DIVE_RADIUS = 1.8f;
        public const float JAG = 0.55f;            // m, how far each step of the rift jumps to a side
        public const float CRACK_SCALE = 1.2f;     // the rift's slabs (the user: 20 % bigger)
        public const float SLIT_BITE = 1f;         // m, the rift's bites (the user: wider, 30 % more, then 50 % more, then 35 % more)
        public const float SLIT_STEP = 0.5f;       // m between them
        public const float BRANCH_CHANCE = 0.1f;
        private const int START_TRIES = 16;

        // ---- Where it opens: a random side, inside the map, over ground ----

        /// <summary>A spot <paramref name="distance"/> m off <paramref name="centre"/> on a random side, inside the map, over ground.</summary>
        public static bool TryPickStart(Vector3 centre, Vector2 mapMin, Vector2 mapMax, RaycastHit[] hits, out Vector3 start)
        {
            float a0 = Random.value * Mathf.PI * 2f;
            for (int i = 0; i < START_TRIES; i++)
            {
                Vector3 p = StartCandidate(centre, a0, i);
                if (!IsInsideMap(p, mapMin, mapMax))
                    continue;
                if (!WormGroundUseCase.TryGetGround(p, hits, out start))
                    continue;
                return true;
            }
            start = default;
            return false;
        }

        /// <summary>The <paramref name="i"/>-th of the 16 spots round <paramref name="centre"/>, starting at angle <paramref name="a0"/> (radians).</summary>
        public static Vector3 StartCandidate(Vector3 centre, float a0, int i)
        {
            float a = a0 + i * Mathf.PI * 2f / 16f;
            return centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * START_DISTANCE;
        }

        /// <summary>The point's XZ lies within the map's corners (edges included).</summary>
        public static bool IsInsideMap(Vector3 p, Vector2 mapMin, Vector2 mapMax) =>
            !(p.x < mapMin.x || p.x > mapMax.x || p.z < mapMin.y || p.z > mapMax.y);

        // ---- How it runs ----

        /// <summary>Where along its winding the crack starts (0..10).</summary>
        public static float RollPhase() => Random.value * 10f;

        /// <summary>
        /// One frame of the crack running at <paramref name="target"/>: its straight course <paramref name="line"/> moves on
        /// and <paramref name="travelled"/> grows; <paramref name="wound"/> is the head wound off the course to a side.
        /// False — it is within <see cref="ERUPT_DISTANCE"/> of the target and stops (nothing moved).
        /// </summary>
        public static bool TryAdvance(ref Vector3 line, ref float travelled, Vector3 target, float phase, float deltaTime,
            out Vector3 along, out Vector3 side, out Vector3 wound)
        {
            Vector3 to = target - line;
            to.y = 0f;
            if (to.magnitude <= ERUPT_DISTANCE)
            {
                along = side = wound = default;
                return false;
            }

            along = to.normalized;
            float step = CRACK_SPEED * deltaTime;
            line += along * step;
            travelled += step;
            side = Vector3.Cross(Vector3.up, along);
            wound = line + side * (Mathf.Sin(travelled * 0.55f + phase) * CRACK_WIGGLE);
            return true;
        }

        /// <summary>A step of the rift jumping a little to a side off the head (the user: like broken asphalt).</summary>
        public static Vector3 Jag(Vector3 head, Vector3 side) => head + side * Random.Range(-JAG, JAG);

        /// <summary>The rift's light at its head at <paramref name="time"/> s: flickering, as if something burns down there.</summary>
        public static float GlowIntensity(float time) => 9f * Mathf.Lerp(0.6f, 1.2f, Mathf.PerlinNoise(time * 7f, 0.3f));

        /// <summary>The rift's light flaring with the burst and dying away, <paramref name="t"/> 0..1.</summary>
        public static float GlowOutIntensity(float t) => Mathf.Lerp(40f, 0f, t);

        /// <summary>The flat course from <paramref name="from"/> to <paramref name="to"/>; too short — <paramref name="fallback"/>.</summary>
        public static Vector3 CourseDirection(Vector3 from, Vector3 to, Vector3 fallback)
        {
            Vector3 course = to - from;
            course.y = 0f;
            return course.sqrMagnitude > 1e-4f ? course.normalized : fallback;
        }

        /// <summary>
        /// One bite of the running rift from <paramref name="last"/> to the jagged step <paramref name="jag"/>: the slit
        /// cut along the jump, a slab every other step or so (sides taking turns, <paramref name="slabSide"/> flips), now
        /// and then a short branch.
        /// </summary>
        public static void BiteStep(Vector3 last, Vector3 jag, Vector3 along, ref float slabSide, RaycastHit[] hits)
        {
            Slit(last, jag);
            Vector3 dir = CourseDirection(last, jag, along);
            // A slab every other step or so, sides taking turns: each is a voxel body with colliders.
            if (Random.value < 0.5f)
                WormShards.Heave(jag, dir, slabSide = -slabSide, CRACK_SCALE);
            // Now and then a short branch splits off.
            if (Random.value < BRANCH_CHANCE)
                Branch(jag, dir, hits);
        }

        /// <summary>A narrow cut from a to b: small bites close together, a few chips flying.</summary>
        public static void Slit(Vector3 a, Vector3 b)
        {
            int n = SlitBites(a, b);
            for (int i = 1; i <= n; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                float r = SLIT_BITE * Random.Range(0.8f, 1.25f);
                // Crumbs fly up out of it as it runs (the user): a stronger throw and more of them.
                WormGroundUseCase.Bite(p + Vector3.down * (r * 0.4f), r, 4.9f, 14);
                // Crumbs fly out of the rift as it runs (the user: bright and juicy): the ground's own colours, up and out.
                WormGroundUseCase.Crumbs(p, 16, 4.2f, 9.1f, 0.45f);
            }
        }

        /// <summary>How many bites a slit from a to b takes (one at least).</summary>
        public static int SlitBites(Vector3 a, Vector3 b)
        {
            float length = Vector3.Distance(a, b);
            return Mathf.Max(1, Mathf.CeilToInt(length / SLIT_STEP));
        }

        /// <summary>A short side crack: a few jagged steps off at an angle, thinning out.</summary>
        public static void Branch(Vector3 from, Vector3 dir, RaycastHit[] hits)
        {
            Vector3 heading = BranchHeading(dir);
            Vector3 side = Vector3.Cross(Vector3.up, heading);
            Vector3 at = from;
            int steps = Random.Range(3, 6);
            for (int i = 0; i < steps; i++)
            {
                Vector3 next = at + heading * 0.4f + side * Random.Range(-0.15f, 0.15f);
                if (WormGroundUseCase.TryGetGround(next, hits, out Vector3 g))
                    next = g;
                Slit(at, next);
                if (Random.value < 0.4f)
                    WormShards.Heave(next, heading, Random.value < 0.5f ? 1f : -1f, 0.6f);
                at = next;
            }
        }

        /// <summary>A branch's heading: 30..65° off <paramref name="dir"/> to a random side.</summary>
        public static Vector3 BranchHeading(Vector3 dir)
        {
            float turn = Random.Range(30f, 65f) * (Random.value < 0.5f ? -1f : 1f);
            return Quaternion.Euler(0f, turn, 0f) * dir;
        }

        // ---- The burst and the dive ----

        /// <summary>A split of the build-up: a spot 0.8 m..<see cref="BURST_RADIUS"/> round <paramref name="at"/>.</summary>
        public static Vector3 BurstSplit(Vector3 at) =>
            at + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(0.8f, BURST_RADIUS);

        /// <summary>One split of the build-up round where it will come out: a slit out to it, a slab heaved up at its end.</summary>
        public static void SplitAround(Vector3 at)
        {
            Vector3 split = BurstSplit(at);
            Slit(at, split);
            WormShards.Heave(split, split - at, Random.value < 0.5f ? 1f : -1f, 0.7f);
        }

        /// <summary>The burst's first, wide bite (the user: epic).</summary>
        public static void BurstOpen(Vector3 at) => WormGroundUseCase.Bite(at, BURST_RADIUS * 1.3f, 12f, 140);

        /// <summary>
        /// The rest of the burst: a big spray of earth, a fountain of it from deep down, the ground left heaved up round
        /// the hole.
        /// </summary>
        public static void BurstSpray(Vector3 at)
        {
            WormGroundUseCase.Crumbs(at, 300, 8.4f, 18.2f, 2f);
            // A fountain of earth up out of the hole with it: bites from deep down throw their crumbs high.
            WormGroundUseCase.Bite(at + Vector3.down * 1.2f, BURST_RADIUS * 0.9f, 22f, 160);
            WormGroundUseCase.Bite(at + Vector3.down * 0.4f, BURST_RADIUS * 0.6f, 30f, 90);
            WormShards.Erupt(at, BURST_RADIUS);
        }

        /// <summary>The landing thump: the ground knocked in under it, crumbs up.</summary>
        public static void Land(Vector3 at)
        {
            WormGroundUseCase.Bite(at, 1.1f, 9f, 70);
            WormGroundUseCase.Crumbs(at, 130, 4.2f, 8.4f, 1f);
        }

        /// <summary>
        /// The dive's hole (the user: more epic): a deep, wide hole, a big throw of crumbs, the full lip of slabs caving in,
        /// pointing down into it.
        /// </summary>
        public static void DiveHole(Vector3 land)
        {
            WormGroundUseCase.Bite(land, DIVE_RADIUS * 1.4f, 14f, 160);
            WormGroundUseCase.Crumbs(land, 280, 7.7f, 16.8f, 2.5f);
            WormGroundUseCase.Bite(land + Vector3.down * 1.3f, DIVE_RADIUS * 1.1f, 20f, 120);
            WormGroundUseCase.Bite(land + Vector3.down * 2.4f, DIVE_RADIUS * 0.8f, 10f, 40);
            WormShards.Erupt(land, DIVE_RADIUS * 1.2f, 1f, true); // the lip caves in, its slabs pointing down into the hole
        }
    }
}
