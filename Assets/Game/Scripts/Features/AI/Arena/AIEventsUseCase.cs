using Atomic.Elements;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The arena director's own signals: a wave began, the arena is cleared. With a run the director also tells the
    /// core (IRunService.MarkArenaCleared); without one (sandbox, bench, tests) these are the only signals. Enemy
    /// deaths go through the core's IEnemyDeaths. The events are the GameContext's (AIContextAPI), made on first use;
    /// raising one without a context does nothing. Main thread.
    /// </summary>
    public static class AIEventsUseCase
    {
        /// <summary>A wave of the arena began: its index from 0.</summary>
        public static IEvent<int> WaveStarted(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, AIContextAPI.WaveStartedEvent, static () => new Event<int>());

        /// <summary>Every wave is out and nothing is alive.</summary>
        public static IEvent ArenaCleared(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, AIContextAPI.ArenaClearedEvent, static () => new Event());

        public static void RaiseWaveStarted(IGameContext context, int wave)
        {
            if (context != null)
                WaveStarted(context).Invoke(wave);
        }

        public static void RaiseArenaCleared(IGameContext context)
        {
            if (context != null)
                ArenaCleared(context).Invoke();
        }
    }
}
