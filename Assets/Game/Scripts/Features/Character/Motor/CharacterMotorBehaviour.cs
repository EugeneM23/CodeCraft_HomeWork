using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character's physics step. It reads the entity's values into a MotorState and runs
    /// CharacterMotorUseCase.Step. Then it pushes the bodies it hit, writes the values back, moves the kinematic body
    /// (MovePosition and MoveRotation, so interpolation works) and raises Jumped and Landed.
    /// </summary>
    public sealed class CharacterMotorBehaviour : IEntityInit, IEntityFixedTick
    {
        private const int MAX_HITS = 16;

        private readonly RaycastHit[] _hits = new RaycastHit[MAX_HITS];
        private readonly Collider[] _overlaps = new Collider[MAX_HITS];
        private readonly List<PushContact> _pushes = new(MAX_HITS);

        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private CharacterMotorConfig _config;
        private IVariable<Vector3> _moveInput;
        private IVariable<bool> _sprintInput;
        private IVariable<float> _jumpBuffer;
        private IVariable<float> _attackTime;
        private IVariable<Vector3> _velocity;
        private IReactiveVariable<bool> _isGrounded;
        private IVariable<Vector3> _groundNormal;
        private IVariable<float> _timeSinceGrounded;
        private IReactiveVariable<bool> _isCrouching;
        private IVariable<PlatformAnchor> _platform;
        private IEvent _jumped;
        private IEvent<float> _landed;

        public void Init(IEntity entity)
        {
            _body = entity.GetCharacterBody();
            _capsule = entity.GetCharacterCapsule();
            _config = entity.GetMotorConfig();
            _moveInput = entity.GetMoveInput();
            _sprintInput = entity.GetSprintInput();
            _jumpBuffer = entity.GetJumpBuffer();
            _attackTime = entity.GetAttackTime();
            _velocity = entity.GetVelocity();
            _isGrounded = entity.GetIsGrounded();
            _groundNormal = entity.GetGroundNormal();
            _timeSinceGrounded = entity.GetTimeSinceGrounded();
            _isCrouching = entity.GetIsCrouching();
            _platform = entity.GetPlatform();
            _jumped = entity.GetJumped();
            _landed = entity.GetLanded();
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            CapsuleQuery query = new(_capsule.height, _capsule.radius, _config.skinWidth, _config.collisionMask, _capsule,
                _hits, _overlaps);
            Vector3 move = CharacterAttackUseCase.Movement(_moveInput.Value, _attackTime.Value);
            MotorInput input = new(move, _sprintInput.Value, _isCrouching.Value);
            MotorState state = ReadState();

            _pushes.Clear();
            CharacterMotorUseCase.Step(ref state, input, query, _config, deltaTime, _pushes);
            PushUseCase.PushAll(_pushes, _config.maxPushForce, deltaTime);

            WriteState(state);
            _body.MovePosition(state.position);
            _body.MoveRotation(state.rotation);
            if (state.jumped)
                _jumped.Invoke();
            if (state.landed)
                _landed.Invoke(state.landingSpeed);
        }

        private MotorState ReadState() => new()
        {
            position = _body.position,
            rotation = _body.rotation,
            velocity = _velocity.Value,
            isGrounded = _isGrounded.Value,
            groundNormal = _groundNormal.Value,
            timeSinceGrounded = _timeSinceGrounded.Value,
            jumpBuffer = _jumpBuffer.Value,
            platform = _platform.Value,
        };

        private void WriteState(in MotorState state)
        {
            _velocity.Value = state.velocity;
            _isGrounded.Value = state.isGrounded;
            _groundNormal.Value = state.groundNormal;
            _timeSinceGrounded.Value = state.timeSinceGrounded;
            _jumpBuffer.Value = state.jumpBuffer;
            _platform.Value = state.platform;
        }
    }
}
