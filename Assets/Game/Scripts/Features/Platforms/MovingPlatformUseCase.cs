using UnityEngine;

namespace Game
{
    /// <summary>Where a moving platform is at a time: an eased there-and-back and a steady turn.</summary>
    public static class MovingPlatformUseCase
    {
        public static Vector3 Position(in PlatformRoute route, float time)
        {
            if (route.period <= 0f)
                return route.origin;

            float phase = 0.5f - 0.5f * Mathf.Cos(time / route.period * 2f * Mathf.PI);
            return route.origin + route.offset * phase;
        }

        public static Quaternion Rotation(in PlatformRoute route, float time) =>
            Quaternion.Euler(0f, route.spinSpeed * time, 0f) * route.startRotation;
    }
}
