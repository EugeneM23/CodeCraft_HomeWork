using Atomic.Elements;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Gameplay moments that have no entity event of their own, for listeners outside the gameplay code: sound,
    /// camera, HUD. The events are the GameContext's (GameSignalsContextAPI), made on first use; raising one without a
    /// context does nothing. Main thread; no allocation per raise. Experience picked up is CombatSignalsUseCase.XpPicked.
    /// </summary>
    public static class GameSignalsUseCase
    {
        // Blasts as such come through ExplosionEventsUseCase.Exploded (shells and the air strike); ShellExploded only
        // tells the shell's blast apart, raised just before its Exploded at the same point.

        /// <summary>
        /// An explosive projectile (the tank's cannon shell) went off: its point. Raised right before the same blast's
        /// ExplosionEventsUseCase.Exploded.
        /// </summary>
        public static IEvent<Vector3> ShellExploded(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, GameSignalsContextAPI.ShellExplodedEvent, static () => new Event<Vector3>());

        /// <summary>Something struck mud: point, size of the hit (m) — a bullet is small, a blast is its radius.</summary>
        public static IEvent<Vector3, float> MudHit(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, GameSignalsContextAPI.MudHitEvent, static () => new Event<Vector3, float>());

        /// <summary>The tank crushed an enemy to death: point, tank speed (m/s).</summary>
        public static IEvent<Vector3, float> Crushed(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, GameSignalsContextAPI.CrushedEvent, static () => new Event<Vector3, float>());

        /// <summary>The air strike was switched on.</summary>
        public static IEvent AirStrikeCalled(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, GameSignalsContextAPI.AirStrikeCalledEvent, static () => new Atomic.Elements.Event());

        /// <summary>An air bomb was dropped: the bomb, alive until it explodes.</summary>
        public static IEvent<Transform> AirBombDropped(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, GameSignalsContextAPI.AirBombDroppedEvent, static () => new Event<Transform>());

        public static void RaiseShellExploded(IGameContext context, Vector3 point)
        {
            if (context != null)
                ShellExploded(context).Invoke(point);
        }

        public static void RaiseMudHit(IGameContext context, Vector3 point, float size)
        {
            if (context != null)
                MudHit(context).Invoke(point, size);
        }

        public static void RaiseCrushed(IGameContext context, Vector3 point, float speed)
        {
            if (context != null)
                Crushed(context).Invoke(point, speed);
        }

        public static void RaiseAirStrikeCalled(IGameContext context)
        {
            if (context != null)
                AirStrikeCalled(context).Invoke();
        }

        public static void RaiseAirBombDropped(IGameContext context, Transform bomb)
        {
            if (context != null)
                AirBombDropped(context).Invoke(bomb);
        }
    }
}
