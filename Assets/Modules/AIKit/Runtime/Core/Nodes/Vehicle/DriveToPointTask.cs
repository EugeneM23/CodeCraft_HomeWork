using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Drive To Point: a vehicle drives to the point in Point (a Vector3 variable: an escort spot, a place). It slows to
    /// Slow Throttle within Slow Within, boosts beyond Boost Beyond, and is Done within Arrive. Needs an
    /// <see cref="IVehicleActuator"/> body; any other body walks.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Vehicle/Drive To Point", "Task", "aikit.task.vehicle.drive-point", Success = "Arrived", Failure = "No Point", Simple = true)]
    public sealed class DriveToPointTask : AgentTask
    {
        [Tooltip("The variable with the point")]
        [VariableName(VariableType.Vector3)] public string Point = "";

        [Tooltip("Done within this many metres of it")]
        [Min(0f)] public float Arrive = 4f;

        [Tooltip("Nearer than this it drives at Slow Throttle, metres")]
        [Min(0f)] public float SlowWithin = 12f;

        [Range(0f, 1f)] public float SlowThrottle = 0.5f;

        [Tooltip("Farther than this it boosts, metres (0 — never)")]
        [Min(0f)] public float BoostBeyond;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            if (string.IsNullOrEmpty(Point))
                return TaskStatus.Failure;

            Vector3 flat = context.Blackboard.Get(Point, context.Position) - context.Position;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance <= Arrive)
                return TaskStatus.Success;

            float throttle = distance > SlowWithin ? 1f : SlowThrottle;
            bool boost = BoostBeyond > 0f && distance > BoostBeyond;
            if (context.Actuator is IVehicleActuator vehicle)
                vehicle.Drive(flat, throttle, boost);
            else
                context.Actuator?.Move(flat / distance, throttle);
            return TaskStatus.Running;
        }
    }
}
