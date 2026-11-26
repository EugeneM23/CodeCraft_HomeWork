using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): an underground worm. A crack opens in the ground far off and runs at the player, the earth
    /// breaking along it; some way short of the player the ground bursts and the monster (a cube for now) tears out of
    /// it, stands a few seconds, then leaps and dives back into the ground. U in the sandbox (EnemyTankSpawner).
    /// <para>An Atomic entity: <see cref="WormInstaller"/> puts it together (its Worm value), <see cref="WormBehaviour"/>
    /// steps its phases from the world (they stand still on pause); the phases are <see cref="WormPhaseUseCase"/>'s, where it
    /// goes and what it breaks <see cref="WormCrackUseCase"/>'s, <see cref="WormMoveUseCase"/>'s and
    /// <see cref="WormGroundUseCase"/>'s. What it does and in what order is its AI Kit agent's (<see cref="Graph"/>).</para>
    /// </summary>
    public static class WormPrototype
    {
        /// <summary>XZ corners of the ground it may come out of (the sandbox's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-1000f, -1000f);

        public static Vector2 MapMax { get; set; } = new(1000f, 1000f);

        /// <summary>A worm under the ground some way off the player, coming at it. Null — spawning is off.</summary>
        public static MonoEntity Spawn()
        {
            if (SpawnSwitch.Off)
                return null; // the debug panel's «Все спавны выкл.»
            MonoEntity entity = BossAgent.Create<WormInstaller>("[Worm]", Vector3.zero, Quaternion.identity);
            global::AIKit.Entities.AIAgentInstaller.AddTo(entity, new WormActuator(entity.GetWorm()), Graph());
            return entity;
        }

        // ---- What it does and in what order is its AI Kit graph's; each phase is the body's own (WormPhaseUseCase.Begin) ----

        public const string SURFACE = "Surface";
        public const string CRACK = "Crack";
        public const string BURST = "Burst";
        public const string WATCH = "Watch";
        public const string DIVE = "Dive";

        /// <summary>
        /// The worm's graph: <c>Brain ─► Start (once) → Run Phase Surface → Crack → Burst → Watch → Dive</c>. Surface — a
        /// spot 30 m off the player on a random side (none: it is gone); Crack — the rift runs at the player and stops 8 m
        /// short of it; Burst — it tears out; Watch — 3 s turned to the player; Dive — a leap into the ground, and it is gone.
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState start = g.Decision(new global::AIKit.StartReasoner(), 1, "Start");
            g.Chain(start,
                new global::AIKit.RunPhaseTask { Phase = SURFACE },
                new global::AIKit.RunPhaseTask { Phase = CRACK },
                new global::AIKit.RunPhaseTask { Phase = BURST },
                new global::AIKit.RunPhaseTask { Phase = WATCH },
                new global::AIKit.RunPhaseTask { Phase = DIVE });
            return g.Build();
        }
    }
}
