using UnityEngine;

namespace Game
{
    /// <summary>
    /// A damped spring on values the caller keeps (offset <c>x</c> from rest and its rate <c>v</c>), stepped with
    /// semi-implicit Euler, plus the stops it may hit and the exponential smoothing that eases a value towards another.
    /// Stateless; shared by every feature that springs or eases (the gun's nod, the suspension).
    /// </summary>
    public static class SpringUseCase
    {
        /// <summary>
        /// Stiffness (1/s²) and damping (1/s) of a spring that swings at <paramref name="frequencyHz"/> and dies at
        /// <paramref name="dampingRatio"/> (1 — no overshoot).
        /// </summary>
        public static void FromFrequency(float frequencyHz, float dampingRatio, out float stiffness, out float damping)
        {
            float w = 2f * Mathf.PI * frequencyHz;
            stiffness = w * w;
            damping = 2f * dampingRatio * w;
        }

        /// <summary>
        /// One step: the rate takes the outside <paramref name="force"/> (per unit mass), the pull back to rest and the
        /// damping; the offset then moves at the new rate.
        /// </summary>
        public static void Step(ref float x, ref float v, float force, float stiffness, float damping, float deltaTime)
        {
            v += (force - stiffness * x - damping * v) * deltaTime;
            x += v * deltaTime;
        }

        /// <summary><see cref="Step(ref float,ref float,float,float,float,float)"/> on each axis of a vector.</summary>
        public static void Step(ref Vector3 x, ref Vector3 v, Vector3 force, float stiffness, float damping,
            float deltaTime)
        {
            v += (force - stiffness * x - damping * v) * deltaTime;
            x += v * deltaTime;
        }

        /// <summary>
        /// At ±<paramref name="limit"/> the offset hits a stop: it is held there and bounces back off it, keeping
        /// <paramref name="keep"/> of its rate. True when it hit.
        /// </summary>
        public static bool BounceOffStops(ref float x, ref float v, float limit, float keep)
        {
            if (x > limit || x < -limit)
            {
                x = Mathf.Clamp(x, -limit, limit);
                v = -v * keep;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Share of the way to its target a value eased with time constant <paramref name="timeConstant"/> goes in
        /// <paramref name="deltaTime"/>: <c>1 − e^(−dt/τ)</c>, the same whatever the frame rate.
        /// </summary>
        public static float SmoothFactor(float deltaTime, float timeConstant) => 1f - Mathf.Exp(-deltaTime / timeConstant);

        /// <summary>
        /// Share of a value left after <paramref name="deltaTime"/> of decay at <paramref name="rate"/> (1/s): <c>e^(−rate·dt)</c>
        /// — the velocity drag keeps, or <c>1 − Decay</c> eased toward a target given as a rate, not a time constant.
        /// </summary>
        public static float Decay(float deltaTime, float rate) => Mathf.Exp(-rate * deltaTime);

        /// <summary>
        /// Share of the way to its target a value eased at <paramref name="rate"/> (1/s) goes in <paramref name="deltaTime"/>:
        /// <c>1 − e^(−rate·dt)</c> — <see cref="SmoothFactor"/> for an ease given as a rate, not a time constant.
        /// </summary>
        public static float SmoothRate(float deltaTime, float rate) => 1f - Mathf.Exp(-rate * deltaTime);
    }
}
