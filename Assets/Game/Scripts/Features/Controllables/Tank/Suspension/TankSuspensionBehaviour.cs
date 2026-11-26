using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Raycast suspension: every road wheel is a sphere cast down from its mount on the hull, and
    /// the spring between them pushes the hull up at the mount. Nothing else holds the tank off the
    /// ground, so it rests on the springs, sinks into craters, rocks over floor chips and leans
    /// under the drive's push and the cannon's kick.
    ///
    /// A sphere the size of the wheel, rather than a thin ray, so a crater rim is met by the
    /// wheel's rounded front and rolled over instead of being found only once the wheel is past it.
    ///
    /// Also keeps the tank from turning over: past <see cref="TankSuspensionUseCase.SOFT_TILT"/> a righting torque
    /// grows with the excess, strong enough that no blast or wall tips it much further.
    ///
    /// A parked tank — nobody inside, upright and standing still on its springs for
    /// <see cref="TankSuspensionUseCase.REST_DELAY"/> — is put to sleep, and while it sleeps nothing is cast and nothing
    /// pushes it (<see cref="TankSuspension.Resting"/>). It used to cast ten spheres and apply ten
    /// forces every step for a hull that did not move, and the forces alone kept the body awake for
    /// good. Gravity goes off with the springs that carried the weight, so a step in which a hit,
    /// a blast or a body walking into it wakes the tank drops it no more than it lifts it. Anything
    /// that wakes it, a new driver, or the ground under a wheel changing — looked at again
    /// every <see cref="TankSuspensionUseCase.REST_PROBE_INTERVAL"/> — gives gravity back, and that step runs as before.
    /// The rules and the sums are TankSuspensionUseCase's.
    /// </summary>
    public sealed class TankSuspensionBehaviour : IEntityInit, IEntityFixedTick
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private Rigidbody _body;
        private TankSuspension _suspension;

        // Optional: a tank without a driver slot (tests) never rests.
        private IValue<IEntity> _driver;
        private float _stillFor;
        private float _sinceProbe;
        private bool _gravityBeforeRest;

        // The last collider looked up for mud and its MudSurface (TankSuspensionUseCase.SinkUnder).
        private TankSuspensionUseCase.MudCache _mud;

        public void Init(IEntity entity)
        {
            _body = entity.GetRiggedBody();
            _suspension = entity.GetSuspension();
            _driver = entity.TryGetDriver(out IReactiveVariable<IEntity> driver) ? driver : null;
            TankSuspensionUseCase.Tune(_body, _suspension);
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            if (KeepResting(deltaTime))
                return;

            Vector3 up = _body.rotation * Vector3.up;

            // Before anything is pushed: a force applied in the step the body is put to sleep would
            // either be dropped or wake it again.
            if (TankSuspensionUseCase.StoodStillLongEnough(_driver != null, _driver != null && _driver.Value != null,
                    _body.isKinematic, _body.linearVelocity, _body.angularVelocity, up, deltaTime, ref _stillFor))
            {
                _gravityBeforeRest = TankSuspensionUseCase.Rest(_body, _suspension);
                _sinceProbe = 0f;
                return;
            }

            TankSuspensionUseCase.Spring(_body, _suspension, up, deltaTime, Hits, ref _mud);
            if (TankSuspensionUseCase.TryGetRighting(up, _body.rotation, _body.angularVelocity, out Vector3 torque))
                _body.AddTorque(torque, ForceMode.Acceleration);
        }

        /// <summary>
        /// True while the parked tank sleeps on: the step is skipped. Otherwise ends the rest —
        /// woken by anything at all, a driver in, the ground under a wheel changed — and the step
        /// runs as normal.
        /// </summary>
        private bool KeepResting(float deltaTime)
        {
            if (!_suspension.Resting)
                return false;

            bool driven = _driver != null && _driver.Value != null;
            if (!driven && _body.IsSleeping() && !(TimerUseCase.Repeat(ref _sinceProbe, deltaTime, TankSuspensionUseCase.REST_PROBE_INTERVAL) &&
                    TankSuspensionUseCase.GroundChanged(_suspension, -(_body.rotation * Vector3.up), Hits, ref _mud)))
                return true;

            _stillFor = 0f;
            TankSuspensionUseCase.Wake(_body, _suspension, _gravityBeforeRest);
            return false;
        }
    }
}
