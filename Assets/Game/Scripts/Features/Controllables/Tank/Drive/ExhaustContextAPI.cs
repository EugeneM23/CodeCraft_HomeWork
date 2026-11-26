using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>GameContext keys of the tank's exhaust.</summary>
    [EntityExtensionsAPI]
    public static partial class ExhaustContextAPI
    {
        /// <summary>
        /// The cube every tank's exhaust particles draw (ExhaustCubesUseCase), one per level: made and destroyed by
        /// <see cref="ExhaustCubeMeshBehaviour"/>, taken by TankExhaustBehaviour.
        /// </summary>
        public static readonly ValueKey<IGameContext, Mesh> ExhaustCubeMesh = new(nameof(ExhaustCubeMesh));
    }
}
