using UnityEngine;

namespace Game
{
    /// <summary>Crouching: how tall the capsule should be, whether there is room to stand, and the capsule's shape.</summary>
    public static class CrouchUseCase
    {
        private const float HEIGHT_EPSILON = 0.001f;

        /// <summary>Crouch while the key is held; otherwise stand, but only if a standing capsule fits.</summary>
        public static float TargetHeight(bool crouchHeld, float currentHeight, Vector3 position, CharacterMotorConfig config)
        {
            if (crouchHeld)
                return config.crouchHeight;
            if (currentHeight >= config.standHeight - HEIGHT_EPSILON)
                return config.standHeight;
            return CanStandUp(position, config) ? config.standHeight : config.crouchHeight;
        }

        /// <summary>Nothing is in the space of a standing capsule (the own collider is on the Character layer, outside the mask).</summary>
        public static bool CanStandUp(Vector3 position, CharacterMotorConfig config)
        {
            float radius = config.radius - config.skinWidth;
            Vector3 bottom = position + Vector3.up * (config.radius + config.skinWidth);
            Vector3 top = position + Vector3.up * (config.standHeight - config.radius);
            return !Physics.CheckCapsule(bottom, top, radius, config.collisionMask, QueryTriggerInteraction.Ignore);
        }

        public static bool IsCrouched(float targetHeight, CharacterMotorConfig config) =>
            targetHeight < config.standHeight - HEIGHT_EPSILON;

        public static float MoveHeight(float current, float target, CharacterMotorConfig config, float dt) =>
            Mathf.MoveTowards(current, target, config.crouchTransitionSpeed * dt);

        /// <summary>Sets the capsule (bottom stays at the feet), the camera's look point and the squashed look.</summary>
        public static void ApplyHeight(float height, CapsuleCollider capsule, Transform pivot, Transform visual,
            CharacterMotorConfig config, bool force)
        {
            if (!force && Mathf.Approximately(capsule.height, height) && Mathf.Approximately(capsule.radius, config.radius))
                return;

            capsule.radius = config.radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            pivot.localPosition = new Vector3(0f, height - config.pivotBelowTop, 0f);
            visual.localScale = new Vector3(1f, height / config.standHeight, 1f);
        }
    }
}
