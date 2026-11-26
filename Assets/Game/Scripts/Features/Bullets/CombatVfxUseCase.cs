using UnityEngine;

namespace Game
{
    /// <summary>
    /// Finding the level's shared fire effects (<see cref="CombatVfxBehaviour"/>) for a caller made without the level's
    /// context (a prefab's behaviour, a scene object): the instance it has cached while it lives, else the one in the
    /// running GameContext, cached anew. A level restarted in the same scene destroys the old one, so the cache
    /// (a Unity object) reads null then and is looked up again. Stateless: the caller keeps the cache.
    /// </summary>
    public static class CombatVfxUseCase
    {
        /// <summary>The level's hit sparks, or null without a running level.</summary>
        public static VoxelSparks Find(ref VoxelSparks cache)
        {
            if (cache == null && GameContext.TryGetInstance(out GameContext game) && game != null)
                game.TryGetHitSparks(out cache);
            return cache;
        }

        /// <summary>
        /// Sparks off a hit (<see cref="VoxelSparks.Emit"/>) when there are <paramref name="sparks"/>: null (no level, the
        /// tests) throws none.
        /// </summary>
        public static void Emit(VoxelSparks sparks, Vector3 point, Vector3 normal, Vector3 direction, int count = 26,
            float power = 1f)
        {
            if (sparks != null)
                sparks.Emit(point, normal, direction, count, power);
        }

        /// <summary>The level's muzzle fire, or null without a running level.</summary>
        public static VoxelMuzzleFire Find(ref VoxelMuzzleFire cache)
        {
            if (cache == null && GameContext.TryGetInstance(out GameContext game) && game != null)
                game.TryGetMuzzleFire(out cache);
            return cache;
        }
    }
}
