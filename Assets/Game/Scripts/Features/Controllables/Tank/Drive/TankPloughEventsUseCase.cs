using Atomic.Elements;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A tank's nose ploughed into the ground: point, impact strength 0..1 (TankPloughMath.ImpactStrength: closing speed
    /// into the real face on a scale all presets share, times the preset's ImpactScale). For sound. The event is the
    /// GameContext's (TankContextAPI.PloughedEvent), made on first use; raising it without a context does nothing.
    /// </summary>
    public static class TankPloughEventsUseCase
    {
        public static IEvent<Vector3, float> Ploughed(IGameContext context) =>
            ContextValueUseCase.GetOrAdd(context, TankContextAPI.PloughedEvent, static () => new Event<Vector3, float>());

        public static void RaisePloughed(IGameContext context, Vector3 point, float strength)
        {
            if (context != null)
                Ploughed(context).Invoke(point, strength);
        }
    }
}
