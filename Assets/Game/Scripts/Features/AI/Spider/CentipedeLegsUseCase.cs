using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The legs of <see cref="CentipedeBoss"/>: real steps (the user). A foot stays where it was put while the body slides
    /// on; once its spot has drifted too far it steps - lifted in an arc onto a new spot found on the surface. The steps
    /// run down the body as a wave: a leg does not step while its neighbour on the same side or its pair across does.
    /// </summary>
    public static class CentipedeLegsUseCase
    {
        public const float STEP_TIME = 0.16f;      // s a foot is in the air
        public const float STEP_DISTANCE = 0.45f;  // m (× SIZE) a planted foot may lag before it steps
        public const float STEP_HEIGHT = 0.3f;     // m (× SIZE), the arc
        public const float SPREAD = 1.05f;         // the foot's rest spot out from the middle (segment space)

        /// <summary>One leg of segment <paramref name="index"/> on <paramref name="side"/> (0 left, 1 right): set down, carried on its arc, or lifted.</summary>
        internal static void Step(RaycastHit[] hits, CentipedeBoss.Segment[] segments, int index, int side, float taper, float dt)
        {
            const float size = CentipedeBodyUseCase.SIZE;
            CentipedeBoss.Segment seg = segments[index];
            Transform root = seg.Root;
            Vector3 up = root.up;
            float sx = side == 0 ? -1f : 1f;
            CentipedeBoss.Leg leg = seg.Legs[side];
            Vector3 lead = seg.Velocity * (STEP_TIME * 1.5f);
            if (!leg.Started)
            {
                leg.Foot = Ideal(hits, root, sx, taper, Vector3.zero, out leg.Planted);
                leg.Started = true;
            }
            if (leg.Stepping)
            {
                leg.T += dt / STEP_TIME;
                float k = Mathf.Min(leg.T, 1f);
                leg.Foot = Vector3.Lerp(leg.From, leg.To, k) + leg.Up * (Mathf.Sin(k * Mathf.PI) * STEP_HEIGHT * size);
                if (leg.T >= 1f)
                {
                    leg.Stepping = false;
                    leg.Foot = leg.To;
                }
            }
            else
            {
                Vector3 ideal = Ideal(hits, root, sx, taper, lead, out bool found);
                float far = Vector3.Distance(leg.Foot, ideal);
                // Stepping in a wave: not with the pair across, nor with the neighbours on this side.
                bool free = !seg.Legs[1 - side].Stepping
                            && (index == 0 || !segments[index - 1].Legs[side].Stepping)
                            && (index == segments.Length - 1 || !segments[index + 1].Legs[side].Stepping);
                if (!leg.Planted || far > STEP_DISTANCE * size * 2.5f || (far > STEP_DISTANCE * size && free))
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

        /// <summary>The spot a foot wants: out at its rest place (and <paramref name="lead"/> on) and down onto the surface there (the wall, on a wall).</summary>
        public static Vector3 Ideal(RaycastHit[] hits, Transform root, float sx, float taper, Vector3 lead, out bool found)
        {
            const float size = CentipedeBodyUseCase.SIZE, height = CentipedeBodyUseCase.HEIGHT;
            Vector3 rest = root.TransformPoint(new Vector3(SPREAD * sx * taper, 0f, 0f)) + lead;
            Vector3 up = root.up;
            if (SpiderSurfaceUseCase.Cast(hits, rest + up * (height * size), -up, height * size * 3f, out RaycastHit hit))
            {
                found = true;
                return hit.point;
            }
            found = false;
            return rest - up * (height * size);
        }

        /// <summary>The hip on the segment's side and the knee raised over the middle of hip and foot, a little out.</summary>
        public static void Joints(Transform root, float sx, float taper, Vector3 foot, out Vector3 hip, out Vector3 knee)
        {
            const float size = CentipedeBodyUseCase.SIZE;
            Vector3 up = root.up;
            hip = root.TransformPoint(new Vector3(0.45f * sx * taper, 0f, 0f));
            Vector3 mid = (hip + foot) * 0.5f;
            knee = mid + up * (0.35f * size * taper) + (mid - root.position).normalized * (0.1f * size);
        }

        /// <summary>
        /// A leg piece from a to b (its box runs one unit along its local z): its rotation and its z scale under a parent
        /// scaled by <paramref name="parentScaleZ"/> (the beast is scaled, SIZE). False: too short to place.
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
