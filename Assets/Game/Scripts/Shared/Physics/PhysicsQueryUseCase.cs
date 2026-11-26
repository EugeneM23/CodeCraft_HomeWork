using UnityEngine;

namespace Game
{
    /// <summary>
    /// Plain physics queries every feature asks the same way: the nearest real hit of a cast, the ground below a point,
    /// and the box that stands for a body's hull. Stateless; buffers belong to the caller.
    /// </summary>
    public static class PhysicsQueryUseCase
    {
        /// <summary>
        /// The nearest of the first <paramref name="count"/> <paramref name="hits"/> of a cast. Hits the shape already
        /// overlapped where the cast started are left out: Unity gives them no point or normal to go by. With
        /// <paramref name="skipLoose"/> also bodies that move on their own (a non-kinematic rigidbody: debris, a crate),
        /// which are not ground to stand on.
        /// </summary>
        public static bool NearestHit(RaycastHit[] hits, int count, bool skipLoose, out RaycastHit nearest) =>
            NearestHit(hits, count, skipLoose, false, out nearest);

        /// <summary>
        /// <see cref="NearestHit(RaycastHit[], int, bool, out RaycastHit)"/>; with <paramref name="skipTouching"/> every hit at
        /// distance 0 is left out too, not only those without a point (the walkers' rays: a face touching the ray's start
        /// is not ground ahead).
        /// </summary>
        public static bool NearestHit(RaycastHit[] hits, int count, bool skipLoose, bool skipTouching, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance <= 0f && (skipTouching || hit.point == Vector3.zero))
                    continue;

                if (skipLoose)
                {
                    Rigidbody body = hit.rigidbody;
                    if (body != null && !body.isKinematic)
                        continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                    nearest = hit;
                }
            }

            return best < float.MaxValue;
        }

        /// <summary>
        /// The ground straight below <paramref name="point"/>: a ray down from <paramref name="lift"/> m above it,
        /// <paramref name="reach"/> m long, against <paramref name="mask"/>; triggers are ignored.
        /// </summary>
        public static bool TryGetGroundBelow(Vector3 point, float lift, float reach, int mask, out RaycastHit hit) =>
            Physics.Raycast(point + Vector3.up * lift, Vector3.down, out hit, reach, mask, QueryTriggerInteraction.Ignore);

        /// <summary>The biggest solid (not trigger) box collider on <paramref name="body"/>'s object: its hull. Null for none.</summary>
        public static BoxCollider BiggestBox(Rigidbody body)
        {
            BoxCollider biggest = null;
            float volume = 0f;
            if (body == null)
                return null;
            foreach (BoxCollider box in body.GetComponents<BoxCollider>())
            {
                if (box.isTrigger)
                    continue;
                Vector3 size = Vector3.Scale(box.size, box.transform.lossyScale);
                float v = Mathf.Abs(size.x * size.y * size.z);
                if (v > volume)
                {
                    volume = v;
                    biggest = box;
                }
            }

            return biggest;
        }
    }
}
