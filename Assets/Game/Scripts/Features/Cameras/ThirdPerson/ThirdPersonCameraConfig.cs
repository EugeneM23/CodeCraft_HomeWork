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

        [Header("Bobbing (the Bobbing mode of MayaScripts' maya_camshake)")]
        [Tooltip("The share of a real head's bobbing: 1 is a first-person head, 0 turns bobbing off.")]
        [Range(0, 2)] public float bobStrength = 0.5f;
        [Tooltip("Roll toward the stance foot, degrees peak to peak.")]
        [Min(0)] public float bobRoll = 1f;
        [Tooltip("A short jolt at every footfall, degrees (it drops half as many cm).")]
        [Min(0)] public float bobFootfall = 0.6f;
        [Tooltip("How much the steps differ from each other, %.")]
        [Range(0, 50)] public float bobVariation = 10f;
        [Tooltip("How fast the bobbing comes in and dies as the character starts, stops or leaves the ground, 1/s.")]
        [Min(0)] public float bobFade = 6f;
        [Tooltip("Slower than this the character stands and does not bob, m/s.")]
        [Min(0)] public float bobMinSpeed = 0.3f;

        [Header("Handheld (the Handheld mode of MayaScripts' maya_camshake)")]
        [Tooltip("The share of the operator's shake below; 0 turns it off. Maya's presets: Calm sway 2.57, speed 0.49, " +
                 "jitter 0.07 at 2.71 Hz, roll 0.38, drift 6.04; Handheld (the defaults); Nervous sway 1.8, speed 1.8, " +
                 "jitter 0.3 at 9.5 Hz, roll 0.5, drift 3.")]
        [Range(0, 2)] public float handheldStrength = 0.5f;
        [Tooltip("The slow sway of the body and the hands' corrections, degrees peak to peak.")]
        [Min(0)] public float handheldSway = 1f;
        [Tooltip("How fast the sway and the drift wander (1 is 0.25 Hz of sway).")]
        [Min(0.01f)] public float handheldSpeed = 1f;
        [Tooltip("The hands' tremor, degrees peak to peak.")]
        [Min(0)] public float handheldJitter = 0.12f;
        [Tooltip("The tremor's own rate, Hz.")]
        [Range(1, 15)] public float handheldJitterHz = 7f;
        [Tooltip("The roll's share of the sway and the tremor (0..1).")]
        [Range(0, 1)] public float handheldRoll = 0.4f;
        [Tooltip("The camera's own travel, cm peak to peak.")]
        [Min(0)] public float handheldDrift = 1.5f;

        [Header("Landing")]
        [Tooltip("Landings slower than this do not shake the camera, m/s.")]
        [Min(0)] public float landingMinSpeed = 3f;
        [Tooltip("The camera's drop per m/s of landing speed above the minimum, m.")]
        [Min(0)] public float landingDrop = 0.03f;
        [Tooltip("The nod down per m/s of landing speed above the minimum, degrees.")]
        [Min(0)] public float landingPitch = 0.6f;
        [Min(0)] public float landingMaxDrop = 0.3f;
        [Min(0)] public float landingMaxPitch = 5f;
        [Tooltip("The landing's wave, crest to crest, s.")]
        [Min(0.01f)] public float landingWave = 0.35f;
        [Tooltip("How long the landing rings, s.")]
        [Min(0.01f)] public float landingSpan = 0.6f;
    }
}
