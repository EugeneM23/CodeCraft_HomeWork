using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>The worm's gamepad for its agent: only its phases (<see cref="WormPrototype.BeginPhase"/>); it does not walk.</summary>
    [PhaseNames(WormPrototype.SURFACE, WormPrototype.CRACK, WormPrototype.BURST, WormPrototype.WATCH, WormPrototype.DIVE)]
    public sealed class WormActuator : AgentActuatorBase, IPhaseActuator
    {
        private readonly WormPrototype _worm;

        public WormActuator(WormPrototype worm) => _worm = worm;

        public override AgentBodyInfo Body => new()
        {
            Position = _worm != null ? _worm.transform.position : Vector3.zero,
            Up = Vector3.up,
            Forward = Vector3.forward,
            IsGrounded = true,
            Radius = 1f,
            Height = 4f
        };

        public bool BeginPhase(string phase) => _worm != null && _worm.BeginPhase(phase);

        public PhaseState PhaseState => _worm != null ? _worm.PhaseState : PhaseState.Failed;
    }
}
