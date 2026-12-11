using Atomic.Entities;

namespace Game
{
    /// <summary>
    /// Keys every kind of entity may have. The Add/Get/Set/Has/Del extension methods are generated into this
    /// partial class at compile time by Atomic's EntityAPIGenerator.
    /// </summary>
    [EntityExtensionsAPI]
    public static partial class EntityAPI
    {
        public static readonly ValueKey<IEntity, UnityEngine.Transform> Transform = new(nameof(Transform));
    }
}
