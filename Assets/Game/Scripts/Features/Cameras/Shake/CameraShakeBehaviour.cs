using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Displaces the camera transform while a shake is running, on top of wherever it stands.
    ///
    /// The shake is an offset over the camera's own position. It used to be laid over a rest pose captured once in
    /// Init: the sandbox's arcade camera now moves the camera under its rig every frame (VoxelSandboxOrbit's circle),
    /// so a cannon shot threw it back to that old spot for the shake's length — the view jumped and the fog swallowed
    /// the screen (the user). Now each frame the base is the camera's position less the offset this shake laid on last
    /// frame — or, when something else moved the camera since, the position it was moved to — so automatic fire still
    /// does not walk the camera away and a camera driven by someone else is shaken where it is.
    /// </summary>
    public class CameraShakeBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        private Transform _cameraTransform;
        private IEvent<CameraShakeArgs> _cameraShakeEvent;

        private bool _isShaking;
        private float _shakeTimeRemaining;
        private float _shakeStrength;
        private float _shakeDuration;

        // The offset laid on last frame, and the position that left the camera at.
        private Vector3 _offset;
        private Vector3 _written;
        private bool _hasWritten;

        public void Init(IEntity entity)
        {
            _cameraShakeEvent = entity.GetCameraShakeEvent();
            _cameraShakeEvent.Subscribe(OnShake);
            _cameraTransform = entity.GetTransform();
            _isShaking = false;
        }

        public void Dispose(IEntity entity)
        {
            // Without this the handler stayed on the camera entity event for the rest of the
            // process, holding a destroyed transform, and a reload added a second copy.
            _cameraShakeEvent.Unsubscribe(OnShake);
            _cameraShakeEvent = null;

            if (_isShaking && _cameraTransform != null)
                _cameraTransform.localPosition = Base();

            _isShaking = false;
        }

        private void OnShake(CameraShakeArgs args)
        {
            _shakeDuration = Mathf.Max(args.ShakeDuration, 0.0001f);
            _shakeStrength = args.ShakeStrength;
            _shakeTimeRemaining = _shakeDuration;
            if (!_isShaking)
            {
                _offset = Vector3.zero;
                _hasWritten = false;
            }
            _isShaking = true;
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (!_isShaking) return;

            Vector3 rest = Base();
            _shakeTimeRemaining -= deltaTime;

            if (_shakeTimeRemaining <= 0f)
            {
                _cameraTransform.localPosition = rest;
                _isShaking = false;
                _offset = Vector3.zero;
                _hasWritten = false;
                return;
            }

            ShakeTransformUseCase.ShakePosition(
                _cameraTransform,
                rest,
                _shakeStrength,
                _shakeTimeRemaining / _shakeDuration
            );
            _offset = _cameraTransform.localPosition - rest;
            _written = _cameraTransform.localPosition;
            _hasWritten = true;
        }

        // Where the camera stands without the shake: its position less last frame's offset, unless it was moved since.
        private Vector3 Base()
        {
            Vector3 now = _cameraTransform.localPosition;
            return _hasWritten && (now - _written).sqrMagnitude < 1e-8f ? now - _offset : now;
        }
    }
}
