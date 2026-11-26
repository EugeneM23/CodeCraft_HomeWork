using AIKit;
using Atomic.Elements;
using Atomic.Entities;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): an enemy copy of the player's tank, driven by an AI Kit graph (<see cref="Graph"/>). It
    /// closes to a fighting range, holds there turning its hull to us, backs off when we come too close, and shoots
    /// armour-piercing once the turret is on us. No shot (off screen, something solid — not voxels — in the way): it
    /// comes on in till there is one.
    /// </summary>
    public sealed class EnemyTankBrain : TankAIBrain
    {
        public const string TARGET = "Target";
        public const string HAS_SHOT = "Has Shot";

        private const float FAR = 14f;          // drives up while further than this, m
        private const float NEAR = 7f;          // backs off while nearer than this, m
        private const float FIRE_RANGE = 18f;   // shoots inside this, m (the user: not from far off)

        /// <summary>Spawned and alive enemy tanks (for the sandbox's counter).</summary>
        public static int Alive { get; private set; }

        private static readonly System.Collections.Generic.List<EnemyTankBrain> s_all = new();

        /// <summary>The live enemy tanks (the ally's targets: IEnemyTargets holds only the horde).</summary>
        public static System.Collections.Generic.IReadOnlyList<EnemyTankBrain> All => s_all;

        protected override void Count(int delta)
        {
            Alive += delta;
            if (delta > 0)
                s_all.Add(this);
            else
                s_all.Remove(this);
        }

        protected override void Start()
        {
            base.Start();
            Entity.AddEnemyTag();

            // Armour-piercing: an HE blast hurts only monsters (ExplosionUseCase), so HE would never scratch us.
            if (Entity.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null &&
                GameContext.TryGetInstance(out GameContext game) && game.TryGetAmmoConfig(out TankAmmoConfig ammo))
                AmmoUseCase.GetOrAdd(cannon.Value, ammo).Value = ShellKind.ArmourPiercing;
        }

        protected override BehaviorGraph BuildGraph() => Graph();

        /// <summary>
        /// The enemy tank's graph:
        /// <code>
        /// Player Tank ─► [Target] ─► Brain         Tank Shot ─► [Has Shot]
        /// Brain ─► Approach (1)     farther than 14          → Drive To Target (1)     On Tick → Aim And Fire
        ///       ─► Find A Shot (2)  farther than 7, no shot  → Drive To Target (1)     On Tick → Aim And Fire
        ///       ─► Back Off (3)     nearer than 7            → Drive To Target (−0.7)  On Tick → Aim And Fire
        ///       ─► Hold Range (4)   seen                     → Hold Facing             On Tick → Aim And Fire
        ///       ─► No Target (5)                             → Hold Facing
        /// </code>
        /// Aim And Fire: the cannon, within 18 m, only with a shot, 1.2–3 s of its own between shots.
        /// </summary>
        public static BehaviorGraph Graph()
        {
            var g = new BrainGraphBuilder();
            g.Variable(TARGET, VariableType.Transform);
            g.Variable(HAS_SHOT, VariableType.Bool);
            g.Sensor(new PlayerTankSensorTask { StoreIn = TARGET });
            g.Sensor(new TankShotSensorTask { StoreFlag = HAS_SHOT, Target = TARGET });
            g.BrainTask.Target = TARGET;

            AgentState fire = g.Block(new AimAndFireTask
            {
                Weapon = CANNON,
                Range = FIRE_RANGE,
                OnlyIf = HAS_SHOT,
                PauseMin = 1.2f,
                PauseMax = 3f
            }, "Aim And Fire");

            AgentState approach = g.Decision(new DistanceReasoner { FartherThan = FAR }, 1, "Approach");
            g.Chain(approach, new DriveToTargetTask { Throttle = 1f });
            g.OnTick(approach, fire);

            AgentState findShot = g.Decision(new DistanceReasoner
            {
                FartherThan = NEAR,
                Condition = new CompareCondition(HAS_SHOT, VariableType.Bool, false)
            }, 2, "Find A Shot");
            g.Chain(findShot, new DriveToTargetTask { Throttle = 1f });
            g.OnTick(findShot, fire);

            AgentState backOff = g.Decision(new DistanceReasoner { NearerThan = NEAR }, 3, "Back Off");
            g.Chain(backOff, new DriveToTargetTask { Throttle = -0.7f });
            g.OnTick(backOff, fire);

            AgentState hold = g.Decision(new DistanceReasoner(), 4, "Hold Range");
            g.Chain(hold, new HoldFacingTask());
            g.OnTick(hold, fire);

            AgentState idle = g.Decision(new DailyRoutineReasoner(), 5, "No Target");
            g.Chain(idle, new HoldFacingTask());
            return g.Build();
        }
    }
}
