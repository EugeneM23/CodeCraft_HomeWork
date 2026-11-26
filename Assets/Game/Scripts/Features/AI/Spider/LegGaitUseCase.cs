using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Leg gaits of the many-legged bosses, one UseCase for both walks:
    /// <list type="bullet">
    /// <item>jointed legs (<see cref="SpiderLeg"/>, the spider): each leg on its own (the user: reach further, hold on
    /// longer, not one set formation) - a planted foot stays put until it is strained (left far behind, swept to the edge
    /// of its sector, at the end of its reach, or its leg goes through a house) and only then lifts, the most strained
    /// first, while few are up and not next to a neighbour in the air; it lands well ahead, where its rest spot is going,
    /// a little off it each time;</item>
    /// <item>stepping feet (<see cref="SteppingFoot"/>, the centipede): a foot stays where it was put while the body
    /// slides on; once its spot has drifted too far it steps - lifted in an arc onto the surface under its rest spot - not
    /// while its neighbours step (<see cref="LegStride"/> sets the numbers).</item>
    /// </list>
    /// </summary>
    public static class LegGaitUseCase
    {
        public const float JITTER_ALONG = 0.3f;    // m a foot lands off its rest spot along the leg, at most (the user: not always the same spot)
        public const float JITTER_ACROSS = 0.12f;  // m across the leg, towards a neighbour: kept small
        public const float RETARGET_SPEED = 6f;    // m/s a flying foot's aim may move (the body turned meanwhile)
        public const float REST_SETTLE = 0.3f;     // m, standing still it tidies feet further off than this
        public const float LEAD_SECTOR = 16f;      // deg ahead of its rest bearing a foot may land, the most
        public const float MIN_STANCE = 0.3f;      // s a foot stands at least once set down
        public const float BLOCKED_STEP = 0.05f;    // s a leg may stay through a house with every bend before it steps anew (0.25 at 2.6 m/s let it go 1.4 m deep at a run)
        public const float CROWDED_STEP = 0.25f;   // s a leg may crowd a neighbour with every bend before it steps anew
        public const float ORDER_GAP = 6f;         // deg a foot keeps behind the bearing of the foot ahead of it on its side (the feet's order, front to back)
        public const float ORDER_URGENT = 2f;      // deg: closer than this it steps at once, whatever

        /// <summary>
        /// This frame's stepping decisions: flying feet re-aimed, hanging feet grab a hold, the most strained planted
        /// foot lifted; standing about (not piloted), now and then a foot shifted (the user: idle motions).
        /// </summary>
        internal static void Walk(SpiderBodyState s, SpiderFootholdSearch search, SpiderLeg[] legs, float dt, int frame, float now)
        {
            int off = 0;
            for (int i = 0; i < legs.Length; i++)
                if (!legs[i].Planted)
                    off++;

            // Feet up at once: on the ground SpiderTuning.MaxOff (at a run short quick strides need it); on a house (up a
            // wall, on a roof) one fewer, so it holds on with five or more.
            int maxOff = MaxOff(s);
            bool still = s.velocity.sqrMagnitude < 0.09f && Mathf.Abs(s.turnRate) < 3f;
            s.stillFor = still ? s.stillFor + dt : 0f;
            int worst = -1;
            float worstStrain = 1f;
            for (int i = 0; i < legs.Length; i++)
            {
                SpiderLeg leg = legs[i];
                if (leg.Stepping)
                {
                    // In the air: the aim follows where the rest spot is going (the body turned or slowed meanwhile). A leg
                    // that went through a house with every bend on its way (the body ran on and tilted onto the wall: the spot
                    // foreseen is no good now) looks again at once, however far through the swing.
                    bool blocked = leg.ThroughHouse;
                    if ((blocked || (leg.Progress < 0.75f && (frame + i) % 3 == 0))
                        && FootholdUseCase.Target(s, search, leg, Lead(s, leg, leg.Remaining), out Vector3 at, out Vector3 n))
                        leg.Retarget(at, n, RETARGET_SPEED);
                    continue;
                }
                if (!leg.Planted)
                {
                    // Hanging (no surface was in reach): it grabs one as soon as there is.
                    if (FootholdUseCase.Target(s, search, leg, 0f, out Vector3 at, out Vector3 n, (frame + i) % 4 == 0))
                    {
                        leg.Step(at, n, s.up, Outward(s, leg, at), Duration(leg.Foot, at));
                        leg.Loose = search.lastLoose;
                    }
                    else
                        leg.Dangle(InTheOpen(s, leg, Tucked(s.root, leg)), s.up, dt);
                    continue;
                }
                leg.PlantedFor += dt;
                float strain = Strain(s, leg, still, now);
                // Crowding a neighbour (its foot on the neighbour's, its bones against the neighbour's, or its foot swept
                // under the body to the other side) is as urgent as a torn foot: held by the rule of three up at a run, a
                // lagging foot ran into its neighbour and the legs crossed (the user).
                bool torn = Torn(s.root, leg);
                bool urgent = torn || leg.Blocked > BlockedFor(leg)
                              || (leg.PlantedFor >= MIN_STANCE && leg.Crowded(Vector3.Cross(s.up, s.root.forward).normalized))
                              || OrderGap(s, leg) < ORDER_URGENT;
                // Up on a house with no more feet to spare (it holds on with five): only a foot through the house or torn
                // off goes at once; one crowding a neighbour or out of order waits for a foot to come down.
                if (urgent && HoldsOn(off, maxOff) && !leg.ThroughHouse && !torn)
                    urgent = false;
                if (urgent)
                    strain += 10f;
                bool neighbourUp = (leg.Ahead != null && leg.Ahead.Stepping) || (leg.Behind != null && leg.Behind.Stepping);
                if (strain >= worstStrain && (urgent || (off < maxOff && !neighbourUp)))
                {
                    worst = i;
                    worstStrain = strain;
                }
            }
            if (worst >= 0)
                Lift(s, search, legs[worst]);

            // Standing about (idling on a house): now and then a foot is shifted a little (the user: idle motions). Not
            // while the player drives it: stopped between keys it looked like a foot feeling about, twitching.
            if (s.halted && !s.piloted && (s.fidget -= dt) <= 0f)
            {
                s.fidget = Random.Range(1.2f, 3f);
                SpiderLeg leg = legs[Random.Range(0, legs.Length)];
                if (leg.Planted && off < maxOff)
                    Lift(s, search, leg);
            }
        }

        /// <summary>
        /// A foot's bearing from its hip on the body's plane, forward of straight out positive (deg): the order of the feet
        /// on a side goes by it, front to back.
        /// </summary>
        public static float FootBearing(SpiderBodyState s, SpiderLeg leg, Vector3 foot)
        {
            Transform root = s.root;
            Vector3 d = Vector3.ProjectOnPlane(foot - root.TransformPoint(leg.HipLocal), s.up);
            return Mathf.Atan2(Vector3.Dot(d, root.forward), Mathf.Abs(Vector3.Dot(d, root.right))) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// How near (deg) a planted foot has come to a planted neighbour on its side where it is the one that drifted off its
        /// rest bearing the more (turning on the spot the feet of a side sweep round together, forward on one side, back on
        /// the other): that foot is the one to step. MaxValue: no such neighbour.
        /// </summary>
        public static float OrderGap(SpiderBodyState s, SpiderLeg leg)
        {
            if (!leg.Planted)
                return float.MaxValue;
            float own = FootBearing(s, leg, leg.Foot);
            float drift = Mathf.Abs(own - RestBearing(s, leg));
            float gap = float.MaxValue;
            SpiderLeg behind = leg.Behind, ahead = leg.Ahead;
            if (behind != null && behind.Planted)
            {
                float b = FootBearing(s, behind, behind.Foot);
                if (drift >= Mathf.Abs(b - RestBearing(s, behind)))
                    gap = Mathf.Min(gap, own - b);
            }
            if (ahead != null && ahead.Planted)
            {
                float a = FootBearing(s, ahead, ahead.Foot);
                if (drift >= Mathf.Abs(a - RestBearing(s, ahead)))
                    gap = Mathf.Min(gap, a - own);
            }
            return gap;
        }

        private static float RestBearing(SpiderBodyState s, SpiderLeg leg) => FootBearing(s, leg, s.root.TransformPoint(leg.RestLocal));

        /// <summary>A landing spot keeps <see cref="ORDER_GAP"/> off the planted feet either side of it on its side, in their order.</summary>
        public static bool BetweenNeighbours(SpiderBodyState s, SpiderLeg leg, Vector3 at)
        {
            float b = FootBearing(s, leg, at);
            SpiderLeg ahead = leg.Ahead, behind = leg.Behind;
            return (ahead == null || !ahead.Planted || b <= FootBearing(s, ahead, ahead.Foot) - ORDER_GAP)
                   && (behind == null || !behind.Planted || b >= FootBearing(s, behind, behind.Foot) + ORDER_GAP);
        }

        /// <summary>
        /// A wall ahead will have the body turned up onto it within a step's time, and then no bend of this planted leg
        /// reaches its foot clear of the house.
        /// </summary>
        public static bool WallComing(SpiderBodyState s, SpiderLeg leg)
        {
            if (s.wallDistance == float.MaxValue || !leg.Planted)
                return false;
            SpiderBodyUseCase.Foresee(s, SpiderTuning.StepMax, out Vector3 position, out Quaternion rotation);
            Vector3 up = rotation * Vector3.up;
            if (Vector3.Dot(up, s.up) > WALL_COMING_TILT)
                return false; // not turning up onto it yet
            leg.SetBodyForward(rotation * Vector3.forward);
            return !leg.CanReach(position + rotation * leg.HipLocal, leg.Foot + leg.Normal * FootholdUseCase.ANKLE_UP,
                rotation * leg.RestDir, up);
        }

        public const float WALL_COMING_TILT = 0.97f;   // cos of the tilt onto a wall ahead from which the planted legs are looked at

        /// <summary>Up on a house (a cap under the ground's) with <paramref name="off"/> feet already up to that cap: no more go.</summary>
        public static bool HoldsOn(int off, int maxOff) => maxOff < SpiderTuning.MaxOff && off >= maxOff;

        /// <summary>Seconds a leg with no clear bend holds on: through a house <see cref="BLOCKED_STEP"/>, crowding a neighbour <see cref="CROWDED_STEP"/>.</summary>
        public static float BlockedFor(SpiderLeg leg) => leg.ThroughHouse ? BLOCKED_STEP : CROWDED_STEP;

        /// <summary>Feet that may be up at once: <see cref="SpiderTuning.MaxOff"/> on the ground, one fewer up on a house (a wall, a roof).</summary>
        public static int MaxOff(SpiderBodyState s) =>
            s.up.y < 0.85f || SpiderSteerUseCase.OnHouse(s.root.position.y, s.groundY, s.up) ? Mathf.Max(1, SpiderTuning.MaxOff - 1) : SpiderTuning.MaxOff;

        /// <summary>How strained a planted foot is, 1 and over: it should lift.</summary>
        internal static float Strain(SpiderBodyState s, SpiderLeg leg, bool still, float now)
        {
            // Just set down: it holds a moment whatever (the user: a foot kept looking for a hold and twitched). Torn
            // off or through a house it still goes at once (Walk adds that).
            if (leg.PlantedFor < MIN_STANCE)
                return 0f;
            Transform root = s.root;
            Vector3 hip = root.TransformPoint(leg.HipLocal);
            Vector3 local = root.InverseTransformPoint(leg.Foot) - leg.HipLocal;
            local.y = 0f;
            float bearing = local.sqrMagnitude > 1e-4f ? Vector3.Angle(local, leg.RestDir) : 0f;
            float behind = Vector3.ProjectOnPlane(root.TransformPoint(leg.RestLocal + leg.Jitter) - leg.Foot, s.up).magnitude;
            // On a hold found far off its bearing (the wide search) it is judged by that search's own bounds, or it
            // lifted the moment it landed, found the same hold again and set it back down.
            float astray = leg.Loose ? FootholdUseCase.LOOSE_SECTOR + 10f : SpiderTuning.Astray;
            float hold = leg.Loose ? SpiderTuning.Hold * 2f : SpiderTuning.Hold;
            float strain = Mathf.Max(behind / hold, bearing / astray, Vector3.Distance(hip, leg.Foot) / (leg.Reach + 0.1f));
            // Drifted onto a neighbour (turning on the spot at a run): it steps before the two cross.
            if (OrderGap(s, leg) < ORDER_GAP)
                strain = Mathf.Max(strain, 1f);
            // A wall ahead within its reach (the user: it should set its feet on the house before its body gets there): a
            // front foot not on it yet goes up onto it now.
            if (WallCalls(s, leg, hip, now))
            {
                leg.WallTry = now;
                strain = Mathf.Max(strain, 1f);
            }
            // A wall coming: by the time it could step, the body will be turned up onto the wall; a foot whose leg would then
            // go through the house steps now, while it still has a clear way (SpiderBodyUseCase.Foresee).
            if (strain < 1f && WallComing(s, leg))
                strain = 1f;
            // Standing still a while: feet far off their spots are tidied in.
            if (still && s.stillFor > 0.6f && !s.halted && !leg.Loose && behind > REST_SETTLE * 2f)
                strain = Mathf.Max(strain, 1f);
            return strain;
        }

        /// <summary>
        /// Lifts a foot to land well ahead, a little off its rest spot (the user: not always the same spot): along the
        /// leg mostly, hardly towards the neighbours; never further ahead round the body than <see cref="LEAD_SECTOR"/>.
        /// </summary>
        internal static void Lift(SpiderBodyState s, SpiderFootholdSearch search, SpiderLeg leg)
        {
            leg.Jitter = leg.RestDir * Random.Range(-JITTER_ALONG, JITTER_ALONG)
                         + Vector3.Cross(Vector3.up, leg.RestDir) * Random.Range(-JITTER_ACROSS, JITTER_ACROSS);
            float swing = SpiderTuning.StepMax * 0.6f;
            float ahead = Lead(s, leg, swing);
            Vector3 at = default, normal = default;
            bool found = false;
            for (int tries = 0; tries < 3; tries++, ahead *= 0.5f)
            {
                found = FootholdUseCase.Target(s, search, leg, ahead, out at, out normal);
                Vector3 local = s.root.InverseTransformPoint(at) - leg.HipLocal;
                local.y = 0f;
                if (!found || local.sqrMagnitude < 1e-4f || (Vector3.Angle(local, leg.RestDir) <= LEAD_SECTOR && BetweenNeighbours(s, leg, at)))
                    break;
            }
            if (!found) // nothing round its spot: it feels all round (Target, thorough)
                found = FootholdUseCase.Target(s, search, leg, Lead(s, leg, swing) * 0.5f, out at, out normal, true);
            float duration = Duration(leg.Foot, at);
            if (found)
            {
                if (!leg.Planted || Vector3.Distance(leg.Foot, at) > 0.15f)
                {
                    leg.Step(at, normal, s.up, Outward(s, leg, at), duration);
                    leg.Loose = search.lastLoose;
                }
                else
                {
                    // Its own spot is still the best there is: it stays, and is not asked again for a while.
                    leg.PlantedFor = 0f;
                    leg.Loose = search.lastLoose;
                }
            }
            else if (leg.Planted && !Torn(s.root, leg) && leg.Blocked <= BlockedFor(leg))
                leg.PlantedFor = 0f; // nothing better: it keeps what it stands on (lifted into the air it hung, looked, stepped back - the twitching)
            else // nothing to stand on: it still swings (no snap), to hang in the air where the spot would be
                leg.Step(InTheOpen(s, leg, Tucked(s.root, leg)), normal, s.up, Outward(s, leg, at), duration, false);
        }

        /// <summary>Every foot set down where it finds a hold (spawned), else held at its rest spot in the air.</summary>
        internal static void PlantAll(SpiderBodyState s, SpiderFootholdSearch search, SpiderLeg[] legs)
        {
            for (int i = 0; i < legs.Length; i++)
            {
                SpiderLeg leg = legs[i];
                if (FootholdUseCase.Target(s, search, leg, 0f, out Vector3 at, out Vector3 normal))
                {
                    leg.Foot = at;
                    leg.Normal = normal;
                    leg.Planted = true;
                }
                else
                {
                    leg.Foot = s.root.TransformPoint(leg.RestLocal);
                    leg.Normal = s.up;
                }
            }
        }

        /// <summary>Seconds ahead to aim a foot: it lands SpiderTuning.LandAhead before its rest spot, the swing's time on top.</summary>
        internal static float Lead(SpiderBodyState s, SpiderLeg leg, float swing) => LeadFor(RestVelocity(s, leg.RestLocal).magnitude, swing);

        /// <summary><see cref="Lead"/> for a rest spot moving at <paramref name="speed"/> m/s.</summary>
        public static float LeadFor(float speed, float swing) => swing + (speed > 0.3f ? Mathf.Min(SpiderTuning.LandAhead / speed, 1.2f) : 0f);

        /// <summary>How long a step from <paramref name="from"/> to <paramref name="to"/> takes.</summary>
        public static float Duration(Vector3 from, Vector3 to) =>
            Mathf.Clamp(Vector3.Distance(from, to) / SpiderTuning.FootSpeed, SpiderTuning.StepMin, SpiderTuning.StepMax);

        /// <summary>
        /// Where a foot with nothing to stand on is held: drawn in towards the body and a little down, as a spider curls
        /// a leg it does not use (held out at its rest spot it stuck stiffly into the air off a wall).
        /// </summary>
        internal static Vector3 Tucked(Transform root, SpiderLeg leg) => root.TransformPoint(leg.HipLocal + leg.RestDir * 2f + Vector3.down * 1.6f);

        /// <summary>A point in the air for a hanging foot, short of any wall between the hip and it (it hung inside the house).</summary>
        internal static Vector3 InTheOpen(SpiderBodyState s, SpiderLeg leg, Vector3 at)
        {
            Vector3 hip = s.root.TransformPoint(leg.HipLocal);
            Vector3 span = at - hip;
            float length = span.magnitude;
            if (length > 1e-3f && SurfaceWalkUseCase.Cast(s.hits, hip, span / length, length, out RaycastHit hit))
            {
                // A wall right at the hip: the leg is held folded up and out off it instead (it hung under the body).
                if (hit.distance < leg.Reach * FootholdUseCase.MIN_SPAN)
                    return hip + (s.up * 1.6f + s.root.TransformDirection(leg.RestDir) * 1.2f);
                return hit.point - span / length * 0.4f + hit.normal * 0.2f;
            }
            return at;
        }

        /// <summary>The swing bows out away from the hip, on the plane it stands on.</summary>
        public static Vector3 Outward(Vector3 hip, Vector3 foot, Vector3 at, Vector3 up)
        {
            Vector3 outward = Vector3.ProjectOnPlane((foot + at) * 0.5f - hip, up);
            return outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.zero;
        }

        /// <summary>How fast a rest spot (in the body's space) moves over the surface (the body walking and turning).</summary>
        public static Vector3 RestVelocity(SpiderBodyState s, Vector3 restLocal)
        {
            Vector3 r = s.root.TransformPoint(restLocal) - s.root.position;
            return Vector3.ProjectOnPlane(s.velocity + Vector3.Cross(s.spin, r), s.up);
        }

        /// <summary>A foot past its leg's reach from the hip: it goes now, whatever the others do.</summary>
        public static bool Torn(Vector3 hip, Vector3 foot, float reach) => Vector3.Distance(hip, foot) > reach + 0.2f;

        /// <summary>
        /// A front leg, a wall ahead within its reach and the foot not on that wall yet (and not tried within the last
        /// second): it should go up onto it now.
        /// </summary>
        public static bool WallCalls(SpiderBodyState s, Vector3 restLocal, Vector3 footNormal, float reach, float wallTry, Vector3 hip, float now) =>
            s.wallDistance < float.MaxValue && restLocal.z > 1f && Vector3.Dot(footNormal, s.wallNormal) < 0.6f
            && Vector3.Distance(hip, s.wallPoint) < reach * 0.9f && now - wallTry > 1f;

        /// <summary>How many feet stand, swing and hang.</summary>
        public static void CountLegs(SpiderLeg[] legs, out int planted, out int stepping, out int hanging)
        {
            planted = stepping = hanging = 0;
            if (legs == null)
                return;
            foreach (SpiderLeg leg in legs)
                if (leg.Planted)
                    planted++;
                else if (leg.Stepping)
                    stepping++;
                else
                    hanging++;
        }

        private static Vector3 Outward(SpiderBodyState s, SpiderLeg leg, Vector3 at) => Outward(s.root.TransformPoint(leg.HipLocal), leg.Foot, at, s.up);

        private static bool Torn(Transform root, SpiderLeg leg) => Torn(root.TransformPoint(leg.HipLocal), leg.Foot, leg.Reach);

        private static bool WallCalls(SpiderBodyState s, SpiderLeg leg, Vector3 hip, float now) =>
            WallCalls(s, leg.RestLocal, leg.Normal, leg.Reach, leg.WallTry, hip, now);

        // ---- Stepping feet ----

        /// <summary>
        /// One stepping foot of a body part at <paramref name="root"/> moving at <paramref name="velocity"/>, on its side
        /// <paramref name="sx"/> (-1, 1): set down on its first frame, carried on its arc, or lifted when its spot drifted
        /// past <see cref="LegStride.stepDistance"/> - and not with the foot <paramref name="across"/> nor the neighbours
        /// <paramref name="ahead"/> and <paramref name="behind"/> on its side stepping (null: none there) - or far past it
        /// whatever they do.
        /// </summary>
        public static void Step(RaycastHit[] hits, in LegStride stride, SteppingFoot leg, SteppingFoot across, SteppingFoot ahead, SteppingFoot behind,
            Transform root, Vector3 velocity, float sx, float taper, float dt)
        {
            Vector3 up = root.up;
            Vector3 lead = velocity * (stride.stepTime * 1.5f);
            if (!leg.Started)
            {
                leg.Foot = FootholdUseCase.Below(hits, stride, root, sx, taper, Vector3.zero, out leg.Planted);
                leg.Started = true;
            }
            if (leg.Stepping)
            {
                leg.T += dt / stride.stepTime;
                float k = Mathf.Min(leg.T, 1f);
                leg.Foot = Vector3.Lerp(leg.From, leg.To, k) + leg.Up * (Mathf.Sin(k * Mathf.PI) * stride.stepHeight * stride.size);
                if (leg.T >= 1f)
                {
                    leg.Stepping = false;
                    leg.Foot = leg.To;
                }
            }
            else
            {
                Vector3 ideal = FootholdUseCase.Below(hits, stride, root, sx, taper, lead, out bool found);
                float far = Vector3.Distance(leg.Foot, ideal);
                // Stepping in a wave: not with the pair across, nor with the neighbours on this side.
                bool free = !across.Stepping && (ahead == null || !ahead.Stepping) && (behind == null || !behind.Stepping);
                if (!leg.Planted || far > stride.stepDistance * stride.size * 2.5f || (far > stride.stepDistance * stride.size && free))
                {
                    leg.From = leg.Foot;
                    leg.To = ideal;
                    leg.Up = up;
                    leg.T = 0f;
                    leg.Stepping = true;
                    leg.Planted = found;
                }
            }
        }

        /// <summary>A stepping foot's hip on its side of the body part and the knee raised over the middle of hip and foot, a little out.</summary>
        public static void Joints(in LegStride stride, Transform root, float sx, float taper, Vector3 foot, out Vector3 hip, out Vector3 knee)
        {
            Vector3 up = root.up;
            hip = root.TransformPoint(new Vector3(stride.hipOut * sx * taper, 0f, 0f));
            Vector3 mid = (hip + foot) * 0.5f;
            knee = mid + up * (stride.kneeRise * stride.size * taper) + (mid - root.position).normalized * (stride.kneeOut * stride.size);
        }

        /// <summary>
        /// A leg piece from a to b (its box runs one unit along its local z): its rotation and its z scale under a parent
        /// scaled by <paramref name="parentScaleZ"/>. False: too short to place.
        /// </summary>
        public static bool PartPose(Vector3 a, Vector3 b, Vector3 up, float parentScaleZ, out Quaternion rotation, out float scaleZ)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f)
            {
                rotation = default;
                scaleZ = 0f;
                return false;
            }
            rotation = Quaternion.LookRotation(d / length, up);
            scaleZ = length / Mathf.Max(parentScaleZ, 1e-4f);
            return true;
        }
    }
}
