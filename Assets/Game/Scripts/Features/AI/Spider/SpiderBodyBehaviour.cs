using AIKit.Entities;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The spider's body each tick (from the world: it stands still on pause): its agent's intent read, the way it wants,
    /// what it feels round it and on its feet, the move (<see cref="SpiderBodyUseCase.Walk"/>).
    /// </summary>
    public sealed class SpiderBodyBehaviour : IEntityInit, IEntityTick
    {
        private SpiderBodyState _body;
        private SpiderLeg[] _legs;
        private IValue<Vector3> _goal;
        private IValue<bool> _halted;

        public void Init(IEntity entity)
        {
            _body = entity.GetSpiderBody();
            _legs = entity.GetSpiderLegs();
            _goal = entity.TryGetAgentGoal(out IReactiveVariable<Vector3> goal) ? goal : null;
            _halted = entity.TryGetAgentHalted(out IReactiveVariable<bool> halted) ? halted : null;
        }

        public void Tick(IEntity entity, float deltaTime) =>
            SpiderBodyUseCase.Walk(_body, _legs, _goal, _halted, SpiderBoss.MapMin, SpiderBoss.MapMax, deltaTime);
    }
}
