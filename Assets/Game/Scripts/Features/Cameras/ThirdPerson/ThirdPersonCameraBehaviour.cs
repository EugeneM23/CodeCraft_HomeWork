using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// LateTick, after the character's interpolated pose, builds the camera's base pose:
    /// - turns by the mouse, or by itself behind the running character;
    /// - trails the character's look point on a spring and frames it by speed and crouch;
    /// - puts the camera behind the look point over the shoulder, short of walls, and sets the field of view.
    /// CameraShakeBehaviour adds the bobbing, the handheld and the landing on top.
    /// </summary>
    public sealed class ThirdPersonCameraBehaviour : IEntityInit, IEntityLateTick
    {
        private Transform _transform;
        private Camera _lens;
        private Transform _target;
        private ThirdPersonCameraConfig _config;
        private CharacterMotorConfig _motor;
        private IVariable<Vector3> _subjectVelocity;
        private IReactiveVariable<bool> _subjectCrouching;
        private IVariable<Vector2> _look;
        private IVariable<float> _idle;
        private IVariable<float> _yaw;
        private IVariable<float> _pitch;
        private IVariable<float> _distance;
        private IVariable<CameraFollowState> _follow;
        private IVariable<CameraFramingState> _framing;

        public void Init(IEntity entity)
        {
            IEntity subject = entity.GetCameraSubject();
            _target = subject.GetCameraPivot();
            _motor = subject.GetMotorConfig();
            _subjectVelocity = subject.GetVelocity();
            _subjectCrouching = subject.GetIsCrouching();

            _transform = entity.GetTransform();
            _lens = entity.GetCameraLens();
            _config = entity.GetCameraConfig();
            _look = entity.GetLookInput();
            _idle = entity.GetLookIdleTime();
            _yaw = entity.GetCameraYaw();
            _pitch = entity.GetCameraPitch();
            _distance = entity.GetCameraDistance();
            _follow = entity.GetCameraFollow();
            _framing = entity.GetCameraFraming();

            _yaw.Value = _target.eulerAngles.y;
            _pitch.Value = _config.startPitch;
            _distance.Value = _config.distance;
            _follow.Value = CameraFollowUseCase.Start(_target.position);
        }

        public void LateTick(IEntity entity, float deltaTime)
        {
            Vector2 look = _look.Value;
            _look.Value = Vector2.zero;
            _idle.Value = CameraRecenterUseCase.IdleTime(_idle.Value, look, deltaTime);
            Vector3 planar = CameraFramingUseCase.Planar(_subjectVelocity.Value);

            float yaw = _yaw.Value;
            float pitch = _pitch.Value;
            OrbitCameraUseCase.Rotate(ref yaw, ref pitch, look, _config);
            yaw = CameraRecenterUseCase.Recenter(yaw, _idle.Value, planar, _motor, _config, deltaTime);
            _yaw.Value = yaw;
            _pitch.Value = pitch;

            _follow.Value = CameraFollowUseCase.Follow(_follow.Value, _target.position, _config, deltaTime);
            _framing.Value = CameraFramingUseCase.Step(_framing.Value, planar, _subjectCrouching.Value, _motor, _config, deltaTime);
            CameraFramingState framing = _framing.Value;

            Quaternion orientation = OrbitCameraUseCase.Orientation(yaw, pitch);
            Vector3 trailing = OrbitCameraUseCase.Reachable(_target.position, _follow.Value.point + framing.lookAhead, _config);
            Vector3 lookPoint = OrbitCameraUseCase.LookPoint(trailing, yaw, _config);
            float wanted = CameraFramingUseCase.Distance(framing, _config);
            _distance.Value = OrbitCameraUseCase.Distance(lookPoint, orientation, _distance.Value, wanted, _config, deltaTime);

            _transform.SetPositionAndRotation(lookPoint + orientation * Vector3.back * _distance.Value, orientation);
            _lens.fieldOfView = CameraFramingUseCase.FieldOfView(framing, _config);
        }
    }
}
