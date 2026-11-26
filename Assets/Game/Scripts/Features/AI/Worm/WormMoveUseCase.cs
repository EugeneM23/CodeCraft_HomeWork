using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// How the worm's body moves once it is out: the leap out of the hole and the thump of the landing, its breathing
    /// while it stands, its leap back into the ground. The ray buffer is the caller's.
    /// </summary>
    public static class WormMoveUseCase
    {
        /// <summary>A direction flattened onto the ground and normalised; none left — forward.</summary>
        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
        }

        /// <summary>The body's rotation turned from <paramref name="from"/> to <paramref name="target"/> on the ground.</summary>
        public static bool TryFace(Vector3 from, Vector3 target, out Quaternion rotation)
        {
            Vector3 look = Flat(target - from);
            if (look.sqrMagnitude > 0.01f)
            {
                rotation = Quaternion.LookRotation(look);
                return true;
            }
            rotation = Quaternion.identity;
            return false;
        }

        // ---- Out of the hole (the user: flung high out of the hole, turning over a little, then falls and lands beside it) ----

        /// <summary>
        /// The leap out of the hole at <paramref name="at"/> of a body sized <paramref name="body"/>, turned
        /// <paramref name="facing"/> (its forward <paramref name="forward"/>): it lands 2..3.5 m ahead on the ground.
        /// </summary>
        public static WormLeap PlanLeap(Vector3 at, Vector3 forward, Quaternion facing, Vector3 body, RaycastHit[] hits)
        {
            WormLeap leap;
            leap.Below = at + Vector3.down * (body.y + 0.5f);
            Vector3 toward = Flat(forward);
            Vector3 landAt = at + toward * Random.Range(2f, 3.5f);
            if (WormGroundUseCase.TryGetGround(landAt, hits, out Vector3 landGround))
                landAt = landGround;
            leap.LandAt = landAt;
            leap.Stand = landAt + Vector3.up * (body.y * 0.5f);
            leap.Facing = facing;
            leap.Tumble = facing * Quaternion.Euler(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
            float apex = Random.Range(7f, 9f);
            leap.Top = Vector3.Lerp(at, landAt, 0.45f) + Vector3.up * (apex + body.y * 0.5f);
            return leap;
        }

        /// <summary>Out of the hole to the top, <paramref name="k"/> 0..1: fast out, slowing to the top.</summary>
        public static Vector3 RisePosition(WormLeap leap, float k)
        {
            float ease = 1f - (1f - k) * (1f - k); // fast out, slowing to the top
            return Vector3.Lerp(leap.Below, leap.Top, ease);
        }

        /// <summary>From the top down onto the ground, <paramref name="k"/> 0..1: speeding up as it falls.</summary>
        public static Vector3 FallPosition(WormLeap leap, float k) => Vector3.Lerp(leap.Top, leap.Stand, k * k);

        /// <summary>How squashed it is <paramref name="t"/> s into a landing of <paramref name="duration"/> s (0 → 0.25 → 0).</summary>
        public static float Squash(float t, float duration) => Mathf.Sin(t / duration * Mathf.PI) * 0.25f;

        /// <summary>The body's scale squashed by <paramref name="s"/>: lower and wider.</summary>
        public static Vector3 SquashScale(Vector3 body, float s) =>
            new(body.x * (1f + s * 0.6f), body.y * (1f - s), body.z * (1f + s * 0.6f));

        /// <summary>Its middle squashed by <paramref name="s"/>: its feet stay on the ground.</summary>
        public static Vector3 SquashPosition(Vector3 stand, Vector3 body, float s) => stand + Vector3.down * (body.y * s * 0.5f);

        // ---- Standing, breathing ----

        /// <summary>The breath <paramref name="t"/> s into standing.</summary>
        public static float Breath(float t) => Mathf.Sin(t * 5f) * 0.06f;

        /// <summary>The body's scale breathing in by <paramref name="breath"/>: taller and thinner.</summary>
        public static Vector3 BreathScale(Vector3 body, float breath) =>
            new(body.x * (1f - breath * 0.5f), body.y * (1f + breath), body.z * (1f - breath * 0.5f));

        /// <summary>Its middle breathing in by <paramref name="breath"/>: its feet stay on the ground.</summary>
        public static Vector3 BreathPosition(Vector3 stand, Vector3 body, float breath) =>
            stand + Vector3.up * (body.y * breath * 0.5f);

        // ---- Back into the ground: a leap off to the side, nose over ----

        /// <summary>
        /// Where it dives in: 7 m off to a side (±70° off <paramref name="forward"/>) on the ground, or half its height
        /// below where it stands. <paramref name="nose"/> — turned nose down along the way it goes.
        /// </summary>
        public static Vector3 PlanDive(Vector3 from, Vector3 forward, Vector3 body, RaycastHit[] hits, out Quaternion nose)
        {
            Vector3 away = Quaternion.Euler(0f, Random.Range(-70f, 70f), 0f) * Flat(forward);
            Vector3 land = from + away * 7f;
            if (WormGroundUseCase.TryGetGround(land, hits, out Vector3 ground))
                land = ground;
            else
                land.y = from.y - body.y * 0.5f;
            nose = Quaternion.LookRotation(Vector3.down, away);
            return land;
        }

        /// <summary>The dive's arc, <paramref name="k"/> 0..1: 5 m up at the middle.</summary>
        public static Vector3 DiveArc(Vector3 from, Vector3 land, float k) =>
            Vector3.Lerp(from, land, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 5f);

        /// <summary>The body turning nose over in the dive, <paramref name="k"/> 0..1.</summary>
        public static Quaternion DiveTurn(Quaternion start, Quaternion nose, float k) =>
            Quaternion.Slerp(start, nose, Mathf.SmoothStep(0f, 1f, k));

        /// <summary>Where it sinks to: all of it under the ground it dived into.</summary>
        public static Vector3 DiveUnder(Vector3 land, Vector3 body) => land + Vector3.down * (body.y + 1f);
    }
}
