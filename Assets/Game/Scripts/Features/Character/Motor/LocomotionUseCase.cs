using UnityEngine;

namespace Game
{
    /// <summary>Turns the player's wish to move into the body's velocity.</summary>
    public static class LocomotionUseCase
    {
        private const float MIN_SPEED = 0.00001f;

        /// <summary>A stick or WASD (x right, y forward) as a world direction for a camera turned by yaw degrees.</summary>
        public static Vector3 ToWorldDirection(Vector2 input, float yawDegrees)
        {
            Vector3 local = Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f);
            return Quaternion.Euler(0f, yawDegrees, 0f) * local;
        }

        public static float TargetSpeed(CharacterMotorConfig config, bool sprint, bool crouching) =>
            crouching ? config.crouchSpeed : sprint ? config.sprintSpeed : config.walkSpeed;

        /// <summary>
        /// On the ground the velocity follows the surface toward the input speed (accelerating or braking); in the air
        /// only the horizontal part changes, by air control.
        /// </summary>
        public static Vector3 Accelerate(Vector3 velocity, Vector3 moveInput, float speed, in GroundHit ground, bool grounded,
            CharacterMotorConfig config, float dt)
        {
            Vector3 target = moveInput * speed;
            if (grounded)
            {
                Vector3 current = Vector3.ProjectOnPlane(velocity, ground.normal);
                float rate = target.sqrMagnitude > MIN_SPEED ? config.groundAcceleration : config.groundDeceleration;
                return Vector3.MoveTowards(current, AlongSurface(target, ground.normal), rate * dt);
            }

            Vector3 horizontal = new(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, target, config.airAcceleration * dt);
            return new Vector3(horizontal.x, velocity.y, horizontal.z);
        }

        /// <summary>A horizontal velocity laid onto a surface, keeping its speed (so running downhill does not take off).</summary>
        public static Vector3 AlongSurface(Vector3 horizontal, Vector3 normal)
        {
            float speed = horizontal.magnitude;
            if (speed < MIN_SPEED)
                return Vector3.zero;

            Vector3 along = Vector3.ProjectOnPlane(horizontal, normal);
            return along.sqrMagnitude < MIN_SPEED ? Vector3.zero : along.normalized * speed;
        }
    }
}
