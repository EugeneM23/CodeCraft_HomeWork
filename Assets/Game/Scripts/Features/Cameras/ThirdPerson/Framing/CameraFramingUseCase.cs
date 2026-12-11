using UnityEngine;

namespace Game
{
    /// <summary>
    /// The framing by the character's motion: a wider view and a longer distance toward sprint speed, closer while
    /// crouching, the look point a little ahead along the run. All smoothed over framingTime.
    /// </summary>
    public static class CameraFramingUseCase
    {
        public static Vector3 Planar(Vector3 velocity) => new(velocity.x, 0f, velocity.z);

        public static CameraFramingState Step(in CameraFramingState state, Vector3 planarVelocity, bool crouching,
            CharacterMotorConfig motor, ThirdPersonCameraConfig config, float dt)
        {
            float sprintTarget = Mathf.InverseLerp(motor.walkSpeed, motor.sprintSpeed, planarVelocity.magnitude);
            float crouchTarget = crouching ? 1f : 0f;
            Vector3 lookAheadTarget = motor.sprintSpeed > 0f
                ? Vector3.ClampMagnitude(planarVelocity / motor.sprintSpeed, 1f) * config.lookAhead
                : Vector3.zero;

            float sprintVelocity = state.sprintVelocity;
            float crouchVelocity = state.crouchVelocity;
            Vector3 lookAheadVelocity = state.lookAheadVelocity;
            float sprint = SpringUseCase.Damp(state.sprint, sprintTarget, ref sprintVelocity, config.framingTime, dt);
            float crouch = SpringUseCase.Damp(state.crouch, crouchTarget, ref crouchVelocity, config.framingTime, dt);
            Vector3 lookAhead = SpringUseCase.Damp(state.lookAhead, lookAheadTarget, ref lookAheadVelocity, config.framingTime, dt);
            return new CameraFramingState(sprint, sprintVelocity, crouch, crouchVelocity, lookAhead, lookAheadVelocity);
        }

        public static float FieldOfView(in CameraFramingState state, ThirdPersonCameraConfig config) =>
            config.fieldOfView + config.sprintFieldOfView * state.sprint;

        public static float Distance(in CameraFramingState state, ThirdPersonCameraConfig config) =>
            Mathf.Max(config.minDistance, config.distance + config.sprintDistance * state.sprint - config.crouchDistance * state.crouch);
    }
}
