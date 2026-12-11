using UnityEngine;

namespace Game
{
    /// <summary>Turning about the vertical.</summary>
    public static class RotateUseCase
    {
        private const float MIN_DIRECTION = 0.0001f;

        /// <summary>Turns toward a horizontal direction at a limited speed; no direction keeps the rotation.</summary>
        public static Quaternion TurnTowards(Quaternion rotation, Vector3 direction, float degreesPerSecond, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < MIN_DIRECTION)
                return rotation;

            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            return Quaternion.RotateTowards(rotation, target, degreesPerSecond * dt);
        }
    }
}
