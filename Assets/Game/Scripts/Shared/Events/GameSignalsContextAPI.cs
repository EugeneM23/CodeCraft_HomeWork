using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>GameContext keys of the gameplay moments without an entity event (GameSignalsUseCase).</summary>
    [EntityExtensionsAPI]
    public static partial class GameSignalsContextAPI
    {
        public static readonly ValueKey<IGameContext, IEvent<Vector3>> ShellExplodedEvent = new(nameof(ShellExplodedEvent));
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> MudHitEvent = new(nameof(MudHitEvent));
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> CrushedEvent = new(nameof(CrushedEvent));
        public static readonly ValueKey<IGameContext, IEvent> AirStrikeCalledEvent = new(nameof(AirStrikeCalledEvent));
        public static readonly ValueKey<IGameContext, IEvent<Transform>> AirBombDroppedEvent = new(nameof(AirBombDroppedEvent));
    }
}
