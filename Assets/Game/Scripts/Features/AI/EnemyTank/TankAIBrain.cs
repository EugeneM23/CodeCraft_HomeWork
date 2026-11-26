using AIKit;
using AIKit.Entities;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): a copy of the player's tank driven by an AI Kit agent (Docs/AI/AIKit_AllMonsters.md §3).
    /// This is the tank's body for the agent — its gamepad: it writes the same keys the player's controllers write —
    /// Driver, DriveInput, DriveBoost, RotateDirection — and pulls FireAction, so the tank drives, aims and shoots with all
    /// its own physics, recoil and effects. The steering, the aim, the shot and the way out of being stuck live here; what
    /// to drive to and what to shoot at is the agent's graph (<see cref="BuildGraph"/>), stepped by its entity.
    /// </summary>
    public abstract class TankAIBrain : MonoBehaviour, IAgentActuator, IVehicleActuator, IAimActuator, IFireActuator
    {
        public const int CANNON = 0;
        public const int MACHINE_GUN = 1;

        protected const float FIRE_ANGLE = TankAIUseCase.FIRE_ANGLE;   // the turret is this close to the aim, degrees
        private const float RADIUS = 2.2f;
        private const float HEIGHT = 2.4f;

        private static readonly RaycastHit[] s_hits = new RaycastHit[8];

        protected MonoEntity Entity { get; private set; }
        protected Rigidbody Hull { get; private set; }
        protected Transform Pivot { get; private set; }
        protected readonly PlayerTank Player = new();

        /// <summary>The agent that drives this tank (its graph, blackboard).</summary>
        public AICharacter Agent { get; private set; }

        private IReactiveVariable<Vector2> _drive;
        private IReactiveVariable<bool> _boost;
        private IReactiveVariable<Vector3> _aim;
        private Health _health;

        private float _stuck;
        private float _backup;
        private float _backupTurn;
        private float _startedAt;
        private bool _counted;
        private bool _dead;

        public enum LineOfFire { Clear, ThroughVoxels, Blocked }

        protected virtual void Start()
        {
            Entity = GetComponent<MonoEntity>();
            Hull = GetComponent<Rigidbody>();
            _drive = Entity.GetDriveInput();
            Entity.TryGetDriveBoost(out _boost);
            _aim = Entity.GetRotateDirection();
            Pivot = Entity.GetTurretPivot();
            Entity.TryGetHealth(out _health);

            // It is the AI's to drive; the player's controllers never see it (it is not the player's character).
            Entity.GetDriver().Value = Entity;

            // One ear in the scene: the player's tank. The driver behaviour made one here too.
            if (TryGetComponent(out AudioListener ear))
                Destroy(ear);

            Count(+1);
            _counted = true;
            _startedAt = Time.time;

            AIAgentBehaviour agent = AIAgentInstaller.AddTo(Entity, this, BuildGraph());
            Agent = agent.Character;
            Agent.ThinkInterval = 0.1f;
        }

        /// <summary>The sandbox's counter of this kind of tank.</summary>
        protected abstract void Count(int delta);

        /// <summary>What the tank does: its AI Kit graph (sensors, Brain, decisions, chains).</summary>
        protected abstract BehaviorGraph BuildGraph();

        private void OnDestroy() => Uncount();

        private void OnDisable() => Uncount();

        private void Uncount()
        {
            if (!_counted)
                return;
            _counted = false;
            Count(-1);
        }

        private void Update()
        {
            if (_dead || Entity == null)
                return;
            if (_health == null || !_health.IsEmpty())
            {
                BodyTick();
                return;
            }

            // Dead: the agent stops thinking, the tank lets go of the sticks.
            _dead = true;
            if (Agent != null)
                Agent.IsThinking = false;
            _drive.Value = Vector2.zero;
            SetBoost(false);
            enabled = false;                              // the ally's target search skips a disabled one
        }

        /// <summary>A frame of the body while alive (the ally's crush); nothing by default. Decisions are the graph's.</summary>
        protected virtual void BodyTick()
        {
        }

        /// <summary>Alive and driven by its agent.</summary>
        protected bool IsAlive => !_dead && Entity != null;

        public Vector3 GunPosition => TankAIUseCase.GunPosition(Pivot, transform.position);

        // ---------- IAimActuator ----------

        public void AimAt(Vector3 point)
        {
            if (IsAlive && TankAIUseCase.TryAimDirection(point - GunPosition, out Vector3 aim))
                _aim.Value = aim;
        }

        public void AimAlong(Vector3 direction)
        {
            if (IsAlive && TankAIUseCase.TryAimDirection(direction, out Vector3 aim))
                _aim.Value = aim;
        }

        public virtual Vector3 AimPointOf(Transform target)
        {
            Player.Refresh();
            return TankAIUseCase.AimPointOf(target, Player);
        }

        // ---------- IVehicleActuator ----------

        /// <summary>Stands still, the hull turned to <paramref name="face"/> (flat); zero — just stands.</summary>
        public void Hold(Vector3 face)
        {
            if (!IsAlive || Backing())
                return;
            _drive.Value = TankAIUseCase.HoldStick(Forward, face);
            SetBoost(false);
            _stuck = 0f;
        }

        /// <summary>
        /// Drives along <paramref name="flat"/> (an offset on the ground) with <paramref name="throttle"/> (−1 back … 1
        /// ahead). Ahead it turns first when the goal is well off the nose; boost — Shift held.
        /// </summary>
        public void Drive(Vector3 flat, float throttle, bool boost = false)
        {
            if (!IsAlive || Backing())
                return;

            Vector2 stick = TankAIUseCase.DriveStick(Forward, flat, throttle, boost, out bool boostOn);
            _drive.Value = stick;
            SetBoost(boostOn);

            // Throttling and not moving: up against a wall or a house. Back off turning away, then try again.
            float speed = Vector3.Dot(Hull.linearVelocity, Forward);
            TankAIUseCase.TickStuck(ref _stuck, ref _backup, ref _backupTurn, Time.time, _startedAt, stick.y, speed,
                Time.deltaTime);
        }

        // ---------- IFireActuator ----------

        /// <summary>
        /// The cannon at <paramref name="target"/> when the engine has cranked, the turret is on it and the gun is loaded.
        /// True — fired. Other weapons are the subclass's (<see cref="FireOther"/>).
        /// </summary>
        public bool Fire(int weapon, Vector3 target)
        {
            if (!IsAlive || TankAIUseCase.IsCranking(Time.time, _startedAt))
                return false;
            if (weapon != CANNON)
                return FireOther(weapon, target);
            if (Pivot == null)
                return false;

            if (!TankAIUseCase.IsOnTarget(Pivot.forward, Pivot.position, target))
                return false;

            if (!Entity.GetFireCondition().Invoke())
                return false;

            Entity.GetFireAction().Invoke();
            return true;
        }

        /// <summary>A weapon other than the cannon (the ally's machine gun); none by default.</summary>
        protected virtual bool FireOther(int weapon, Vector3 target) => false;

        // ---------- IAgentActuator: a walk is a drive ahead ----------

        AgentBodyInfo IAgentActuator.Body => new()
        {
            Position = transform.position,
            Velocity = Hull != null ? Hull.linearVelocity : Vector3.zero,
            Up = transform.up,
            IsGrounded = true,
            Forward = Forward,
            Radius = RADIUS,
            Height = HEIGHT,
            MaxSpeed = 10f
        };

        public void Move(Vector3 direction, float speedScale = 1f)
        {
            if (direction.sqrMagnitude < 1e-4f)
                Hold(Vector3.zero);
            else
                Drive(direction, Mathf.Clamp01(speedScale));
        }

        public void Face(Vector3 direction) => Hold(direction);

        public void Stop() => Hold(Vector3.zero);

        public void SetVertical(float axis)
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

        public void Apply(float dt)
        {
        }

        // ---------- what the sensors ask ----------

        /// <summary>
        /// What lies between the gun and <paramref name="to"/>, past this tank, loose debris and <paramref name="through"/>
        /// (the target's own body). Voxel walls are no cover — a shell goes through them or blows them open; anything
        /// else solid blocks, <paramref name="block"/> (a friend in the way) too.
        /// </summary>
        public LineOfFire Line(Vector3 to, Transform through, Transform block = null) =>
            TankAIUseCase.Line(GunPosition, to, transform, through, block, s_hits);

        public Vector3 Forward => TankAIUseCase.FlatForward(transform.forward);

        protected static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        private bool Backing()
        {
            if (!TankAIUseCase.TickBackup(ref _backup, Time.deltaTime))
                return false;
            _drive.Value = new Vector2(_backupTurn, -1f);
            SetBoost(false);
            return true;
        }

        private void SetBoost(bool on)
        {
            if (_boost != null && _boost.Value != on)
                _boost.Value = on;
        }
    }
}
