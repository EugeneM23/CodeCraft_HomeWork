using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Life in the cockroach houses (SandboxHouseRoaches): a few roaches crawl about the outside of each house that
    /// holds them - anywhere over its four walls and round the corners, at random, belly to the wall as the spider
    /// climbs; they stop, turn about, crawl on, and now and then go in at a window and come out at another. A
    /// searchlight or headlight beam on one makes it bolt across the wall until it is out of the light.
    /// </summary>
    /// <remarks>UnityEngine.Random is rolled in the order the behaviour always rolled it.</remarks>
    public static class HouseRoachCrawlUseCase
    {
        public const int PER_HOUSE_MIN = 2;
        public const int PER_HOUSE_MAX = 4;
        public const float SCALE = 0.5f;          // a bit smaller than the swarm's
        public const float SIZE_RANGE = 0.16f;    // ± share each is bigger or smaller (the user: less difference; the swarm's _HordeSizeRange too)
        // How they go (the user: chaotic, wilful - a sharp dash, a dead stop, a think, off somewhere else): short dashes
        // that bend as they go, sometimes swerve to a new spot or freeze for a blink on the way; between them a pause
        // with the head jerking about, and a quick turn to the new way before it is off.
        public const float SPEED_MIN = 1.1f;      // m/s of a dash
        public const float SPEED_MAX = 2.2f;
        public const float PANIC = 2.2f;          // times the speed when frightened: a bolt
        public const float ACCEL = 14f;           // m/s² up to speed: off at once
        public const float STOP_MIN = 0.25f;      // s it stands and thinks
        public const float STOP_MAX = 2.2f;
        public const float LONG_STOP = 0.2f;      // share of the stops that last longer (up to STOP_LONG)
        public const float STOP_LONG = 4.5f;
        public const float WANDER_MIN = 0.4f;     // m: how far the next spot is
        public const float WANDER = 2.6f;
        public const float SWERVE = 0.45f;        // chance a second that it swerves to a new spot mid-dash
        public const float FREEZE = 0.35f;        // chance a second that it freezes mid-dash a blink
        public const float FREEZE_MIN = 0.08f;    // s
        public const float FREEZE_MAX = 0.35f;
        public const float BEND = 55f;            // deg the dash bends off straight at most, slowly wandering
        public const float LOOK_MIN = 0.2f;       // s between the head's jerks while it stands
        public const float LOOK_MAX = 0.7f;
        public const float AIM = 0.12f;           // s it turns to the new way before it runs

        // Smoothness (the user: jerks at corners and ledges looked like bugs).
        public const float FOLLOW_POS = 22f;      // 1/s the drawn place follows the worked-out one
        public const float FOLLOW_ROT = 16f;      // 1/s the drawn turn follows
        public const float SNAP_EASE = 14f;       // 1/s the depth to the real wall eases
        public const float SNAP_JUMP = 0.6f;      // m: a sudden deeper hit is a gap or a window's recess, not the wall
        public const float SNAP_HOLD = 1f;        // s a sudden deeper hit is walked over; still there after it, it is the wall
        // m above and below where a sudden deeper hit is looked at: a gap or a window has wall round it at the old depth
        private static readonly float[] HoleProbes = { 0.5f, -0.5f, 1f, -1f };
        public const float DEEP = 0.4f;           // m in from the band past which a corner is not rounded
        public const float SLIDE = 1.2f;          // m/s over its own speed the drawn place may catch up at, at most
        public const float TO_WINDOW = 0.3f;      // share of the walks that end at a window
        public const float GO_IN = 0.5f;          // share of those that go in there
        public const float THROUGH = 0.4f;        // s to climb in or out
        public const float HIDE_MIN = 1.5f;       // s inside before it comes out at some window
        public const float HIDE_MAX = 5f;
        public const float LIGHT_MIN = 5f;        // only real beams frighten (not the dim glow of a brake light)

        /// <summary>
        /// A few roaches (<see cref="PER_HOUSE_MIN"/>..<see cref="PER_HOUSE_MAX"/>) put about the house's band at
        /// random, each standing a moment first; <paramref name="ids"/> numbers them.
        /// </summary>
        public static void Spawn(RoachHouse house, float t, ref int ids, List<HouseRoachRunner> runners)
        {
            RoachHouseSurface surface = house.Surface;
            int count = Random.Range(PER_HOUSE_MIN, PER_HOUSE_MAX + 1);
            for (int n = 0; n < count; n++)
            {
                var r = new HouseRoachRunner
                {
                    House = house,
                    U = Random.Range(0f, surface.Length),
                    V = Random.Range(0.5f, surface.Top),
                    Phase = Random.value * 50f,
                    Size = Random.Range(1f - SIZE_RANGE, 1f + SIZE_RANGE)
                };
                r.WaitUntil = t + Random.Range(0f, STOP_MAX);
                r.Id = ++ids;
                runners.Add(r);
            }
        }

        /// <summary>
        /// Every roach a step on: the ones whose house is gone or empty are dropped, the ones in sight are listed in
        /// <paramref name="visible"/> (cleared first) for the searchlight.
        /// </summary>
        /// <param name="houses">The houses' stocks; null - not asked.</param>
        /// <param name="beams">The beams they run from (SearchlightBeams.All).</param>
        public static void StepAll(List<HouseRoachRunner> runners, HouseZombies houses, IReadOnlyList<Light> beams, RaycastHit[] hits,
            float t, float dt, List<HouseCrawlers.Crawler> visible)
        {
            visible.Clear();
            for (int i = runners.Count - 1; i >= 0; i--)
            {
                HouseRoachRunner r = runners[i];
                // The house is gone or empty (broken open, they poured out): no more of them about it.
                if (r.House.Root == null || (houses != null && !houses.HasStock(r.House.Root)))
                {
                    runners.RemoveAt(i);
                    continue;
                }
                Step(r, beams, hits, t, dt);
                if (!r.Hidden)
                    visible.Add(new HouseCrawlers.Crawler { Id = r.Id, Position = r.Matrix.GetColumn(3), House = r.House.Middle });
            }
        }

        /// <summary>A beam on <paramref name="at"/>: a spot light of the registered beams, bright enough, in range and in its cone.</summary>
        public static bool Lit(Vector3 at, IReadOnlyList<Light> beams)
        {
            // The registered beams (SearchlightBeams) by index: no scene search, no boxed enumerator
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
        public static void Choose(HouseRoachRunner r, float t)
        {
            RoachHouse h = r.House;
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
            r.Doing = HouseRoachDoing.Run;
            // A quick turn to the new way first (not when it bolts from a beam, or swerves mid-dash).
            r.AimUntil = r.Scared || r.Velocity > 0.1f ? t : t + AIM;
        }

        // The way to the spot in (u, v), bent off straight by a slow wander (less as it gets there).
        public static Vector2 Way(HouseRoachRunner r, RoachHouseSurface s, float t, out float left)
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

        /// <summary>
        /// One roach a step on: it stands and looks about, dashes, goes in at a window, waits inside, comes out at
        /// another; then on the bricks (a ray in to the real wall) and its drawn pose eased after the worked-out one.
        /// </summary>
        public static void Step(HouseRoachRunner r, IReadOnlyList<Light> beams, RaycastHit[] hits, float t, float dt)
        {
            RoachHouseSurface s = r.House.Surface;
            r.Hidden = false;
            Vector3 normal = s.SmoothNormal(r.U);
            Vector3 pos = s.Point(r.U, r.V);

            // A beam on it (the user): it does not hide, it bolts - across the wall, fast, till it is out of the light.
            if (!r.Scared && (r.Doing == HouseRoachDoing.Wait || r.Doing == HouseRoachDoing.Run) && Lit(pos, beams))
            {
                r.Scared = true;
                Choose(r, t);
            }

            Quaternion rot;
            switch (r.Doing)
            {
                case HouseRoachDoing.Wait:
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
                            r.Doing = HouseRoachDoing.Run;
                            r.AimUntil = t;
                        }
                        else
                            Choose(r, t);
                    }
                    break;
                }
                case HouseRoachDoing.Run:
                {
                    Vector2 way = Way(r, s, t, out float left);
                    Vector3 face = RoachHouseUseCase.OnBand(s, r.U, way);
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
                        Arrive(r, beams, t);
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
                                r.Doing = HouseRoachDoing.Wait;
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
                case HouseRoachDoing.Enter:
                {
                    // Over the sill and in: from belly-to-the-wall to level, head in.
                    RoachHouseWindow w = r.House.Windows[r.Window];
                    r.T += dt / THROUGH;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(r.T, 1f));
                    // From where it stood on the real wall (the band's point less the depth it had), not the band's box.
                    pos = Vector3.Lerp(s.Point(w.Spot.x, w.Spot.y) - w.Out * (r.Depth - RoachHouseUseCase.OFF_WALL),
                        w.Glass - w.Out * RoachHouseUseCase.INSIDE_DEPTH, k);
                    rot = Quaternion.Slerp(OnWall(w.Out, r.Face), Quaternion.LookRotation(-w.Out, Vector3.up), Mathf.Min(1f, k * 2f));
                    if (r.T >= 1f)
                    {
                        r.Doing = HouseRoachDoing.Inside;
                        r.WaitUntil = t + Random.Range(HIDE_MIN, HIDE_MAX);
                    }
                    break;
                }
                case HouseRoachDoing.Inside:
                {
                    r.Hidden = true;
                    rot = Quaternion.identity;
                    if (t >= r.WaitUntil)
                    {
                        // Out at some window of the house, one with no beam on it.
                        int pick = Random.Range(0, r.House.Windows.Count);
                        RoachHouseWindow w = r.House.Windows[pick];
                        if (Lit(s.Point(w.Spot.x, w.Spot.y), beams))
                        {
                            r.WaitUntil = t + 1f;
                            break;
                        }
                        r.Window = pick;
                        r.T = 0f;
                        r.Doing = HouseRoachDoing.Exit;
                        // The real wall's depth at this window, so it comes out onto the bricks, not the band's box.
                        r.Depth = RoachHouseUseCase.WallDepth(r.House.Body, s.Point(w.Spot.x, w.Spot.y), w.Out, r.Depth, hits);
                    }
                    break;
                }
                default: // Exit
                {
                    RoachHouseWindow w = r.House.Windows[r.Window];
                    r.T += dt / THROUGH;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Min(r.T, 1f));
                    pos = Vector3.Lerp(w.Glass - w.Out * RoachHouseUseCase.INSIDE_DEPTH,
                        s.Point(w.Spot.x, w.Spot.y) - w.Out * (r.Depth - RoachHouseUseCase.OFF_WALL), k);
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
            if (r.Doing == HouseRoachDoing.Wait || r.Doing == HouseRoachDoing.Run)
            {
                // The rounded corner only where the wall is near the band: where it is set deep in (an L-shaped house's
                // notch), turning the normal would swing the roach round on that long lever.
                Vector3 snapNormal = Vector3.Slerp(s.Normal(r.U), normal, Mathf.Clamp01(1f - Mathf.Abs(r.Depth) / DEEP));
                pos = Snap(r, pos, snapNormal, dt, hits);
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
                Vector3 eased = Vector3.Lerp(r.Pos, pos, SpringUseCase.SmoothRate(dt, FOLLOW_POS));
                float most = (r.Velocity * 1.2f + SLIDE) * dt;
                r.Pos = r.Doing is HouseRoachDoing.Run or HouseRoachDoing.Wait ? Vector3.MoveTowards(r.Pos, eased, most) : eased;
                r.Rot = Quaternion.Slerp(r.Rot, rot, SpringUseCase.SmoothRate(dt, FOLLOW_ROT));
            }
            r.Matrix = Matrix4x4.TRS(r.Pos, r.Rot, Vector3.one * (SCALE * r.Size));
        }

        // The wall's real face under the band's point: the first hit on the house going in from a little outside. Where
        // the house has nothing there (a corner cut in, a gap), it keeps the offset it had.
        public static Vector3 Snap(HouseRoachRunner r, Vector3 pos, Vector3 normal, float dt, RaycastHit[] hits)
        {
            float depth = RoachHouseUseCase.WallDepth(r.House.Body, pos, normal, float.NaN, hits);
            bool hole = r.Posed && depth - r.Depth > SNAP_JUMP && IsHole(r.House.Body, pos, normal, r.Depth, hits);
            r.Depth = EaseDepth(r.Depth, depth, r.Posed, dt, hole, ref r.DeepFor);
            return pos - normal * (r.Depth - RoachHouseUseCase.OFF_WALL);
        }

        // Eased by time (it was half-way each frame: a step at 30 and at 120 frames a second alike). A hit suddenly much
        // deeper in a hole of the wall (a gap, a window's recess: <see cref="IsHole"/>) is walked over, for at most
        // <see cref="SNAP_HOLD"/> s. Anywhere else it is the wall stepping back (a porch it came off, an L-shaped house's
        // notch), and it goes on to it at once: it used to keep the old depth and stand in the air beside the house.
        /// <param name="was">The depth it had.</param>
        /// <param name="depth">The depth found now; NaN - nothing found, it keeps <paramref name="was"/>.</param>
        /// <param name="posed">It has a pose to ease from; else it takes the depth found at once.</param>
        /// <param name="hole">The deeper hit is a hole in the wall (<see cref="IsHole"/>).</param>
        /// <param name="deepFor">Seconds it has walked over a hole (the runner's; 0 once it is off it).</param>
        public static float EaseDepth(float was, float depth, bool posed, float dt, bool hole, ref float deepFor)
        {
            if (float.IsNaN(depth))
                return was;
            if (posed && hole && depth - was > SNAP_JUMP)
            {
                deepFor += dt;
                if (deepFor < SNAP_HOLD)
                    return was;
            }
            else
            {
                deepFor = 0f;
            }

            return posed ? Mathf.Lerp(was, depth, SpringUseCase.SmoothRate(dt, SNAP_EASE)) : depth;
        }

        // A sudden deeper hit at the band's point is a hole in the wall (a gap, a window's recess, a door) when there is wall
        // at the old depth just above or below it; with none, the wall itself steps back there.
        /// <param name="was">The depth the runner had.</param>
        public static bool IsHole(Component body, Vector3 pos, Vector3 normal, float was, RaycastHit[] hits)
        {
            foreach (float dy in HoleProbes)
            {
                float depth = RoachHouseUseCase.WallDepth(body, pos + Vector3.up * dy, normal, float.NaN, hits);
                if (!float.IsNaN(depth) && depth - was <= SNAP_JUMP)
                    return true;
            }

            return false;
        }

        /// <summary>At the spot it ran to: on again if still in a beam, in at the window sometimes, else a rest.</summary>
        public static void Arrive(HouseRoachRunner r, IReadOnlyList<Light> beams, float t)
        {
            // Still in the light: on again at once, as fast. At a window it means to: sometimes in.
            if (r.Scared && Lit(r.House.Surface.Point(r.U, r.V), beams))
            {
                Choose(r, t);
                return;
            }
            r.Scared = false;
            if (r.Window >= 0 && Random.value < GO_IN)
            {
                r.T = 0f;
                r.Doing = HouseRoachDoing.Enter;
                return;
            }
            Rest(r, t);
        }

        /// <summary>A stop: it stands still for a while (now and then a long while), its head soon jerking about.</summary>
        public static void Rest(HouseRoachRunner r, float t)
        {
            r.Doing = HouseRoachDoing.Wait;
            r.Resume = false;
            r.Velocity = 0f;
            r.WaitUntil = t + (Random.value < LONG_STOP ? Random.Range(STOP_MAX, STOP_LONG) : Random.Range(STOP_MIN, STOP_MAX));
            r.LookAt = t + Random.Range(0.05f, LOOK_MAX);
            r.Phase = Random.value * 50f;
        }

        // Belly to the wall, head along the way it goes.
        public static Quaternion OnWall(Vector3 normal, Vector3 face)
        {
            face -= normal * Vector3.Dot(face, normal);
            return Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.up, normal);
        }
    }
}
