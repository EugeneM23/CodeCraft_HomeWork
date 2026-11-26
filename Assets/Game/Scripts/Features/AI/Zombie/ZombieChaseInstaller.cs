using AIKit;
using AIKit.Entities;
using Atomic.Entities;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Gives a skinned zombie its body (<see cref="ZombieChaseBehaviour"/>: the walker's motor, the hull ring, the bite)
    /// and its AI Kit agent (<see cref="Graph"/>): it goes for the tank, takes a place round the hull and bites. Listed
    /// after the zombie's core installer (its walking values, health and weapon come first). Put on <c>Zombie.prefab</c>
    /// by Tools/AI/Give Zombies Chase.
    /// </summary>
    public sealed class ZombieChaseInstaller : MonoEntityInstaller
    {
        /// <summary>The behaviour made by the last <see cref="Install"/>.</summary>
        public ZombieChaseBehaviour Behaviour { get; private set; }

        public override void Install(IEntity entity)
        {
            IEntity level = LevelAIUseCase.Ensure(GameContext.TryGetInstance(out GameContext game) ? game : null);
            Behaviour = new ZombieChaseBehaviour(level);
            entity.AddBehaviour(Behaviour);

            MonoEntity mono = entity as MonoEntity ?? GetComponent<MonoEntity>();
            AIAgentInstaller.AddTo(mono, new ZombieActuator(Behaviour, mono.transform), Graph(), level);
        }

        /// <summary>
        /// The skinned zombie's graph:
        /// <code>
        /// Brain ─► Bite (1)       it bites now or can start one     → Zombie Move: Bite
        ///       ─► At Hull (2)    the hull within the bite, a place → Zombie Move: Stand At Hull
        ///       ─► Take Place (3) within 4 m of the hull            → Zombie Move: Take Place
        ///       ─► Chase (4)      the tank is there                 → Zombie Move: Chase
        ///       ─► No Tank (5)                                      → Stand
        /// </code>
        /// </summary>
        public static BehaviorGraph Graph()
        {
            var g = new BrainGraphBuilder();
            Add(g, ZombieSituationReasoner.Situation.Bite, ZombieMoveTask.Move.Bite, 1, "Bite");
            Add(g, ZombieSituationReasoner.Situation.AtHull, ZombieMoveTask.Move.StandAtHull, 2, "At Hull");
            Add(g, ZombieSituationReasoner.Situation.NearHull, ZombieMoveTask.Move.TakePlace, 3, "Take Place");
            Add(g, ZombieSituationReasoner.Situation.Tank, ZombieMoveTask.Move.Chase, 4, "Chase");
            AgentState idle = g.Decision(new DailyRoutineReasoner(), 5, "No Tank");
            g.Chain(idle, new HoldFacingTask());
            return g.Build();
        }

        private static void Add(BrainGraphBuilder g, ZombieSituationReasoner.Situation when, ZombieMoveTask.Move move,
            int priority, string name)
        {
            AgentState decision = g.Decision(new ZombieSituationReasoner { When = when }, priority, name);
            g.Chain(decision, new ZombieMoveTask { Do = move });
        }
    }
}
