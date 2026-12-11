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

        /// <summary>How far back the camera may be: at once closer when a wall is in the way, back out smoothly.</summary>
        public static float Distance(Vector3 lookPoint, Quaternion orientation, float current, ThirdPersonCameraConfig config,
            float dt)
        {
            float wanted = config.distance;
            if (Physics.SphereCast(lookPoint, config.collisionRadius, orientation * Vector3.back, out RaycastHit hit,
                    config.distance, config.collisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(config.minDistance, hit.distance);

            return wanted < current ? wanted : Mathf.MoveTowards(current, wanted, config.returnSpeed * dt);
        }
    }
}
