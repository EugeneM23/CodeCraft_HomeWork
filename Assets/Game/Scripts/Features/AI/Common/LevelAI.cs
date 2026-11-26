using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The level's AI entity (<see cref="LevelAIInstaller"/>): the one the horde and the elites share. It is a value of the
    /// GameContext (AIContextAPI.LevelAI); without a GameContext (tests) the scene's LevelAIInstaller stands for it. A
    /// level that has none in its scene gets one from <see cref="Ensure"/> — a <c>[LevelAI]</c> object made in the active
    /// scene, so a scene need not be edited to have AI. Looked up at load (Init), never in a tick.
    /// </summary>
    public static class LevelAI
    {
        /// <summary>The level's AI entity, or null when there is none yet.</summary>
        public static IEntity Current
        {
            get
            {
                if (GameContext.TryGetInstance(out GameContext game))
                    return TryGetLive(game, out IEntity level) ? level : null;
                return FindInstalled(out MonoEntity found) ? found : null;
            }
        }

        // The registered level AI, unless its object is gone (destroyed with its scene).
        private static bool TryGetLive(GameContext game, out IEntity level) =>
            game.TryGetLevelAI(out level) && !(level is Object unity && unity == null);

        /// <summary>
        /// The level's AI entity: the registered one, one in the scene, or a new <c>[LevelAI]</c> made with
        /// <paramref name="navigation"/> (null — the defaults). Its grid is read on first use.
        /// </summary>
        public static IEntity Ensure(LevelNavOptions navigation = null)
        {
            if (GameContext.TryGetInstance(out GameContext game) && TryGetLive(game, out IEntity level))
                return level;

            LevelAIInstaller existing = Object.FindFirstObjectByType<LevelAIInstaller>();
            if (existing != null && existing.TryGetComponent(out MonoEntity found))
            {
                if (!found.HasAILevelTag())
                    existing.Install(found);
                Register(found);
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
            installer.Install(entity);
            return entity;
        }

        internal static void Register(MonoEntity entity)
        {
            if (GameContext.TryGetInstance(out GameContext game))
                game.SetLevelAI(entity);
        }

        internal static void Unregister(MonoEntity entity)
        {
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetLevelAI(out IEntity level) &&
                ReferenceEquals(level, entity))
                game.DelLevelAI();
        }

        // Without a GameContext: the scene's installed level AI, as registering it would have kept it.
        private static bool FindInstalled(out MonoEntity found)
        {
            found = null;
            LevelAIInstaller existing = Object.FindFirstObjectByType<LevelAIInstaller>();
            return existing != null && existing.TryGetComponent(out found) && found.HasAILevelTag();
        }
    }
}
