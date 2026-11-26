using UnityEngine;

namespace Game
{
    /// <summary>
    /// How a town lamp or traffic light behaves at night (TownLampLight is its shell): its character by its place, a sick
    /// lamp's fits, a traffic light's cycle, the sparks, and when it counts as broken.
    /// </summary>
    public static class TownLampUseCase
    {
        /// <summary>Share of its voxels a lamp keeps before it counts as broken.</summary>
        public const float BROKEN_SHARE = 0.85f;

        /// <summary>How far in front of a traffic light's glass its light sits.</summary>
        private static readonly Vector3 HeadOut = new(0f, 0f, -0.35f);

        public static readonly Color Red = new(1f, 0.12f, 0.08f);
        public static readonly Color Amber = new(1f, 0.6f, 0.1f);
        public static readonly Color Green = new(0.2f, 1f, 0.45f);

        /// <summary>A lamp's own traits (rolled by its place) and the state of a sick lamp's fits.</summary>
        public struct Fits
        {
            public float NextFit;
            public float FitUntil;
            public float DeadUntil;
            public float Level;
            public float Snap;
            public float Flare;
            public float Hum;
            public float HumDepth;
            public float Die;
        }

        /// <summary>A lamp's character by its place: half burn steady, a quarter are sick, some only spark, some are dead.</summary>
        public static TownLampLight.Mood PickMood(Vector3 position, bool trafficLight)
        {
            uint h = (uint)(Mathf.RoundToInt(position.x * 10f) * 73856093) ^ (uint)(Mathf.RoundToInt(position.z * 10f) * 19349663);
            h ^= h >> 13;
            h *= 0x5bd1e995;
            h ^= h >> 15;
            float roll = (h & 0xFFFF) / 65536f;
            if (trafficLight)
                return roll < 0.4f ? TownLampLight.Mood.Signals : roll < 0.65f ? TownLampLight.Mood.BlinkingAmber
                    : roll < 0.8f ? TownLampLight.Mood.Sick : roll < 0.9f ? TownLampLight.Mood.Sparking : TownLampLight.Mood.Dead;
            return roll < 0.5f ? TownLampLight.Mood.Steady : roll < 0.75f ? TownLampLight.Mood.Sick
                : roll < 0.87f ? TownLampLight.Mood.Sparking : TownLampLight.Mood.Dead;
        }

        /// <summary>A dead lamp and one that only sparks give no light at all.</summary>
        public static bool IsDark(TownLampLight.Mood mood) => mood is TownLampLight.Mood.Dead or TownLampLight.Mood.Sparking;

        /// <summary>Its traits, rolled by the lamp's place (the same lamp, the same traits), the first fit at <paramref name="now"/> + 0.5..6 s.</summary>
        public static Fits RollFits(Vector3 lampPosition, float now)
        {
            var rng = new System.Random(Mathf.RoundToInt(lampPosition.x * 37f + lampPosition.z * 101f));
            Fits fits = default;
            fits.Level = 1f;
            fits.NextFit = now + Roll(rng, 0.5f, 6f);
            fits.Snap = Roll(rng, 0.15f, 0.5f);
            fits.Flare = Roll(rng, 1.1f, 1.8f);
            fits.Hum = Roll(rng, 1.5f, 6f);
            fits.HumDepth = Roll(rng, 0.05f, 0.2f);
            fits.Die = Roll(rng, 0f, 0.5f);
            return fits;
        }

        private static float Roll(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);

        /// <summary>
        /// The lamp is broken: gone, or its voxel body gone or lost a good part of itself. <paramref name="whole"/> is
        /// its voxel count when first seen whole (0 until then).
        /// </summary>
        public static bool CheckBroken(bool lampAlive, bool hasBody, int solidCount, ref int whole)
        {
            if (hasBody && whole == 0)
                whole = solidCount;
            return !lampAlive || (whole > 0 && (!hasBody || solidCount < whole * BROKEN_SHARE));
        }

