using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// One centipede (the entity's CentipedeBody, <see cref="CentipedeInstaller"/>): its head's walk over any surface, its
    /// agent's goal, the track the body follows (newest first), the segments with their legs, the feelers and the
    /// materials made for it. Handed to <see cref="CentipedeBodyUseCase"/> and <see cref="CentipedeLookUseCase"/>.
    /// </summary>
    public sealed class CentipedeBodyState
    {
        /// <summary>The ray buffer of its head and legs (shared by all centipedes: they cast one after another).</summary>
        public RaycastHit[] hits;

        public Transform root;
        public Transform head;
        public CentipedeBoss.Segment[] segments;
        public readonly List<CentipedeBoss.Sample> track = new();

        // ---- The head ----
        public Vector3 up = Vector3.up;
        public Vector3 forward = Vector3.forward;
        public Vector3 fall;

        // ---- What its agent wants (AI Kit) ----
        public Vector3 goal;
        public readonly Atomic.Elements.ReactiveVariable<Vector3> agentUp = new(Vector3.up);   // its up for the agent (AgentUp)

        // ---- The look ----
        public readonly List<CentipedeBoss.Feeler> feelers = new();
        public readonly List<Material> materials = new();
    }
}
