using UnityEngine;

namespace Game
{
    /// <summary>The character motor's tuning: speeds, jump, ground rules, capsule, pushing.</summary>
    [CreateAssetMenu(menuName = "Game/Character/Motor Config", fileName = "CharacterMotorConfig")]
    public sealed class CharacterMotorConfig : ScriptableObject
    {
        [Header("Speed")]
        [Min(0)] public float walkSpeed = 4f;
        [Min(0)] public float sprintSpeed = 7f;
        [Min(0)] public float crouchSpeed = 2f;
        [Tooltip("How fast the body gets to the input speed on the ground, m/s².")]
        [Min(0)] public float groundAcceleration = 40f;
        [Tooltip("How fast the body stops on the ground without input, m/s².")]
        [Min(0)] public float groundDeceleration = 50f;
        [Tooltip("Air control: how fast the horizontal speed changes in the air, m/s².")]
        [Min(0)] public float airAcceleration = 10f;

        [Header("Jump and fall")]
        [Min(0)] public float jumpHeight = 1.2f;
        [Min(0)] public float gravity = 25f;
        [Tooltip("Gravity multiplier while falling: above 1 makes the fall heavier than the rise.")]
        [Min(1)] public float fallGravityMultiplier = 1.6f;
        [Min(0)] public float maxFallSpeed = 40f;
        [Tooltip("How long after leaving the ground a jump still works, s.")]
        [Min(0)] public float coyoteTime = 0.12f;
        [Tooltip("How long a jump press waits for the ground, s.")]
        [Min(0)] public float jumpBufferTime = 0.15f;

        [Header("Ground")]
        [Tooltip("The steepest slope the character stands and walks on, degrees; steeper ones it slides down.")]
        [Range(0, 89)] public float slopeLimit = 45f;
        [Tooltip("The highest step the character walks up without jumping, m.")]
        [Min(0)] public float stepHeight = 0.35f;
        [Tooltip("How far down the body is pulled to stay on the ground over slopes and step edges, m.")]
        [Min(0)] public float snapDistance = 0.3f;
        [Tooltip("How far below the capsule the ground is still found, m.")]
        [Min(0)] public float groundProbeDistance = 0.1f;
        [Tooltip("The gap kept between the capsule and what it touches, m.")]
        [Min(0.001f)] public float skinWidth = 0.02f;
        [Range(1, 8)] public int maxSlideIterations = 4;
        [Tooltip("What the capsule collides with. Must leave out the Character layer.")]
        public LayerMask collisionMask = ~0;

        [Header("Capsule")]
        [Min(0.05f)] public float radius = 0.35f;
        [Min(0.1f)] public float standHeight = 1.8f;
        [Min(0.1f)] public float crouchHeight = 1f;
        [Tooltip("How fast the capsule grows or shrinks when standing up or crouching, m/s.")]
        [Min(0)] public float crouchTransitionSpeed = 8f;
        [Tooltip("How far below the top of the capsule the camera looks from, m.")]
        [Min(0)] public float pivotBelowTop = 0.2f;

        [Header("Facing")]
        [Tooltip("How fast the body turns to the input direction, degrees/s.")]
        [Min(0)] public float facingSpeed = 720f;

        [Header("Attack")]
        [Tooltip("How long an attack holds the character still: no running, turning or jumping, s.")]
        [Min(0)] public float attackDuration = 1.3f;

        [Header("Pushing")]
        [Tooltip("The most force the character pushes a dynamic body with, N.")]
        [Min(0)] public float maxPushForce = 800f;
    }
}
