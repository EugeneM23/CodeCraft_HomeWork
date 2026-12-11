using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Every frame the animator follows the character's velocity, crouch and ground; a jump and an attack request
    /// start their clips (CharacterAnimationUseCase).
    /// </summary>
    public sealed class CharacterAnimationBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        private Animator _animator;
        private float _runClipSpeed;
        private IVariable<Vector3> _velocity;
        private IReactiveVariable<bool> _crouching;
        private IReactiveVariable<bool> _grounded;
        private IEvent _jumped;
        private IEvent _attackRequested;

        public void Init(IEntity entity)
        {
            _animator = entity.GetCharacterAnimator();
            _runClipSpeed = entity.GetRunClipSpeed();
            _velocity = entity.GetVelocity();
            _crouching = entity.GetIsCrouching();
            _grounded = entity.GetIsGrounded();
            _jumped = entity.GetJumped();
            _attackRequested = entity.GetAttackRequested();
            _jumped.OnEvent += OnJumped;
            _attackRequested.OnEvent += OnAttack;
        }

        public void Dispose(IEntity entity)
        {
            if (_jumped != null)
                _jumped.OnEvent -= OnJumped;
            if (_attackRequested != null)
                _attackRequested.OnEvent -= OnAttack;
        }

        public void Tick(IEntity entity, float deltaTime) =>
            CharacterAnimationUseCase.Apply(_animator, _velocity.Value, _crouching.Value, _grounded.Value, _runClipSpeed, deltaTime);

        private void OnJumped() => CharacterAnimationUseCase.PlayJump(_animator);

        private void OnAttack() => CharacterAnimationUseCase.PlayAttack(_animator);
    }
}
