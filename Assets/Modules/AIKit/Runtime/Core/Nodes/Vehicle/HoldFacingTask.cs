using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Hold Facing: stands turned to the Brain's target (no target — just stands) for as long as its decision holds. A
    /// vehicle turns its hull on the spot; any other body only faces.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Vehicle/Hold Facing", "Task", "aikit.task.vehicle.hold", Simple = true, NeverFails = true)]
    public sealed class HoldFacingTask : AgentTask
    {
        [Tooltip("Turns the way the target faces (an escort beside its leader) instead of to the target")]
        public bool AlongTarget;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            Transform target = context.BrainTarget != null ? context.BrainTarget : context.Target;
            Vector3 face = Vector3.zero;
            if (target != null)
            {
                face = AlongTarget ? target.forward : target.position - context.Position;
                face.y = 0f;
            }

            if (context.Actuator is IVehicleActuator vehicle)
            {
                vehicle.Hold(face);
            }
            else if (context.Actuator != null)
            {
                context.Actuator.Stop();
                if (face.sqrMagnitude > 0.01f)
                    context.Actuator.Face(face.normalized);
            }
            return TaskStatus.Running;
        }
    }
}
