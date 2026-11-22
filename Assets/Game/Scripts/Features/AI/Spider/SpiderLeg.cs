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
    internal sealed class SpiderLeg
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

        private Vector3 _from, _to, _fromNormal, _toNormal, _outward;
        private float _t, _duration = 0.3f;
        private bool _land = true;
        private Vector3 _hang;            // a hanging foot's drift, m/s
        private Vector3 _clawDir;
        private const float CLAW_TURN = 5f;     // rad/s the claw turns to its surface at most
        private float _arc = 1f;          // this step's arc, a share of the full one
        private const float FULL_STEP = 1.8f;   // m a step goes for the full arc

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
            _arc = Mathf.Clamp(Vector3.Distance(Foot, to) / FULL_STEP, 0.4f, 1f);
            _fromNormal = Planted ? Normal : bodyUp;
            _to = to;
            _toNormal = normal;
            _t = 0f;
            _duration = Mathf.Max(duration, 0.05f);
            Stepping = true;
            Planted = false;
        }

        /// <summary>
        /// The landing spot moved (the body turned or sped up while the foot is in the air): the foot heads for the new
        /// one, its aim moving at most <paramref name="maxMove"/> m this frame (no pop).
        /// </summary>
        public void Retarget(Vector3 to, Vector3 normal, float maxMove)
        {
            if (!Stepping)
                return;
            _to = Vector3.MoveTowards(_to, to, maxMove);
            _toNormal = Vector3.RotateTowards(_toNormal, normal, maxMove, 0f).normalized;
        }

        /// <summary>Moves a stepping foot on; true on the frame it lands.</summary>
        public bool Advance(float dt, float stepHeight, float sideArc, Vector3 bodyUp)
        {
            if (!Stepping)
                return false;
            _t += dt / _duration;
            if (_t >= 1f)
            {
                Foot = _to;
                Normal = _toNormal;
                Stepping = false;
                Planted = _land; // a swing into thin air ends hanging
                return _land;
            }
            // Eased at both ends, along and up alike: the foot leaves and meets the surface with no kick.
            float s = Mathf.SmoothStep(0f, 1f, _t);
            // Up and over along the mean of the two surfaces and the body: a foot going from the ground onto a wall
            // swings out round the corner, not through it; it comes down onto the surface at the end, claw first.
            Vector3 lift = (_fromNormal + _toNormal + bodyUp).normalized;
            // And out to the side (the user: not only up - an arc): the foot swings wide of the hip and back in.
            float bow = Mathf.Sin(s * Mathf.PI) * _arc;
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

            // The claw goes into the surface steeply: from the tip back out along the normal, leaning a little to the hip.
            Vector3 toHip = Vector3.ProjectOnPlane(hip - Foot, Normal);
            Vector3 clawWant = (Normal * 0.85f + (toHip.sqrMagnitude > 1e-4f ? toHip.normalized : Vector3.zero) * 0.4f).normalized;
            // Turning smoothly (a new surface's normal, the hip passing over the foot): the ankle never pops.
            _clawDir = _clawDir == Vector3.zero ? clawWant : Vector3.RotateTowards(_clawDir, clawWant, CLAW_TURN * dt, 0f);
            Vector3 clawDir = _clawDir;
            Vector3 ankle = Foot + clawDir * _clawLength;

            // Two bones, hip → ankle, the knee bending up (a spider's high knees) in the leg's own upright plane, never
            // towards a neighbour: always to the same hand of the hip → ankle line, turned with it about the plane's
            // axis, so it goes smoothly round as a foot reaches up a wall instead of flipping over to the other side.
            Vector3 axis = Vector3.Cross(legOut, bodyUp);
            Vector3 pole = Vector3.Cross(axis, ankle - hip);
            Vector3 tibiaEnd = SolveTwoBone(hip, ankle, _femurLength, _tibiaLength, pole, out Vector3 knee);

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