        /// <summary>A steady lamp's share of light: full with a faint hum.</summary>
        public static float HumLevel(in Fits fits, float x, float t) =>
            LightFlickerUseCase.HumLevel(fits.HumDepth, x * 3.1f, t, fits.Hum);

        /// <summary>
        /// A sparking lamp: no light, only now and then a shower of sparks off the glass. True when one is due, with
        /// how many sparks.
        /// </summary>
        public static bool TryStartSparks(float t, ref Fits fits, out int count)
        {
            count = 0;
            if (t < fits.NextFit)
                return false;
            fits.NextFit = t + Random.Range(0.6f, 4f);
            count = Random.Range(6, 16);
            return true;
        }

        /// <summary>
        /// A sick lamp at <paramref name="t"/>: steady with a hum, then a fit - it snaps between dark, a brownout and a
        /// flare, sparks fly; some fits end in the dark a while. Sets <see cref="Fits.Level"/>; true when sparks fly now,
        /// with how many.
        /// </summary>
        public static bool StepSick(float t, float x, ref Fits fits, out int sparks)
        {
            sparks = 0;
            if (t < fits.DeadUntil)
            {
                fits.Level = 0f;
                return false;
            }

            if (t >= fits.NextFit && t >= fits.FitUntil)
            {
                fits.FitUntil = t + Random.Range(0.3f, 2.2f);
                fits.NextFit = fits.FitUntil + Random.Range(1.5f, 12f);
                if (Random.value < fits.Die)
                {
                    fits.DeadUntil = fits.FitUntil + Random.Range(6f, 20f);
                    fits.NextFit = fits.DeadUntil + Random.Range(0.5f, 3f);
                }
            }

            if (t < fits.FitUntil)
            {
                if (Random.value < fits.Snap)
                {
                    fits.Level = LightFlickerUseCase.RollFitLevel(0.45f, 0.75f, 0.15f, 0.4f, 1.05f, fits.Flare);
                    if (fits.Level > 1f || Random.value < 0.25f)
                    {
                        sparks = Random.Range(5, 12);
                        return true;
                    }
                }
            }
            else
                fits.Level = HumLevel(fits, x, t);
            return false;
        }

        /// <summary>
        /// A traffic light's cycle at <paramref name="time"/>: red 6 s, green 6 s, amber 2 s. Its lamp
        /// <paramref name="head"/> (0 red, 1 amber, 2 green) and colour.
        /// </summary>
        public static void PickSignal(float time, out int head, out Color colour)
        {
            float c = Mathf.Repeat(time, 14f);
            if (c < 6f)
            {
                head = 0;
                colour = Red;
            }
            else if (c < 12f)
            {
                head = 2;
                colour = Green;
            }
            else
            {
                head = 1;
                colour = Amber;
            }
        }

        /// <summary>A broken traffic light's amber: on 0.6 s, off 0.6 s, its phase shifted by its hum.</summary>
        public static float BlinkAmber(in Fits fits, float t) => LightFlickerUseCase.BlinkLevel(t, fits.Hum, 1.2f, 0.6f);

        /// <summary>Where the light sits in front of the lamp's glass <paramref name="head"/> (world).</summary>
        public static Vector3 HeadPosition(Transform lamp, Vector3 head) => lamp.TransformPoint(head + HeadOut);

        /// <summary>A shower of <paramref name="count"/> sparks off one of its glasses. False when it has no lamp or glass.</summary>
        /// <param name="sparks">The level's hit sparks; null throws none (still true: the lamp had its fit).</param>
        public static bool EmitSparks(Transform lamp, Vector3[] heads, int count, VoxelSparks sparks)
        {
            if (lamp == null || heads == null || heads.Length == 0)
                return false;
            Vector3 at = lamp.TransformPoint(heads[Random.Range(0, heads.Length)]);
            CombatVfxUseCase.Emit(sparks, at, Vector3.down, Vector3.down + Random.insideUnitSphere * 0.6f, count, 0.5f);
            return true;
        }
    }
}
