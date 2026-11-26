using Atomic.Elements;
using Atomic.Entities;

namespace Game
{
    /// <summary>GameContext keys of the arena's elite for the HUD (EliteStatusUseCase).</summary>
    [EntityExtensionsAPI]
    public static partial class EliteContextAPI
    {
        public static readonly ValueKey<IGameContext, EliteStatusState> EliteStatus = new(nameof(EliteStatus));
        public static readonly ValueKey<IGameContext, IEvent> EliteAppearedEvent = new(nameof(EliteAppearedEvent));
        public static readonly ValueKey<IGameContext, IEvent<float>> EliteHealthChangedEvent = new(nameof(EliteHealthChangedEvent));
        public static readonly ValueKey<IGameContext, IEvent> EliteDiedEvent = new(nameof(EliteDiedEvent));
    }
}
