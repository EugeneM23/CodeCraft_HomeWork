using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>Each physics step: the platform's kinematic body goes to its pose for the time (MovingPlatformUseCase).</summary>
    public sealed class MovingPlatformBehaviour : IEntityInit, IEntityFixedTick
    {
        private Rigidbody _body;
        private PlatformRoute _route;
        private IVariable<float> _time;

        public void Init(IEntity entity)
        {
            _body = entity.GetPlatformBody();
            _route = entity.GetPlatformPath();
            _time = entity.GetPlatformTime();
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            _time.Value += deltaTime;
            _body.MovePosition(MovingPlatformUseCase.Position(_route, _time.Value));
            _body.MoveRotation(MovingPlatformUseCase.Rotation(_route, _time.Value));
        }
    }
}
