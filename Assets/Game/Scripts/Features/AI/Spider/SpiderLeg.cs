using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// One leg of <see cref="SpiderBoss"/>: hip, femur, tibia and claw out of thin cubes, its lengths its own. The claw's tip is planted at a point
    /// a raycast found (ground, wall, roof) and stays there while the body walks on; the knee and ankle come from a
    /// 2-bone analytic IK (law of cosines), the claw itself points into the surface along its normal.
    /// <para>The knee bends in the leg's own upright plane (hip, foot and the body's up), so legs whose feet keep their
    /// order round the body never cross (the user: the legs tangled).</para>
    /// </summary>
    public sealed class SpiderLeg
    {
        // A widow's legs (the user: much longer, thin, no hair): long femur and tibia, a fine tip.
        private const float FEMUR_THICK = 0.15f;
        private const float TIBIA_THICK = 0.11f;
        private const float CLAW_THICK = 0.06f;
        private const float KNEE_KNOB = 0.18f;

        private readonly float _femurLength, _tibiaLength, _clawLength;

        /// <summary>Hip to ankle at full stretch: past this the foot is torn off and stepped anew.</summary>
        public float Reach { get; }

        public readonly Vector3 HipLocal;
        public readonly Vector3 RestLocal;

        /// <summary>The rest spot's bearing from the hip on the body's plane (body space, flat, unit).</summary>
        public readonly Vector3 RestDir;

        /// <summary>Where in the gait cycle (0..1) this foot lifts.</summary>
        public readonly float Phase;

        public Vector3 Foot;
        public Vector3 Normal = Vector3.up;
        public bool Planted;
        public bool Stepping;

        /// <summary>Its foot stands on a hold found only by the wide search (far off its bearing): judged more loosely, so it does not lift at once and look again (the twitching).</summary>
        public bool Loose;

        /// <summary>Seconds the foot has stood since it last landed.</summary>
        public float PlantedFor;

        /// <summary>When (Time.time) it was last called up onto a wall ahead: not again for a second.</summary>
        public float WallTry = -10f;

        private Vector3 _from, _to, _fromNormal, _toNormal, _outward;
        private float _t, _duration = 0.3f;
        private bool _land = true;
        private Vector3 _aim, _aimNormal;   // where the flying foot is heading now (Retarget)
        private float _aimSpeed;             // m/s its aim may move
        private Vector3 _hang;            // a hanging foot's drift, m/s
        private Vector3 _clawDir;
        private const float CLAW_TURN = 8f;     // rad/s the claw turns to its surface at most
        private float _arc = 1f;          // this step's arc, a share of the full one
        private const float FULL_STEP = 1.8f;   // m a step goes for the full arc
        private const float CORNER_LIFT = 0.8f; // m more arc for a step onto a surface square to the one it left
        private const float FULL_TIME = 0.33f;  // s a step takes for the full arc

        /// <summary>
        /// This step's offset of the foot's spot from its rest spot, in the body's space (the user: not always the same
        /// spot): drawn anew before each step, kept while the foot stands.
        /// </summary>
        public Vector3 Jitter;

        /// <summary>How far through its step the foot is, 0..1 (0 while it stands).</summary>
        public float Progress => Stepping ? Mathf.Clamp01(_t) : 0f;

        /// <summary>Seconds of this step still to go (0 while it stands).</summary>
        public float Remaining => Stepping ? Mathf.Max(0f, 1f - _t) * _duration : 0f;

        private readonly Transform _femur, _tibia, _claw, _knee, _ankle;

        /// <summary>Where its bones were put last (hip, knee, the tibia's end).</summary>
        public Vector3 HipAt, KneeAt, AnkleAt;

        public SpiderLeg(Transform parent, Vector3 hipLocal, Vector3 restLocal, float phase, Material material, Material claw,
            float femur, float tibia, float tip)
        {
            _femurLength = femur;
            _tibiaLength = tibia;
            _clawLength = tip;
            Reach = femur + tibia;
            HipLocal = hipLocal;
            RestLocal = restLocal;
            RestDir = new Vector3(restLocal.x - hipLocal.x, 0f, restLocal.z - hipLocal.z).normalized;
            Phase = phase;
            _sideSign = hipLocal.x >= 0f ? 1f : -1f;
            _bendSide = restLocal.z > 3f ? 1 : restLocal.z < -3f ? -1 : 0;
            _femur = Cube(parent, "Femur", material);
            _tibia = Cube(parent, "Tibia", material);
            _claw = Cube(parent, "Claw", claw);
            _knee = Cube(parent, "Knee", material);
            _ankle = Cube(parent, "Ankle", material);
            _knee.localScale = Vector3.one * KNEE_KNOB;
            _ankle.localScale = Vector3.one * (KNEE_KNOB * 0.7f);
        }

        /// <summary>
        /// Lifts the foot off and carries it in <paramref name="duration"/> s along an arc to <paramref name="to"/>,
        /// planted there on landing; the arc bows out along <paramref name="outward"/> (away from the hip) as well as up.
        /// </summary>
        public void Step(Vector3 to, Vector3 normal, Vector3 bodyUp, Vector3 outward, float duration, bool land = true)
        {
            _land = land;
            _hang = Vector3.zero;
            _outward = outward;
            _from = Foot;
            // A short step (tidying the feet, a slow walk) a lower, narrower arc: a full one in little time snapped.
            // And a quick one lower too (the lift's snap grows as the square of its speed).
            _arc = Mathf.Clamp(Vector3.Distance(Foot, to) / FULL_STEP, 0.4f, 1f) * Mathf.Clamp(duration * duration / (FULL_TIME * FULL_TIME), 0.45f, 1f);
            _fromNormal = Planted ? Normal : bodyUp;
            _to = to;
            _toNormal = normal;
            _aim = to;
            _aimNormal = normal;
            _t = 0f;
            _duration = Mathf.Max(duration, 0.05f);
            Stepping = true;
            Planted = false;
        }

        /// <summary>
        /// The landing spot moved (the body turned or sped up while the foot is in the air): the foot heads for the new
        /// one, its aim moving at most <paramref name="speed"/> m/s (no pop).
        /// </summary>
        public void Retarget(Vector3 to, Vector3 normal, float speed)
        {
            if (!Stepping)
                return;
            _aim = to;
            _aimNormal = normal;
            _aimSpeed = speed;
            _land = true; // a swing begun into thin air found something to land on
        }

        /// <summary>Moves a stepping foot on; true on the frame it lands.</summary>
        public bool Advance(float dt, float stepHeight, float sideArc, Vector3 bodyUp)
        {
            if (!Stepping)
                return false;
            _t += dt / _duration;
            // Towards the latest aim a little every frame (it is looked for every few frames: no jump when it moves), less
            // and less as the foot comes down: a landing spot still sliding after the body (at a run) made the foot meet the
            // surface at speed and stop dead (a pop).
            float settle = _throughHouse ? 1f : Mathf.Clamp01(1f - _t); // through a house: off to the new spot at full speed
            _to = Vector3.MoveTowards(_to, _aim, _aimSpeed * dt * settle);
            _toNormal = Vector3.RotateTowards(_toNormal, _aimNormal, _aimSpeed * dt * settle, 0f).normalized;
            if (_t >= 1f)
            {
                Foot = _to;
                Normal = _toNormal;
                Stepping = false;
                Planted = _land; // a swing into thin air ends hanging
                PlantedFor = 0f;
                return _land;
            }
            // Eased at both ends, along and up alike: the foot leaves and meets the surface with no kick.
            float s = Mathf.SmoothStep(0f, 1f, _t);
            // Up and over along the mean of the two surfaces and the body: a foot going from the ground onto a wall
            // swings out round the corner, not through it; it comes down onto the surface at the end, claw first.
            Vector3 lift = (_fromNormal + _toNormal + bodyUp).normalized;
            // And out to the side (the user: not only up - an arc): the foot swings wide of the hip and back in.
            float bow = Mathf.Sin(s * Mathf.PI) * _arc;
            // From one surface onto another (the ground onto a wall, a wall over the roof's edge) it swings higher, round the
            // corner: steps kept low on the flat for the run (no pops) cut through the house's corner.
            float corner = 1f - Vector3.Dot(_fromNormal, _toNormal);
            stepHeight += CORNER_LIFT * Mathf.Clamp01(corner);
            Foot = Vector3.Lerp(_from, _to, s) + lift * (bow * stepHeight) + _outward * (bow * sideArc);
            Normal = Vector3.Slerp(_fromNormal, _toNormal, s);
            return false;
        }

        /// <summary>Hangs the foot in the air (no surface in reach), not planted.</summary>
        public void Dangle(Vector3 at, Vector3 bodyUp, float dt)
        {
            Foot = Vector3.SmoothDamp(Foot, at, ref _hang, 0.2f, 12f, dt); // no snap from a swing into the hang
            Normal = bodyUp;
            Planted = false;
            Stepping = false;
        }

        /// <summary>IK: the cubes from the hip (on <paramref name="body"/>, the bobbing body) to the planted claw.</summary>
        public void Pose(Transform body, Vector3 bodyUp, float dt)
        {
            Vector3 hip = body.TransformPoint(HipLocal);
            Vector3 legOut = body.TransformDirection(RestDir);
            _bodyForward = body.forward;

            // The claw goes into the surface steeply: from the tip back out along the normal, leaning a little to the hip.
            Vector3 toHip = Vector3.ProjectOnPlane(hip - Foot, Normal);
            Vector3 clawWant = (Normal + (toHip.sqrMagnitude > 1e-4f ? toHip.normalized : Vector3.zero) * 0.15f).normalized; // near square to it: a leaning claw went into the next voxel step
            // Turning smoothly (a new surface's normal, the hip passing over the foot): the ankle never pops.
            _clawDir = _clawDir == Vector3.zero ? clawWant : Vector3.RotateTowards(_clawDir, clawWant, CLAW_TURN * dt, 0f);
            Vector3 clawDir = _clawDir;
            Vector3 ankle = Foot + clawDir * _clawLength;

            // Two bones, hip → ankle, the knee bending up (a spider's high knees) in the leg's own upright plane, never
            // towards a neighbour: always to the same hand of the hip → ankle line, turned with it about the plane's
            // axis, so it goes smoothly round as a foot reaches up a wall instead of flipping over to the other side.
            // Where that bend would put a bone through a house (the user: the legs went through the walls), the knee
            // swings round the hip → ankle line to the nearest clear side, smoothly.
            _poseDt = dt;
            _blockedBefore = _blockedFor;
            _blockedFor = 0f;
            _throughHouse = false;
            _shy = true;
            float want = ClearBend(hip, ankle, legOut, bodyUp, _bendWant);
            _shy = false;
            _bendWant = want;
            // Never the knee over on the other side of the body (a foot high up a wall, a swing over the top: the user saw
            // the legs cross): then it bends outward instead, turned to smoothly like any other bend.
            Solve(hip, ankle, legOut, bodyUp, want, out Vector3 kneeWant);
            Vector3 bodyRight = Vector3.Cross(bodyUp, _bodyForward);
            if (bodyRight.sqrMagnitude > 1e-4f && Vector3.Dot(kneeWant - hip, bodyRight.normalized) * _sideSign < -KNEE_OVER)
            {
                Vector3 span = ankle - hip;
                Vector3 plain = Vector3.ProjectOnPlane(Vector3.Cross(Vector3.Cross(legOut, bodyUp), span), span);
                Vector3 outward = Vector3.ProjectOnPlane(bodyRight.normalized * _sideSign + bodyUp * 0.3f, span);
                if (plain.sqrMagnitude > 1e-6f && outward.sqrMagnitude > 1e-6f)
                {
                    want = Vector3.SignedAngle(plain, outward, span);
                    _bendWant = want;
                }
            }
            _bend = Mathf.SmoothDampAngle(_bend, want, ref _bendSpeed, BEND_TIME, float.PositiveInfinity, dt);
            Vector3 tibiaEnd = Solve(hip, ankle, legOut, bodyUp, _bend, out Vector3 knee);

            Place(_femur, hip, knee, FEMUR_THICK, bodyUp);
            Place(_tibia, knee, tibiaEnd, TIBIA_THICK, bodyUp);
            // Out of reach (a long step, a foot torn away): the claw stretches to the tip, the tip stays on the surface.
            Place(_claw, tibiaEnd, Foot, CLAW_THICK, bodyUp);
            _knee.position = knee;
            _knee.rotation = body.rotation;
            _ankle.position = tibiaEnd;
            _ankle.rotation = body.rotation;
            HipAt = hip;
            KneeAt = knee;
            AnkleAt = tibiaEnd;
        }

        // ---- Keeping the bones out of the houses ----

        private static readonly float[] BENDS = { 0f, 30f, -30f, 60f, -60f };  // a front leg's knee forward, a back one's back (Clear)
        private static readonly float[] REACH_BENDS = { 0f, 30f, -30f };
        private const float BEND_TIME = 0.2f;    // s the knee takes to swing round to a clear side
        private float _bend, _bendWant, _bendSpeed, _poseDt, _blockedFor, _blockedBefore;
        private bool _shy;                  // posing: the neighbours count as in the way too
        private readonly float _sideSign;   // +1 a right leg, -1 a left one
        private readonly int _bendSide;     // +1 a front leg (its knee may swing forward), -1 a back one, 0 a middle one
        private Vector3 _bodyForward = Vector3.forward;   // the body's forward, as posed or as foreseen (SetBodyForward)
        private const float KNEE_OVER = 0.3f;   // m a knee may lean over to the other side of its hip, at most

        /// <summary>The body's forward the next clearance checks go by (the pose a step is aimed for).</summary>
        public void SetBodyForward(Vector3 forward) => _bodyForward = forward;

        /// <summary>Seconds the leg has gone through something with every bend of its knee (0 while one is clear).</summary>
        public float Blocked { get => _blockedFor; private set => _blockedFor = value; }

        /// <summary>It is <see cref="Blocked"/> by a house, not only by crowding a neighbour: every bend goes through a house.</summary>
        public bool ThroughHouse => _throughHouse;

        private bool _throughHouse;

        // The knee for a bend (deg about the hip → ankle line off the plain one); returns the tibia's end.
        private Vector3 Solve(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float bend, out Vector3 knee)
        {
            Vector3 span = ankle - hip;
            Vector3 pole = Vector3.Cross(Vector3.Cross(legOut, up), span);
            if (Mathf.Abs(bend) > 0.01f)
                pole = Quaternion.AngleAxis(bend, span) * pole;
            return SolveTwoBone(hip, ankle, _femurLength, _tibiaLength, pole, out knee);
        }

        // The bend nearest the plain one (the last one first, so it does not hop between two) whose femur and tibia
        // pass through nothing; the plain one when none is clear.
        private float ClearBend(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float last)
        {
            if (Clear(hip, ankle, legOut, up, 0f))
                return 0f;
            if (Mathf.Abs(last) > 0.01f && Clear(hip, ankle, legOut, up, last))
                return last;
            for (int i = 1; i < BENDS.Length; i++)
                if (Clear(hip, ankle, legOut, up, BENDS[i]))
                    return BENDS[i];
            _blockedFor = _blockedBefore + _poseDt; // no bend clear: the foot has to go (SpiderBoss steps it anew)
            // Through a house (not only crowding a neighbour): no bend is clear of the houses alone.
            bool shy = _shy;
            _shy = false;
            _throughHouse = true;
            for (int i = 0; i < BENDS.Length && _throughHouse; i++)
                _throughHouse = !Clear(hip, ankle, legOut, up, BENDS[i]);
            _shy = shy;
            return _throughHouse ? LeastDeep(hip, ankle, legOut, up, last) : 0f;
        }

        // No bend is clear (the body ran on past a house's corner): till the foot steps anew, the bend whose bones go the
        // least deep into the house (the plain one went straight through the corner, metres deep at a run). The last one
        // kept unless another is clearly shallower, so the knee does not hop between two.
        private float LeastDeep(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float last)
        {
            float best = Allowed(hip, ankle, legOut, up, last) ? BonesDeep(hip, ankle, legOut, up, last) - DEEP_KEEP : float.MaxValue;
            float bend = best < float.MaxValue ? last : 0f;
            for (int i = 0; i < BENDS.Length; i++)
            {
                if (Mathf.Abs(BENDS[i] - last) < 0.01f || !Allowed(hip, ankle, legOut, up, BENDS[i]))
                    continue;
                float deep = BonesDeep(hip, ankle, legOut, up, BENDS[i]);
                if (deep < best)
                {
                    best = deep;
                    bend = BENDS[i];
                }
            }
            return bend;
        }

        private const float DEEP_KEEP = 0.1f;   // m shallower another bend must be to be taken over the last one

        // How far the femur and the tibia of a bend go inside a house, together.
        private float BonesDeep(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float bend)
        {
            Vector3 end = Solve(hip, ankle, legOut, up, bend, out Vector3 knee);
            return Inside(hip, knee) + Inside(knee, end);
        }

        // The bend keeps the leg's own rules (Clear without the houses): a front knee forward, a back one back, a middle
        // one plain; the knee on its own side of the body.
        private bool Allowed(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float bend)
        {
            Solve(hip, ankle, legOut, up, bend, out Vector3 knee);
            if (Mathf.Abs(bend) > 0.01f)
            {
                if (_bendSide == 0)
                    return false;
                Solve(hip, ankle, legOut, up, 0f, out Vector3 plain);
                if (Vector3.Dot(knee - plain, _bodyForward * _bendSide) <= 0f)
                    return false;
            }
            Vector3 right = Vector3.Cross(up, _bodyForward);
            return right.sqrMagnitude <= 1e-4f || Vector3.Dot(knee - hip, right.normalized) * _sideSign >= -KNEE_OVER;
        }

        // How much of a → b lies inside solid colliders: from its first way in from either end (a ray started inside a
        // collider does not see it, so each end is looked at from the other).
        private static float Inside(Vector3 a, Vector3 b)
        {
            Vector3 span = b - a;
            float length = span.magnitude;
            if (length < 1e-3f)
                return 0f;
            Vector3 dir = span / length;
            float fromA = FirstSolid(a, dir, length), fromB = FirstSolid(b, -dir, length);
            if (fromA >= length && fromB >= length)
                return 0f;
            return Mathf.Max(0f, length - (fromA < length ? fromA : 0f) - (fromB < length ? fromB : 0f));
        }

        // The distance to the first solid (not loose) collider along a ray, length when none.
        private static float FirstSolid(Vector3 from, Vector3 dir, float length)
        {
            int count = Physics.RaycastNonAlloc(from, dir, s_hits, length, ~0, QueryTriggerInteraction.Ignore);
            float nearest = length;
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = s_hits[i].rigidbody;
                if ((body == null || body.isKinematic) && s_hits[i].distance < nearest)
                    nearest = s_hits[i].distance;
            }
            return nearest;
        }

        private bool Clear(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, float bend)
        {
            Vector3 end = Solve(hip, ankle, legOut, up, bend, out Vector3 knee);
            if (Mathf.Abs(bend) > 0.01f)
            {
                // Only away from its neighbours (the user: the legs tangled): a front leg's knee forward, a back one's
                // back; a middle leg's only to keep off its neighbours (posing: either way, clear of both of them - up on a
                // house its foot cannot always step anew at once), else not at all (its foot steps anew instead).
                if (_bendSide == 0)
                {
                    if (!_shy)
                        return false;
                }
                else
                {
                    Solve(hip, ankle, legOut, up, 0f, out Vector3 plain);
                    Vector3 forward = _bodyForward * _bendSide; // the body's own forward (from the leg's bearing it came out forward-inward: the knee went over to the other side)
                    if (Vector3.Dot(knee - plain, forward) <= 0f)
                        return false;
                }
            }
            // The knee stays on its own side of the body: a right leg's to the right of its hip, give or take (the user: the
            // legs crossed - a front knee had swung over to the other side). None clear: the foot steps anew (Blocked).
            Vector3 right = Vector3.Cross(up, _bodyForward);
            if (right.sqrMagnitude > 1e-4f && Vector3.Dot(knee - hip, right.normalized) * _sideSign < -KNEE_OVER)
                return false;
            return Open(hip, knee) && Open(knee, end) && (!_shy || !NearNeighbours(hip, knee, end));
        }

        /// <summary>The leg's plain bend to an ankle at <paramref name="ankle"/> passes through nothing.</summary>
        public bool ClearAt(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up) => Clear(hip, ankle, legOut, up, 0f);

        /// <summary>The knee (out) and the tibia's end (returned) of the plain bend to an ankle at <paramref name="ankle"/>.</summary>
        public Vector3 PlainKnee(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up, out Vector3 knee) => Solve(hip, ankle, legOut, up, 0f, out knee);

        /// <summary>The leg can stand on a spot whose ankle is at <paramref name="ankle"/>: some bend of the knee is clear.</summary>
        public bool CanReach(Vector3 hip, Vector3 ankle, Vector3 legOut, Vector3 up)
        {
            foreach (float bend in REACH_BENDS)
                if (Clear(hip, ankle, legOut, up, bend))
                    return true;
            return false;
        }


        // ---- Keeping off the neighbours (the user: the legs tangled) ----

        /// <summary>The legs on either side of this one on its side of the body (null at the ends).</summary>
        public SpiderLeg Ahead, Behind;

        private const float KEEP_OFF = 0.3f;   // m a leg keeps off its neighbours' bones

        private const float CROWD = 0.9f;   // m a foot keeps off its neighbours' feet

        /// <summary>A foot (or ankle) at <paramref name="at"/> would stand within <see cref="CROWD"/> of a neighbour's foot.</summary>
        public bool NearNeighbourFeet(Vector3 at) =>
            (Ahead != null && (Ahead.Foot - at).sqrMagnitude < CROWD * CROWD) || (Behind != null && (Behind.Foot - at).sqrMagnitude < CROWD * CROWD);

        /// <summary>
        /// Standing in a neighbour's way: its foot on a neighbour's, its bones against a neighbour's, or its foot swept under
        /// the body over to the other side (<paramref name="bodyRight"/>: the body's right).
        /// </summary>
        public bool Crowded(Vector3 bodyRight)
        {
            if (!Planted)
                return false;
            if (Vector3.Dot(Foot - HipAt, bodyRight) * _sideSign < -0.2f)
                return true;
            return NearNeighbourFeet(Foot) || NearNeighbours(HipAt, KneeAt, AnkleAt);
        }

        // The bones hip (its first 0.4 m aside: the hips sit close) → knee → end come within KEEP_OFF of a neighbour's
        // bones as they were last put.
        public bool NearNeighbours(Vector3 hip, Vector3 knee, Vector3 end)
        {
            Vector3 from = Vector3.MoveTowards(hip, knee, 0.4f);
            return Near(Ahead, from, knee) || Near(Ahead, knee, end) || Near(Behind, from, knee) || Near(Behind, knee, end);
        }

        private static bool Near(SpiderLeg other, Vector3 p, Vector3 q)
        {
            if (other == null)
                return false;
            Vector3 oh = Vector3.MoveTowards(other.HipAt, other.KneeAt, 0.4f);
            return Close(p, q, oh, other.KneeAt) || Close(p, q, other.KneeAt, other.AnkleAt) || Close(p, q, other.AnkleAt, other.Foot);
        }

        /// <summary>Two segments come within <see cref="KEEP_OFF"/> (closest points, Ericson 5.1.9).</summary>
        public static bool Close(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2);
            if (a <= 1e-8f || e <= 1e-8f)
                return false;
            float f = Vector3.Dot(d2, r), c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), denom = a * e - b * b;
            float s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
            float t = (b * s + f) / e;
            if (t < 0f)
            {
                t = 0f;
                s = Mathf.Clamp01(-c / a);
            }
            else if (t > 1f)
            {
                t = 1f;
                s = Mathf.Clamp01((b - c) / a);
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).sqrMagnitude < KEEP_OFF * KEEP_OFF;
        }
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        // Nothing solid (the houses, the ground; loose debris aside) between a and b, a few cm at the ends aside.
        private static bool Open(Vector3 a, Vector3 b)
        {
            Vector3 span = b - a;
            float length = span.magnitude - 0.1f;
            if (length <= 0f)
                return true;
            Vector3 dir = span.normalized;
            int count = Physics.RaycastNonAlloc(a + dir * 0.05f, dir, s_hits, length, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody body = s_hits[i].rigidbody;
                if (body == null || body.isKinematic)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Analytic 2-bone IK: the knee of a chain of <paramref name="a"/> and <paramref name="b"/> from
        /// <paramref name="root"/> to <paramref name="target"/>, bent towards <paramref name="pole"/>. Returns the chain's
        /// end — the target itself when in reach, else as far towards it as the bones go.
        /// </summary>
        public static Vector3 SolveTwoBone(Vector3 root, Vector3 target, float a, float b, Vector3 pole, out Vector3 knee)
        {
            Vector3 span = target - root;
            float d = span.magnitude;
            Vector3 dir = d > 1e-5f ? span / d : Vector3.down;
            // Near full stretch the knee's angle runs away (a tiny change of reach swings it a lot): past 90 % the
            // reach eases towards full instead of hitting it, so the knee straightens smoothly and never snaps.
            float full = a + b, soft = full * 0.9f;
            if (d > soft)
                d = full - (full - soft) * Mathf.Exp(-(d - soft) / (full - soft));
            float dc = Mathf.Clamp(d, Mathf.Abs(a - b) + 1e-3f, full - 1e-4f);
            float cos = (a * a + dc * dc - b * b) / (2f * a * dc);
            float sin = Mathf.Sqrt(Mathf.Max(0f, 1f - cos * cos));
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f)
                bend = Vector3.ProjectOnPlane(Vector3.up, dir);
            if (bend.sqrMagnitude < 1e-6f)
                bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            bend.Normalize();
            knee = root + dir * (a * cos) + bend * (a * sin);
            return root + dir * dc;
        }

        private static void Place(Transform segment, Vector3 a, Vector3 b, float thick, Vector3 up)
        {
            Vector3 span = b - a;
            float length = span.magnitude;
            segment.position = (a + b) * 0.5f;
            if (length > 1e-4f)
                segment.rotation = Quaternion.LookRotation(span / length, Mathf.Abs(Vector3.Dot(span / length, up)) > 0.98f ? Vector3.forward : up);
            segment.localScale = new Vector3(thick, thick, Mathf.Max(length, 0.01f));
        }

        private static Transform Cube(Transform parent, string name, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // the sun casts none in the mood; thin legs' shadows were noise
            return go.transform;
        }
    }
}
