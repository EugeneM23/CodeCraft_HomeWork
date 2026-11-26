using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>GameContext keys of the combat events (CombatSignalsUseCase).</summary>
    [EntityExtensionsAPI]
    public static partial class CombatSignalsContextAPI
    {
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> CannonFiredEvent = new(nameof(CannonFiredEvent));
        public static readonly ValueKey<IGameContext, IEvent<float>> TankStunnedEvent = new(nameof(TankStunnedEvent));
        public static readonly ValueKey<IGameContext, IEvent<Vector3, int>> XpPickedEvent = new(nameof(XpPickedEvent));
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> SmokeDeployedEvent = new(nameof(SmokeDeployedEvent));
    }
}
