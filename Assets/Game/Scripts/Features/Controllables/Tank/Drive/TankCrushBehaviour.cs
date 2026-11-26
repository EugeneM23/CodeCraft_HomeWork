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
        // The kill (damage, death, voxel gibs) and the tank's spray and stain, apart (perf debt of the crush frame).
        private static readonly Unity.Profiling.ProfilerMarker KillMarker = new("Crush.Kill");
        private static readonly Unity.Profiling.ProfilerMarker SprayMarker = new("Crush.SprayAndStain");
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

            _blood = _config.blood.ToVoxels();
            _skin = _body.GetComponent<VoxelizedModel>();
            _input = entity.TryGetDriveInput(out IReactiveVariable<Vector2> input) ? input : null;
            _maxSpeed = entity.TryGetMoveSpeed(out IReactiveVariable<float> speed) ? speed : null;
            _hull = TankCrushUseCase.BiggestBox(_body);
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

            ContactPoint contact = collision.GetContact(0);
            if (TankCrushUseCase.TryGetPressingSpeed(_input.Value.y, _maxSpeed.Value, _body.transform.forward,
                    contact.normal, out float speed))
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
                Kill(victim, point, speed);
        }

        /// <summary>The crush itself: the body dies, the blood bursts from under the tracks and splashes the side it burst on.</summary>
        private void Kill(IEntity victim, Vector3 point, float speed)
        {
            KillMarker.Begin();
            DamageUseCase.TakeDamage(victim, _crush);
            KillMarker.End();
            if (TankCrushUseCase.IsAlive(victim))
                return;
            GameSignals.RaiseCrushed(point, speed);

            SprayMarker.Begin();
            Vector3 under = TankCrushUseCase.GroundUnder(point);
            Spray(under, speed);
            if (_skin != null && _skin.Bodies.Count > 0 && _blood.Length > 0 && _config.splashes > 0)
                TankCrushUseCase.EnqueueStain(_pending, ref _pendingCount, _body.transform.InverseTransformPoint(point),
                    point.y - under.y);
            SprayMarker.End();
        }

        /// <summary>
        /// The knocked-down bodies (KnockdownBehaviour.Down) the hull is over now: popped from under the tracks, at the
        /// tank's speed (the blood fans as in a crush), however slowly it rolls onto them.
        /// </summary>
        private void CrushTheDown()
        {
            List<KnockdownBehaviour> down = KnockdownBehaviour.Down;
            if (down.Count == 0)
                return;

            Transform frame = _hull.transform;
            Vector3 half = Vector3.Scale(_hull.size, frame.lossyScale) * 0.5f;
            float speed = TankCrushUseCase.DownSpeed(_body.linearVelocity, _minSpeed);
            for (int i = down.Count - 1; i >= 0; i--)
            {
                if (i >= down.Count)
                    continue;
                KnockdownBehaviour body = down[i];
                if (!TankCrushUseCase.IsUnderHull(frame, _hull.center, half, body.Position) ||
                    !TankCrushUseCase.IsAlive(body.Entity))
                    continue;
                // Its voxel death reads this at once (GibRules.ReadHit, KillingHit.UnderHull): flesh and blood out low, from under the tracks.
                KillingHit.CrushingUnderHull = true;
                try
                {
                    KillUnderHull(body.Entity, body.Position, speed, frame.TransformPoint(_hull.center), frame.rotation, half);
                }
                finally
                {
                    KillingHit.CrushingUnderHull = false;
                }
            }
        }

        /// <summary>
        /// A knocked-down body popped under the hull: it dies (its voxel flesh stays out of sight, KillingHit.UnderHull), and
        /// its blood and bits burst out from under the belly to every side as hard as an HE shell's hit (VoxelSpray.UnderHull):
        /// from the footprint's edge, flat, so nothing comes up through the hull or lands on it. Only the tracks take blood.
        /// </summary>
        private void KillUnderHull(IEntity victim, Vector3 point, float speed, Vector3 hullCenter, Quaternion hullRotation, Vector3 half)
        {
            KillMarker.Begin();
            DamageUseCase.TakeDamage(victim, _crush);
            KillMarker.End();
            if (TankCrushUseCase.IsAlive(victim))
                return;
            GameSignals.RaiseCrushed(point, speed);

            SprayMarker.Begin();
            Vector3 under = TankCrushUseCase.GroundUnder(point);
            VoxelSpray.UnderHull(point, hullCenter, hullRotation, half, under.y - 0.1f, VoxelSpray.UNDER_HULL_DROPS, VoxelSpray.UNDER_HULL_BITS,
                VoxelSpray.UNDER_HULL_SPEED, _blood, _blood, VoxelSpray.UNDER_HULL_DROP_SIZE, VoxelSpray.UNDER_HULL_BIT_SIZE,
                _body.linearVelocity * TankCrushUseCase.INHERIT);
            TankBloodStains.Squash(point, 0.6f);
            SprayMarker.End();
        }

        /// <summary>Blood bursts from under the tracks in three fans: out to either side and back along the tracks.</summary>
        private void Spray(Vector3 under, float speed)
        {
            TankCrushUseCase.SprayFans(_body.linearVelocity, _body.transform.forward, speed, _config.slowSpray,
                _config.fastSpray, out Vector3 travel, out Vector3 side, out float slow, out float fast);
            Vector3 inherit = _body.linearVelocity * TankCrushUseCase.INHERIT;
            float size = _config.blood.dropSize;
            int drops = _config.dropsPerFan;
            float spread = _config.spread;

            VoxelSpray.Burst(under, side + Vector3.up * TankCrushUseCase.SIDE_LIFT, drops, slow, fast, spread, _blood, size, inherit);
            VoxelSpray.Burst(under, -side + Vector3.up * TankCrushUseCase.SIDE_LIFT, drops, slow, fast, spread, _blood, size, inherit);
            VoxelSpray.Burst(under, -travel + Vector3.up * TankCrushUseCase.BACK_LIFT, drops, slow, fast, spread, _blood, size, inherit);
        }
    }
}
