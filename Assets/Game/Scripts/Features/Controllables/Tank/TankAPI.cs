using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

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

        /// <summary>The middle of the turret's own meshes in the hull's frame, worked out when asked (TankTurretUseCase): the orbit camera's centre.</summary>
        public static readonly ValueKey<IEntity, IFunction<Vector3>> TurretCentre = new(nameof(TurretCentre));

        /// <summary>The main gun's entity (its prefab instance), for the pool prewarm.</summary>
        public static readonly ValueKey<IEntity, IValue<MonoEntity>> Cannon = new(nameof(Cannon));

        /// <summary>
        /// The pooled burst put at the muzzle on every shot of the cannon, or null while the voxel smoke turns it off
        /// (TankMuzzleSmokeUseCase.UsesParticleBurst); asked when needed. For the pool prewarm.
        /// </summary>
        public static readonly ValueKey<IEntity, IFunction<MonoEntity>> MuzzleSmokePrefab = new(nameof(MuzzleSmokePrefab));

        /// <summary>The pooled blast the tank goes up in (null: none). For the pool prewarm.</summary>
        public static readonly ValueKey<IEntity, IValue<MonoEntity>> WreckBlastPrefab = new(nameof(WreckBlastPrefab));

        /// <summary>The plough presets the sandbox switches between (M); none without presets.</summary>
        public static readonly ValueKey<IEntity, TankPloughConfig[]> PloughPresets = new(nameof(PloughPresets));

        /// <summary>Which of the <see cref="PloughPresets"/> is in use, round and round (TankPloughUseCase.Preset).</summary>
        public static readonly ValueKey<IEntity, IReactiveVariable<int>> PloughPresetIndex = new(nameof(PloughPresetIndex));
    }
}
