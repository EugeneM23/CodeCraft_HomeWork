using UnityEngine;

namespace Game
{
    /// <summary>
    /// Generic steps of a light's life, for any lamp (town lamps, tank lamps, the searchlight, red windows): a faint hum,
    /// a swell, a noise or timed blink, a fit's random level (dark, a brownout or a flare), when fits come, a fade
    /// between off and on and a hand's tremor. Everything comes in as arguments.
    /// </summary>
    public static class LightFlickerUseCase
    {
        /// <summary>
        /// A share of full light that hums: 1 less up to <paramref name="depth"/> of Perlin noise at
        /// (<paramref name="seed"/>, <paramref name="time"/> × <paramref name="rate"/>).
        /// </summary>
        public static float HumLevel(float depth, float seed, float time, float rate) =>
            1f - depth * Mathf.PerlinNoise(seed, time * rate);

        /// <summary>From <paramref name="min"/> to 1, swelling on noise of <paramref name="seed"/> at <paramref name="rate"/>.</summary>
        public static float SwellLevel(float seed, float time, float rate, float min) =>
            Mathf.Lerp(min, 1f, Mathf.PerlinNoise(seed, time * rate));

        /// <summary>Off for the moments the noise of <paramref name="seed"/> at <paramref name="rate"/> dips under <paramref name="share"/>.</summary>
        public static bool NoiseBlink(float seed, float time, float rate, float share) =>
            Mathf.PerlinNoise(seed, time * rate) < share;

        /// <summary>A blink: 1 for the first <paramref name="onFor"/> s of every <paramref name="period"/> s (shifted by <paramref name="phase"/>), else 0.</summary>
        public static float BlinkLevel(float time, float phase, float period, float onFor) =>
            Mathf.Repeat(time + phase, period) < onFor ? 1f : 0f;

        /// <summary>
        /// A fit's level, rolled: below <paramref name="darkBelow"/> dark (0), below <paramref name="brownBelow"/> a
        /// brownout in [<paramref name="brownMin"/>, <paramref name="brownMax"/>), else a flare in
        /// [<paramref name="flareMin"/>, <paramref name="flareMax"/>). One Random.value, then at most one Random.Range.
        /// </summary>
        public static float RollFitLevel(float darkBelow, float brownBelow, float brownMin, float brownMax, float flareMin, float flareMax)
        {
            float roll = Random.value;
            return roll < darkBelow ? 0f : roll < brownBelow ? Random.Range(brownMin, brownMax) : Random.Range(flareMin, flareMax);
        }

        /// <summary>
        /// Fits now and then: once the gap is over and the last fit done, a new one starts lasting
        /// <paramref name="fitMin"/>..<paramref name="fitMax"/> s, the next one <paramref name="gapMin"/>..<paramref name="gapMax"/> s after.
        /// True: one started at <paramref name="time"/>.
        /// </summary>
        public static bool TryStartFit(float time, ref float nextFit, ref float fitUntil, float fitMin, float fitMax, float gapMin, float gapMax)
        {
            if (time < nextFit || time < fitUntil)
                return false;
            fitUntil = time + Random.Range(fitMin, fitMax);
            nextFit = fitUntil + Random.Range(gapMin, gapMax);
            return true;
        }

        /// <summary>A level moved <paramref name="step"/> towards 1 (<paramref name="on"/>) or 0.</summary>
        public static float Fade(float level, bool on, float step) => Mathf.MoveTowards(level, on ? 1f : 0f, step);

        /// <summary>The tremor of a hand: each axis -0.5..0.5, shaking at <paramref name="rate"/>.</summary>
        public static Vector3 Tremor(float time, float rate) =>
            new(Mathf.PerlinNoise(time * rate, 1.3f) - 0.5f, Mathf.PerlinNoise(time * rate, 4.7f) - 0.5f,
                Mathf.PerlinNoise(time * rate, 8.1f) - 0.5f);
    }
}
