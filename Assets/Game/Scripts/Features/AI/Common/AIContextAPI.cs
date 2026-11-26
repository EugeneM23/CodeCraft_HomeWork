using Atomic.Entities;

namespace Game.AIKit.Adapters
{
    /// <summary>GameContext keys of the AI team.</summary>
    [EntityExtensionsAPI]
    public static partial class AIContextAPI
    {
        /// <summary>The level's AI entity (LevelAIInstaller): the one the horde and the elites share. Use <see cref="LevelAI"/>.</summary>
        public static readonly ValueKey<IGameContext, IEntity> LevelAI = new(nameof(LevelAI));

        /// <summary>The sandbox's enemy-tank spawner while it is enabled (the debug panel's buttons).</summary>
        public static readonly ValueKey<IGameContext, EnemyTankSpawner> EnemyTankSpawner = new(nameof(EnemyTankSpawner));
    }
}
