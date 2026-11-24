using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace AIKit.Entities
{
    /// <summary>
    /// The gamepad of a body that walks by itself (<see cref="IGoalActuator"/>) on an Atomic entity: the agent's goal and
    /// "stand" go into the entity's <c>AgentGoal</c> / <c>AgentHalted</c> (made here when missing, written only on a
    /// change), and the body's own behaviour reads them. A walk (<see cref="Move"/>) is a goal a few metres along it.
    /// The body's up comes from <c>AgentUp</c> when the entity has it.
    /// </summary>
    public sealed class EntityGoalActuator : IAgentActuator, IGoalActuator
    {
        private const float WALK_AHEAD = 4f;

        private readonly Transform _root;
        private readonly IReactiveVariable<Vector3> _goal;
        private readonly IReactiveVariable<bool> _halted;
        private readonly IValue<Vector3> _up;
        private readonly float _radius;
        private readonly float _height;

        public EntityGoalActuator(IEntity entity, Transform root, float radius = 1f, float height = 1f)
        {
            _root = root;
            _radius = radius;
            _height = height;
            if (!entity.TryGetAgentGoal(out _goal))
                entity.AddAgentGoal(_goal = new ReactiveVariable<Vector3>(root.position));
            if (!entity.TryGetAgentHalted(out _halted))
                entity.AddAgentHalted(_halted = new ReactiveVariable<bool>());
            entity.TryGetAgentUp(out _up);
        }

        public void GoTo(Vector3 point)
        {
            if (_goal.Value != point)
                _goal.Value = point;
            if (_halted.Value)
                _halted.Value = false;
        }

        public void Halt()
        {
            if (!_halted.Value)
                _halted.Value = true;
        }

        public AgentBodyInfo Body => new()
        {
            Position = _root.position,
            Up = _up != null ? _up.Value : _root.up,
            Forward = _root.forward,
            IsGrounded = true,
            Radius = _radius,
            Height = _height
        };

        public void Move(Vector3 direction, float speedScale = 1f)
        {
            if (direction.sqrMagnitude < 1e-6f)
                Halt();
            else
                GoTo(_root.position + direction.normalized * WALK_AHEAD);
        }

        public void Face(Vector3 direction)
        {
        }

        public void Stop() => Halt();

        public void SetVertical(float axis)
        {
        }

        public void Jump(float holdTime)
        {
        }

        public float HoldTimeForHeight(float rise) => 0f;

        public void Crouch(bool crouch)
        {
        }

        public void DropThrough()
        {
        }

        public void Apply(float dt)
        {
        }
    }
}
