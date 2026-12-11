using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>Every frame: the capsule's height goes toward crouching or standing (CrouchUseCase).</summary>
    public sealed class CharacterCrouchBehaviour : IEntityInit, IEntityTick
    {
        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private Transform _pivot;
        private Transform _visual;
        private CharacterMotorConfig _config;
        private IVariable<bool> _crouchInput;
        private IReactiveVariable<bool> _isCrouching;

        public void Init(IEntity entity)
        {
            _body = entity.GetCharacterBody();
            _capsule = entity.GetCharacterCapsule();
            _pivot = entity.GetCameraPivot();
            _visual = entity.GetCharacterVisual();
            _config = entity.GetMotorConfig();
            _crouchInput = entity.GetCrouchInput();
            _isCrouching = entity.GetIsCrouching();
            CrouchUseCase.ApplyHeight(_config.standHeight, _capsule, _pivot, _visual, _config, true);
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            float target = CrouchUseCase.TargetHeight(_crouchInput.Value, _capsule.height, _body.position, _config);
            float height = CrouchUseCase.MoveHeight(_capsule.height, target, _config, deltaTime);
            CrouchUseCase.ApplyHeight(height, _capsule, _pivot, _visual, _config, false);
            _isCrouching.Value = CrouchUseCase.IsCrouched(target, _config);
        }
    }
}
