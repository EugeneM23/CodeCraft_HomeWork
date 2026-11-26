namespace Game.AIKit.Adapters
{
    /// <summary>
    /// How often and how loud the horde is heard (<see cref="HordeSoundView"/> plays it through <see cref="IHordeAudio"/>):
    /// the crowd's loops, the count of the living, the bites and the acid hits at most 4 times a second each, the share of
    /// the crowd near the tank. Allocates nothing.
    /// </summary>
    public static class HordeSoundUseCase
    {
        /// <summary>A throttled sound is heard at most once in this many seconds.</summary>
        public const float INTERVAL = 0.25f;

        /// <summary>Share of the <paramref name="alive"/> monsters that are near the tank (<paramref name="near"/>), 0..1; 0 with none alive.</summary>
        public static float DensityOf(int alive, int near) => alive > 0 ? (float)near / alive : 0f;

        /// <summary>The count of the living is told again: it changed since it was last heard (<paramref name="heard"/>).</summary>
        public static bool IsAliveNews(int alive, int heard) => alive != heard;
    }
}
