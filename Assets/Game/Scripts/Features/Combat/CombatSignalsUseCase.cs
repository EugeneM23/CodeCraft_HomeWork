using Atomic.Elements;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Combat events for sound, HUD and AI: the GameContext's (CombatSignalsContextAPI), made on first use; raising one
    /// without a context does nothing. Subscribers keep the Subscription and dispose it. Skill changes come from the
    /// run (IRunService.SkillChanged), not from here.
    /// </summary>
    public static class CombatSignalsUseCase
    {
        /// <summary>The cannon fired: muzzle point, game time (GameTicks.Time). The elite hears it.</summary>
        public static IEvent<Vector3, float> CannonFired(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, CombatSignalsContextAPI.CannonFiredEvent, static () => new Event<Vector3, float>());

        /// <summary>The tank was stunned for this many seconds.</summary>
        public static IEvent<float> TankStunned(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, CombatSignalsContextAPI.TankStunnedEvent, static () => new Event<float>());

        /// <summary>The tank picked up experience: point, amount. The pickup sound listens here too.</summary>
        public static IEvent<Vector3, int> XpPicked(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, CombatSignalsContextAPI.XpPickedEvent, static () => new Event<Vector3, int>());

        /// <summary>Smoke launchers fired: centre, radius.</summary>
        public static IEvent<Vector3, float> SmokeDeployed(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, CombatSignalsContextAPI.SmokeDeployedEvent, static () => new Event<Vector3, float>());

        public static void RaiseCannonFired(IGameContext context, Vector3 muzzle, float time)
        {
            if (context != null)
                CannonFired(context).Invoke(muzzle, time);
        }

        public static void RaiseTankStunned(IGameContext context, float seconds)
        {
            if (context != null)
                TankStunned(context).Invoke(seconds);
        }

        public static void RaiseXpPicked(IGameContext context, Vector3 point, int amount)
        {
            if (context != null)
                XpPicked(context).Invoke(point, amount);
        }

        public static void RaiseSmokeDeployed(IGameContext context, Vector3 center, float radius)
        {
            if (context != null)
                SmokeDeployed(context).Invoke(center, radius);
        }
    }
}
