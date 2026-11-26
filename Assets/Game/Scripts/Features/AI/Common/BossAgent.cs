using AIKit;
using AIKit.Entities;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A boss made in code (the spider, the centipede) as an AI Kit agent on an Atomic entity (Docs/AI/AIKit_AllMonsters.md
    /// §3): the entity is made first (<see cref="Create"/>), the boss's body goes on it, then <see cref="Attach"/> gives it
    /// the agent — its graph decides, its body walks by itself to the entity's AgentGoal or stands (AgentHalted).
    /// </summary>
    public static class BossAgent
    {
        /// <summary>An empty entity at <paramref name="position"/>, ticked by Unity (the agent's own fixed tick, if no world).</summary>
        public static MonoEntity Create(string name, Vector3 position, Quaternion rotation)
        {
            // MonoEntity.Create constructs the entity's storage (AddComponent alone does not).
            MonoEntity entity = MonoEntity.Create(new MonoEntity.CreateArgs
            {
                name = name,
                installOnAwake = false,
                uninstallOnDestroy = true,
                disposeValues = true,
                useUnityLifecycle = true
            });
            entity.transform.SetPositionAndRotation(position, rotation);
            return entity;
        }

        /// <summary>
        /// An entity at <paramref name="position"/>, <paramref name="scale"/> times its size, put together at once by its
        /// <typeparamref name="T"/> installer (a boss's body: its values and behaviours), which the entity also takes
        /// apart when it is destroyed. Its behaviours tick from the world (on the game loop: they stand still on pause).
        /// </summary>
        public static MonoEntity Create<T>(string name, Vector3 position, Quaternion rotation, float scale = 1f)
            where T : MonoEntityInstaller
        {
            // The list is the entity's own: the installer added to it after the GameObject exists is installed and
            // uninstalled with the entity (MonoEntity.Install / Uninstall).
            var installers = new System.Collections.Generic.List<MonoEntityInstaller>(1);
            MonoEntity entity = MonoEntity.Create(new MonoEntity.CreateArgs
            {
                name = name,
                installOnAwake = false,
                uninstallOnDestroy = true,
                disposeValues = true,
                useUnityLifecycle = true,
                sceneInstallers = installers
            });
            entity.transform.SetPositionAndRotation(position, rotation);
            entity.transform.localScale = Vector3.one * scale;
            installers.Add(entity.gameObject.AddComponent<T>());
            entity.Install();
            return entity;
        }

        /// <summary>
        /// Makes <paramref name="entity"/> an agent with <paramref name="graph"/>, the body's up being
        /// <paramref name="up"/>; gives back the intent its body reads.
        /// </summary>
        public static void Attach(MonoEntity entity, IValue<Vector3> up, BehaviorGraph graph, float radius,
            out IReactiveVariable<Vector3> goal, out IReactiveVariable<bool> halted, Transform at = null)
        {
            if (up != null)
                entity.AddAgentUp(up);
            var actuator = new EntityGoalActuator(entity, at != null ? at : entity.transform, radius);
            AIAgentInstaller.AddTo(entity, actuator, graph, at: at);
            goal = entity.GetAgentGoal();
            halted = entity.GetAgentHalted();
        }
    }
}
