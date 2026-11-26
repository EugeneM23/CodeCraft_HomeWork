using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The cockroaches' sounds (<see cref="SandboxRoaches"/>, the user: more repulsive), made from noise here, the project has none:
    /// a dry rustle of shells and legs that swells with how many are about the tank, a hiss now and then (the hissing cockroach),
    /// and a crunch for each one that dies by the tank. What plays and how loud; the samples of each sound. No state: the
    /// random rolls are the caller's (UnityEngine.Random, in its order).
    /// </summary>
    public static class RoachSoundUseCase
    {
        /// <summary>Metres round the tank that count for the rustle.</summary>
        public const float NEAR = 9f;
        /// <summary>This many about the tank: the rustle at full.</summary>
        public const int RUSTLE_FULL = 40;
        public const float RUSTLE_VOLUME = 0.55f;
        public const float HISS_VOLUME = 0.7f;
        public const float CRUNCH_VOLUME = 0.9f;
        /// <summary>The roaches about the tank are counted this often, s.</summary>
        public const float COUNT_EVERY = 0.25f;
        /// <summary>At most a crunch this often, s.</summary>
        public const float CRUNCH_GAP = 0.07f;
        /// <summary>Samples a second of the made sounds.</summary>
        public const int RATE = 44100;

        /// <summary>Live roaches of <paramref name="sim"/> within <see cref="NEAR"/> of <paramref name="tank"/>, counted up to <see cref="RUSTLE_FULL"/>.</summary>
        public static int CountNear(HordeSimulation sim, float3 tank)
        {
            int near = 0;
            for (int i = 0; i < sim.HighWater && near < RUSTLE_FULL; i++)
                if (sim.IsSlotLive(i) && math.distancesq(sim.GetTargetPosition(i), tank) < NEAR * NEAR)
                    near++;
            return near;
        }

        /// <summary>The rustle's volume eased toward its share for <paramref name="near"/> roaches about the tank (0.8 a second).</summary>
        public static float RustleVolume(float volume, int near, float deltaTime)
        {
            float want = RUSTLE_VOLUME * Mathf.Clamp01(near / (float)RUSTLE_FULL);
            return Mathf.MoveTowards(volume, want, deltaTime * 0.8f);
        }

        /// <summary>A hiss is due: more than three about the tank, and its time (<paramref name="hissAt"/>) has come.</summary>
        public static bool HissDue(int near, float time, float hissAt) => near > 3 && time >= hissAt;

        /// <summary>Seconds to the next hiss for <paramref name="near"/> roaches about the tank: the more, the sooner (<paramref name="roll"/>: 1.5..4.5).</summary>
        public static float HissGap(int near, float roll) => roll * (RUSTLE_FULL / (float)Mathf.Max(near, 8)) * 0.5f;

        /// <summary>
        /// A crunch is due: one fewer alive than last time with some about the tank, and not too soon after the last one
        /// (<paramref name="crunchAt"/>: the next is then <see cref="CRUNCH_GAP"/> on).
        /// </summary>
        public static bool CrunchDue(int alive, int lastAlive, int near, float time, ref float crunchAt) =>
            alive < lastAlive && near > 0 && TimerUseCase.TryFire(ref crunchAt, time, CRUNCH_GAP);

        /// <summary>Dry clicks of shells and claws, scattered: sparse sharp ticks over a faint scratchy hiss, two seconds, looped.</summary>
        public static float[] RustleSamples()
        {
            var rng = new Unity.Mathematics.Random(31);
            int length = RATE * 2;
            var data = new float[length];
            float last = 0f;
            for (int i = 0; i < length; i++)
            {
                float white = rng.NextFloat(-1f, 1f);
                float high = white - last; // a crude high-pass: scratchy
                last = white;
                data[i] = high * 0.05f;
            }
            for (int k = 0; k < 900; k++)
            {
                int at = rng.NextInt(0, length - 400);
                float amp = rng.NextFloat(0.1f, 0.45f);
                int len = rng.NextInt(60, 300);
                for (int j = 0; j < len; j++)
                    data[at + j] += rng.NextFloat(-1f, 1f) * amp * math.exp(-j / (len * 0.25f));
            }
            return data;
        }

        /// <summary>The hissing cockroach's hiss: breathy noise, a quick swell and a long fade, a little rough.</summary>
        public static float[] HissSamples()
        {
            var rng = new Unity.Mathematics.Random(77);
            int length = (int)(RATE * 0.9f);
            var data = new float[length];
            float a = 0f, b = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float env = math.saturate(t / 0.08f) * math.pow(1f - t, 1.6f);
                float white = rng.NextFloat(-1f, 1f);
                a = math.lerp(a, white, 0.6f);          // a soft low-pass...
                float band = white - a;                // ...taken off: the breathy middle and top
                b = math.lerp(b, band, 0.5f);
                float rough = 0.75f + 0.25f * math.sin(i * 0.0021f) * math.sin(i * 0.013f);
                data[i] = b * env * rough * 0.9f;
            }
            return data;
        }

        /// <summary>A crunch: a cracking shell - a burst of hard clicks over a short wet squelch (each <paramref name="seed"/> its own).</summary>
        public static float[] CrunchSamples(uint seed)
        {
            var rng = new Unity.Mathematics.Random(seed * 101u + 7u);
            int length = (int)(RATE * 0.22f);
            var data = new float[length];
            float low = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)length;
                float white = rng.NextFloat(-1f, 1f);
                low = math.lerp(low, white, 0.08f);
                data[i] = low * 1.6f * math.exp(-t * 9f); // the squelch
            }
            for (int k = 0; k < 14; k++)
            {
                int at = rng.NextInt(0, length / 2);
                float amp = rng.NextFloat(0.4f, 1f) * (1f - at / (float)length);
                for (int j = 0; j < 90 && at + j < length; j++)
                    data[at + j] += rng.NextFloat(-1f, 1f) * amp * math.exp(-j / 18f);
            }
            return data;
        }
    }
}
