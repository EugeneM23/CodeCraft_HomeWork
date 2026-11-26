using UnityEngine;

namespace Game
{
    /// <summary>Procedural noise on the plane, shared by every feature that wants a natural-looking pattern (mud relief).</summary>
    public static class NoiseUseCase
    {
        /// <summary>
        /// Three octaves of value noise at <paramref name="p"/>, 0..1; the same point always gives the same value. The same
        /// sum as MudFbm in Shaders/Mud/MudCommon.hlsl, so the CPU and the GPU see the same ground: change both together.
        /// </summary>
        public static float Fbm(Vector2 p)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            for (int octave = 0; octave < 3; octave++)
            {
                sum += ValueNoise(p) * amplitude;
                p = p * 2.03f + new Vector2(17.1f, 17.1f);
                amplitude *= 0.5f;
            }
            return sum / 0.875f;
        }

        private static float Frac(float v) => v - Mathf.Floor(v);

        private static float Hash(Vector2 p)
        {
            p = new Vector2(Frac(p.x * 123.34f), Frac(p.y * 456.21f));
            float d = Vector2.Dot(p, p + new Vector2(45.32f, 45.32f));
            p += new Vector2(d, d);
            return Frac(p.x * p.y);
        }

        private static float ValueNoise(Vector2 p)
        {
            Vector2 i = new(Mathf.Floor(p.x), Mathf.Floor(p.y));
            Vector2 f = p - i;
            Vector2 u = new(f.x * f.x * (3f - 2f * f.x), f.y * f.y * (3f - 2f * f.y));

            float a = Hash(i);
            float b = Hash(i + new Vector2(1f, 0f));
            float c = Hash(i + new Vector2(0f, 1f));
            float d = Hash(i + new Vector2(1f, 1f));
            return Mathf.Lerp(Mathf.Lerp(a, b, u.x), Mathf.Lerp(c, d, u.x), u.y);
        }
    }
}
