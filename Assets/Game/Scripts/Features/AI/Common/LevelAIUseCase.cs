using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The level's AI entity (<see cref="LevelAIInstaller"/>): the one the horde and the elites share. It is a value of the
    /// GameContext (AIContextAPI.LevelAI), and the context is given by whoever asks (an installer, a behaviour made by one);
    /// without a GameContext (null: tests) <see cref="Ensure"/> finds the scene's one again each time. A level that has
    /// none in its scene gets one from <see cref="Ensure"/> — a <c>[LevelAI]</c> object made in the active scene, so a scene
    /// need not be edited to have AI. Looked up at load (Init), never in a tick.
    /// </summary>
    public static class LevelAIUseCase
    {
        /// <summary>The level's AI entity <paramref name="game"/> keeps, unless its object is gone (destroyed with its scene).</summary>
        public static bool TryGet(IGameContext game, out IEntity level)
        {
            level = null;
            return game != null && game.TryGetLevelAI(out level) && !(level is Object unity && unity == null);
        }

        /// <summary>
        /// The level's AI entity: the one <paramref name="game"/> keeps, one in the scene, or a new <c>[LevelAI]</c> made
        /// with <paramref name="navigation"/> (null — the defaults). Its grid is read on first use.
        /// </summary>
        public static IEntity Ensure(IGameContext game, LevelNavOptions navigation = null)
        {
            if (TryGet(game, out IEntity level))
                return level;

            LevelAIInstaller existing = Object.FindFirstObjectByType<LevelAIInstaller>(); // perf-ok: once at load, when the context has none
            if (existing != null && existing.TryGetComponent(out MonoEntity found))
            {
                existing.Bind(game);
                if (!found.HasAILevelTag())
                    existing.Install(found);
                Register(game, found);
                return found;
            }

            // MonoEntity.Create constructs the entity's storage (AddComponent alone does not).
            MonoEntity entity = MonoEntity.Create(new MonoEntity.CreateArgs
            {
                name = "[LevelAI]",
                installOnAwake = false,
                uninstallOnDestroy = true,
                disposeValues = true,
                useUnityLifecycle = true
            });
            var installer = entity.gameObject.AddComponent<LevelAIInstaller>();
            installer.Configure(navigation);
            installer.Bind(game);
            installer.Install(entity);
            return entity;
        }

        /// <summary><paramref name="game"/> keeps <paramref name="entity"/> as the level's AI (nothing without a context).</summary>
        public static void Register(IGameContext game, MonoEntity entity)
        {
            if (game != null && !(game is Object unity && unity == null))
                game.SetLevelAI(entity);
        }

        /// <summary><paramref name="game"/> lets go of <paramref name="entity"/> if it is the level's AI it keeps.</summary>
        public static void Unregister(IGameContext game, MonoEntity entity)
        {
            if (game != null && !(game is Object unity && unity == null) && game.TryGetLevelAI(out IEntity level) &&
                ReferenceEquals(level, entity))
                game.DelLevelAI();
        }
    }
}
