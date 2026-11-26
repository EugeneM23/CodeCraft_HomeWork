using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A hit on a cockroach house (the user): most of them burst out of the windows or break out through the roof and
    /// run down the walls, only a few come out of the shell's hole (HouseZombies lets a handful out of it); on the
    /// ground each turns into a real one of the swarm (SandboxRoaches' horde). SandboxHouseRoaches holds the lists.
    /// </summary>
    /// <remarks>UnityEngine.Random is rolled in the order the behaviour always rolled it.</remarks>
    public static class HouseRoachPourUseCase
    {
        public const int POUR = 70;                // roaches a hit lets out, at most
        public const float POUR_TIME = 5f;         // s they keep coming out after a hit
        public const float POUR_GAP = 6f;          // s before the same house pours again
        public const float DOWN_SPEED = 3.5f;      // m/s down the wall
        public const float OUT_TIME = 0.35f;       // s to climb out of an opening onto the wall
        public const float TO_WINDOWS = 0.55f;     // share out of the windows
        public const float TO_ROOF = 0.4f;         // share through the roof; the rest out of the shell's hole
        public const int ROOF_HOLES_MIN = 1;       // holes they break in the roof
        public const int ROOF_HOLES_MAX = 3;
        public const float ROOF_BREAK_MIN = 0.5f;  // s after the hit the roof starts to give
        public const float ROOF_BREAK_MAX = 1.6f;
        public const float ROOF_HOLE = 0.9f;       // m: the bite out of the roof
        public const float ROOF_SPEED = 3.2f;      // m/s over the roof to its edge
        public const float ROOF_INSET = 1.2f;      // m in from the walls a roof hole is
        public const int ROOF_SAMPLES = 4;         // heights read along its way over the roof

        /// <summary>
        /// A carve at <paramref name="point"/>: the first roach house in its reach pours, unless it poured a moment ago
        /// or has none left - its stock goes down, roof holes are planned and the pourers queued.
        /// </summary>
        /// <param name="zombies">The houses' stocks; null - nothing pours.</param>
        /// <param name="pouredAt">When each house last poured.</param>
        /// <param name="roofBreaks">Every roof hole still to bite (new ones are added).</param>
        /// <param name="brokenWindows">The windows whose pane has burst already.</param>
        public static void StartPour(List<RoachHouse> houses, HouseZombies zombies, Vector3 point, float radius, float t,
            Dictionary<RoachHouse, float> pouredAt, List<RoachHouseRoofBreak> roofBreaks, List<RoachHouseWindow> brokenWindows,
            List<HouseRoachPourer> pouring, RaycastHit[] wallHits)
        {
            if (zombies == null)
                return;
            foreach (RoachHouse h in houses)
            {
                if (h.Root == null || h.Body == null)
                    continue;
                Bounds b = h.Body.WorldBounds;
                b.Expand(radius * 2f + 0.5f);
                if (!b.Contains(point))
                    continue;
                float since = pouredAt.TryGetValue(h, out float last) ? t - last : float.MaxValue;
                // AI Kit: the house's release is its group rules' (HordeHouseRules.Release); off — the old check.
                if (HordeCrowdRules.Enabled ? HordeHouseRules.Release(since) != HordeHouseRules.RELEASE : since < POUR_GAP)
                    return;
                int n = zombies.TakeRoaches(h.Root, POUR);
                if (n <= 0)
                    return;
                pouredAt[h] = t;
                // Most out of the windows (their glass bursts) and through the roof (they break
                // a few holes in it), a few out of the hole the hit made.
                Vector3 holeNormal = RoachHouseUseCase.NearestFace(h.Surface, point);
                List<RoachHouseRoofBreak> roof = RoofHoles(h.Surface, h.Body, h.Body.WorldBounds, t, roofBreaks, wallHits);
                for (int i = 0; i < n; i++)
                    pouring.Add(PlanPourer(h, i, n, point, holeNormal, roof, t, brokenWindows, wallHits));
                return;
            }
        }

        /// <summary>
        /// The <paramref name="i"/>-th of <paramref name="n"/> roaches out of a hit house: when it starts, how big it
        /// is, and where it comes out - a window (its pane bursts before the first one), the roof or the shell's hole.
        /// </summary>
        /// <param name="holeNormal">The outward normal of the wall the hit made its hole in.</param>
        /// <param name="roof">This hit's roof holes.</param>
        public static HouseRoachPourer PlanPourer(RoachHouse h, int i, int n, Vector3 point, Vector3 holeNormal,
            List<RoachHouseRoofBreak> roof, float t, List<RoachHouseWindow> brokenWindows, RaycastHit[] wallHits)
        {
            RoachHouseSurface s = h.Surface;
            var p = new HouseRoachPourer
            {
                House = h,
                StartAt = t + Random.Range(0f, POUR_TIME) * (i / (float)n + 0.1f),
                Size = Random.Range(1f - HouseRoachCrawlUseCase.SIZE_RANGE, 1f + HouseRoachCrawlUseCase.SIZE_RANGE)
            };
            float pick = Random.value;
            if (HordeCrowdRules.Enabled)
            {
                // AI Kit: where it comes out is its house's group rules' (HordeHouseRules.Exit), mapped onto
                // the old bands so the body below plays it as before.
                byte exit = HordeHouseRules.Exit(h.Windows.Count > 0, roof.Count > 0, pick);
                pick = exit == HordeHouseRules.WINDOW ? 0f : exit == HordeHouseRules.ROOF ? TO_WINDOWS : 1f;
            }
            else
            {
                if (h.Windows.Count == 0)
                    pick = TO_WINDOWS + pick * TO_ROOF; // no windows: the roof (and the hole)
                if (roof.Count == 0 && pick >= TO_WINDOWS && pick < TO_WINDOWS + TO_ROOF)
                    pick = h.Windows.Count > 0 ? 0f : 1f;
            }
            if (pick < TO_WINDOWS)
            {
                RoachHouseWindow w = h.Windows[Random.Range(0, h.Windows.Count)];
                p.Inside = w.Glass - w.Out * RoachHouseUseCase.INSIDE_DEPTH;
                p.Normal = w.Out;
                p.U = w.Spot.x + Random.Range(-0.4f, 0.4f);
                p.V = w.Spot.y + Random.Range(-0.3f, 0.3f);
                if (!brokenWindows.Contains(w))
                {
                    // The pane bursts before the first one comes through it.
                    brokenWindows.Add(w);
                    VoxelDamage.ShatterGlass(w.Glass, RoachHouseUseCase.WINDOW_JOIN, RoachHouseUseCase.WINDOW_JOIN * 1.2f);
                }
            }
            else if (pick < TO_WINDOWS + TO_ROOF && PlanRoof(p, roof[Random.Range(0, roof.Count)], h.Body, h.Body.WorldBounds, wallHits))
            {
                // Through the roof: planned above.
            }
            else
            {
                Vector2 uv = s.Coords(point, holeNormal);
                p.Inside = point - holeNormal * 0.8f;
                p.Normal = holeNormal;
                p.U = uv.x + Random.Range(-0.5f, 0.5f);
                p.V = Mathf.Max(0.3f, uv.y + Random.Range(-0.4f, 0.4f));
            }
            return p;
        }

        // A few spots on the house's roof (rays down at its body, in from the walls) they will break out through, each a
        // moment after the hit.
        /// <param name="body">The house's body (see <see cref="RoachHouseUseCase.RoofAt{TBody}"/>); <paramref name="bounds"/> - its world bounds.</param>
        /// <param name="roofBreaks">Every roof hole still to bite: the new ones are added here too.</param>
        public static List<RoachHouseRoofBreak> RoofHoles<TBody>(RoachHouseSurface s, TBody body, Bounds bounds, float t,
            List<RoachHouseRoofBreak> roofBreaks, RaycastHit[] wallHits) where TBody : Component
        {
            var holes = new List<RoachHouseRoofBreak>(ROOF_HOLES_MAX);
            int want = Random.Range(ROOF_HOLES_MIN, ROOF_HOLES_MAX + 1);
            for (int tries = 0; tries < want * 4 && holes.Count < want; tries++)
            {
                float x = Mathf.Lerp(s.XMin + ROOF_INSET, s.XMax - ROOF_INSET, Random.value);
                float z = Mathf.Lerp(s.ZMin + ROOF_INSET, s.ZMax - ROOF_INSET, Random.value);
                if (!RoachHouseUseCase.RoofAt(body, bounds, x, z, wallHits, out float y))
                    continue;
                var hole = new RoachHouseRoofBreak { At = new Vector3(x, y, z), When = t + Random.Range(ROOF_BREAK_MIN, ROOF_BREAK_MAX), Left = 3 };
                holes.Add(hole);
                roofBreaks.Add(hole);
            }
            return holes;
        }

        // Its way out through the roof: up out of the hole, over the roof to the eave above one of the walls (heights read
        // once now), then down that wall.
        /// <param name="body">The house's body (see <see cref="RoachHouseUseCase.RoofAt{TBody}"/>); <paramref name="bounds"/> - its world bounds.</param>
        public static bool PlanRoof<TBody>(HouseRoachPourer p, RoachHouseRoofBreak hole, TBody body, Bounds bounds, RaycastHit[] wallHits)
            where TBody : Component
        {
            RoachHouseSurface s = p.House.Surface;
            Vector3 face = Random.Range(0, 4) switch { 0 => Vector3.left, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.forward };
            Vector3 start = hole.At + new Vector3(Random.Range(-0.4f, 0.4f), 0f, Random.Range(-0.4f, 0.4f));
            Vector2 uv = s.Coords(start, face);
            float u = uv.x + Random.Range(-0.6f, 0.6f);
            Vector3 foot = s.Point(u, 0f);
            Vector3 inner = foot - s.Normal(u) * (RoachHouseUseCase.OFF_WALL + 0.25f); // just inside the wall's face: the roof over it
            if (!RoachHouseUseCase.RoofAt(body, bounds, inner.x, inner.z, wallHits, out float eave))
                return false;
            var ridge = new Vector3[ROOF_SAMPLES + 1];
            float length = 0f;
            for (int k = 0; k <= ROOF_SAMPLES; k++)
            {
                float f = k / (float)ROOF_SAMPLES;
                Vector3 q = Vector3.Lerp(start, new Vector3(foot.x, eave, foot.z), f);
                if (k > 0 && k < ROOF_SAMPLES && RoachHouseUseCase.RoofAt(body, bounds, q.x, q.z, wallHits, out float y))
                    q.y = y;
                else if (k == 0)
                    q.y = hole.At.y;
                ridge[k] = q + Vector3.up * 0.05f;
                if (k > 0)
                    length += Vector3.Distance(ridge[k - 1], ridge[k]);
            }
            p.Roof = true;
            p.RoofHole = hole.At;
            p.Ridge = ridge;
            p.RoofLength = Mathf.Max(length, 0.1f);
            p.Inside = start - Vector3.up * 0.9f;
            p.Normal = s.Normal(u);
            p.U = u;
            p.V = eave - s.Ground;
            p.StartAt = Mathf.Max(p.StartAt, hole.When + 0.1f); // not before the roof gives
            return true;
        }

        // The roof gives where they push out: a bite as the first get there, a couple more as more come through.
        /// <param name="breaking">Set while a bite is taken: the bite's own carve is not a new hit (the caller's flag, by ref).</param>
        public static void BreakRoofs(List<RoachHouseRoofBreak> roofBreaks, float t, ref bool breaking)
        {
            for (int i = roofBreaks.Count - 1; i >= 0; i--)
            {
                RoachHouseRoofBreak r = roofBreaks[i];
                if (t < r.When)
                    continue;
                breaking = true;
                VoxelDamage.Blast(r.At + new Vector3(Random.Range(-0.3f, 0.3f), -0.2f, Random.Range(-0.3f, 0.3f)),
                    ROOF_HOLE * Random.Range(0.85f, 1.2f), 5f, null, false, 40);
                breaking = false;
                r.Left--;
                r.When = t + Random.Range(0.4f, 0.9f);
                if (r.Left <= 0)
                    roofBreaks.RemoveAt(i);
            }
        }

        /// <summary>
        /// The pour a step on: the roofs give, and every pourer whose turn has come climbs out and down; on the ground
        /// it joins the swarm and is dropped from <paramref name="pouring"/>.
        /// </summary>
        /// <param name="swarm">The roach horde they join; null - they are only dropped.</param>
        /// <param name="spawnOff">The debug panel's «Все спавны выкл.» (SpawnSwitch.Off): the ones on their way out wait.</param>
        /// <param name="breaking">See <see cref="BreakRoofs"/>.</param>
        public static void StepAll(List<HouseRoachPourer> pouring, List<RoachHouseRoofBreak> roofBreaks, HordeBehaviour swarm,
            bool spawnOff, float t, float dt, ref bool breaking)
        {
            if (spawnOff)
                return; // the debug panel's «Все спавны выкл.»: the ones on their way out wait
            BreakRoofs(roofBreaks, t, ref breaking);
            for (int i = pouring.Count - 1; i >= 0; i--)
            {
                HouseRoachPourer p = pouring[i];
                if (t < p.StartAt)
                    continue;
                if (Step(p, i, t, dt, swarm))
                    pouring.RemoveAt(i);
            }
        }

        /// <summary>
        /// One pourer a step on: up out of the roof's hole and over the roof to the eave, or out of its opening onto the
        /// wall; then down the wall, wriggling. True: it reached the ground (and joined <paramref name="swarm"/>) - done.
        /// </summary>
        /// <param name="i">Its index in the pour: the wriggle's phase.</param>
        public static bool Step(HouseRoachPourer p, int i, float t, float dt, HordeBehaviour swarm)
        {
            RoachHouseSurface s = p.House.Surface;
            Vector3 pos;
            Quaternion rot;
            if (p.Roof && !p.Out)
            {
                if (!p.OnRoof)
                {
                    // Up out of the roof's hole, head first.
                    p.T += dt / OUT_TIME;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(p.T, 1f));
                    pos = Vector3.Lerp(p.Inside, p.Ridge[0], k);
                    Vector3 way = p.Ridge[1] - p.Ridge[0];
                    way.y = 0f;
                    if (way.sqrMagnitude < 1e-4f)
                        way = p.Normal;
                    rot = Quaternion.Slerp(Quaternion.LookRotation(Vector3.up, -way), Quaternion.LookRotation(way, Vector3.up), Mathf.Max(0f, k * 2f - 1f));
                    if (p.T >= 1f)
                    {
                        p.OnRoof = true;
                        p.T = 0f;
                    }
                }
                else
                {
                    // Over the roof to the eave, wriggling, along the heights read on the way.
                    p.T += ROOF_SPEED * dt / p.RoofLength;
                    float f = Mathf.Min(p.T, 1f) * ROOF_SAMPLES;
                    int a = Mathf.Min((int)f, ROOF_SAMPLES - 1);
                    Vector3 from = p.Ridge[a], to = p.Ridge[a + 1];
                    Vector3 side = Vector3.Cross(Vector3.up, to - from).normalized;
                    pos = Vector3.Lerp(from, to, f - a) + side * (Mathf.Sin(t * 9f + i) * 0.12f);
                    Vector3 dir = to - from;
                    rot = dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir.normalized + side * (Mathf.Sin(t * 9f + i) * 0.3f), Vector3.up) : Quaternion.identity;
                    if (p.T >= 1f)
                    {
                        p.Out = true; // over the edge: down the wall from the eave
                        p.T = 1f;
                    }
                }
            }
            else if (!p.Out)
            {
                // Squeezing out of the opening onto the wall, turning from level to belly-to-the-wall, head down.
                p.T += dt / OUT_TIME;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(p.T, 1f));
                pos = Vector3.Lerp(p.Inside, s.Point(p.U, p.V), k);
                rot = Quaternion.Slerp(Quaternion.LookRotation(p.Normal, Vector3.up), HouseRoachCrawlUseCase.OnWall(p.Normal, Vector3.down), Mathf.Max(0f, k * 2f - 1f));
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
                rot = HouseRoachCrawlUseCase.OnWall(n, Vector3.down + s.Along(p.U) * (Mathf.Sin(t * 9f + i) * 0.3f));
                if (p.V <= 0.15f)
                {
                    // On the ground: one of the swarm now, off at the tank.
                    if (swarm != null)
                    {
                        Vector3 at = s.Point(p.U, 0f) + n * 0.5f;
                        at.y = s.Ground;
                        swarm.SpawnDropping(at, n * 1.5f + Vector3.up * 0.5f);
                    }
                    return true;
                }
            }
            p.Matrix = Matrix4x4.TRS(pos, rot, Vector3.one * (HouseRoachCrawlUseCase.SCALE * p.Size));
            p.Shown = true; // LateUpdate draws it from here on
            return false;
        }
    }
}
