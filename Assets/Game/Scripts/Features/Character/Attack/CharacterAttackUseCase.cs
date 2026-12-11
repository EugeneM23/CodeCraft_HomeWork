using Atomic.Entities;

namespace Game
{
    /// <summary>The character's attack. For now only the swing's animation listens: no hits, no damage.</summary>
    public static class CharacterAttackUseCase
    {
        public static void RequestAttack(IEntity character) => character.GetAttackRequested().Invoke();
    }
}
