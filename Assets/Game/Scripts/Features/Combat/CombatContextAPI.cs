using Atomic.Entities;

namespace Game
{
    /// <summary>GameContext keys of the combat team.</summary>
    [EntityExtensionsAPI]
    public static partial class CombatContextAPI
    {
        /// <summary>Every enemy the guns can aim at; the AI team registers the horde as a source.</summary>
        public static readonly ValueKey<IGameContext, IEnemyTargets> EnemyTargets = new(nameof(EnemyTargets));

        /// <summary>The tank's smoke screen (special module E).</summary>
        public static readonly ValueKey<IGameContext, ISmokeScreen> SmokeScreen = new(nameof(SmokeScreen));

        /// <summary>The level's hit sparks (machine-gun hits, HE hits, ricochets, lamps): made and destroyed by CombatVfxBehaviour.</summary>
        public static readonly ValueKey<IGameContext, VoxelSparks> HitSparks = new(nameof(HitSparks));

        /// <summary>The level's muzzle fire (the guns' voxel flame): made and destroyed by CombatVfxBehaviour.</summary>
        public static readonly ValueKey<IGameContext, VoxelMuzzleFire> MuzzleFire = new(nameof(MuzzleFire));

        /// <summary>The level's combat numbers (CombatConfig): GameContextInstaller puts them in.</summary>
        public static readonly ValueKey<IGameContext, CombatConfig> CombatConfig = new(nameof(CombatConfig));

        /// <summary>The cannon's shell types (TankAmmoConfig): GameContextInstaller puts them in.</summary>
        public static readonly ValueKey<IGameContext, TankAmmoConfig> AmmoConfig = new(nameof(AmmoConfig));
    }
}
