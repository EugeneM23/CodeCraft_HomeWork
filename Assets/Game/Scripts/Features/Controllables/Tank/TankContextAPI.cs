using System.Collections.Generic;
using Atomic.Entities;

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
    }
}
