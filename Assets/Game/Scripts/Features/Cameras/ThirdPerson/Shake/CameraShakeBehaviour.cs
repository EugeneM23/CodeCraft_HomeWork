using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// LateTick, after ThirdPersonCameraBehaviour's base pose: steps the bobbing on with the character, ages the
    /// landing's kick and lays bobbing + handheld + kick over the pose. A landing of the character starts a kick.
    /// </summary>
    public sealed class CameraShakeBehaviour : IEntityInit, IEntityLateTick, IEntityDispose
    {
        private Transform _transform;
        private ThirdPersonCameraConfig _config;
        private IVariable<Vector3> _subjectVelocity;
        private IReactiveVariable<bool> _subjectGrounded;
        private IEvent<float> _subjectLanded;
        private IVariable<float> _yaw;
        private IVariable<float> _time;
        private IVariable<CameraBobState> _bob;
        private IVariable<CameraKickState> _kick;

        public void Init(IEntity entity)
        {
            IEntity subject = entity.GetCameraSubject();
            _subjectVelocity = subject.GetVelocity();
            _subjectGrounded = subject.GetIsGrounded();
            _subjectLanded = subject.GetLanded();

            _transform = entity.GetTransform();
            _config = entity.GetCameraConfig();
            _yaw = entity.GetCameraYaw();
            _time = entity.GetShakeTime();
            _bob = entity.GetCameraBob();
            _kick = entity.GetCameraKick();

            _subjectLanded.OnEvent += OnLanded;
        }

        public void Dispose(IEntity entity)
        {
            if (_subjectLanded != null)
                _subjectLanded.OnEvent -= OnLanded;
        }

        public void LateTick(IEntity entity, float deltaTime)
        {
            _time.Value += deltaTime;
            float speed = CameraFramingUseCase.Planar(_subjectVelocity.Value).magnitude;
            _bob.Value = CameraBobUseCase.Advance(_bob.Value, speed, _subjectGrounded.Value, _config, deltaTime);
            _kick.Value = CameraShakeUseCase.Age(_kick.Value, deltaTime);

            CameraShakePose pose = CameraBobUseCase.Pose(_bob.Value, speed, _time.Value, _config)
                                   + CameraShakeUseCase.Handheld(_time.Value, _config)
                                   + CameraShakeUseCase.KickPose(_kick.Value, _config);
            CameraShakeUseCase.Apply(_transform, pose, _yaw.Value);
        }

        private void OnLanded(float landingSpeed) =>
            _kick.Value = CameraShakeUseCase.Kick(_kick.Value, landingSpeed, _config);
    }
}
