using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>Every frame: the animator follows the character's velocity and crouch (CharacterAnimationUseCase).</summary>
    public sealed class CharacterAnimationBehaviour : IEntityInit, IEntityTick
    {
        private Animator _animator;
        private float _runClipSpeed;
        private IVariable<Vector3> _velocity;
        private IReactiveVariable<bool> _crouching;

        public void Init(IEntity entity)
        {
            _animator = entity.GetCharacterAnimator();
            _runClipSpeed = entity.GetRunClipSpeed();
            _velocity = entity.GetVelocity();
            _crouching = entity.GetIsCrouching();
        }

        public void Tick(IEntity entity, float deltaTime) =>
            CharacterAnimationUseCase.Apply(_animator, _velocity.Value, _crouching.Value, _runClipSpeed, deltaTime);
    }
}
