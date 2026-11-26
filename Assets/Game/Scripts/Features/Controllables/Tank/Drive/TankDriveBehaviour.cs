using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Tank drive on top of the raycast suspension: the throttle runs the hull along its own
    /// forward over the ground, the turn stick spins it about its own up.
    ///
    /// The speed is not written into the body. The change of velocity it takes is applied as a
    /// force at the centre of the tracks' contact patch, below the centre of mass. Linearly that
    /// is the same thing; it also gives the torque real tracks give, so the hull squats when
    /// pulling away, dips when braking and leans out of a turn on its springs by itself. The same
    /// push removes any sideways slide at once: tracks hold.
    ///
    /// Except at high speed. Going at least <see cref="_driftSpeed"/> along the hull, the tracks take
    /// the slide out at no more than <see cref="_sideGrip"/> m/s². Holding the line in a turn takes
    /// speed × turn rate sideways, so only a sharp turn at that speed asks for more; the hull then
    /// slides out by just the excess, and grips again as soon as the turn eases. The cap is high
    /// enough that a bump's small slip still goes in one step.
    ///
    /// Grip is the share of wheels on the ground. With none, nothing is driven: a tank in the air
    /// cannot steer.
    ///
    /// The speeds still ramp (TankDriveMath), and a speed the hull is not actually making — nosed
    /// into a wall — is dropped, so backing off starts from rest.
    ///
    /// Shift is engine power: <see cref="_boostMultiplier"/> times the top speed, the turn rate and
    /// both ramps while the stick is off centre. Braking is the brakes', not the engine's: unchanged.
    ///
    /// The squat and the dip are then made <see cref="_pitchLean"/> times stronger: the push along
    /// the hull is given that much longer a lever below the centre of mass, as an added torque
    /// only, so the speeds and the lean in a turn stay as they are.
    /// </summary>
    public sealed class TankDriveBehaviour : IEntityInit, IEntityFixedTick
    {
        private readonly float _acceleration;
        private readonly float _braking;
        private readonly float _turnAcceleration;
        private readonly float _pitchLean;
        private float _boostMultiplier;
        private readonly float _driftSpeed;
        private readonly float _sideGrip;

        private bool _drifting;

        /// <summary>Last step the tracks could not take the whole slide out: the hull is drifting.</summary>
        public bool Drifting => _drifting;

        /// <summary>Shift's power: boost top speed over normal top speed (at least 1). The loadout sets it.</summary>
        public float BoostMultiplier
        {
            get => _boostMultiplier;
            set => _boostMultiplier = Mathf.Max(1f, value);
        }

        private IEntity _entity;

        private Rigidbody _body;
        private TankSuspension _suspension;
        private IValue<Vector2> _input;
        private IValue<bool> _boost;
        private IValue<float> _maxSpeed;
        private IValue<float> _turnSpeed;
        private IValue<IEntity> _driver;
        private Health _health;

        private float _speed;
        private float _turnRate;

        /// <summary>Holds the stick at zero until it runs (TankAPI.TankEngine). None: always running (the tests).</summary>
        private TankEngine _engine;

        public TankDriveBehaviour(float acceleration, float braking, float turnAcceleration, float pitchLean = 1f,
            float boostMultiplier = 1f, float driftSpeed = float.PositiveInfinity, float sideGrip = float.PositiveInfinity)
        {
            _driftSpeed = Mathf.Max(0f, driftSpeed);
            _sideGrip = Mathf.Max(0f, sideGrip);
            _acceleration = acceleration;
            _braking = braking;
            _turnAcceleration = turnAcceleration;
            _pitchLean = Mathf.Max(0f, pitchLean);
            _boostMultiplier = Mathf.Max(1f, boostMultiplier);
        }

        public void Init(IEntity entity)
        {
            _entity = entity;
            _body = entity.GetRiggedBody();
            _suspension = entity.GetSuspension();
            _input = entity.GetDriveInput();
            _boost = entity.TryGetDriveBoost(out IReactiveVariable<bool> boost) ? boost : null;
            _maxSpeed = entity.GetMoveSpeed();
            _turnSpeed = entity.GetRotationSpeed();
            _driver = entity.GetDriver();
            _health = entity.GetHealth();
            _engine = entity.TryGetTankEngine(out TankEngine engine) ? engine : null;
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            // Parked and put to sleep by the suspension, which runs first: there is nothing to brake,
            // and the push or the spin written below would only wake the body again.
            if (_suspension.Resting && _driver.Value == null)
                return;

            // Stunned (the elite's leap): the stick counts as let go, so the hull brakes to a stop.
            bool canDrive = (_engine == null || _engine.Running) && !TankStunUseCase.IsStunned(_entity) &&
                            _driver.Value != null && _health.Exists();
            Vector2 input = TankDriveUseCase.Stick(canDrive, canDrive ? _input.Value : Vector2.zero);

            Vector3 ground = _suspension.GroundNormal;
            Vector3 forward = TankDriveUseCase.Forward(_body.rotation, ground);
            float actual = Vector3.Dot(_body.linearVelocity, forward);
            _speed = TankDriveUseCase.HoldStall(_speed, actual, _body.rotation);

            float boost = TankDriveUseCase.Boost(_boost != null && _boost.Value, input, _boostMultiplier);
            _speed = TankDriveUseCase.Speed(_speed, input.y, _maxSpeed.Value, boost, _acceleration, _braking, deltaTime);
            _turnRate = TankDriveUseCase.TurnRate(_turnRate, input.x, _turnSpeed.Value, boost, _turnAcceleration, deltaTime);

            float grip = _suspension.Grip;
            if (grip <= 0f || deltaTime <= 0f)
                return;

            Vector3 change = TankDriveUseCase.TrackChange(forward, ground, _speed,
                Vector3.ProjectOnPlane(_body.linearVelocity, ground), actual, grip, _driftSpeed, _sideGrip, deltaTime, out _drifting);
            Vector3 push = change * (_body.mass / deltaTime);
            _body.AddForceAtPosition(push, _suspension.ContactCentre, ForceMode.Force);

            Vector3 up = _body.rotation * Vector3.up;
            float drop = Vector3.Dot(_body.worldCenterOfMass - _suspension.ContactCentre, up);
            if (TankDriveUseCase.TryGetPitchLean(push, forward, up, drop, _pitchLean, out Vector3 torque))
                _body.AddTorque(torque, ForceMode.Force);

            _body.angularVelocity = TankDriveUseCase.Spin(_body.angularVelocity, up, _turnRate, grip);
        }
    }
}
