using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>GameContext keys of the tank.</summary>
    [EntityExtensionsAPI]
    public static partial class TankContextAPI
    {
        /// <summary>
        /// The tanks enabled in the scene now (TankRegistryUseCase; a registry instead of a scene search). Made by the first
        /// tank that registers; iterate by index.
        /// </summary>
        public static readonly ValueKey<IGameContext, List<IEntity>> Tanks = new(nameof(Tanks));

        /// <summary>A tank's nose ploughed into the ground: point, impact 0..1 (TankPloughEventsUseCase).</summary>
        public static readonly ValueKey<IGameContext, IEvent<Vector3, float>> PloughedEvent = new(nameof(PloughedEvent));
    }
}
