namespace Game
{
    /// <summary>
    /// Plain timers on values the caller keeps: a cooldown on a clock, a repeat that starts over each time it fires, and
    /// a one-off wait. Stateless; shared by every feature that counts time (turrets, zombie re-planning, knockdowns).
    /// </summary>
    public static class TimerUseCase
    {
        /// <summary>
        /// A cooldown on a clock: true when <paramref name="now"/> has reached <paramref name="nextTime"/>; the next is
        /// then <paramref name="interval"/> on from now. False leaves it as it was.
        /// </summary>
        public static bool TryFire(ref float nextTime, float now, float interval)
        {
            if (now < nextTime)
                return false;
            nextTime = now + interval;
            return true;
        }

        /// <summary>
        /// Counts <paramref name="deltaTime"/> on; true once <paramref name="period"/> has passed, and the count starts
        /// over from 0.
        /// </summary>
        public static bool Repeat(ref float elapsed, float deltaTime, float period)
        {
            elapsed += deltaTime;
            if (elapsed < period)
                return false;
            elapsed = 0f;
            return true;
        }

        /// <summary>Counts <paramref name="deltaTime"/> on; true once <paramref name="duration"/> has passed (it keeps counting).</summary>
        public static bool Elapse(ref float elapsed, float deltaTime, float duration)
        {
            elapsed += deltaTime;
            return elapsed >= duration;
        }

        /// <summary>
        /// Something done at a rate (spawning, throwing, emitting): <paramref name="amount"/> (rate × time, per metre ×
        /// metres...) is added to what is owed, the whole ones are taken off and returned, the fraction waits for next time.
        /// </summary>
        public static int TakeWhole(ref float owed, float amount)
        {
            owed += amount;
            int count = UnityEngine.Mathf.FloorToInt(owed);
            owed -= count;
            return count;
        }

        /// <summary>Share of <paramref name="duration"/> passed, 0..1; a zero duration is done at once.</summary>
        public static float Progress(float elapsed, float duration) =>
            duration > 0f ? UnityEngine.Mathf.Clamp01(elapsed / duration) : 1f;
    }
}
