using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// LateTick, after the character's interpolated pose: turns by LookInput, takes the look point over the shoulder
    /// and puts the camera behind it, short of walls.
    /// </summary>
    public sealed class ThirdPersonCameraBehaviour : IEntityInit, IEntityLateTick
    {
        private Transform _transform;
        private Transform _target;
        private ThirdPersonCameraConfig _config;
        private IVariable<Vector2> _look;
        private IVariable<float> _yaw;
        private IVariable<float> _pitch;
        private IVariable<float> _distance;

        public void Init(IEntity entity)
        {
            _transform = entity.GetTransform();
            _target = entity.GetCameraTarget();
            _config = entity.GetCameraConfig();
            _look = entity.GetLookInput();
            _yaw = entity.GetCameraYaw();
            _pitch = entity.GetCameraPitch();
            _distance = entity.GetCameraDistance();

            _yaw.Value = _target.eulerAngles.y;
            _pitch.Value = _config.startPitch;
            _distance.Value = _config.distance;
        }

        public void LateTick(IEntity entity, float deltaTime)
        {
            float yaw = _yaw.Value;
            float pitch = _pitch.Value;
            OrbitCameraUseCase.Rotate(ref yaw, ref pitch, _look.Value, _config);
            _look.Value = Vector2.zero;
            _yaw.Value = yaw;
            _pitch.Value = pitch;

            Quaternion orientation = OrbitCameraUseCase.Orientation(yaw, pitch);
            Vector3 lookPoint = OrbitCameraUseCase.LookPoint(_target.position, yaw, _config);
            _distance.Value = OrbitCameraUseCase.Distance(lookPoint, orientation, _distance.Value, _config, deltaTime);
            _transform.SetPositionAndRotation(lookPoint + orientation * Vector3.back * _distance.Value, orientation);
        }
    }
}
