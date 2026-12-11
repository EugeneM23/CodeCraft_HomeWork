using UnityEngine;

namespace Game
{
    /// <summary>
    /// What the character's animator plays, from its motion: the speed over the ground (the locomotion blend:
    /// idle → walk → run), the run played faster past its own speed (a sprint), and the crouch.
    /// </summary>
    public static class CharacterAnimationUseCase
    {
        public const string SPEED = "Speed";
        public const string MOTION_SCALE = "MotionScale";
        public const string CROUCH = "Crouch";
        private const float SPEED_DAMPING = 0.1f;   // s: the blend follows the speed this softly

        private static readonly int SpeedId = Animator.StringToHash(SPEED);
        private static readonly int MotionScaleId = Animator.StringToHash(MOTION_SCALE);
        private static readonly int CrouchId = Animator.StringToHash(CROUCH);

        /// <summary>1 up to the run clip's own speed, faster past it, so the feet keep up with a sprint.</summary>
        public static float MotionScale(float speed, float runClipSpeed) =>
            runClipSpeed > 0f ? Mathf.Max(1f, speed / runClipSpeed) : 1f;

        public static void Apply(Animator animator, Vector3 velocity, bool crouching, float runClipSpeed, float dt)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            animator.SetFloat(SpeedId, speed, SPEED_DAMPING, dt);
            animator.SetFloat(MotionScaleId, MotionScale(speed, runClipSpeed));
            animator.SetBool(CrouchId, crouching);
        }
    }
}
