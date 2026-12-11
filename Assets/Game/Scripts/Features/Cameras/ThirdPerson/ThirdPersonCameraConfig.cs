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
    }
}
