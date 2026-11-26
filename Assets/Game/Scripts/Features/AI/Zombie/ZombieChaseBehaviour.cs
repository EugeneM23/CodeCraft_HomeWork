using System.Collections.Generic;
using AIKit;
using AIKit.Entities;
using Atomic.Elements;
using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A skinned zombie's brain (the sandbox's hand-placed <c>Zombie.prefab</c>): it goes for the player's tank, takes a
    /// place round the hull and bites it.
    /// <list type="bullet">
    /// <item>Far from the hull: the level's A* (<see cref="VoxelGridNavigator"/> over <see cref="LevelNav"/>), asked
    /// again every <see cref="REPLAN"/> s; no grid or no way â€” straight at the tank.</item>
    /// <item>Within <see cref="NEAR"/> of the hull: to its place on the ring (<see cref="ZombieRing"/>), round the
    /// hull, not through it; with no free place it waits a body further out.</item>
    /// <item>The hull within the bite's reach (<see cref="RegaxBiteRunner"/>): it fires its held weapon â€” the attack
    /// animation and the hit at its event, as every enemy's.</item>
    /// <item>Bodies: a soft push from the other skinned zombies near, and the elite's motor (<see cref="EliteMotor"/>):
    /// no walking through walls of the grid, through the hull or through another zombie. The horde steps out of its way
    /// (<see cref="HordeObstacles"/>).</item>
    /// </list>
    /// The walk itself is the entity's own (<c>MoveDirection</c> at its <c>MoveSpeed</c>): the speed is the prefab's.
    /// Steps with the level's agents (<see cref="AIWorldBehaviour"/>); the motor places the body after the walk
    /// (<see cref="Tick"/>). No managed allocations after start.
    /// </summary>
    public sealed class ZombieChaseBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        /// <summary>Radius of the body (its capsule), m.</summary>
        public const float BODY_RADIUS = 0.5f;

        /// <summary>Half the distance two skinned zombies keep between their middles outright (the motor), m: a body and a hand.</summary>
        public const float KEEP_APART = 0.55f;

        /// <summary>It hops down off a ledge this deep, m (a ramp's side, a box it stands on): the grid's step limits only the climb.</summary>
        public const float MAX_DROP = 2.5f;

        /// <summary>Within this of the hull it goes for its place on the ring instead of following the path, m.</summary>
        public const float NEAR = 4f;

        /// <summary>Seconds between path plans while far.</summary>
        public const float REPLAN = ZombieChaseUseCase.REPLAN;

        private readonly IEntity _level;

        private IEntity _entity;
        private Transform _transform;
        private Health _health;
        private PlayerTank _tank;
        private LevelNav _nav;
        private EliteMotor _motor;
        private AtomicActuator _actuator;
        private Stick _stick;
        private VoxelGridNavigator _navigator;
        private RegaxBiteRunner _bite;
        private int _obstacle = -1;
        private float _sincePlan;
        private bool _bound;

        /// <summary>Where the other skinned zombies stand, filled before each push (ZombieChaseUseCase.Separation).</summary>
        private readonly List<Vector3> _others = new(32);

        /// <param name="level">The level's AI entity; null â€” <see cref="LevelAI.Ensure"/> at start.</param>
        public ZombieChaseBehaviour(IEntity level = null) => _level = level;


        /// <summary>Its place on the hull ring, -1 none (<see cref="ZombieRing"/>).</summary>
        public int RingSlot { get; internal set; } = -1;

        /// <summary>Where it stands (feet).</summary>
        public Vector3 Position => _transform != null ? _transform.position : Vector3.zero;

        /// <summary>It is alive and chasing (it may hold a place on the ring).</summary>
        public bool CanHoldPlace => _bound;

        public RegaxBiteRunner Bite => _bite;

        public VoxelGridNavigator Navigator => _navigator;

        public void Init(IEntity entity)
        {
            _entity = entity;
            _transform = entity.GetTransform();
            _health = entity.TryGetHealth(out Health health) ? health : null;

            IEntity level = _level ?? LevelAI.Ensure();
            _tank = level.GetPlayerVehicle();
            _nav = level.GetLevelNavigation();

            _motor = new EliteMotor(_transform, KEEP_APART) { MaxDrop = MAX_DROP };
            _motor.Bind(_nav, _tank);
            _actuator = new AtomicActuator(_transform, _motor);
            _actuator.Bind(entity);
            _stick = new Stick(_actuator);
            _navigator = new VoxelGridNavigator(_stick, _nav);
            _bite = new RegaxBiteRunner(_transform, _tank, entity);

            if (_transform.TryGetComponent(out Rigidbody rigidbody))
                rigidbody.isKinematic = true;              // the motor places it on the grid; the crush finds it by overlap
            _motor.Snap();

            // Spread the first plans over a second: twenty zombies must not ask the one A* in the same frame.
            _sincePlan = REPLAN * UnityEngine.Random.value;
            _obstacle = HordeObstacles.Register(_transform.position, BODY_RADIUS);
            ZombieRing.Join(this);
            _bound = true;
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (!_bound)
                return;
            if (IsDead)
            {
                Unbind();
                return;
            }

            _motor.Tick(deltaTime);
            HordeObstacles.Set(_obstacle, _transform.position, BODY_RADIUS);
        }

        public void Dispose(IEntity entity) => Unbind();

        // ---- What it does is its AI Kit graph's (ZombieChaseInstaller.Graph): the blocks below are its body's moves,
        // each pressing the stick for this step; Apply (its agent's actuator, ZombieActuator) sends it to the walker ----

        private Vector3 _move;
        private bool _face;

        /// <summary>The player's tank is there and alive.</summary>
        public bool HasTank => _bound && _tank != null && _tank.IsPresent;

        /// <summary>The hull's gap from its feet, m (far when there is no tank).</summary>
        public float HullGap => HasTank ? _tank.DistanceToHull(_transform.position) : float.MaxValue;

        /// <summary>The hull is within the bite and it holds a place on the ring: it stands and bites there.</summary>
        public bool AtHull => HasTank && HullGap <= RegaxBiteRunner.REACH && RingSlot >= 0;

        /// <summary>Near enough the hull to go for its place on the ring.</summary>
        public bool NearHull => HasTank && HullGap <= NEAR;

        public bool Biting => _bound && _bite.IsRunning;

        public bool CanBite => HasTank && _bite.CanStart(null);

        /// <summary>Starts a bite at the tank. False — it cannot now.</summary>
        public bool BeginBite()
        {
            if (!CanBite)
                return false;
            _bite.Begin(null);
            _move = Vector3.zero;
            _face = true;
            return true;
        }

        /// <summary>It faces the tank and does not walk (biting).</summary>
        public void FaceTank()
        {
            _move = Vector3.zero;
            _face = true;
        }

        /// <summary>At its place on the hull: it stands (the others still push it softly), facing the tank.</summary>
        public void StandAtHull() => Press(Vector3.zero);

        /// <summary>To its place on the ring (or the waiting row a place further out), round the hull.</summary>
        public void GoToPlace()
        {
            Vector3 move = Vector3.zero;
            if (HasTank && _tank.TryGetHullFrame(out Vector3 c, out Vector3 r, out Vector3 f, out _))
            {
                _navigator.Clear();
                int count = ZombieRing.Count;
                move = ZombieChaseUseCase.ToPlace(_transform.position, c, r, f, RingSlot, count,
                    count > 0 ? ZombieRing.Half : float2.zero, ZombieRing.Length);
            }
            Press(move);
        }

        /// <summary>Far: the path to the tank, re-planned every REPLAN s; no path (yet) — straight at it.</summary>
        public void ChaseTank(float dt)
        {
            if (!HasTank)
            {
                Idle();
                return;
            }
            if (ZombieChaseUseCase.ShouldReplan(ref _sincePlan, dt, _navigator.Status == NavStatus.Idle) &&
                ZombieChaseUseCase.IsLost(_navigator.SetDestination(_tank.Transform.position)))
                _navigator.Clear();

            _stick.Clear();
            _navigator.Step(dt);
            Vector3 toTank = GeometryUseCase.Flat(_transform.position, _tank.AimPoint);
            Press(ZombieChaseUseCase.ChaseDirection(_stick.Pressed, _stick.Direction, toTank));
        }

        /// <summary>No tank: it stands, nothing pressed.</summary>
        public void Idle()
        {
            _navigator?.Clear();
            _move = Vector3.zero;
            _face = false;
        }

        // A move of its own plus the soft push from the others; standing, it faces the tank.
        private void Press(Vector3 move)
        {
            List<ZombieChaseBehaviour> members = ZombieRing.Members;
            _others.Clear();
            for (int i = 0; i < members.Count; i++)
                if (members[i] != this)
                    _others.Add(members[i].Position);
            _move = ZombieChaseUseCase.Press(move, ZombieChaseUseCase.Separation(_transform.position, _others), out _face);
        }

        /// <summary>The end of its agent's step: what was pressed goes to the walker (ZombieActuator.Apply).</summary>
        public void ApplyStep(float dt)
        {
            if (!_bound)
                return;
            if (IsDead)
            {
                Unbind();
                return;
            }
            _bite.Tick(dt);
            ZombieRing.Update(_tank);
            bool hasTank = HasTank;
            Vector3 toTank = _face && hasTank ? GeometryUseCase.Flat(_transform.position, _tank.AimPoint) : Vector3.zero;
            ZombieChaseUseCase.Drive(_actuator, _move, _face, hasTank, toTank, dt);
        }

        private bool IsDead => _health != null && _health.IsEmpty();

        private void Unbind()
        {
            if (!_bound)
                return;
            _bound = false;
            ZombieRing.Leave(this);
            HordeObstacles.Unregister(_obstacle);
            _obstacle = -1;
            _bite?.Cancel();
            _navigator?.Clear();
            _actuator?.Stop();
            _motor?.Release();
        }

        /// <summary>
        /// What the navigator presses, kept for the brain to add the push from the others before it goes to the body;
        /// the body is the walker's (<see cref="AtomicActuator"/>).
        /// </summary>
        private sealed class Stick : IAgentActuator
        {
            private readonly AtomicActuator _body;

            public Stick(AtomicActuator body) => _body = body;

            public bool Pressed { get; private set; }

            public Vector3 Direction { get; private set; }

            public void Clear()
            {
                Pressed = false;
                Direction = Vector3.zero;
            }

            public AgentBodyInfo Body => _body.Body;

            public void Move(Vector3 direction, float speedScale = 1f)
            {
                direction.y = 0f;
                Direction = direction.sqrMagnitude > 1f ? direction.normalized : direction;
                Direction *= Mathf.Clamp01(speedScale);
                Pressed = Direction.sqrMagnitude > 1e-6f;
            }

            public void SetVertical(float axis)
            {
            }

            public void Face(Vector3 direction)
            {
            }

            public void Jump(float holdTime)
            {
            }

            public float HoldTimeForHeight(float rise) => 0f;

            public void Crouch(bool crouch)
            {
            }

            public void DropThrough()
            {
            }

            public void Stop() => Clear();

            public void Apply(float dt)
            {
            }
        }
    }
}
