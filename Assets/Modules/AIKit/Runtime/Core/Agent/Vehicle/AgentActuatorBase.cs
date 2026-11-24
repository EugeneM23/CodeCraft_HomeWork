using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// A gamepad that does nothing by default: a body that takes only some of the commands (a boss with phases, a turret)
    /// overrides those and inherits the rest as no-ops.
    /// </summary>
    public abstract class AgentActuatorBase : IAgentActuator
    {
        public abstract AgentBodyInfo Body { get; }

        public virtual void Move(Vector3 direction, float speedScale = 1f)
        {
        }

        public virtual void SetVertical(float axis)
        {
        }

        public virtual void Face(Vector3 direction)
        {
        }

        public virtual void Jump(float holdTime)
        {
        }

        public virtual float HoldTimeForHeight(float rise) => 0f;

        public virtual void Crouch(bool crouch)
        {
        }

        public virtual void DropThrough()
        {
        }

        public virtual void Stop()
        {
        }

        public virtual void Apply(float dt)
        {
        }
    }
}
