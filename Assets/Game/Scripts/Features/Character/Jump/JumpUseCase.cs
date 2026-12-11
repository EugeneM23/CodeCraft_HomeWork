using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The jump (buffered press, coyote time, take-off speed) and the fall.</summary>
    public static class JumpUseCase
    {
        /// <summary>A jump press: it waits jumpBufferTime for the ground. A swing in progress ignores it.</summary>
        public static void RequestJump(IEntity character)
        {
            if (CharacterAttackUseCase.IsAttacking(character))
                return;
            character.GetJumpBuffer().Value = character.GetMotorConfig().jumpBufferTime;
        }

        public static float Countdown(float timer, float dt) => Mathf.Max(0f, timer - dt);

        public static bool CanJump(float jumpBuffer, bool grounded, float timeSinceGrounded, CharacterMotorConfig config) =>
            jumpBuffer > 0f && (grounded || timeSinceGrounded <= config.coyoteTime);

        public static float TakeOffSpeed(CharacterMotorConfig config) => Mathf.Sqrt(2f * config.gravity * config.jumpHeight);

        /// <summary>Leaves the ground: keeps the horizontal speed, adds the platform's motion, rises to jumpHeight.</summary>
        public static Vector3 Jump(Vector3 velocity, Vector3 platformVelocity, CharacterMotorConfig config)
        {
            Vector3 result = new Vector3(velocity.x, 0f, velocity.z) + new Vector3(platformVelocity.x, 0f, platformVelocity.z);
            result.y = Mathf.Max(0f, platformVelocity.y) + TakeOffSpeed(config);
            return result;
        }

        /// <summary>Gravity, heavier on the way down, with the fall speed capped.</summary>
        public static Vector3 ApplyGravity(Vector3 velocity, CharacterMotorConfig config, float dt)
        {
            float gravity = velocity.y < 0f ? config.gravity * config.fallGravityMultiplier : config.gravity;
            velocity.y = Mathf.Max(velocity.y - gravity * dt, -config.maxFallSpeed);
            return velocity;
        }
    }
}
