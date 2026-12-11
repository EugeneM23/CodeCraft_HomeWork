using UnityEngine;

namespace Game
{
    /// <summary>
    /// The look point trails the character on a spring. It is quick across the ground and softer up and down, so
    /// steps and landings do not jerk the picture, and it never lags more than maxLag behind.
    /// </summary>
    public static class CameraFollowUseCase
    {
        public static CameraFollowState Start(Vector3 target) => new(target, Vector3.zero);

        public static CameraFollowState Follow(in CameraFollowState state, Vector3 target, ThirdPersonCameraConfig config, float dt)
        {
            Vector3 point = state.point;
            Vector3 velocity = state.velocity;
            point.x = SpringUseCase.Damp(point.x, target.x, ref velocity.x, config.followTime, dt);
            point.z = SpringUseCase.Damp(point.z, target.z, ref velocity.z, config.followTime, dt);
            point.y = SpringUseCase.Damp(point.y, target.y, ref velocity.y, config.followTimeVertical, dt);

            Vector3 lag = point - target;
            if (lag.magnitude > config.maxLag)
                point = target + lag.normalized * config.maxLag;
            return new CameraFollowState(point, velocity);
        }
    }
}
