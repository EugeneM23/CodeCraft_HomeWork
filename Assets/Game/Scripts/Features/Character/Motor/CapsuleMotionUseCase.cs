using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The kinematic capsule's physics: sweeps, the ground under it, collide-and-slide, steps, keeping to the ground
    /// and getting out of what moved into it. A position is the capsule's feet; the capsule stands upright.
    /// </summary>
    public static class CapsuleMotionUseCase
    {
        private const float MIN_MOVE = 0.0001f;
        private const float FACE_PROBE = 0.05f;
        private const float FACE_NUDGE = 0.01f;
        private const float SLOPE_EPSILON = 0.01f;

        public static void CapsulePoints(Vector3 position, float height, float radius, out Vector3 bottom, out Vector3 top)
        {
            bottom = position + Vector3.up * radius;
            top = position + Vector3.up * Mathf.Max(radius, height - radius);
        }

        public static bool IsWalkable(Vector3 normal, float slopeLimit) =>
            Vector3.Angle(normal, Vector3.up) <= slopeLimit + SLOPE_EPSILON;

        /// <summary>The closest hit of the capsule swept along a direction, skipping itself and what it starts inside.</summary>
        public static bool Cast(Vector3 position, in CapsuleQuery query, Vector3 direction, float distance, out RaycastHit closest)
        {
            CapsulePoints(position, query.height, query.radius, out Vector3 bottom, out Vector3 top);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, query.radius, direction, query.hits, distance, query.mask,
                QueryTriggerInteraction.Ignore);

            closest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = query.hits[i];
                if (hit.collider == query.self)
                    continue;
                // Overlapping at the start (distance 0, point zero): Depenetrate deals with that, not the sweep.
                if (hit.distance <= 0f && hit.point == Vector3.zero)
                    continue;
                if (!found || hit.distance < closest.distance)
                {
                    closest = hit;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// A capsule resting on a box edge reports a slanted normal. The face just past the edge, away from the
        /// capsule's axis, gives the surface's own normal.
        /// </summary>
        public static Vector3 FaceNormal(RaycastHit hit, Vector3 position)
        {
            Vector3 away = hit.point - position;
            away.y = 0f;
            Vector3 origin = hit.point + Vector3.up * FACE_PROBE + Vector3.ClampMagnitude(away.normalized, 1f) * FACE_NUDGE;
            return hit.collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit face, FACE_PROBE * 2f)
                ? face.normal
                : hit.normal;
        }

        /// <summary>What is under the capsule, within groundProbeDistance.</summary>
        public static GroundHit ProbeGround(Vector3 position, in CapsuleQuery query, CharacterMotorConfig config)
        {
            GroundHit ground = GroundHit.None;
            Vector3 start = position + Vector3.up * query.skin;
            if (!Cast(start, query, Vector3.down, config.groundProbeDistance + query.skin * 2f, out RaycastHit hit))
                return ground;

            Vector3 normal = IsWalkable(hit.normal, config.slopeLimit) ? hit.normal : FaceNormal(hit, position);
            ground.normal = normal;
            ground.point = hit.point;
            ground.collider = hit.collider;
            ground.isGrounded = IsWalkable(normal, config.slopeLimit);
            return ground;
        }

        /// <summary>
        /// Collide-and-slide: moves by the displacement, stopping a skin short of what it hits and sliding the rest
        /// along it. On the ground a wall or a too-steep slope counts as vertical, so walking does not climb it, and a
        /// low obstacle is tried as a step first. Velocity into what it hit is taken out, except into dynamic bodies:
        /// those are pushed (collected in pushes) and the character keeps pressing.
        /// </summary>
        public static Vector3 Move(Vector3 position, Vector3 displacement, in CapsuleQuery query, CharacterMotorConfig config,
            bool grounded, ref Vector3 velocity, List<PushContact> pushes)
        {
            Vector3 remaining = displacement;
            for (int i = 0; i < config.maxSlideIterations; i++)
            {
                float distance = remaining.magnitude;
                if (distance < MIN_MOVE)
                    break;

                Vector3 direction = remaining / distance;
                if (!Cast(position, query, direction, distance + query.skin, out RaycastHit hit))
                {
                    position += remaining;
                    break;
                }

                float travel = Mathf.Max(0f, hit.distance - query.skin);
                position += direction * travel;
                remaining = direction * (distance - travel);

                Rigidbody body = hit.rigidbody;
                bool dynamic = body != null && !body.isKinematic;
                if (dynamic)
                    pushes.Add(new PushContact(body, hit.point, direction, Mathf.Max(0f, Vector3.Dot(velocity, direction))));

                bool wallLike = grounded && hit.normal.y > -SLOPE_EPSILON && !IsWalkable(hit.normal, config.slopeLimit);
                if (wallLike && !dynamic && TryStepUp(position, remaining, query, config, out Vector3 stepped))
                {
                    position = stepped;
                    break;
                }

                Vector3 normal = wallLike ? Flatten(hit.normal, direction) : hit.normal;
                remaining = Vector3.ProjectOnPlane(remaining, normal);
                if (!dynamic && Vector3.Dot(velocity, normal) < 0f)
                    velocity = Vector3.ProjectOnPlane(velocity, normal);
            }

            return position;
        }

        /// <summary>
        /// Up by stepHeight, forward by the move, down to the ground. It succeeds only on walkable ground whose
        /// contact is no higher than stepHeight above the feet, so a taller block is not climbed bit by bit.
        /// </summary>
        public static bool TryStepUp(Vector3 position, Vector3 move, in CapsuleQuery query, CharacterMotorConfig config,
            out Vector3 stepped)
        {
            stepped = position;
            Vector3 forward = new(move.x, 0f, move.z);
            float length = forward.magnitude;
            if (length < MIN_MOVE || config.stepHeight <= 0f)
                return false;
            forward /= length;

            float rise = config.stepHeight + query.skin;
            if (Cast(position, query, Vector3.up, rise + query.skin, out RaycastHit ceiling))
                rise = Mathf.Max(0f, ceiling.distance - query.skin);
            Vector3 raised = position + Vector3.up * rise;

            float ahead = length;
            if (Cast(raised, query, forward, length + query.skin, out RaycastHit wall))
                ahead = Mathf.Max(0f, wall.distance - query.skin);
            if (ahead < MIN_MOVE)
                return false;
            Vector3 advanced = raised + forward * ahead;

            if (!Cast(advanced, query, Vector3.down, rise + query.skin, out RaycastHit floor))
                return false;
            if (floor.point.y - position.y > config.stepHeight + query.skin)
                return false;
            Vector3 normal = IsWalkable(floor.normal, config.slopeLimit) ? floor.normal : FaceNormal(floor, advanced);
            if (!IsWalkable(normal, config.slopeLimit))
                return false;

            stepped = advanced + Vector3.down * Mathf.Max(0f, floor.distance - query.skin);
            return true;
        }

        /// <summary>Pulls the capsule down onto walkable ground within snapDistance, keeping the skin gap.</summary>
        public static Vector3 SnapToGround(Vector3 position, in CapsuleQuery query, CharacterMotorConfig config)
        {
            Vector3 start = position + Vector3.up * query.skin;
            if (!Cast(start, query, Vector3.down, config.snapDistance + query.skin * 2f, out RaycastHit hit))
                return position;

            Vector3 normal = IsWalkable(hit.normal, config.slopeLimit) ? hit.normal : FaceNormal(hit, position);
            if (!IsWalkable(normal, config.slopeLimit))
                return position;

            return position + Vector3.down * (hit.distance - query.skin * 2f);
        }

        /// <summary>Moves the capsule out of colliders that moved into it (a platform, a box).</summary>
        public static Vector3 Depenetrate(Vector3 position, Quaternion rotation, in CapsuleQuery query)
        {
            CapsulePoints(position, query.height, query.radius, out Vector3 bottom, out Vector3 top);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, query.radius, query.overlaps, query.mask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = query.overlaps[i];
                if (other == query.self)
                    continue;

                Transform otherTransform = other.transform;
                Rigidbody otherBody = other.attachedRigidbody;
                bool onBody = otherBody != null && otherBody.transform == otherTransform;
                Vector3 otherPosition = onBody ? otherBody.position : otherTransform.position;
                Quaternion otherRotation = onBody ? otherBody.rotation : otherTransform.rotation;

                if (Physics.ComputePenetration(query.self, position, rotation, other, otherPosition, otherRotation,
                        out Vector3 direction, out float depth))
                    position += direction * (depth + query.skin * 0.5f);
            }

            return position;
        }

        private static Vector3 Flatten(Vector3 normal, Vector3 direction)
        {
            normal.y = 0f;
            if (normal.sqrMagnitude < MIN_MOVE)
                normal = new Vector3(-direction.x, 0f, -direction.z);
            return normal.sqrMagnitude < MIN_MOVE ? Vector3.up : normal.normalized;
        }
    }
}
