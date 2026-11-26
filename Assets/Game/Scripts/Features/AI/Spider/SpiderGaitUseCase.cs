using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The gait of <see cref="SpiderBoss"/>: each leg on its own (the user: reach further, hold on longer, not one set
    /// formation) - a planted foot stays put until it is strained (left far behind, swept to the edge of its sector, at
    /// the end of its reach, or its leg goes through a house) and only then lifts, the most strained first, while few are
    /// up and not next to a neighbour in the air; it lands well ahead, where its rest spot is going, a little off it each
    /// time.
    /// </summary>
    public static class SpiderGaitUseCase
    {
        public const float JITTER_ALONG = 0.3f;    // m a foot lands off its rest spot along the leg, at most (the user: not always the same spot)
        public const float JITTER_ACROSS = 0.12f;  // m across the leg, towards a neighbour: kept small
        public const float RETARGET_SPEED = 6f;    // m/s a flying foot's aim may move (the body turned meanwhile)
        public const float REST_SETTLE = 0.3f;     // m, standing still it tidies feet further off than this
        public const float LEAD_SECTOR = 16f;      // deg ahead of its rest bearing a foot may land, the most
        public const float MIN_STANCE = 0.3f;      // s a foot stands at least once set down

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

            bool still = s.velocity.sqrMagnitude < 0.09f && Mathf.Abs(s.turnRate) < 3f;
            s.stillFor = still ? s.stillFor + dt : 0f;
            int worst = -1;
            float worstStrain = 1f;
            for (int i = 0; i < legs.Length; i++)
            {
                SpiderLeg leg = legs[i];
                if (leg.Stepping)
                {
                    // In the air: the aim follows where the rest spot is going (the body turned or slowed meanwhile).
                    if (leg.Progress < 0.75f && (frame + i) % 3 == 0
                        && SpiderFootholdUseCase.Target(s, search, leg, Lead(s, leg, leg.Remaining), out Vector3 at, out Vector3 n))
                        leg.Retarget(at, n, RETARGET_SPEED);
                    continue;
                }
                if (!leg.Planted)
                {
                    // Hanging (no surface was in reach): it grabs one as soon as there is.
                    if (SpiderFootholdUseCase.Target(s, search, leg, 0f, out Vector3 at, out Vector3 n, (frame + i) % 4 == 0))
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
                bool urgent = Torn(s.root, leg) || leg.Blocked > 0.25f
                              || (leg.PlantedFor >= MIN_STANCE && leg.Crowded(Vector3.Cross(s.up, s.root.forward).normalized));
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
                Lift(s, search, legs[worst]);

            // Standing about (idling on a house): now and then a foot is shifted a little (the user: idle motions). Not
            // while the player drives it: stopped between keys it looked like a foot feeling about, twitching.
            if (s.halted && !s.piloted && (s.fidget -= dt) <= 0f)
            {
                s.fidget = Random.Range(1.2f, 3f);
                SpiderLeg leg = legs[Random.Range(0, legs.Length)];
                if (leg.Planted && off < SpiderTuning.MaxOff)
                    Lift(s, search, leg);
            }
        }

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
            float astray = leg.Loose ? SpiderFootholdUseCase.LOOSE_SECTOR + 10f : SpiderTuning.Astray;
            float hold = leg.Loose ? SpiderTuning.Hold * 2f : SpiderTuning.Hold;
            float strain = Mathf.Max(behind / hold, bearing / astray, Vector3.Distance(hip, leg.Foot) / (leg.Reach + 0.1f));
            // A wall ahead within its reach (the user: it should set its feet on the house before its body gets there): a
            // front foot not on it yet goes up onto it now.
            if (WallCalls(s, leg, hip, now))
            {
                leg.WallTry = now;
                strain = Mathf.Max(strain, 1f);
            }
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
                found = SpiderFootholdUseCase.Target(s, search, leg, ahead, out at, out normal);
                Vector3 local = s.root.InverseTransformPoint(at) - leg.HipLocal;
                local.y = 0f;
                if (!found || local.sqrMagnitude < 1e-4f || Vector3.Angle(local, leg.RestDir) <= LEAD_SECTOR)
                    break;
            }
            if (!found) // nothing round its spot: it feels all round (Target, thorough)
                found = SpiderFootholdUseCase.Target(s, search, leg, Lead(s, leg, swing) * 0.5f, out at, out normal, true);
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
            else if (leg.Planted && !Torn(s.root, leg) && leg.Blocked <= 0.25f)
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
                if (SpiderFootholdUseCase.Target(s, search, leg, 0f, out Vector3 at, out Vector3 normal))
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
            if (length > 1e-3f && SpiderSurfaceUseCase.Cast(s.hits, hip, span / length, length, out RaycastHit hit))
            {
                // A wall right at the hip: the leg is held folded up and out off it instead (it hung under the body).
                if (hit.distance < leg.Reach * SpiderFootholdUseCase.MIN_SPAN)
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
        internal static void CountLegs(SpiderLeg[] legs, out int planted, out int stepping, out int hanging)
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
    }
}
