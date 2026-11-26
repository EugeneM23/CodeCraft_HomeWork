using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Run Phase: the body plays out its set piece called Phase (a boss's phase or attack, <see cref="IPhaseActuator"/>):
    /// Done when it is over, Failed when the body has no such phase, cannot start it now, or it went wrong.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Boss/Run Phase", "Task", "aikit.task.run-phase", Success = "Done", Failure = "Failed", Simple = true)]
    public sealed class RunPhaseTask : AgentTask
    {
        private sealed class Mem
        {
            public bool Started;
        }

        [Tooltip("The body's phase by its name (the worm: Surface, Crack, Burst, Watch, Dive)")]
        [PhaseName]
        public string Phase = "";

        protected override void OnEnter(AgentContext context)
        {
            base.OnEnter(context);
            Memory<Mem>(context).Started = context.Actuator is IPhaseActuator body && body.BeginPhase(Phase);
        }

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            if (!Memory<Mem>(context).Started || context.Actuator is not IPhaseActuator body)
                return TaskStatus.Failure;
            return body.PhaseState switch
            {
                PhaseState.Done => TaskStatus.Success,
                PhaseState.Failed => TaskStatus.Failure,
                _ => TaskStatus.Running
            };
        }
    }
}
