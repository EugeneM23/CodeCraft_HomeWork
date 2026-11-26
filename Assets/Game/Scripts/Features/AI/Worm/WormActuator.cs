using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>The worm's gamepad for its agent: only its phases (<see cref="WormPhaseUseCase.Begin"/>); it does not walk.</summary>
    [PhaseNames(WormPrototype.SURFACE, WormPrototype.CRACK, WormPrototype.BURST, WormPrototype.WATCH, WormPrototype.DIVE)]
    public sealed class WormActuator : AgentActuatorBase, IPhaseActuator
    {
        private readonly WormState _worm;

        public WormActuator(WormState worm) => _worm = worm;

        // The worm is still there (its object not destroyed: it dove in, or had nowhere to come up).
        private bool IsAlive() => _worm != null && _worm.root != null;

        public override AgentBodyInfo Body => new()
        {
            Position = IsAlive() ? _worm.root.position : Vector3.zero,
            Up = Vector3.up,
            Forward = Vector3.forward,
            IsGrounded = true,
            Radius = 1f,
            Height = 4f
        };

        public bool BeginPhase(string phase) => IsAlive() && WormPhaseUseCase.Begin(_worm, phase);

        public PhaseState PhaseState => IsAlive() ? _worm.phaseState : PhaseState.Failed;
    }
}
