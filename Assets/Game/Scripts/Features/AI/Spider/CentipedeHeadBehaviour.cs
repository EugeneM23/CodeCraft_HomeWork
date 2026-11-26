using AIKit.Entities;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The centipede's head each tick (from the world: it stands still on pause): towards its agent's goal over any
    /// surface, winding, its track recorded (<see cref="CentipedeBodyUseCase.Walk"/>).
    /// </summary>
    public sealed class CentipedeHeadBehaviour : IEntityInit, IEntityTick
    {
        private CentipedeBodyState _body;
        private IValue<Vector3> _goal;

        public void Init(IEntity entity)
        {
            _body = entity.GetCentipedeBody();
            _goal = entity.TryGetAgentGoal(out IReactiveVariable<Vector3> goal) ? goal : null;
        }

        public void Tick(IEntity entity, float deltaTime) =>
            CentipedeBodyUseCase.Walk(_body, _goal, CentipedeBoss.MapMin, CentipedeBoss.MapMax, Time.time, deltaTime);
    }
}
