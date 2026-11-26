using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>GameContext keys of the blasts.</summary>
    [EntityExtensionsAPI]
    public static partial class ExplosionContextAPI
    {
        /// <summary>A blast: point, radius (m). Made on first use (ExplosionEventsUseCase).</summary>
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> ExplodedEvent = new(nameof(ExplodedEvent));
    }
}
