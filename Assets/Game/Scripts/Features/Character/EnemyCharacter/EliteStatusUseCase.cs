using Atomic.Elements;

namespace Game
{
    /// <summary>
    /// The elite on the arena for the HUD (its health bar): whether one is alive, its health 0..1, when it appears and
    /// when it dies. Reported by the horde's big Regax (HordeEliteUseCase); read by the menu team. One elite at a time.
    /// The state and the events are the GameContext's (EliteContextAPI), made on first use: a new level starts with none.
    /// Without a context nothing is reported and none is alive. In the Game assembly so the menu reads it without
    /// referencing the AI adapters. Main thread.
    /// </summary>
    public static class EliteStatusUseCase
    {
        public static EliteStatusState State(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, EliteContextAPI.EliteStatus, static () => new EliteStatusState());

        public static bool IsAlive(IGameContext context) =>
            context != null && context.TryGetEliteStatus(out EliteStatusState state) && state.IsAlive;

        /// <summary>Health share 0..1 while alive; 0 otherwise.</summary>
        public static float Health01(IGameContext context) =>
            context != null && context.TryGetEliteStatus(out EliteStatusState state) ? state.Health01 : 0f;

        public static IEvent Appeared(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, EliteContextAPI.EliteAppearedEvent, static () => new Event());

        /// <summary>Health share changed (0..1).</summary>
        public static IEvent<float> HealthChanged(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, EliteContextAPI.EliteHealthChangedEvent, static () => new Event<float>());

        public static IEvent Died(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, EliteContextAPI.EliteDiedEvent, static () => new Event());

        public static void ReportAppeared(IGameContext context, float health01)
        {
            if (context == null)
                return;
            EliteStatusState state = State(context);
            state.IsAlive = true;
            state.Health01 = health01;
            Appeared(context).Invoke();
        }

        public static void ReportHealth(IGameContext context, float health01)
        {
            if (context == null)
                return;
            EliteStatusState state = State(context);
            if (!state.IsAlive || health01 == state.Health01)
                return;
            state.Health01 = health01;
            HealthChanged(context).Invoke(health01);
        }

        public static void ReportDied(IGameContext context)
        {
            if (context == null)
                return;
            EliteStatusState state = State(context);
            if (!state.IsAlive)
                return;
            state.IsAlive = false;
            state.Health01 = 0f;
            Died(context).Invoke();
        }
    }

    /// <summary>The elite's bar of a level (EliteStatusUseCase): one alive and its health share.</summary>
    public sealed class EliteStatusState
    {
        public bool IsAlive;
        public float Health01;
    }
}
