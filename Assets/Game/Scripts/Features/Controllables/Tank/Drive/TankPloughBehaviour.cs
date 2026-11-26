using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank's nose rips a chunk out of ground it hits at speed and the hull bounces off it, nose up,
    /// instead of stopping dead against it. The hull never goes into the ground: it collides with the
    /// terrain all the time and the springs are left alone.
    ///
    /// Every physics step it sweeps the hull's box a moment ahead along its flight. Ground the nose is
    /// about to hit hard enough (TankPloughMath.IsNoseHit) is dug out before it gets there — three digs
    /// across the nose, ahead and down into the slope, the notch the nose meets — and the earth dug out
    /// flies up and ahead as one big clump and crumbs (IEarthThrow, VoxelDebris.ThrowEarth). At the same
    /// moment the hull pushes off: it keeps part of its speed (SpeedLoss), its velocity is turned up the
    /// ramp of MaxRamp it rips out, the hop lifts the bow and the nose spins up (PitchKick).
    /// For ClimbTime after it the hull climbs no faster than that: the jump is the preset's, not the
    /// slope's. Out of a crater it jumps over the far rim nose-up rather than crawling out.
    ///
    /// A hit the sweep missed (the collider was rebuilt late, a thin ledge) shows as a step that
    /// lost much of the speed: it is answered after the fact, from the speed before it.
    ///
    /// The first plough of a session makes one empty dig above the ground at level load (WarmUp), so the
    /// first chunk does not pay for the carve job's first run mid-drive, and one throw of no earth, which
    /// JIT-compiles ThrowEarth and shows nothing. The rules and the sums are TankPloughUseCase's.
    /// </summary>
    public sealed class TankPloughBehaviour : IEntityInit, IEntityFixedTick, IEntityDisable
    {
        // Seconds of game time between looks for a ready terrain body to warm up on, while there is none.
        private const float WARM_UP_RETRY = 0.5f;

        private static readonly RaycastHit[] s_hits = new RaycastHit[8];
        // The first plough of the session has made its warm-up dig (WarmUp).
        private static bool s_warmedUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_warmedUp = false;

        private readonly BoxCollider _hull;
        private readonly IEarthThrow _earth;
        private Rigidbody _body;
        private IValue<IEntity> _driver;
        private IGameContext _game; // where a hard impact is announced (TankPloughEventsUseCase.Ploughed)
        private TankSuspension _suspension;

        // The plough's clock, bite and bounce timers, climb cap and tallies (TankPloughUseCase.Hit).
        private TankPloughUseCase.PloughState _state;
        // When this tank next looks for a ready terrain body to warm up on, while none was.
        private float _nextWarmUpTry;
        private Vector3 _lastVelocity;
        private bool _hasLast;

        /// <summary>The preset in use.</summary>
        public TankPloughConfig Config { get; set; }

        /// <summary>Hits the hull bounced off. For tests.</summary>
        public int Impacts => _state.Impacts;

        /// <summary>Debris cubes the chunks threw (VoxelDebris.ThrowEarth). For tests.</summary>
        public int ThrownCubes => _state.ThrownCubes;

        /// <summary>Chunks thrown (ThrowEarth calls). For tests.</summary>
        public int Throws => _state.Throws;

        public TankPloughBehaviour(BoxCollider hull, TankPloughConfig config, IEarthThrow earth)
        {
            _hull = hull;
            Config = config;
            _earth = earth;
        }

        public void Init(IEntity entity)
        {
            _game = GameContext.TryGetInstance(out GameContext game) ? game : null;
            _body = entity.GetRiggedBody();
            _driver = entity.TryGetDriver(out IReactiveVariable<IEntity> driver) ? driver : null;
            _suspension = entity.TryGetSuspension(out TankSuspension suspension) ? suspension : null;
        }

        /// <summary>A dead or disabled tank comes back with no climb cap left over.</summary>
        public void Disable(IEntity entity) => _state.ClimbUntil = 0f;

        public void FixedTick(IEntity entity, float deltaTime)
        {
            _state.Time += deltaTime;
            if (!s_warmedUp && TimerUseCase.TryFire(ref _nextWarmUpTry, _state.Time, WARM_UP_RETRY))
                s_warmedUp = TankPloughUseCase.WarmUp(_earth, Config != null ? Config.BiteRadiusMax : 1f);
            TankPloughConfig config = Config;
            if (config == null || _hull == null || _body.isKinematic)
            {
                _hasLast = false;
                _state.ClimbUntil = 0f;
                return;
            }

            Vector3 velocity = _body.linearVelocity;
            float speed = velocity.magnitude;
            if (TankPloughUseCase.IsMissedHit(_hasLast, _lastVelocity, speed, config.MinSpeed) &&
                TankPloughUseCase.Sweep(_hull, _lastVelocity, TankPloughUseCase.MISSED_REACH, s_hits, out RaycastHit missed))
                Hit(missed, _lastVelocity, config);
            else if (speed >= config.MinSpeed &&
                     TankPloughUseCase.Sweep(_hull, velocity, speed * config.LookAhead + TankPloughUseCase.SKIN, s_hits, out RaycastHit ahead))
                Hit(ahead, velocity, config);
            if (_state.Time < _state.ClimbUntil)
                TankPloughUseCase.CapClimb(ref _state, _body, _suspension);

            _lastVelocity = _body.linearVelocity;
            _hasLast = true;
        }

        private void Hit(RaycastHit hit, Vector3 velocity, TankPloughConfig config) =>
            TankPloughUseCase.Hit(_game, ref _state, _earth, _body, _hull, hit, velocity, config, _driver != null && _driver.Value != null);

        /// <summary>The terrain body whose bounds hold <paramref name="point"/>, or null (TankPloughUseCase.FindGround).</summary>
        public static VoxelBody FindGround(Vector3 point) => TankPloughUseCase.FindGround(point);
    }
}
