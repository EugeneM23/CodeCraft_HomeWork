using UnityEngine;

namespace Game
{
    /// <summary>
    /// A tank's wiring shorts now and then (the user): for a second or so its lamps stutter - dead, browned out, flaring -
    /// then it is fine again for a good while. <see cref="Level(float)"/> is the share of their light to give this frame.
    /// </summary>
    public sealed class ElectricFault
    {
        private const float GAP_MIN = 15f;     // s between two shorts
        private const float GAP_MAX = 40f;
        private const float FIT_MIN = 0.4f;    // s a short lasts
        private const float FIT_MAX = 1.5f;

        private float _next = -1f;   // set on the first call: no Time in a MonoBehaviour's field initializer
        private float _until = -1f;
        private float _snapAt;
        private float _level = 1f;

        /// <summary>It just flared this frame (sparks fly).</summary>
        public bool Flared { get; private set; }

        public float Level() => Level(Time.time);

        /// <summary>The share of light at time <paramref name="t"/> s; the clock must not run backwards.</summary>
        public float Level(float t)
        {
            Flared = false;
            if (_next < 0f)
                _next = t + Random.Range(6f, 25f);
            if (t >= _next && t >= _until)
            {
                _until = t + Random.Range(FIT_MIN, FIT_MAX);
                _next = _until + Random.Range(GAP_MIN, GAP_MAX);
            }
            if (t >= _until)
                return 1f;
            if (t >= _snapAt)
            {
                _snapAt = t + Random.Range(0.03f, 0.12f);
                float roll = Random.value;
                _level = roll < 0.45f ? 0f : roll < 0.75f ? Random.Range(0.15f, 0.5f) : Random.Range(1.05f, 1.35f);
                Flared = _level > 1f;
            }
            return _level;
        }
    }
}
