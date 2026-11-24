using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Aim And Fire: turns the aim (a turret, <see cref="IAimActuator"/>) to the Brain's target and pulls the trigger of
    /// Weapon (<see cref="IFireActuator"/>) when the target is within Range, Only If is on and its own pause since the
    /// last shot is over — the body says whether it can (reloaded, aimed). Done at once: put it on a decision's On Tick,
    /// and the agent aims and shoots whatever its chain drives it to.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Vehicle/Aim And Fire", "Task", "aikit.task.vehicle.fire", Success = "Done", Simple = true, NeverFails = true)]
    public sealed class AimAndFireTask : AgentTask
    {
        private sealed class Mem
        {
            public float NextShot = float.NegativeInfinity;
        }

        [Tooltip("The body's weapon by its index (a tank: 0 — the cannon, 1 — the machine gun)")]
        [Min(0)] public int Weapon;

        [Tooltip("Shoots only at a target this near, metres (flat)")]
        [Min(0f)] public float Range = 18f;

        [Tooltip("A flag of the board that must be on to shoot (a clear line, on screen); empty — no such check")]
        [VariableName(VariableType.Bool)] public string OnlyIf = "";

        [Tooltip("Its own pause between shots on top of the weapon's reload, seconds (random up to Pause Max)")]
        [Min(0f)] public float PauseMin = 1.2f;

        [Min(0f)] public float PauseMax = 3f;

        public override bool IsInstant => true;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            Transform target = context.BrainTarget != null ? context.BrainTarget : context.Target;
            if (target == null)
                return TaskStatus.Success;

            var aim = context.Actuator as IAimActuator;
            Vector3 point = aim != null ? aim.AimPointOf(target) : target.position;
            aim?.AimAt(point);

            Mem m = Memory<Mem>(context);
            if (context.LocalTime < m.NextShot || context.Actuator is not IFireActuator trigger)
                return TaskStatus.Success;

            Vector3 flat = point - context.Position;
            flat.y = 0f;
            if (flat.magnitude > Range)
                return TaskStatus.Success;
            if (!string.IsNullOrEmpty(OnlyIf) && !context.Blackboard.Get(OnlyIf, false))
                return TaskStatus.Success;

            if (trigger.Fire(Weapon, point))
                m.NextShot = context.LocalTime + context.Range(PauseMin, Mathf.Max(PauseMin, PauseMax));
            return TaskStatus.Success;
        }
    }
}
