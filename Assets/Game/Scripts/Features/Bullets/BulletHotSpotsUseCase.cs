using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of a bullet's hot point (BulletHotSpots): how it cools from white-orange to dull red, where the glowing
    /// voxel and its light sit off the surface, how big and bright they are for a hit's power. Stateless: the rings of
    /// spots and lights belong to the component.
    /// </summary>
    public static class BulletHotSpotsUseCase
    {
        public const float SIZE = 0.07f;
        public const float GLOW = 12f;

        public static readonly Color WhiteHot = new(1f, 0.82f, 0.55f);
        public static readonly Color Orange = new(1f, 0.42f, 0.08f);
        public static readonly Color DullRed = new(0.55f, 0.05f, 0.01f);

        /// <summary>
        /// The glow at <paramref name="t"/> (0 just hit, 1 cold): white-orange, then orange, then dull red fading out.
        /// The alpha is the brightness (0..1) the light follows.
        /// </summary>
        public static Color Cooling(float t)
        {
            t = Mathf.Clamp01(t);
            Color c = t < 0.35f ? Color.Lerp(WhiteHot, Orange, t / 0.35f) : Color.Lerp(Orange, DullRed, (t - 0.35f) / 0.65f);
            // Smoothstep: holds hot a moment, then cools (half bright at mid-life, out at the end).
            c.a = 1f - t * t * (3f - 2f * t);
            return c;
        }

        /// <summary>The hot voxel half sunk into the surface: a glowing voxel in the hole, not a cube stuck on the wall.</summary>
        public static Vector3 SpotPoint(Vector3 point, Vector3 n, float power) => point + n * (SIZE * power * 0.15f);

        /// <summary>Where the hit's light burns: off the surface, further for a stronger hit.</summary>
        public static Vector3 LightPoint(Vector3 point, Vector3 n, float power) => point + n * (0.2f * power);

        /// <summary>The voxel's size at <paramref name="t"/>: it shrinks a third as it cools.</summary>
        public static float SpotSize(float scale, float t) => SIZE * scale * (1f - 0.35f * t);

        /// <summary>
        /// The ring of hit lights for a frame: each cools along <see cref="Cooling"/> (its colour, and its peak times the
        /// brightness) and goes off once out.
        /// </summary>
        public static void StepCoolingFlashes(in VfxUseCase.FlashRing ring, float deltaTime)
        {
            for (int i = 0; i < ring.Lights.Length; i++)
            {
                if (!VfxUseCase.AgeFlash(ring, i, deltaTime))
                    continue;
                if (ring.Age[i] >= ring.Life[i])
                {
                    ring.Lights[i].enabled = false;
                    continue;
                }
                Color c = Cooling(ring.Age[i] / ring.Life[i]);
                ring.Lights[i].color = c;
                ring.Lights[i].intensity = ring.Peak[i] * c.a;
            }
        }

        /// <summary>The voxel's drawn colour: bright enough to bloom while hot, a dim red ember at the end.</summary>
        public static Vector4 SpotColour(Color c)
        {
            float glow = Mathf.Lerp(0.6f, GLOW, c.a);
            return new Vector4(c.r * glow, c.g * glow, c.b * glow, 1f);
        }
    }
}
