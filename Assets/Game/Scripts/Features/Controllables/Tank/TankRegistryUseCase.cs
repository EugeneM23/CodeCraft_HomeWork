using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The tanks enabled in the scene now, kept in the GameContext (TankContextAPI.Tanks).</summary>
    public static class TankRegistryUseCase
    {
        /// <summary>A tank enabled: in the list once. The first one makes the list.</summary>
        public static void Register(IGameContext context, IEntity tank)
        {
            if (!context.TryGetTanks(out List<IEntity> tanks))
                context.AddTanks(tanks = new List<IEntity>());
            if (!tanks.Contains(tank))
                tanks.Add(tank);
        }

        /// <summary>A tank disabled or gone: out of the list.</summary>
        public static void Unregister(IGameContext context, IEntity tank)
        {
            if (context.TryGetTanks(out List<IEntity> tanks))
                tanks.Remove(tank);
        }

        /// <summary>The enabled tanks of <paramref name="context"/>; none without any (or without a context).</summary>
        public static IReadOnlyList<IEntity> Tanks(IGameContext context) =>
            context != null && context.TryGetTanks(out List<IEntity> tanks) ? tanks : System.Array.Empty<IEntity>();

        /// <summary>The tank's body, if its object is still there and it has been put together.</summary>
        public static bool TryGetBody(IEntity tank, out Transform body)
        {
            body = null;
            return tank != null && !(tank is Object unity && unity == null) && tank.TryGetTransform(out body) && body != null;
        }
    }
}
