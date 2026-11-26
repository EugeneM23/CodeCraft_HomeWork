using Atomic.Elements;

namespace Game
{
    /// <summary>
    /// Armour hits on the level's tanks (the lab's readout, sounds, a future damage model): the GameContext's events
    /// (ArmourContextAPI), made on first use; raising one without a context does nothing.
    /// </summary>
    public static class TankArmourEventsUseCase
    {
        /// <summary>Every armour hit on any tank.</summary>
        public static IEvent<ArmourHit> Hit(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, ArmourContextAPI.ArmourHitEvent, static () => new Event<ArmourHit>());

        /// <summary>A module or crewman inside a tank was hit: the tank, the zone's name, the hits it has taken.</summary>
        public static IEvent<TankArmour, string, int> ModuleDamaged(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, ArmourContextAPI.ModuleDamagedEvent, static () => new Event<TankArmour, string, int>());

        public static void RaiseHit(IGameContext context, in ArmourHit hit)
        {
            if (context != null)
                Hit(context).Invoke(hit);
        }

        public static void RaiseModuleDamaged(IGameContext context, TankArmour armour, string zone, int hits)
        {
            if (context != null)
                ModuleDamaged(context).Invoke(armour, zone, hits);
        }
    }
}
