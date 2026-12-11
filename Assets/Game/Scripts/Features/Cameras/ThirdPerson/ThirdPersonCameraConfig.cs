using UnityEngine;

namespace Game
{
    /// <summary>The third-person orbit camera's tuning.</summary>
    [CreateAssetMenu(menuName = "Game/Cameras/Third Person Camera Config", fileName = "ThirdPersonCameraConfig")]
    public sealed class ThirdPersonCameraConfig : ScriptableObject
    {
        [Tooltip("How far behind the look point the camera stays, m.")]
        [Min(0)] public float distance = 4f;
        [Tooltip("The closest a wall may push the camera, m.")]
        [Min(0)] public float minDistance = 0.5f;
        [Tooltip("How far right of the character the camera looks from (over the shoulder), m; negative is the left shoulder.")]
        public float shoulderOffset = 0.35f;
        [Tooltip("Degrees per pixel of mouse motion.")]
        [Min(0)] public float sensitivity = 0.12f;
        [Range(-89, 89)] public float minPitch = -30f;
        [Range(-89, 89)] public float maxPitch = 70f;
        [Tooltip("The pitch the camera starts with, degrees.")]
        [Range(-89, 89)] public float startPitch = 15f;
        [Tooltip("The camera's size against walls, m.")]
        [Min(0)] public float collisionRadius = 0.2f;
        [Tooltip("How fast the camera comes back out after a wall, m/s.")]
        [Min(0)] public float returnSpeed = 6f;
        [Tooltip("What the camera does not go through. Must leave out the Character layer.")]
        public LayerMask collisionMask = ~0;

        [Header("Follow")]
        [Tooltip("How long the look point takes to catch the character across the ground, s.")]
        [Min(0)] public float followTime = 0.08f;
        [Tooltip("How long it takes up and down, s: softer, so steps and landings do not jerk the picture.")]
        [Min(0)] public float followTimeVertical = 0.2f;
        [Tooltip("The farthest the look point may trail the character, m.")]
        [Min(0)] public float maxLag = 1f;

        [Header("Framing by speed")]
        [Tooltip("The field of view at walk speed and slower, degrees.")]
        [Range(20, 120)] public float fieldOfView = 60f;
        [Tooltip("The field of view added at sprint speed, degrees.")]
        public float sprintFieldOfView = 10f;
        [Tooltip("The distance added at sprint speed, m.")]
        public float sprintDistance = 0.75f;
        [Tooltip("The distance taken off while crouching, m.")]
        public float crouchDistance = 0.8f;
        [Tooltip("How far ahead along the run the camera looks at sprint speed, m.")]
        [Min(0)] public float lookAhead = 0.6f;
        [Tooltip("How long the framing takes to follow the speed and the crouch, s.")]
        [Min(0)] public float framingTime = 0.3f;

        [Header("Recenter behind the character")]
        [Tooltip("Seconds of a still mouse before the camera turns behind the running character.")]
        [Min(0)] public float recenterDelay = 1.2f;
        [Tooltip("The turn rate at sprint speed, degrees/s; slower runs turn slower.")]
        [Min(0)] public float recenterSpeed = 90f;
        [Tooltip("The slowest run that turns the camera, m/s.")]
        [Min(0)] public float recenterMinSpeed = 1f;
        [Tooltip("A run more than this many degrees from the view (toward the camera) does not turn it.")]
        [Range(0, 180)] public float recenterMaxAngle = 135f;

        [Header("Shake presets")]
        [Tooltip("The camera shake presets (bobbing, handheld, landing); F1, F2, F3, F4 pick them in Play, in this order.")]
        public CameraShakeConfig[] shakePresets;
        [Tooltip("The preset the camera starts with: its index in the list.")]
        [Min(0)] public int startPreset = 1;
    }
}
