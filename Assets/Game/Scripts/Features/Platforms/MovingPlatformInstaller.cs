using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>A moving platform: a kinematic Rigidbody on this object, travelling from where it stands and turning.</summary>
    public sealed class MovingPlatformInstaller : MonoEntityInstaller
    {
        [SerializeField] private Rigidbody _body;
        [Tooltip("Where the platform goes and back from where it stands, m.")]
        [SerializeField] private Vector3 _offset;
        [Tooltip("Seconds for there and back; 0 does not travel.")]
        [SerializeField, Min(0)] private float _period = 6f;
        [Tooltip("Turn about the vertical, degrees/s.")]
        [SerializeField] private float _spinSpeed;

        public override void Install(IEntity entity)
        {
            entity.AddPlatformBody(_body);
            entity.AddPlatformPath(new PlatformRoute(transform.position, transform.rotation, _offset, _period, _spinSpeed));
            entity.AddPlatformTime(new Variable<float>());
            entity.AddBehaviour<MovingPlatformBehaviour>();
        }
    }
}
