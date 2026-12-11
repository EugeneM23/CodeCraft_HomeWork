using UnityEngine;

namespace Game
{
    /// <summary>
    /// Smooth random signals, ported from MayaScripts' maya_camshake (noise, fractal, tremor). Each is a pure
    /// function of the time, a seed and a stream: the same arguments always give the same value.
    /// - Noise: Gaussian knots through a uniform cubic B-spline (C2, no overshoot), unit RMS, swinging about hz
    ///   times a second. The knots come from a hash, not from numpy's generator.
    /// - Fractal: octaves of noise at hz × 2^k with amplitude gain^k, back to unit RMS.
    /// - Tremor: a sine at hz whose amplitude swells and fades and whose phase wanders, both slowly — a hand's
    ///   tremor is a rhythm, not a hiss. Unit RMS.
    /// </summary>
    public static class SmoothNoiseUseCase
    {
        private const float KNOTS_PER_CYCLE = 5.57f;   // a spline through white knots crosses zero 0.359 times a knot
        private const float TREMOR_SWELL = 0.45f;
        private const float TREMOR_WANDER = 0.6f;
        private const int TREMOR_STREAMS = 100000;
        private const float TWO_PI = 2f * Mathf.PI;

        private static readonly float InverseRms = 1f / Mathf.Sqrt(SplineMeanVariance());
        private static readonly float TremorNorm = 1f / Mathf.Sqrt((1f + TREMOR_SWELL * TREMOR_SWELL) * 0.5f);

        public static float Noise(float seconds, int seed, int stream, float hz)
        {
            if (hz <= 0f)
                return 0f;

            float u = seconds * hz * KNOTS_PER_CYCLE;
            int i = Mathf.FloorToInt(u);
            float t = u - i;
            Basis(t, out float b0, out float b1, out float b2, out float b3);
            float sum = b0 * Knot(seed, stream, i - 1) + b1 * Knot(seed, stream, i) + b2 * Knot(seed, stream, i + 1) +
                        b3 * Knot(seed, stream, i + 2);
            return sum * InverseRms;
        }

        public static float Fractal(float seconds, int seed, int stream, float hz, int octaves, float gain = 0.5f)
        {
            float total = 0f;
            float norm = 0f;
            float amplitude = 1f;
            float rate = hz;
            for (int k = 0; k < octaves; k++)
            {
                total += amplitude * Noise(seconds, seed, stream * 16 + k, rate);
                norm += amplitude * amplitude;
                amplitude *= gain;
                rate *= 2f;
            }

            return norm > 0f ? total / Mathf.Sqrt(norm) : total;
        }

        public static float Tremor(float seconds, int seed, int stream, float hz)
        {
            if (hz <= 0f)
                return 0f;

            float slow = Mathf.Max(hz / 7f, 0.1f);
            int streams = TREMOR_STREAMS + 4 * stream;
            float swell = 1f + TREMOR_SWELL * Noise(seconds, seed, streams + 1, slow);
            float wander = TREMOR_WANDER * Noise(seconds, seed, streams + 2, 0.5f * slow);
            float start = TWO_PI * Uniform(Hash(seed, streams + 3, 0, 0x2545F491u));
            float cycle = Mathf.Repeat(hz * seconds, 1f);   // the phase kept small, so float time stays precise
            return swell * Mathf.Sin(TWO_PI * cycle + wander + start) * TremorNorm;
        }

        private static void Basis(float t, out float b0, out float b1, out float b2, out float b3)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            float s = 1f - t;
            b0 = s * s * s / 6f;
            b1 = (3f * t3 - 6f * t2 + 4f) / 6f;
            b2 = (-3f * t3 + 3f * t2 + 3f * t + 1f) / 6f;
            b3 = t3 / 6f;
        }

        // The mean of the squared basis weights over a knot interval: a spline through unit Gaussian knots has this variance.
        private static float SplineMeanVariance()
        {
            const int samples = 4000;
            double sum = 0.0;
            for (int i = 0; i < samples; i++)
            {
                Basis(i / (float)samples, out float b0, out float b1, out float b2, out float b3);
                sum += b0 * b0 + b1 * b1 + b2 * b2 + b3 * b3;
            }

            return (float)(sum / samples);
        }

        // A standard normal knot for (seed, stream, index), by Box-Muller from two hashed uniforms.
        private static float Knot(int seed, int stream, int index)
        {
            float u1 = Mathf.Max(Uniform(Hash(seed, stream, index, 0x9E3779B9u)), 1e-7f);
            float u2 = Uniform(Hash(seed, stream, index, 0x85EBCA6Bu));
            return Mathf.Sqrt(-2f * Mathf.Log(u1)) * Mathf.Cos(TWO_PI * u2);
        }

        private static float Uniform(uint hash) => (hash >> 8) * (1f / 16777216f);

        private static uint Hash(int seed, int stream, int index, uint salt)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)stream * 668265263u + (uint)index * 2246822519u + salt;
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return h ^ (h >> 16);
            }
        }
    }
}
