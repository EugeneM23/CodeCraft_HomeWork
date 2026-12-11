using UnityEngine;

namespace Game
{
    /// <summary>
    /// What the character's animator plays, from its motion:
    /// - the speed over the ground drives the locomotion blend (idle → walk → run);
    /// - past the run's own speed the run plays faster (a sprint);
    /// - the crouch and the ground are passed on as they are;
    /// - a jump and an attack start their clips.
    /// </summary>
    public static class CharacterAnimationUseCase
    {
        public const string SPEED = "Speed";
        public const string MOTION_SCALE = "MotionScale";
        public const string CROUCH = "Crouch";
        public const string GROUNDED = "Grounded";
        public const string JUMP = "Jump";
        public const string ATTACK = "Attack";
        private const float SPEED_DAMPING = 0.1f;   // s: the blend follows the speed this softly

        private static readonly int SpeedId = Animator.StringToHash(SPEED);
        private static readonly int MotionScaleId = Animator.StringToHash(MOTION_SCALE);
        private static readonly int CrouchId = Animator.StringToHash(CROUCH);
        private static readonly int GroundedId = Animator.StringToHash(GROUNDED);
        private static readonly int JumpId = Animator.StringToHash(JUMP);
        private static readonly int AttackId = Animator.StringToHash(ATTACK);

        /// <summary>1 up to the run clip's own speed, faster past it, so the feet keep up with a sprint.</summary>
        public static float MotionScale(float speed, float runClipSpeed) =>
            runClipSpeed > 0f ? Mathf.Max(1f, speed / runClipSpeed) : 1f;

        public static void Apply(Animator animator, Vector3 velocity, bool crouching, bool grounded, float runClipSpeed, float dt)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            animator.SetFloat(SpeedId, speed, SPEED_DAMPING, dt);
            animator.SetFloat(MotionScaleId, MotionScale(speed, runClipSpeed));
            animator.SetBool(CrouchId, crouching);
            animator.SetBool(GroundedId, grounded);
        }

        public static void PlayJump(Animator animator) => animator.SetTrigger(JumpId);

        public static void PlayAttack(Animator animator) => animator.SetTrigger(AttackId);
    }
}
