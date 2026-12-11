using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character: a kinematic Rigidbody with a CapsuleCollider on this object (feet at its origin), a look (Visual)
    /// and the camera's look point (CameraPivot). Crouching runs before the motor, so the motor steps the current capsule.
    /// </summary>
    public sealed class CharacterInstaller : MonoEntityInstaller
    {
        [SerializeField] private Rigidbody _body;
        [SerializeField] private CapsuleCollider _capsule;
        [Tooltip("The point the third-person camera looks from; crouching lowers it.")]
        [SerializeField] private Transform _cameraPivot;
        [Tooltip("The body's look, a child without colliders; crouching squashes it.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private CharacterMotorConfig _config;

        public override void Install(IEntity entity)
        {
            entity.AddTransform(transform);
            entity.AddCharacterBody(_body);
            entity.AddCharacterCapsule(_capsule);
            entity.AddCameraPivot(_cameraPivot);
            entity.AddCharacterVisual(_visual);
            entity.AddMotorConfig(_config);

            entity.AddMoveInput(new Variable<Vector3>());
            entity.AddSprintInput(new Variable<bool>());
            entity.AddCrouchInput(new Variable<bool>());
            entity.AddJumpBuffer(new Variable<float>());

            entity.AddVelocity(new Variable<Vector3>());
            entity.AddIsGrounded(new ReactiveVariable<bool>());
            entity.AddGroundNormal(new Variable<Vector3>(Vector3.up));
            entity.AddTimeSinceGrounded(new Variable<float>());
            entity.AddIsCrouching(new ReactiveVariable<bool>());
            entity.AddPlatform(new Variable<PlatformAnchor>());

            entity.AddJumped(new Atomic.Elements.Event());
            entity.AddLanded(new Event<float>());
            entity.AddAttackRequested(new Atomic.Elements.Event());
            entity.AddAttackTime(new Variable<float>());

            entity.AddBehaviour<CharacterAttackBehaviour>();
            entity.AddBehaviour<CharacterCrouchBehaviour>();
            entity.AddBehaviour<CharacterMotorBehaviour>();
        }
    }
}
