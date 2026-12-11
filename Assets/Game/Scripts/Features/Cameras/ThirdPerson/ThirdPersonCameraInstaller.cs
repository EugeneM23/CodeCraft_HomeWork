using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The third-person camera on this object. It follows a character (its CameraPivot, velocity, ground,
    /// crouch and landings): the base pose first, the shake on top.
    /// </summary>
    public sealed class ThirdPersonCameraInstaller : MonoEntityInstaller
    {
        [Tooltip("The character the camera follows.")]
        [SerializeField] private MonoEntity _subject;
        [SerializeField] private Camera _lens;
        [SerializeField] private ThirdPersonCameraConfig _config;

        public override void Install(IEntity entity)
        {
            entity.AddTransform(transform);
            entity.AddCameraSubject(_subject);
            entity.AddCameraLens(_lens);
            entity.AddCameraConfig(_config);

            entity.AddLookInput(new Variable<Vector2>());
            entity.AddLookIdleTime(new Variable<float>());
            entity.AddCameraYaw(new Variable<float>());
            entity.AddCameraPitch(new Variable<float>());
            entity.AddCameraDistance(new Variable<float>());
            entity.AddCameraFollow(new Variable<CameraFollowState>());
            entity.AddCameraFraming(new Variable<CameraFramingState>());
            entity.AddCameraBob(new Variable<CameraBobState>());
            entity.AddCameraKick(new Variable<CameraKickState>(CameraShakeUseCase.NoKick));
            entity.AddShakePreset(new ReactiveVariable<CameraShakeConfig>());
            entity.AddShakeTime(new Variable<float>());

            entity.AddBehaviour<ThirdPersonCameraBehaviour>();
            entity.AddBehaviour<CameraShakeBehaviour>();
        }
    }
}
