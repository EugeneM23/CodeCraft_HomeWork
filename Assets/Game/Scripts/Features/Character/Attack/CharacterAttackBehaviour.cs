using Atomic.Elements;
using Atomic.Entities;

namespace Game
{
    /// <summary>Every frame the attack's hold runs down (CharacterAttackUseCase).</summary>
    public sealed class CharacterAttackBehaviour : IEntityInit, IEntityTick
    {
        private IVariable<float> _attackTime;

        public void Init(IEntity entity) => _attackTime = entity.GetAttackTime();

        public void Tick(IEntity entity, float deltaTime) =>
            _attackTime.Value = CharacterAttackUseCase.Countdown(_attackTime.Value, deltaTime);
    }
}
