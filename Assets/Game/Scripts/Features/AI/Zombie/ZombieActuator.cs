using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The skinned zombie's gamepad for its agent: its graph's blocks press the body's moves (<see cref="ZombieChaseBehaviour"/>:
    /// chase, take a place, stand at the hull, bite), Apply sends them to the walker once a step.
    /// </summary>
    public sealed class ZombieActuator : AgentActuatorBase
    {
        public ZombieActuator(ZombieChaseBehaviour body, Transform root)
        {
            Zombie = body;
            _root = root;
        }

        private readonly Transform _root;

        public ZombieChaseBehaviour Zombie { get; }

        public override AgentBodyInfo Body => new()
        {
            Position = _root.position,
            Up = Vector3.up,
            Forward = _root.forward,
            IsGrounded = true,
            Radius = ZombieChaseBehaviour.BODY_RADIUS,
            Height = 1.8f
        };

        public override void Stop() => Zombie.Idle();

        public override void Apply(float dt) => Zombie.ApplyStep(dt);
    }
}
