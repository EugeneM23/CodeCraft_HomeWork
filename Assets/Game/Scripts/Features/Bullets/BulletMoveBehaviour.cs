using Atomic.Elements;
using Atomic.Entities;
using Unity.Profiling;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Flies a bullet along its MoveDirection at its MoveSpeed every physics step, swept: at
    /// 20 m/s a step is 0.4 m, longer than a brick wall is thick (MoveUseCase.MoveSwept).
    /// The step's segment is also checked against the enemies without colliders (the horde,
    /// <see cref="EnemyTargets.RaycastNonPhysical"/>): a monster on it is hit
    /// (<see cref="BulletEnemyHitUseCase"/>). Entity enemies are met through physics, as before.
    /// </summary>
    /// <remarks>
    /// Replaces a WhenFixedTick lambda that called MoveSelfSwept with the entity: the condition, the
    /// direction, the speed and the transform looked up on every step of every bullet in flight, and
    /// the body's collider fetched with GetComponent on every hit. All of them are looked up once
    /// here, when the pooled bullet is first rented. The move itself is the same.
    /// </remarks>
    public sealed class BulletMoveBehaviour : IEntityInit, IEntityEnable, IEntityFixedTick
    {
        private static readonly ProfilerMarker MoveMarker = new("Bullet.Move");
        private static Camera s_camera;

        private readonly Rigidbody _body;
        private float _smokeTunnel;

        private IEntity _entity;
        private Transform _transform;
        private IValue<Vector3> _direction;
        private IValue<float> _speed;
        private IExpression<bool> _condition;
        private Collider _own;

        private GameFactory _factory;
        private CombatConfig _combat;
        private TankAmmoConfig _ammo;
        private VoxelSparks _sparks;
        private GameContext _context;
        private IEnemyTargets _targetsSeen;
        private EnemyTargets _targets;
        private bool _noContextThisFlight;
        private EnemyRef _pierced = EnemyRef.None;

        // Out of sight, down (BulletFlightUseCase.LeavesView): the flight so far.
        private bool _seen;
        private bool _falling;
        private bool _started;
        private Vector3 _start;

        /// <param name="body">The bullet's body, swept along the step; null moves it without a sweep.</param>
        public BulletMoveBehaviour(Rigidbody body) => _body = body;

        public void Init(IEntity entity)
        {
            _entity = entity;
            _transform = entity.GetTransform();
            _direction = entity.GetMoveDirection();
            _speed = entity.GetMoveSpeed();

            // Bullets install none; kept so one that does is still stopped by it, as before.
            entity.TryGetMoveCondition(out _condition);

            if (_body != null)
                _own = _body.GetComponent<Collider>();

            _smokeTunnel = BulletFlightUseCase.SmokeTunnel(entity.HasExplosionRadius());
        }

        /// <summary>Rented from the pool: a new shot has pierced nothing yet.</summary>
        public void Enable(IEntity entity)
        {
            _seen = false;
            _falling = false;
            _started = false;
            _pierced = EnemyRef.None;
            _noContextThisFlight = false;
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            if (_condition != null && !_condition.Value)
                return;

            using (MoveMarker.Auto())
                Move(entity, deltaTime);
        }

        private void Move(IEntity entity, float deltaTime)
        {
            Fall(deltaTime);
            Vector3 from = _transform.position;
            MoveUseCase.MoveSwept(_transform, _body, _own, _direction.Value * _speed.Value * deltaTime);
            Vector3 to = _transform.position;
            BulletFlightUseCase.Splash(from, to, _smokeTunnel);

            // The sweep stopped the step at a wall: monsters behind it are not hit.
            LookUpTargets();
            if (_targets != null &&
                BulletFlightUseCase.HitEnemies(_context, _entity, _targets, _factory, _combat, _ammo, _sparks, from, to,
                    ref _pierced))
                return;

            BulletFlightUseCase.CutSmoke(entity, from, to, _smokeTunnel);
        }

        // Every step, cheaply: a pooled bullet outlives a GameContext restarted in the same scene, and the level's
        // combat may be reinstalled with new EnemyTargets. A live cached context costs one native null check and one
        // key lookup; a dead or missing one is looked up again, at most once per flight while there is none
        // (TryGetInstance searches the scene when it has no instance).
        private void LookUpTargets()
        {
            if (_context == null)
            {
                _targetsSeen = null;
                _targets = null;
                _factory = null;
                _combat = null;
                _ammo = null;
                _sparks = null;
                if (_noContextThisFlight)
                    return;
                if (!GameContext.TryGetInstance(out _context) || _context == null)
                {
                    _context = null;
                    _noContextThisFlight = true;
                    return;
                }

                _context.TryGetGameFactory(out _factory);
                _context.TryGetCombatConfig(out _combat);
                _context.TryGetAmmoConfig(out _ammo);
                _context.TryGetHitSparks(out _sparks);
            }

            _context.TryGetEnemyTargets(out IEnemyTargets targets);
            if (ReferenceEquals(targets, _targetsSeen))
                return;

            _targetsSeen = targets;
            _targets = _factory != null && _combat != null && _ammo != null ? targets as EnemyTargets : null;
        }

        // A projectile that has been on screen and flies off it, or has flown far enough, drops into the ground.
        private void Fall(float deltaTime)
        {
            if (!_started)
            {
                _started = true;
                _start = _transform.position;
            }

            if (!_falling && BulletFlightUseCase.IsPastStraight(_transform.position, _start))
                _falling = true;
            if (!_falling)
            {
                if (s_camera == null)
                    s_camera = Camera.main; // perf-ok: looked up again only once the cached camera is gone
                if (s_camera == null)
                    return;
                _falling = BulletFlightUseCase.LeavesView(ref _seen, s_camera.WorldToViewportPoint(_transform.position));
                if (!_falling)
                    return;
            }

            BulletFlightUseCase.Fall(_direction, _speed.Value, _transform, deltaTime);
        }
    }
}
