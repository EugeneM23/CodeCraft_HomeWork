using Atomic.Elements;
using Atomic.Entities;

namespace Game
{
    /// <summary>GameContext keys of the tanks' armour (TankArmourEventsUseCase).</summary>
    [EntityExtensionsAPI]
    public static partial class ArmourContextAPI
    {
        public static readonly ValueKey<IGameContext, IEvent<ArmourHit>> ArmourHitEvent = new(nameof(ArmourHitEvent));
        public static readonly ValueKey<IGameContext, IEvent<TankArmour, string, int>> ModuleDamagedEvent = new(nameof(ModuleDamagedEvent));
    }
}
