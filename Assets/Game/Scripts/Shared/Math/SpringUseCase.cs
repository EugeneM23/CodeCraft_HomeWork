using UnityEngine;

namespace Game
{
    /// <summary>
    /// A critically damped spring toward a target: it settles in about smoothTime without overshoot. Stateless;
    /// the caller keeps the velocity.
    /// </summary>
    public static class SpringUseCase
    {
        private const float MIN_TIME = 0.0001f;

        public static float Damp(float current, float target, ref float velocity, float smoothTime, float dt) =>
            Mathf.SmoothDamp(current, target, ref velocity, Mathf.Max(MIN_TIME, smoothTime), Mathf.Infinity, dt);

        public static Vector3 Damp(Vector3 current, Vector3 target, ref Vector3 velocity, float smoothTime, float dt) =>
            Vector3.SmoothDamp(current, target, ref velocity, Mathf.Max(MIN_TIME, smoothTime), Mathf.Infinity, dt);
    }
}
