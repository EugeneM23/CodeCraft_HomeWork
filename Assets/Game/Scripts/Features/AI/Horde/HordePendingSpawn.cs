using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A monster asked for (<see cref="HordeBehaviour.Spawn"/>, <see cref="HordeBehaviour.SpawnWalking"/>,
    /// <see cref="HordeBehaviour.SpawnDropping"/>) and not yet in the crowd: it goes in once the step is not running
    /// (<see cref="HordeUseCase.SpawnPending"/>).
    /// </summary>
    public struct HordePendingSpawn
    {
        public Vector3 Position;
        public int Row;
        public float HealthScale;
        public float DamageScale;
        /// <summary>Walks out at once (a house's stream, HouseZombies) rather than climbing out of a burrow.</summary>
        public bool Walking;
        /// <summary>Jumps down out of a house's hole (HordeState.Dropping): its jump, out (XZ) and up (Y), m/s.</summary>
        public bool Drop;
        public Vector3 Jump;
    }
}
