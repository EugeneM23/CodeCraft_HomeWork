using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank runs enemies down without slowing. Every physics step, before the simulation, it
    /// looks along its hull a step and a bit ahead: an enemy there, with the tank going faster than
    /// <see cref="TankCrushConfig.minSpeed"/>, dies before the hull touches it — no contact, so
    /// nothing takes the tank's speed (a Regax weighs ten tonnes and would stop it dead). The tank
    /// itself is the killer, so the voxel flesh (VoxelGibs) is thrown away from it; the flesh is
    /// loose and the tank drives through it (PassThroughLoosePiecesBehaviour).
    ///
    /// Blood bursts from under the tracks in three fans, out to either side and back along the
    /// tracks, harder the faster the tank went, and splashes onto the tank's voxel skin the way mud
    /// does, on the side the body burst against — the faces turned to it, thickest right there:
    /// wet voxels that come off the wheels again on dry ground (VoxelTrackRuts).
    ///
    /// Slower, the tank shoves the enemy or stops against it, as before; pressing on against it
    /// with the gas (the contacts) still crushes it, as TankRamBehaviour breaks a wall it pushes.
    /// The player's character is never crushed. The rules and the sums are TankCrushUseCase's.
    /// </summary>
    public sealed class TankCrushBehaviour : IEntityInit, IEntityDispose, IEntityFixedTick
    {
        private static readonly Unity.Profiling.ProfilerMarker StainMarker = new("Crush.StainStep");

        private static readonly Collider[] Hits = new Collider[64];

        /// <summary>The skin's parts and the running sum of their sizes, for picking one by its size (TankCrushUseCase.Splash).</summary>
        private static readonly List<VoxelBody> Parts = new();
        private static readonly List<float> Sizes = new();

        private readonly TankCrushUseCase.PendingStain[] _pending =
            new TankCrushUseCase.PendingStain[TankCrushUseCase.PENDING_STAINS];
        private int _pendingCount;
        private bool _stainsReserved;

        private readonly CollisionContactReceiver _receiver;
        private readonly Rigidbody _body;
        private readonly TankCrushConfig _config;

        private IEntity _crusher;
        private IGameContext _game; // where a crush is announced (GameSignalsUseCase.Crushed)

        /// <summary>The crusher's blow, one for every crush: the same source and factor each time, so none is made per kill.</summary>
        private TakeDamageArgs _crush;
        private Color32[] _blood;
        private VoxelizedModel _skin;
        private IValue<Vector2> _input;
        private IValue<float> _maxSpeed;

        /// <summary>The hull's own box: the biggest solid box collider on the tank's body.</summary>
        private BoxCollider _hull;

        /// <summary>The tank's own colliders: a knocked-down body lets them pass over it (KnockdownBehaviour).</summary>
        private Collider[] _vehicle;

        public TankCrushBehaviour(CollisionContactReceiver receiver, Rigidbody body, TankCrushConfig config)
        {
            _receiver = receiver;
            _body = body;
            _config = config;
            _minSpeed = config.minSpeed;
        }

        private float _minSpeed;
        private float _widthFactor = 1f;

        /// <summary>
        /// Slowest (m/s) the tank closes on an enemy and still crushes it. Starts at
        /// <see cref="TankCrushConfig.minSpeed"/>; the loadout (tracks) sets it.
        /// </summary>
        public float MinSpeed
        {
            get => _minSpeed;
            set => _minSpeed = Mathf.Max(0f, value);
        }

        /// <summary>Multiplier of the width of the box swept ahead for enemies to crush; the loadout (tracks) sets it.</summary>
        public float WidthFactor
        {
            get => _widthFactor;
            set => _widthFactor = Mathf.Max(0.1f, value);
        }

        public void Init(IEntity entity)
        {
            // The killer the crushed body's death reads: where it came from and a blow it cannot survive.
            _crusher = new Entity();
            _crusher.AddTransform(_body.transform);
            _crusher.AddDamage(new ReactiveInt(TankCrushUseCase.CRUSH_DAMAGE));
            _crush = new TakeDamageArgs(_crusher);

            _game = GameContext.TryGetInstance(out GameContext game) ? game : null;
            _blood = _config.blood.ToVoxels();
            _skin = _body.GetComponent<VoxelizedModel>();
            _input = entity.TryGetDriveInput(out IReactiveVariable<Vector2> input) ? input : null;
            _maxSpeed = entity.TryGetMoveSpeed(out IReactiveVariable<float> speed) ? speed : null;
            _hull = PhysicsQueryUseCase.BiggestBox(_body);
            _vehicle = _body.GetComponentsInChildren<Collider>(true);

            _receiver.OnEntered += OnStruck;
            _receiver.OnStayed += OnPressing;
        }

        /// <summary>
        /// Before the physics step: an enemy in the hull's path dies before the hull touches it, so
        /// the tank keeps its speed.
        /// </summary>
        public void FixedTick(IEntity entity, float deltaTime)
        {
            LayStains();
            if (_hull == null || !_hull.enabled)
                return;

            CrushTheDown();

            Transform frame = _hull.transform;
            float forward = Vector3.Dot(_body.linearVelocity, frame.forward);
            float speed = Mathf.Abs(forward);
            if (speed < _minSpeed)
                return;

            TankCrushUseCase.SweepAhead(frame.TransformPoint(_hull.center), Vector3.Scale(_hull.size, frame.lossyScale) * 0.5f,
                frame.forward, frame.up, forward, deltaTime, _widthFactor, out Vector3 centre, out Vector3 half, out Vector3 nose);
            int count = TankCrushUseCase.OverlapEnemies(centre, half, frame.rotation, Hits);
            for (int i = 0; i < count; i++)
            {
                Collider enemy = Hits[i];
                if (enemy != null && TankCrushUseCase.TryGetVictim(TankCrushUseCase.Owner(enemy), out IEntity victim))
                    Crush(victim, enemy.ClosestPoint(nose), speed);
            }
        }

        /// <summary>Reserves the skin's stains once it is built (VoxelizedModel, at Start), then lays this step's queued splashes.</summary>
        private void LayStains()
        {
            if (!_stainsReserved && _skin != null && _skin.Bodies.Count > 0)
            {
                _stainsReserved = true;
                TankCrushUseCase.ReserveStains(_skin.Bodies);
            }

            if (_pendingCount == 0)
                return;
            StainMarker.Begin();
            TankCrushUseCase.StainStep(_pending, ref _pendingCount, _body.transform, _skin.Bodies, _config, _blood, Parts, Sizes);
            StainMarker.End();
        }

        public void Dispose(IEntity entity)
        {
            if (_receiver == null)
                return;
            _receiver.OnEntered -= OnStruck;
            _receiver.OnStayed -= OnPressing;
        }

        /// <summary>Running into the enemy: how fast the tank closes on it at the point of contact.</summary>
        private void OnStruck(Collision collision)
        {
            ContactPoint contact = collision.GetContact(0);
            Vector3 theirs = collision.rigidbody != null ? collision.rigidbody.linearVelocity : Vector3.zero;
            TryCrush(collision, contact,
                TankCrushUseCase.ClosingSpeed(_body.GetPointVelocity(contact.point), theirs, contact.normal));
        }

        /// <summary>
        /// Pressing against it: an enemy too heavy to shove (Regax weighs ten tonnes) stops the hull,
        /// and a stopped hull closes at no speed at all. What counts then is the speed the driver
        /// asks for, while the enemy is ahead — as TankRamBehaviour does for walls.
        /// </summary>
        private void OnPressing(Collision collision)
        {
            if (_input == null || _maxSpeed == null)
                return;

            // The gas first: a contact with the stick at rest (the ground under the tracks) costs nothing more.
            float throttle = _input.Value.y;
            if (!TankCrushUseCase.IsThrottled(throttle))
                return;

            ContactPoint contact = collision.GetContact(0);
            if (TankCrushUseCase.TryGetPressingSpeed(throttle, _maxSpeed.Value, _body.transform.forward, contact.normal,
                    out float speed))
                TryCrush(collision, contact, speed);
        }

        private void TryCrush(Collision collision, ContactPoint contact, float speed)
        {
            GameObject other = collision.rigidbody != null ? collision.rigidbody.gameObject : collision.gameObject;
            if (speed >= _minSpeed && TankCrushUseCase.TryGetVictim(other, out IEntity victim))
                Crush(victim, contact.point, speed);
        }

        /// <summary>Run into: a body that can fall is knocked down first (the user); the hull rolling onto it pops it (CrushTheDown).</summary>
        private void Crush(IEntity victim, Vector3 point, float speed)
        {
            if (!TankCrushUseCase.TryKnockDown(victim, _vehicle))
                TankCrushUseCase.Kill(_game, victim, _crush, point, speed, _body, _skin, _config, _blood, _pending, ref _pendingCount);
        }

        /// <summary>The knocked-down bodies the hull is over now are popped from under the tracks.</summary>
        private void CrushTheDown() =>
            TankCrushUseCase.CrushTheDown(_game, KnockdownBehaviour.Down, _hull, _body, _minSpeed, _crush, _blood);
    }
}
