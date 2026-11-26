using Atomic.Elements;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Every blast in the level, whoever set it off: shells and grenades (ExplosionUseCase) and the air strike. Monsters
    /// listen to flinch and leap away, the horde takes its damage from it. The event is the GameContext's
    /// (ExplosionContextAPI.ExplodedEvent); houses' windows break first (HouseGlassBreaker), the listeners after in the
    /// order they subscribed. Main thread; listeners must not allocate.
    /// </summary>
    public static class ExplosionEventsUseCase
    {
        /// <summary>A blast at a point, with its radius in metres. Made with the glass breaker as its first listener.</summary>
        public static IEvent<Vector3, float> Exploded(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, ExplosionContextAPI.ExplodedEvent, static () => MakeExploded());

        /// <summary>A blast at <paramref name="point"/>; nothing without a context.</summary>
        public static void Raise(IGameContext context, Vector3 point, float radius)
        {
            if (context != null)
                Exploded(context).Invoke(point, radius);
        }

        private static IEvent<Vector3, float> MakeExploded()
        {
            var exploded = new Event<Vector3, float>();
            exploded.OnEvent += HouseGlassBreaker.OnExploded;
            return exploded;
        }
    }
}
