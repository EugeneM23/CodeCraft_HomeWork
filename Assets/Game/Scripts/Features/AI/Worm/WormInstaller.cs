using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Puts a worm together on its entity (<see cref="WormPrototype.Spawn"/>): its state under the ground (no body until
    /// it bursts out) and the behaviour that steps its phases. Its agent comes after, with a <see cref="WormActuator"/>.
    /// </summary>
    public sealed class WormInstaller : MonoEntityInstaller
    {
        // One ray buffer for every worm: they cast one after another.
        private static readonly RaycastHit[] s_hits = new RaycastHit[16];

        public override void Install(IEntity entity)
        {
            entity.AddWorm(new WormState { hits = s_hits, root = transform });
            entity.AddBehaviour(new WormBehaviour());
        }

        public override void Uninstall(IEntity entity)
        {
            if (entity.TryGetWorm(out WormState worm))
                WormPhaseUseCase.Release(worm);
        }
    }
}
