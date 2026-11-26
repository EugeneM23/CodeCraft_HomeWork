using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The visible gun nods on its trunnion as the hull rocks. When the hull's pitch speeds up or slows down
    /// (starting off, braking, a bump, the recoil) the gun lags behind it by part of the turn — not all of it:
    /// a gun that kept its own pitch would take the whole of the hull's rocking on the springs, and that rocking
    /// is close to the gun's own swing and pumps it into the stops. It also lifts when the tank speeds up,
    /// nods when it brakes, and tips against a jolt up or down. A spring brings it back; it settles in a few
    /// swings, each smaller. Never more than <c>limit</c> degrees off its rest. The spring and the motion it feels
    /// are <see cref="TankGunSwayUseCase"/>'s; a shot gets its own flip (<c>shotKick</c>).
    ///
    /// Only the visible gun turns. The fire point stays level on the turret pivot (see TurretAimBehaviour),
    /// so the nod costs no aim.
    /// </summary>
    public sealed class TankGunSwayBehaviour : IEntityInit, IEntityDispose, IEntityTick
    {
        private readonly Transform _gun;
        private readonly float _limit;
        private readonly float _stiffness;
        private readonly float _damping;
        private readonly float _inertia;
        private readonly float _heave;
        private readonly float _surge;
        private readonly float _shotKick;

        private Rigidbody _body;
        private IEvent _fireEvent;
        private Quaternion _rest;
        private Vector3 _lastVelocity;
        private float _lastFixedTime;
        private float _jolt;
        private float _shove;
        private float _lift;
        private float _push;
        private float _hullRate;
        private float _angle;
        private float _rate;

        /// <param name="gun">The gun group, pivoting on the trunnion about its local X.</param>
        /// <param name="limit">Most it nods either way (degrees).</param>
        /// <param name="frequency">Its own swing (Hz).</param>
        /// <param name="dampingRatio">How fast the swing dies: 1 — no overshoot.</param>
        /// <param name="inertia">Share of the hull's change of pitch the gun lags behind (0 — none, 1 — all).</param>
        /// <param name="heave">Barrel tip per vertical jolt (rad per m/s² of the trunnion's acceleration).</param>
        /// <param name="surge">Nod per m/s² along the barrel (rad): up when speeding up, down when braking.</param>
        /// <param name="shotKick">Muzzle flip: upward swing speed (degrees/s) each shot gives the gun.</param>
        public TankGunSwayBehaviour(Transform gun, float limit, float frequency, float dampingRatio, float inertia,
            float heave, float surge, float shotKick = 0f)
        {
            _shotKick = shotKick * Mathf.Deg2Rad;
            _gun = gun;
            _limit = limit * Mathf.Deg2Rad;
            SpringUseCase.FromFrequency(frequency, dampingRatio, out _stiffness, out _damping);
            _inertia = inertia;
            _heave = heave * _stiffness;
            _surge = surge * _stiffness;
        }

        public void Init(IEntity entity)
        {
            _body = entity.GetRiggedBody();
            _rest = _gun.localRotation;
            if (_body != null)
                _lastVelocity = _body.linearVelocity;
            _lastFixedTime = Time.fixedTime;

            if (_shotKick > 0f && entity.TryGetWeapon(out IReactiveVariable<IEntity> weapon) && weapon.Value != null &&
                weapon.Value.TryGetFireEvent(out _fireEvent))
                _fireEvent.Subscribe(OnFire);
        }

        /// <summary>
        /// Degrees the gun is laid up (+) or down (−) on its trunnion, under the sway: the third-person camera's aim
        /// (TankOrbitCamera) sets it, the way World of Tanks lifts the gun to the reticle. 0 — level.
        /// </summary>
        public float Elevation { get; set; }

        private void Apply() => _gun.localRotation = TankGunSwayUseCase.Pose(_rest, _angle, Elevation);

        // The shot flips the muzzle up; the spring brings it back in a few swings.
        private void OnFire() => _rate += _shotKick;

        public void Dispose(IEntity entity)
        {
            _fireEvent?.Unsubscribe(OnFire);
            _fireEvent = null;
            if (_gun != null)
                _gun.localRotation = _rest;
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (_body == null || deltaTime <= 0f)
                return;

            Vector3 velocity = _body.linearVelocity;
            if (TankGunSwayUseCase.IsResting(_body.IsSleeping(), _angle, _rate))
            {
                _lastVelocity = velocity;
                _lastFixedTime = Time.fixedTime;
                _hullRate = 0f;
                Apply(); // the elevation still moves the gun at rest
                return;
            }

            Transform frame = _gun.parent;
            TankGunSwayUseCase.ReadAcceleration(velocity, ref _lastVelocity, Time.fixedTime, ref _lastFixedTime,
                frame.up, frame.forward, ref _jolt, ref _shove);
            float smooth = SpringUseCase.SmoothFactor(deltaTime, TankGunSwayUseCase.SMOOTHING);
            TankGunSwayUseCase.Follow(ref _lift, ref _push, _jolt, _shove, smooth);
            float hullAcceleration = TankGunSwayUseCase.HullPitchAcceleration(ref _hullRate, _body.angularVelocity,
                frame.right, smooth, deltaTime);

            TankGunSwayUseCase.Step(ref _angle, ref _rate, hullAcceleration, _lift, _push, _stiffness, _damping,
                _inertia, _heave, _surge, _limit, deltaTime);
            Apply();
        }
    }
}
