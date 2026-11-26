using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Where a foot can stand. A jointed leg (<see cref="SpiderLeg"/>, the spider: <see cref="Target"/>): every surface
    /// in reach round its rest spot (on the body as it will be when the foot lands), kept in the leg's own sector round
    /// the body, reachable without the leg going through a house or into its neighbours; the nearest to the spot wins. A
    /// stepping foot (the centipede: <see cref="Below"/>): the surface straight under its rest spot.
    /// </summary>
    public static class FootholdUseCase
    {
        public const float STRIDE = 1.9f;          // m, how far ahead a landing spot is foreseen, a share of it
        public const float SECTOR = 6f;            // deg a landing spot may lie off its rest bearing from the hip
        public const float HIT_SECTOR = 12f;       // deg more a found spot may lie off the rest bearing than SECTOR
        public const float MIN_SPAN = 0.5f;        // share of a leg's reach a foot stands off its hip at least
        public const int WIDE_YAW = 60;            // deg either side of its bearing a leg feels round for a hold
        public const int WIDE_STEP = 10;
        public const float LOOSE_SECTOR = 55f;     // deg off its rest bearing a hold found so may lie
        public const float LOOSE_SPAN = 0.45f;     // share of its reach a hold found so may be off the hip, at least
        public const float RISE = 50f, FRONT_RISE = 70f;   // deg above its hip a foot may stand at most (front legs higher)
        public const float OWN_SIDE = 0.3f;        // m off the body's middle on its own side a foot stands at least

        private static readonly float[] YAWS = { 0f, -10f, 10f };                 // deg off the leg's bearing
        private static readonly float[] TILTS = { 0f, -20f, 25f, -40f, 50f, -60f, 75f, 100f };  // deg up (or down: a roof falling away) off the line to the spot
        private static readonly float[] SPOTS_OUT = { 1f, 1.2f, 0.8f, 0.6f };      // share of the way out to the spot

        /// <summary>
        /// The spot a foot wants to be on <paramref name="ahead"/> s from now: its rest spot (and this step's jitter,
        /// kept within <see cref="SECTOR"/> of the rest bearing from the hip, so the feet keep their order round the
        /// body) on the body as it will be then (walking and turning on). Found along the line from the hip out to it
        /// (catches a wall the leg reaches out to), else straight down from it, else round the edge under it;
        /// <paramref name="thorough"/>: else all round within reach. <see cref="SpiderFootholdSearch.lastLoose"/> tells
        /// whether only that wide search found it.
        /// </summary>
        internal static bool Target(SpiderBodyState s, SpiderFootholdSearch search, SpiderLeg leg, float ahead, out Vector3 at, out Vector3 normal,
            bool thorough = false)
        {
            search.lastLoose = false;
            search.wallPrefer = s.wallDistance < float.MaxValue && leg.RestLocal.z > 1f;
            search.wallPreferNormal = s.wallNormal;
            // Where the body will be.
            // Turning on about its up only: a tilt (onto a wall, over a ridge) comes and goes, foreseeing it threw feet
            // under the body.
            float yaw = Vector3.Dot(s.spin, s.up);
            float turn = Mathf.Clamp(yaw * ahead * Mathf.Rad2Deg, -45f, 45f);
            Quaternion rotation = Quaternion.AngleAxis(turn, s.up) * s.root.rotation;
            Vector3 position = s.root.position + Vector3.ClampMagnitude(Vector3.ProjectOnPlane(s.velocity, s.up) * ahead, STRIDE * 1.5f);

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
            search.found.Clear();
            Vector3 side = Vector3.Cross(dir, up).normalized;
            for (int y0 = 0; y0 < YAWS.Length; y0++)
            {
                Vector3 along = Quaternion.AngleAxis(YAWS[y0], up) * dir;
                for (int t = 0; t < TILTS.Length; t++)
                {
                    float tilt = TILTS[t];
                    Vector3 ray = Vector3.RotateTowards(along, tilt >= 0f ? up : -up, Mathf.Abs(tilt) * Mathf.Deg2Rad, 0f);
                    if (SurfaceWalkUseCase.Cast(s.hits, hip, ray, leg.Reach + 0.6f, out RaycastHit hit)
                        && (tilt <= 0f || Vector3.Dot(hit.normal, up) > 0.5f || SurfaceWalkUseCase.Broad(s.hits, hip, ray, side, hit.distance)))
                        Consider(search, leg, hip, rotation, rest, hit);
                }
            }
            for (int k = 0; k < SPOTS_OUT.Length; k++)
            {
                Vector3 spot = hip + (rest - hip) * SPOTS_OUT[k] + up * (y * (1f - SPOTS_OUT[k]));
                if (SurfaceWalkUseCase.Cast(s.hits, spot + up * (SpiderTuning.BodyHeight * 1.2f), -up, SpiderTuning.BodyHeight * 4.5f, out RaycastHit down))
                    Consider(search, leg, hip, rotation, rest, down);
            }
            if (SurfaceWalkUseCase.Cast(s.hits, rest - up * (SpiderTuning.BodyHeight * 0.8f), (position - up * SpiderTuning.BodyHeight - rest).normalized, 3f,
                    out RaycastHit edge))
                Consider(search, leg, hip, rotation, rest, edge);

            if (Pick(search, leg, hip, legOut, up, out at, out normal))
                return true;

            // Nothing round its spot (the user: on a small house the feet hung in the air though there was room): it
            // feels all round within reach - rays from the hip fanned wide either side of its bearing and from steeply
            // down to well up (the walls beside and below, both slopes of a roof, an eave, the ground round a small
            // house), and straight down from spots round the hip - and takes the nearest it can stand on, wandering off
            // its bearing if it must. It hangs only when there is truly nothing.
            if (thorough)
            {
                search.found.Clear();
                search.loose = true;
                Vector3 flatOut = Vector3.ProjectOnPlane(legOut, up).normalized;
                for (int a = -WIDE_YAW; a <= WIDE_YAW; a += WIDE_STEP)
                {
                    Vector3 across = Quaternion.AngleAxis(a, up) * flatOut;
                    for (int e = -88; e <= 70; e += 12)
                    {
                        Vector3 ray = Vector3.RotateTowards(across, e >= 0 ? up : -up, Mathf.Abs(e) * Mathf.Deg2Rad, 0f);
                        if (SurfaceWalkUseCase.Cast(s.hits, hip, ray, leg.Reach + 0.3f, out RaycastHit hit))
                            Consider(search, leg, hip, rotation, rest, hit);
                    }
                    for (float r = 2.2f; r <= leg.Reach; r += 1.1f)
                        if (SurfaceWalkUseCase.Cast(s.hits, hip + across * r + up * 1.5f, -up, leg.Reach + 1.5f, out RaycastHit down))
                            Consider(search, leg, hip, rotation, rest, down);
                }
                search.loose = false;
                if (Pick(search, leg, hip, legOut, up, out at, out normal))
                {
                    search.lastLoose = true;
                    return true;
                }
            }
            at = rest;
            normal = up;
            return false;
        }

        /// <summary>
        /// A spot a foot can stand on: in the leg's reach, not tucked in at the hip (the leg would fold up), and on the
        /// leg's own bearing from the hip, give or take (not under the body or in a neighbour's way: the legs crossed);
        /// <paramref name="loose"/>: the wide search's looser bounds.
        /// </summary>
        public static bool Fits(Vector3 hipLocal, Vector3 restLocal, Vector3 restDir, float legReach, Vector3 hip, Quaternion body, Vector3 point, bool loose)
        {
            float span = (point - hip).magnitude;
            if (span > legReach + 0.3f || span < legReach * (loose ? LOOSE_SPAN : MIN_SPAN))
                return false;
            Vector3 local = Quaternion.Inverse(body) * (point - hip);
            // Not steeply above its hip: from a foot nearly over the hip the knee folds over the body to the other side
            // (the user: the legs crossed). A front leg may reach higher, up a wall ahead.
            float rise = Mathf.Asin(Mathf.Clamp(local.y / Mathf.Max(span, 1e-3f), -1f, 1f)) * Mathf.Rad2Deg;
            // On its own side of the body (the wide search let a front foot land across the middle, ahead).
            if ((hipLocal.x + local.x) * Mathf.Sign(hipLocal.x) < OWN_SIDE)
                return false;
            if (rise > (restLocal.z > 1f ? FRONT_RISE : RISE))
                return false;
            local.y = 0f;
            return local.sqrMagnitude < 0.25f || Vector3.Angle(local, restDir) <= (loose ? LOOSE_SECTOR : SECTOR + HIT_SECTOR);
        }

        /// <summary>
        /// How near a found spot is to the rest spot (lower is better); a front foot with a wall ahead
        /// (<paramref name="wallPrefer"/>) puts spots on that wall first.
        /// </summary>
        public static float Score(Vector3 point, Vector3 normal, Vector3 rest, bool wallPrefer, Vector3 wallNormal)
        {
            float score = (point - rest).sqrMagnitude;
            if (wallPrefer && Vector3.Dot(normal, wallNormal) > 0.7f)
                score *= 0.15f; // a front foot with a wall ahead: up onto the wall first
            return score;
        }

        private static void Consider(SpiderFootholdSearch search, SpiderLeg leg, Vector3 hip, Quaternion body, Vector3 rest, RaycastHit hit)
        {
            if (!Fits(leg.HipLocal, leg.RestLocal, leg.RestDir, leg.Reach, hip, body, hit.point, search.loose))
                return;
            float score = Score(hit.point, hit.normal, rest, search.wallPrefer, search.wallPreferNormal);
            search.found.Add(new SpiderFootholdSearch.Found { Point = hit.point, Normal = hit.normal, Score = score });
        }

        // A spot the leg reaches with its plain bend first (a knee swung round a wall comes near its neighbours), then
        // any clear bend; one whose leg keeps off its neighbours' bones first (the user: the legs tangled), then any.
        private static bool Pick(SpiderFootholdSearch search, SpiderLeg leg, Vector3 hip, Vector3 legOut, Vector3 up, out Vector3 at, out Vector3 normal)
        {
            search.found.Sort((a, b) => a.Score.CompareTo(b.Score));
            for (int pass = 0; pass < 4; pass++)
            for (int i = 0; i < search.found.Count; i++)
            {
                SpiderFootholdSearch.Found f = search.found[i];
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

        // The leg from hip to a foot at foot (its plain bend) would come near a neighbour's bones on its side - or the
        // foot onto a neighbour's foot (the user: feet ran together and the legs crossed).
        private static bool Tangles(SpiderLeg leg, Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up)
        {
            Vector3 end = leg.PlainKnee(hip, ankle, legOut, up, out Vector3 knee);
            return leg.NearNeighbours(hip, knee, end) || leg.NearNeighbourFeet(ankle);
        }

        /// <summary>
        /// The spot a stepping foot wants: out at its rest place on side <paramref name="sx"/> (and <paramref name="lead"/>
        /// on) and down onto the surface there (the wall, on a wall); in the air under the rest place when there is none.
        /// </summary>
        public static Vector3 Below(RaycastHit[] hits, in LegStride stride, Transform root, float sx, float taper, Vector3 lead, out bool found)
        {
            Vector3 rest = root.TransformPoint(new Vector3(stride.spread * sx * taper, 0f, 0f)) + lead;
            Vector3 up = root.up;
            if (SurfaceWalkUseCase.Cast(hits, rest + up * (stride.height * stride.size), -up, stride.height * stride.size * 3f, out RaycastHit hit))
            {
                found = true;
                return hit.point;
            }
            found = false;
            return rest - up * (stride.height * stride.size);
        }
    }
}
