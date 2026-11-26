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

        private float _time;
        // When this tank next looks for a ready terrain body to warm up on, while none was.
        private float _nextWarmUpTry;
        private float _nextBite;
        private float _nextResponse;
        private Vector3 _lastVelocity;
        private bool _hasLast;
        // After a bounce: the most the hull may climb at (m/s), until when, and whether it has been off the
        // ground since (once it lands again the jump is over, and the cap with it).
        private float _climb;
        private float _climbUntil;
        private bool _climbAirborne;
        private TankSuspension _suspension;
        // Voxels the last chunk dug out: a hit that dug nothing bounces nothing.
        private int _lastDug;

        /// <summary>The preset in use.</summary>
        public TankPloughConfig Config { get; set; }

        /// <summary>Hits the hull bounced off. For tests.</summary>
        public int Impacts { get; private set; }

        /// <summary>Debris cubes the chunks threw (VoxelDebris.ThrowEarth). For tests.</summary>
        public int ThrownCubes { get; private set; }

        /// <summary>Chunks thrown (ThrowEarth calls). For tests.</summary>
        public int Throws { get; private set; }

        public TankPloughBehaviour(BoxCollider hull, TankPloughConfig config, IEarthThrow earth)
        {
            _hull = hull;
            Config = config;
            _earth = earth;
        }

        public void Init(IEntity entity)
        {
            _body = entity.GetRiggedBody();
            _driver = entity.TryGetDriver(out IReactiveVariable<IEntity> driver) ? driver : null;
            _suspension = entity.TryGetSuspension(out TankSuspension suspension) ? suspension : null;
        }

        /// <summary>A dead or disabled tank comes back with no climb cap left over.</summary>
        public void Disable(IEntity entity) => _climbUntil = 0f;

        public void FixedTick(IEntity entity, float deltaTime)
        {
            _time += deltaTime;
            if (!s_warmedUp && _time >= _nextWarmUpTry)
            {
                _nextWarmUpTry = _time + WARM_UP_RETRY;
                s_warmedUp = TankPloughUseCase.WarmUp(_earth, Config != null ? Config.BiteRadiusMax : 1f);
            }
            TankPloughConfig config = Config;
            if (config == null || _hull == null || _body.isKinematic)
            {
                _hasLast = false;
                _climbUntil = 0f;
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
            if (_time < _climbUntil)
                CapClimb();

            _lastVelocity = _body.linearVelocity;
            _hasLast = true;
        }

        private void Hit(RaycastHit hit, Vector3 velocity, TankPloughConfig config)
        {
            Transform hull = _hull.transform;
            Vector3 local = hull.InverseTransformPoint(hit.point) - _hull.center;
            if (!TankPloughUseCase.TryGetBounce(local, hit.normal, hull.forward, velocity, config, out Vector3 ramp, out float strength))
                return;
            VoxelBody ground = TankPloughUseCase.FindGround(hit.point);
            if (ground == null)
                return;

            if (_time >= _nextBite)
            {
                _nextBite = _time + config.BiteInterval;
                _lastDug = TankPloughUseCase.RipChunk(_earth, ground, _hull, hit.point, hit.normal, velocity, ramp, strength, config,
                    out int cubes, out bool thrown);
                ThrownCubes += cubes;
                if (thrown)
                    Throws++;
            }

            // Nothing ripped out (bedrock, a sliver of ground): nothing to push off, no bounce, no sound.
            if (_lastDug <= 0 || _time < _nextResponse)
                return;
            _nextResponse = _time + config.ImpactCooldown;
            Impacts++;
            float climb = TankPloughUseCase.Bounce(_body, _hull, velocity, ramp, strength, config);
            TankPloughUseCase.HoldClimb(_time, climb, config.ClimbTime, ref _climb, ref _climbUntil, ref _climbAirborne);

            // A hit at IMPACT_MIN_CLOSING or below bounces the hull but makes no impact: no sound, no shake.
            float impact = TankPloughUseCase.Impact(velocity, config);
            if (impact <= 0f)
                return;
            if (_driver != null && _driver.Value != null && config.ShakeStrength > 0f)
                CameraShakeUseCase.ShakePlayerCamera(new CameraShakeArgs(config.ShakeDuration, config.ShakeStrength * impact)); // perf-ok: once per impact (at most one per ImpactCooldown), not per step
            TankPloughEvents.RaisePloughed(hit.point, impact);
        }

        /// <summary>
        /// The hull climbs no faster than the bounce sent it, until it has been off the ground and landed again
        /// (or ClimbTime is up).
        /// </summary>
        private void CapClimb()
        {
            if (TankPloughUseCase.HasLanded(_suspension != null, _suspension != null ? _suspension.GroundedCount : 0, ref _climbAirborne))
            {
                _climbUntil = 0f;
                return;
            }

            if (TankPloughUseCase.TryCapClimb(_body.linearVelocity, _climb, out Vector3 capped))
                _body.linearVelocity = capped;
        }

        /// <summary>The terrain body whose bounds hold <paramref name="point"/>, or null (TankPloughUseCase.FindGround).</summary>
        public static VoxelBody FindGround(Vector3 point) => TankPloughUseCase.FindGround(point);
    }
}
