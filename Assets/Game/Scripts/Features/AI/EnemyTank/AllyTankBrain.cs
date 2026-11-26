using AIKit;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): a friendly copy of the player's tank. It keeps a spot behind the player and to one side,
    /// catching up with boost when left far behind, and shoots HE at the nearest enemy — zombies and enemy tanks alike
    /// (IEnemyTargets). An HE blast hurts only enemies, so a near miss does not hurt us; it still never fires with us in
    /// the line. With nobody to shoot it turns its gun the way we face.
    /// </summary>
    public sealed class AllyTankBrain : TankAIBrain
    {
        private const float BEHIND = 9f;        // the spot: this far behind the player, m
        private const float ASIDE = 6f;         // and this far to its side, m
        private const float SETTLED = 4f;       // nearer the spot than this it stands, m
        private const float SLOW = 12f;         // nearer than this it drives at half throttle, m
        private const float CATCH_UP = 28f;     // further than this it boosts, m
        private const float TOO_CLOSE = 5f;     // backs off the player nearer than this, m
        private const float FIRE_RANGE = 18f;   // looks for enemies inside this, m (shells fly straight 18 m)
        private const float MIN_RANGE = 6f;     // does not fire at its own nose, m
        private const float AIM_UP = 1.2f;      // aims this high over an enemy's position, m
        private const float SUPPORT_TIME = 3f;  // s after our shot it keeps firing at the same spot
        private const float SUPPORT_RANGE = 30f; // m: a spot further off it leaves alone

        /// <summary>XZ corners of the ground it may drive to (the spawner's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-1000f, -1000f);

        public static Vector2 MapMax { get; set; } = new(1000f, 1000f);

        private float _side;
        private LineOfFire _line = LineOfFire.Clear;

        /// <summary>Spawned and alive friendly tanks (for the sandbox's counter).</summary>
        public static int Alive { get; private set; }


        private static readonly System.Collections.Generic.List<AllyTankBrain> s_all = new();

        /// <summary>The live friendly tanks (a registry instead of a scene search). Iterate by index.</summary>
        public static System.Collections.Generic.IReadOnlyList<AllyTankBrain> All => s_all;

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
            // Every other one on the other side: two allies do not fight for one spot.
            _side = Alive % 2 == 1 ? 1f : -1f;
            if (Entity.TryGetWeapon(out Atomic.Elements.IReactiveVariable<IEntity> cannon) && cannon.Value != null &&
                GameContext.TryGetInstance(out GameContext game) && game.TryGetAmmoConfig(out TankAmmoConfig ammo))
                AmmoUseCase.GetOrAdd(cannon.Value, ammo).Value = ShellKind.HighExplosive;
            ArmMachineGun();
        }

        // The machine gun too (the user): the player's auto gun - it turns to the nearest zombie in range and fires.
        private void ArmMachineGun()
        {
            if (!Entity.TryGetSecondaryWeapon(out Atomic.Elements.IReactiveVariable<IEntity> mg) || mg.Value == null
                || !GameContext.TryGetInstance(out GameContext context) || !context.TryGetEnemyTargets(out IEnemyTargets targets)
                || !context.TryGetCombatConfig(out CombatConfig combat))
                return;
            mg.Value.SetWeaponOwner(Entity);
            // Its own aim and its own call (Point), not the player's cursor.
            mg.Value.AddBehaviour(new AutoGunBehaviour(Entity, targets, combat.Weapons) { Point = () => _mgPoint });
            mg.Value.AddBehaviour(new MuzzleFireBehaviour(false));
            // Its rounds fly through its own hull (it turns to every side), as the player's do.
            if (!mg.Value.HasShooterColliders())
            {
                var hull = new System.Collections.Generic.List<Collider>();
                foreach (Collider c in GetComponentsInChildren<Collider>())
                    if (!c.isTrigger)
                        hull.Add(c);
                if (hull.Count > 0)
                    mg.Value.AddShooterColliders(hull.ToArray());
            }
        }

        /// <summary>Its side of the player: 1 — right, −1 — left (two allies do not fight for one spot).</summary>
        public float Side => _side;

        public const string LEADER = "Target";
        public const string SPOT = "Spot";
        public const string SPOT_DISTANCE = "Spot Distance";

        protected override BehaviorGraph BuildGraph() => Graph();

        /// <summary>
        /// The ally tank's graph:
        /// <code>
        /// Player Tank ─► [Target] ─► Brain      Escort Spot ─► [Spot], [Spot Distance]
        /// Brain ─► Back Off (1)   player nearer than 5    → Drive To Target (−0.8)                    On Tick → Ally Gunnery
        ///       ─► Follow (2)     only if Spot Distance > 4 → Drive To Point (slow within 12, boost beyond 28) On Tick → Ally Gunnery
        ///       ─► Settled (3)    the player is seen      → Hold Facing (along the player)            On Tick → Ally Gunnery
        ///       ─► No Player (4)                          → Hold Facing
        /// </code>
        /// </summary>
        public static BehaviorGraph Graph()
        {
            var g = new BrainGraphBuilder();
            g.Variable(LEADER, VariableType.Transform);
            g.Variable(SPOT, VariableType.Vector3);
            g.Variable(SPOT_DISTANCE, VariableType.Float);
            g.Sensor(new PlayerTankSensorTask { StoreIn = LEADER });
            g.Sensor(new EscortSpotSensorTask
            {
                Leader = LEADER, StorePoint = SPOT, StoreDistance = SPOT_DISTANCE, Behind = BEHIND, Aside = ASIDE
            });
            g.BrainTask.Target = LEADER;

            AgentState guns = g.Block(new AllyGunneryTask(), "Ally Gunnery");

            AgentState backOff = g.Decision(new DistanceReasoner { NearerThan = TOO_CLOSE }, 1, "Back Off");
            g.Chain(backOff, new DriveToTargetTask { Throttle = -0.8f });
            g.OnTick(backOff, guns);

            AgentState follow = g.Decision(new DailyRoutineReasoner
            {
                Condition = new CompareCondition(SPOT_DISTANCE, NumberComparison.Greater, SETTLED)
            }, 2, "Follow");
            g.Chain(follow, new DriveToPointTask
            {
                Point = SPOT, Arrive = SETTLED, SlowWithin = SLOW, SlowThrottle = 0.5f, BoostBeyond = CATCH_UP
            });
            g.OnTick(follow, guns);

            AgentState settled = g.Decision(new DistanceReasoner(), 3, "Settled");
            g.Chain(settled, new HoldFacingTask { AlongTarget = true });
            g.OnTick(settled, guns);

            AgentState idle = g.Decision(new DailyRoutineReasoner(), 4, "No Player");
            g.Chain(idle, new HoldFacingTask());
            return g.Build();
        }

        protected override void BodyTick() => Crush();

        /// <summary>One think of its guns (the graph's Ally Gunnery block), the player being <paramref name="player"/>.</summary>
        public void Gunnery(Transform player)
        {
            if (IsAlive && player != null)
                Shoot(player);
        }

        private float _nextShot;

        // The cannon with its own pause between shots (0.6–1.4 s on top of the reload).
        private void TryCannon(Vector3 target, LineOfFire line)
        {
            if (Time.time < _nextShot || line == LineOfFire.Blocked)
                return;
            if (Fire(CANNON, target))
                _nextShot = Time.time + Random.Range(0.6f, 1.4f);
        }

        // ---- It runs zombies down too (the user): the horde's own crush knows only the player's hull, so the ones under
        // its nose and belly are killed outright while it rolls fast enough ----
        private const float CRUSH_SPEED = 2f;     // m/s
        private const float CRUSH_RADIUS = 1.7f;  // m, two of them: at the nose and the middle of the hull
        private const float CRUSH_NOSE = 2f;      // m ahead of the middle

        private void Crush()
        {
            if (Hull == null)
                return;
            Vector3 velocity = Flat(Hull.linearVelocity);
            if (velocity.magnitude < CRUSH_SPEED || !GameContext.TryGetInstance(out GameContext context)
                || !context.TryGetEnemyTargets(out IEnemyTargets targets))
                return;
            Vector3 middle = transform.position + Vector3.up * 0.6f;
            Vector3 way = velocity.normalized;
            targets.DamageArea(middle + way * CRUSH_NOSE, CRUSH_RADIUS, 100000f, 1f);
            targets.DamageArea(middle, CRUSH_RADIUS, 100000f, 1f);
        }

        // ---- Its own mind (the user: not a copy of the player's every move, at once) ----
        // It sees something, takes a moment, then picks a gun for it - the cannon, the machine gun or both - and keeps to
        // that a while before it thinks again. With nobody about, a shot of ours makes it look where we fired and, a
        // moment later, maybe back us up there - with whatever it picks, not what we used.

        private enum Gun { None, Cannon, Mg, Both }

        private const float REACT_MIN = 0.35f;     // s from seeing an enemy to the first shot
        private const float REACT_MAX = 0.9f;
        private const float THINK_MIN = 1.5f;      // s it keeps to its pick before it thinks again
        private const float THINK_MAX = 3.5f;
        private const float SUPPORT_DELAY_MIN = 0.5f; // s from our shot to its making up its mind
        private const float SUPPORT_DELAY_MAX = 1.4f;
        private const float SUPPORT_SKIP = 0.2f;   // now and then it just does not join in
        private const float MG_RANGE = 22f;
        private const float SPOT_SCATTER = 1.5f;   // m: its own aim on our spot, not our exact point

        private Gun _gun;
        private float _gunUntil;
        private float _readyAt = -1f;              // enemy seen: fires from then
        private float _handledShot = -100f;        // our last shot it has thought about
        private float _decideAt = -1f;
        private float _supportUntil = -1f;
        private Vector3 _supportSpot;
        private Vector3? _mgPoint;

        private void Shoot(Transform player)
        {
            float t = Time.time;
            _mgPoint = null;

            if (FindEnemy(out Vector3 enemy, out Transform body))
            {
                _supportUntil = -1f;
                Vector3 target = enemy + Vector3.up * AIM_UP;
                AimAt(target);
                if (_readyAt < 0f)
                    _readyAt = t + Random.Range(REACT_MIN, REACT_MAX);
                if (t < _readyAt)
                    return; // still sizing it up
                if (t >= _gunUntil)
                    Pick(body != null, Flat(enemy - transform.position).magnitude, t);
                Fire(target, body, player);
                return;
            }
            _readyAt = -1f;

            PlayerShot shot = GameContext.TryGetInstance(out GameContext game) ? PlayerShotsUseCase.Of(game) : null;

            // Our shot: it notices, and a moment later makes up its mind.
            if (PlayerShotsUseCase.TryRecent(shot, t, SUPPORT_TIME, out Vector3 spot) && shot.Time > _handledShot)
            {
                _handledShot = shot.Time;
                if (_decideAt < 0f && t >= _supportUntil)
                    _decideAt = t + Random.Range(SUPPORT_DELAY_MIN, SUPPORT_DELAY_MAX);
            }
            if (_decideAt >= 0f && t >= _decideAt)
            {
                _decideAt = -1f;
                float d = Flat(spot - transform.position).magnitude;
                if (Random.value > SUPPORT_SKIP && d > MIN_RANGE && d < SUPPORT_RANGE)
                {
                    _supportSpot = spot + Flat(Random.insideUnitSphere) * SPOT_SCATTER;
                    _supportUntil = t + Random.Range(THINK_MIN, THINK_MAX);
                    // Not the same gun as ours, necessarily: mostly the other way round, sometimes both.
                    float roll = Random.value;
                    _gun = shot != null && shot.WasMg
                        ? roll < 0.45f ? Gun.Cannon : roll < 0.75f ? Gun.Mg : Gun.Both
                        : roll < 0.45f ? Gun.Mg : roll < 0.75f ? Gun.Cannon : Gun.Both;
                }
            }
            if (t < _supportUntil)
            {
                AimAt(_supportSpot);
                Fire(_supportSpot, null, player);
                return;
            }

            // Our shot just went: it looks there first; otherwise the way we face.
            if (PlayerShotsUseCase.TryRecent(shot, t, SUPPORT_TIME, out Vector3 look))
                AimAt(look);
            else
                AimAlong(Flat(player.forward));
        }

        // What suits the target: an enemy tank wants the cannon, zombies close by the machine gun, and a bit of chance.
        private void Pick(bool tank, float distance, float t)
        {
            float roll = Random.value;
            if (tank)
                _gun = roll < 0.7f ? Gun.Cannon : Gun.Both;
            else if (distance < 9f)
                _gun = roll < 0.6f ? Gun.Mg : roll < 0.9f ? Gun.Both : Gun.Cannon;
            else
                _gun = roll < 0.45f ? Gun.Cannon : roll < 0.75f ? Gun.Mg : Gun.Both;
            _gunUntil = t + Random.Range(THINK_MIN, THINK_MAX);
        }

        private void Fire(Vector3 target, Transform body, Transform player)
        {
            if (Flat(target - transform.position).magnitude < MIN_RANGE)
                return;
            if (Time.frameCount % 6 == 0)
                _line = Line(target, body, player);
            if (_gun is Gun.Cannon or Gun.Both)
                TryCannon(target, _line);
            if (_gun is Gun.Mg or Gun.Both && _line != LineOfFire.Blocked
                && Flat(target - transform.position).magnitude < MG_RANGE)
                _mgPoint = target;
        }

        // The horde (IEnemyTargets) and the enemy tanks, which that list does not hold: the nearest of them.
        private bool FindEnemy(out Vector3 enemy, out Transform body)
        {
            float best = FIRE_RANGE;
            bool found = false;
            enemy = default;
            body = null;
            if (GameContext.TryGetInstance(out GameContext context) && context.TryGetEnemyTargets(out IEnemyTargets targets)
                && targets.TryFindNearest(GunPosition, FIRE_RANGE, out EnemyRef _, out Vector3 zombie))
            {
                enemy = zombie;
                best = Vector3.Distance(GunPosition, zombie);
                found = true;
            }
            // By index: foreach over an IReadOnlyList boxes its enumerator (this runs from the tick)
            System.Collections.Generic.IReadOnlyList<EnemyTankBrain> tanks = EnemyTankBrain.All;
            for (int i = 0; i < tanks.Count; i++)
            {
                EnemyTankBrain tank = tanks[i];
                if (tank == null || !tank.enabled)
                    continue;
                float d = Vector3.Distance(GunPosition, tank.transform.position);
                if (d >= best)
                    continue;
                best = d;
                enemy = tank.transform.position;
                body = tank.transform;
                found = true;
            }
            return found;
        }
    }
}
