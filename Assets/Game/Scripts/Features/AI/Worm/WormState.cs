using System.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// One worm (the entity's Worm value, <see cref="WormInstaller"/>): where its rift's head is, the rift's light, the
    /// body once it is out, the phase its agent began and how it stands, and the phase's steps run each tick
    /// (<see cref="WormPhaseUseCase"/>; they stand still on pause).
    /// </summary>
    public sealed class WormState
    {
        /// <summary>The ray buffer of its ground probes (shared by all worms: they cast one after another).</summary>
        public RaycastHit[] hits;

        public Transform root;
        public readonly PlayerTank player = new();

        public Transform body;   // the monster, once it has torn out
        public Light glow;       // the light in the rift (the user: the crack lit from inside)

        public Vector3 head;     // the rift's head
        public Vector3 last;     // the rift's last jag
        public bool hasLast;
        public float slabSide = 1f;

        /// <summary>How the phase begun last stands.</summary>
        public global::AIKit.PhaseState phaseState;

        // The phase running and the rift's light dying away beside it, each stepped once a tick (not twice in the tick
        // it was begun in: its first step runs at once, as a coroutine's did).
        public IEnumerator phase;
        public int phaseFrame = -1;
        public IEnumerator glowOut;
        public int glowOutFrame = -1;

        /// <summary>Seconds of this tick (what the phases' steps take as their frame time).</summary>
        public float dt;
    }
}
