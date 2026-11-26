using UnityEngine;

namespace Game
{
    /// <summary>
    /// How many of a pooled prefab to make ahead (CombatPoolPrewarm): as many as are alive at once under steady
    /// spawning, plus the biggest burst spawned in one go, capped.
    /// </summary>
    public static class PoolPrewarmUseCase
    {
        /// <summary>
        /// Alive at once under <paramref name="rate"/> spawns a second, each living <paramref name="lifeTime"/> s, plus
        /// the whole <paramref name="burst"/> (at least one) on top: a burst that empties the pool makes the rest
        /// mid-fight. 1..<paramref name="maxPerPrefab"/>.
        /// </summary>
        public static int CountAhead(float rate, float lifeTime, int burst, int maxPerPrefab)
        {
            int alive = Mathf.CeilToInt(Mathf.Min(rate * lifeTime, maxPerPrefab));
            return Mathf.Clamp(alive + Mathf.Max(1, burst), 1, maxPerPrefab);
        }

        /// <summary>
        /// A prefab asked for again: it keeps the higher rate and the bigger burst. False when neither grew (nothing
        /// to change).
        /// </summary>
        public static bool TryRaise(ref float rate, ref int burst, float newRate, int newBurst)
        {
            if (newRate <= rate && newBurst <= burst)
                return false;
            rate = Mathf.Max(newRate, rate);
            burst = Mathf.Max(newBurst, burst);
            return true;
        }
    }
}
