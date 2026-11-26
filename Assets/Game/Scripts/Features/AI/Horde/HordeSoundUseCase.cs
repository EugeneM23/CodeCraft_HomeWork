namespace Game.AIKit.Adapters
{
    /// <summary>
    /// How often and how loud the horde is heard (<see cref="HordeSoundView"/> plays it through <see cref="IHordeAudio"/>):
    /// the crowd's loops, the count of the living, the bites and the acid hits at most 4 times a second each (their throttles,
    /// <see cref="TimerUseCase.Elapse"/>), the share of the crowd near the tank. Allocates nothing.
    /// </summary>
    public static class HordeSoundUseCase
    {
        /// <summary>A throttled sound is heard at most once in this many seconds.</summary>
        public const float INTERVAL = 0.25f;

        /// <summary>Share of the <paramref name="alive"/> monsters that are near the tank (<paramref name="near"/>), 0..1; 0 with none alive.</summary>
        public static float DensityOf(int alive, int near) => alive > 0 ? (float)near / alive : 0f;

        /// <summary>The count of the living is told again: it changed since it was last heard (<paramref name="heard"/>).</summary>
        public static bool IsAliveNews(int alive, int heard) => alive != heard;

        /// <summary>
        /// A throttled sound: its <paramref name="throttle"/> runs on by <paramref name="deltaTime"/>; true (and the throttle starts over)
        /// when the sound is <paramref name="wanted"/> and the throttle ran out (<see cref="INTERVAL"/>).
        /// </summary>
        public static bool TryThrottle(ref float throttle, float deltaTime, bool wanted)
        {
            if (!TimerUseCase.Elapse(ref throttle, deltaTime, INTERVAL) || !wanted)
                return false;
            throttle = 0f;
            return true;
        }

        /// <summary>
        /// The count of the living is told (throttled): when it changed since last heard (<paramref name="heard"/>, then set to
        /// <paramref name="alive"/>) and its throttle ran out.
        /// </summary>
        public static bool TryTellAlive(ref float throttle, ref int heard, int alive, float deltaTime)
        {
            if (!TryThrottle(ref throttle, deltaTime, IsAliveNews(alive, heard)))
                return false;
            heard = alive;
            return true;
        }

        /// <summary>The frame's shots begin: the acid hits' throttle runs on by the frame's time; true when one may be heard this frame.</summary>
        public static bool BeginAcidHits(ref float throttle, float deltaTime) => TimerUseCase.Elapse(ref throttle, deltaTime, INTERVAL);

        /// <summary>An acid hit is heard: the frame's first while one is <paramref name="due"/> (then not again; its throttle starts over).</summary>
        public static bool TryAcidHit(ref bool due, ref float throttle)
        {
            if (!due)
                return false;
            due = false;
            throttle = 0f;
            return true;
        }
    }
}
