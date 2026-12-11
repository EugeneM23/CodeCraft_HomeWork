using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The third-person orbit camera on this object; it orbits a target (the character's CameraPivot).</summary>
    public sealed class ThirdPersonCameraInstaller : MonoEntityInstaller
    {
        [Tooltip("What the camera orbits: the character's CameraPivot.")]
        [SerializeField] private Transform _target;
        [SerializeField] private ThirdPersonCameraConfig _config;

        public override void Install(IEntity entity)
        {
            entity.AddTransform(transform);
            entity.AddCameraTarget(_target);
            entity.AddCameraConfig(_config);
            entity.AddLookInput(new Variable<Vector2>());
            entity.AddCameraYaw(new Variable<float>());
            entity.AddCameraPitch(new Variable<float>());
            entity.AddCameraDistance(new Variable<float>());
            entity.AddBehaviour<ThirdPersonCameraBehaviour>();
        }
    }
}
