using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Drive To Target: a vehicle drives at the Brain's target with Throttle (negative — backs away from it, still facing
    /// it) for as long as its decision holds. Needs an <see cref="IVehicleActuator"/> body; any other body walks.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Vehicle/Drive To Target", "Task", "aikit.task.vehicle.drive", Failure = "No Target", Simple = true)]
    public sealed class DriveToTargetTask : AgentTask
    {
        [Tooltip("−1 full back … 1 full ahead")]
        [Range(-1f, 1f)] public float Throttle = 1f;

        [Tooltip("The vehicle's sprint (a tank's boost), when it has one")]
        public bool Boost;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            Transform target = context.BrainTarget != null ? context.BrainTarget : context.Target;
            if (target == null)
                return TaskStatus.Failure;

            Vector3 flat = target.position - context.Position;
            flat.y = 0f;
            if (context.Actuator is IVehicleActuator vehicle)
                vehicle.Drive(flat, Throttle, Boost);
            else if (context.Actuator != null && flat.sqrMagnitude > 1e-4f)
                context.Actuator.Move(Throttle >= 0f ? flat.normalized : -flat.normalized, Mathf.Abs(Throttle));
            return TaskStatus.Running;
        }
    }
}
