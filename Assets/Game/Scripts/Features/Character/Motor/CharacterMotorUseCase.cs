using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The order of one physics step of the character:
    /// - ride the platform, get out of what moved in, find the ground;
    /// - turn the input into velocity, jump or fall;
    /// - slide and step, keep to the ground;
    /// - note landing and the new platform anchor, turn to the input.
    /// </summary>
    public static class CharacterMotorUseCase
    {
        private const float STANDING_SPEED = 0.05f;

        public static void Step(ref MotorState state, in MotorInput input, in CapsuleQuery query, CharacterMotorConfig config,
            float dt, List<PushContact> pushes)
        {
            bool wasGrounded = state.isGrounded;
            state.jumped = false;
            state.landed = false;
            state.landingSpeed = 0f;

            state.position = PlatformRideUseCase.Carry(state.platform, state.position, dt, out Quaternion turn,
                out Vector3 platformVelocity);
            state.rotation = turn * state.rotation;
            state.position = CapsuleMotionUseCase.Depenetrate(state.position, state.rotation, query);

            GroundHit ground = CapsuleMotionUseCase.ProbeGround(state.position, query, config);
            bool grounded = IsStanding(ground, state.velocity);
            state.jumpBuffer = JumpUseCase.Countdown(state.jumpBuffer, dt);
            state.timeSinceGrounded = grounded ? 0f : state.timeSinceGrounded + dt;

            float speed = LocomotionUseCase.TargetSpeed(config, input.sprint, input.crouching);
            state.velocity = LocomotionUseCase.Accelerate(state.velocity, input.move, speed, ground, grounded, config, dt);

            if (JumpUseCase.CanJump(state.jumpBuffer, grounded, state.timeSinceGrounded, config))
            {
                state.velocity = JumpUseCase.Jump(state.velocity, platformVelocity, config);
                state.jumpBuffer = 0f;
                state.timeSinceGrounded = float.PositiveInfinity; // no second jump from coyote time
                state.jumped = true;
                grounded = false;
            }

            if (!grounded)
                state.velocity = JumpUseCase.ApplyGravity(state.velocity, config, dt);

            float fallSpeed = Mathf.Max(0f, -state.velocity.y);
            state.position = CapsuleMotionUseCase.Move(state.position, state.velocity * dt, query, config, grounded,
                ref state.velocity, pushes);
            if (grounded)
                state.position = CapsuleMotionUseCase.SnapToGround(state.position, query, config);

            GroundHit end = CapsuleMotionUseCase.ProbeGround(state.position, query, config);
            state.isGrounded = !state.jumped && IsStanding(end, state.velocity);
            state.groundNormal = end.normal;
            if (state.isGrounded && !wasGrounded)
            {
                state.landed = true;
                state.landingSpeed = fallSpeed;
            }

            state.platform = PlatformRideUseCase.Anchor(end, state.isGrounded, state.position, platformVelocity);
            state.rotation = RotateUseCase.TurnTowards(state.rotation, input.move, config.facingSpeed, dt);
        }

        /// <summary>On walkable ground and not moving away from it (a jump moves away along the normal).</summary>
        public static bool IsStanding(in GroundHit ground, Vector3 velocity) =>
            ground.isGrounded && Vector3.Dot(velocity, ground.normal) <= STANDING_SPEED;
    }
}
