using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The rules of an arena's waves (GDD §13, AI milestone-1 spec §3): the enemies' strength, the live limit and its
    /// refill, when a wave is due, how a wave joins the queue, when the arena is cleared. Stateless: the
    /// <see cref="ArenaDirector"/> keeps the queue and the clocks and passes them in.
    /// </summary>
    public static class ArenaWaveUseCase
    {
        /// <summary>
        /// Health and damage multiplier of arena <paramref name="arenaIndex"/> (1-based) without a run: the waves'
        /// chapter multiplier (1 when unset) × (1 + 0.06·(arena − 1)).
        /// </summary>
        public static float Strength(ArenaWaves waves, int arenaIndex)
        {
            float chapter = waves != null && waves.chapterMultiplier > 0f ? waves.chapterMultiplier : 1f;
            return chapter * (1f + ArenaDirector.ARENA_STRENGTH_STEP * (Mathf.Max(1, arenaIndex) - 1));
        }

        /// <summary>The waves' live limit; <see cref="ArenaDirector.DEFAULT_LIVE_LIMIT"/> when none is set.</summary>
        public static int LiveLimit(ArenaWaves waves) =>
            waves != null && waves.liveLimit > 0 ? waves.liveLimit : ArenaDirector.DEFAULT_LIVE_LIMIT;

        /// <summary>Wave <paramref name="next"/> is due: there is one, and the fight has lasted its delay (a missing wave: at once).</summary>
        public static bool IsWaveDue(ArenaWave[] waves, int waveCount, int next, float fight) =>
            next < waveCount && fight >= (waves[next]?.delay ?? 0f);

        /// <summary>Length of the queue for <paramref name="total"/> enemies: the current one if it holds them, else the next power of two.</summary>
        public static int QueueCapacity(int length, int total) => length < total ? Mathf.NextPowerOfTwo(total) : length;

        /// <summary>Seconds between two monsters of <paramref name="wave"/> (never negative).</summary>
        public static float SpawnInterval(ArenaWave wave) => Mathf.Max(0f, wave.spawnInterval);

        /// <summary>
        /// Puts the monsters of <paramref name="wave"/> at the queue's tail, what does not fit is dropped.
        /// Interleaved: a wave of crawlers and spitters comes out mixed, not kind after kind.
        /// </summary>
        public static void Enqueue(ArenaWave wave, EnemyKind[] queue, ref int tail)
        {
            ArenaWaveEntry[] entries = wave.entries;
            for (int round = 0; entries != null; round++)
            {
                bool any = false;
                for (int e = 0; e < entries.Length; e++)
                {
                    if (round >= entries[e].count)
                        continue;
                    any = true;
                    if (tail < queue.Length)
                        queue[tail++] = entries[e].kind;
                }

                if (!any)
                    break;
            }
        }

        /// <summary>
        /// The refill switch: on once live enemies drop under <see cref="ArenaDirector.REFILL_SHARE"/> of the limit,
        /// off at the limit, else as it was.
        /// </summary>
        public static bool Refill(bool refilling, int live, int limit)
        {
            if (live < limit * ArenaDirector.REFILL_SHARE)
                refilling = true;
            if (live >= limit)
                refilling = false;
            return refilling;
        }

        /// <summary>Every wave out, nothing queued or summoned and nothing alive: the arena is cleared.</summary>
        public static bool IsCleared(int nextWave, int waveCount, int queued, int summons, IArenaHorde horde) =>
            nextWave >= waveCount && queued == 0 && summons == 0 && (horde?.AliveCount ?? 0) == 0;
    }
}
