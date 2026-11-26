using System;
using Atomic.Entities;

namespace Game
{
    /// <summary>
    /// A value of an entity (usually a context) made the first time anyone asks for it: an event that listeners
    /// subscribe to before any installer ran, a registry the first member makes. Main thread.
    /// </summary>
    public static class ContextValueUseCase
    {
        /// <summary>The entity's value under <paramref name="key"/>; made by <paramref name="make"/> and kept if it has none.</summary>
        public static T GetOrAdd<E, T>(E entity, ValueKey<E, T> key, Func<T> make) where E : IEntity
        {
            if (!entity.TryGetValue(key, out T value))
                entity.AddValue(key, value = make());
            return value;
        }
    }
}
