using UnityEngine;

namespace Game
{
    /// <summary>
    /// The camera turns behind the running character by itself once the mouse has been still for recenterDelay.
    /// It turns faster the faster the run, eases in over RAMP seconds, and leaves a run toward the camera alone.
    /// </summary>
    public static class CameraRecenterUseCase
    {
        private const float RAMP = 0.5f;

        /// <summary>Seconds since the mouse last moved the camera.</summary>
        public static float IdleTime(float idle, Vector2 look, float dt) => look.sqrMagnitude > 0f ? 0f : idle + dt;

        public static float Recenter(float yaw, float idle, Vector3 planarVelocity, CharacterMotorConfig motor,
            ThirdPersonCameraConfig config, float dt)
        {
            float speed = planarVelocity.magnitude;
            if (idle < config.recenterDelay || speed < config.recenterMinSpeed || motor.sprintSpeed <= 0f)
                return yaw;

            float heading = Mathf.Atan2(planarVelocity.x, planarVelocity.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, heading)) > config.recenterMaxAngle)
                return yaw;

            float ease = Mathf.Clamp01((idle - config.recenterDelay) / RAMP);
            float rate = config.recenterSpeed * Mathf.Clamp01(speed / motor.sprintSpeed) * ease;
            return Mathf.MoveTowardsAngle(yaw, heading, rate * dt);
        }
    }
}
