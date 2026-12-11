using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character's attack: a full-body swing that holds the character still for attackDuration. It starts only on
    /// the ground, standing up, and not while another swing runs. For now only the animation listens: no hits, no damage.
    /// </summary>
    public static class CharacterAttackUseCase
    {
        public static void RequestAttack(IEntity character)
        {
            var time = character.GetAttackTime();
            if (IsAttacking(time.Value) || !character.GetIsGrounded().Value || character.GetIsCrouching().Value)
                return;

            time.Value = character.GetMotorConfig().attackDuration;
            character.GetAttackRequested().Invoke();
        }

        public static bool IsAttacking(float attackTime) => attackTime > 0f;

        public static bool IsAttacking(IEntity character) => IsAttacking(character.GetAttackTime().Value);

        public static float Countdown(float attackTime, float dt) => Mathf.Max(0f, attackTime - dt);

        /// <summary>The move the motor gets: none while a swing holds the character still.</summary>
        public static Vector3 Movement(Vector3 move, float attackTime) => IsAttacking(attackTime) ? Vector3.zero : move;
    }
}
