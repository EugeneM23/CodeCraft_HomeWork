using UnityEngine;

namespace Game
{
    /// <summary>The orbit camera: turning by the mouse, the look point over the shoulder, keeping out of walls.</summary>
    public static class OrbitCameraUseCase
    {
        public static void Rotate(ref float yaw, ref float pitch, Vector2 look, ThirdPersonCameraConfig config)
        {
            yaw = Mathf.Repeat(yaw + look.x * config.sensitivity, 360f);
            pitch = Mathf.Clamp(pitch - look.y * config.sensitivity, config.minPitch, config.maxPitch);
        }

        public static Quaternion Orientation(float yaw, float pitch) => Quaternion.Euler(pitch, yaw, 0f);

        /// <summary>The target moved sideways by the shoulder offset, short of a wall at the side.</summary>
        public static Vector3 LookPoint(Vector3 target, float yaw, ThirdPersonCameraConfig config)
        {
            float side = Mathf.Abs(config.shoulderOffset);
            if (side <= 0f)
                return target;

            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * Mathf.Sign(config.shoulderOffset);
            if (Physics.SphereCast(target, config.collisionRadius, direction, out RaycastHit hit, side, config.collisionMask,
                    QueryTriggerInteraction.Ignore))
                side = hit.distance;
            return target + direction * side;
        }

        /// <summary>
        /// The point the camera may look from: the trailing look point, unless a wall stands between it and the
        /// character, then short of that wall. A lagging or leading point never sits inside geometry.
        /// </summary>
        public static Vector3 Reachable(Vector3 from, Vector3 to, ThirdPersonCameraConfig config)
        {
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.0001f)
                return to;

            Vector3 direction = path / length;
            return Physics.SphereCast(from, config.collisionRadius, direction, out RaycastHit hit, length, config.collisionMask,
                QueryTriggerInteraction.Ignore)
                ? from + direction * hit.distance
                : to;
        }

        /// <summary>
        /// How far back the camera may be, up to the wanted distance: at once closer when a wall is in the way,
        /// back out smoothly.
        /// </summary>
        public static float Distance(Vector3 lookPoint, Quaternion orientation, float current, float wanted,
            ThirdPersonCameraConfig config, float dt)
        {
            float allowed = wanted;
            if (Physics.SphereCast(lookPoint, config.collisionRadius, orientation * Vector3.back, out RaycastHit hit,
                    wanted, config.collisionMask, QueryTriggerInteraction.Ignore))
                allowed = Mathf.Max(config.minDistance, hit.distance);

            return allowed < current ? allowed : Mathf.MoveTowards(current, allowed, config.returnSpeed * dt);
        }
    }
}
