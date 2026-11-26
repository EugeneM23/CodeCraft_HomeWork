using Atomic.Entities;

namespace Game
{
    /// <summary>Entity keys of the tank's own parts.</summary>
    [EntityExtensionsAPI]
    public static partial class TankAPI
    {
        /// <summary>
        /// The tank's engine (TankDriveInstaller): the drive and the tracks hold the stick at zero until it runs.
        /// None: always running (the tests, a tank without one).
        /// </summary>
        public static readonly ValueKey<IEntity, TankEngine> TankEngine = new(nameof(TankEngine));
    }
}
