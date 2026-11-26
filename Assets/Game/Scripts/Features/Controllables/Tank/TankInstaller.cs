using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The player's tank. It carries the keys the player controllers read off the character in
    /// PlayerContext.Character — RotateDirection (the turret's aim), Weapon, FireCondition,
    /// FireAction, CameraPoint, Health — and its own drive stick, DriveInput, written by
    /// ControllableDriveController. It runs and fires while it has a Driver
    /// (PlayerVehicleController gives it the player).
    ///
    /// Every collider sits on this object. Collider.TryGetEntity only looks at the collider's own
    /// GameObject, so a collider on a child would leave bullets, blasts and enemy swings unable
    /// to find the tank.
    /// </summary>
    public sealed class TankInstaller : MonoEntityInstaller
    {
        // usecase-ok: the registry of live tanks (Live, OnEnable/OnDisable) is wave 2b's singleton debt, not game logic.
        private static readonly List<TankInstaller> s_live = new();

        /// <summary>The tanks enabled in the scene now (a registry instead of a scene search). Iterate by index.</summary>
        public static IReadOnlyList<TankInstaller> Live => s_live;

        [Header("Drive")]
        [SerializeField] private float _moveSpeed = 6f;
        [Tooltip("Degrees per second the hull turns at full stick.")]
        [SerializeField] private float _turnSpeed = 78f;
        [Tooltip("m/s² gained while speeding up in the direction already travelled.")]
        [SerializeField] private float _acceleration = 6f;
        [Tooltip("m/s² shed when letting off or reversing.")]
        [SerializeField] private float _braking = 12f;
        [Tooltip("Degrees per second² the turn rate ramps at.")]
        [SerializeField] private float _turnAcceleration = 360f;
        [Tooltip("How hard the hull squats pulling away and dips braking: 1 is what the push at the tracks gives by itself, 2 twice that.")]
        [SerializeField, Min(0f)] private float _pitchLean = 2f;
        [Tooltip("Shift held: engine power. Top speed, turn rate and how fast each is reached are all multiplied by this; braking is not.")]
        [SerializeField, Min(1f)] private float _boostMultiplier = 1.8f;
        [Tooltip("m/s along the hull below which the tracks never drift. Above the normal top speed: only Shift drifts.")]
        [SerializeField, Min(0f)] private float _driftSpeed = 7.5f;
        [Tooltip("Above the drift speed: m/s² of sideways slide the tracks can take out. A turn asking more (speed × turn rate) slides out by the excess. Lower drifts more.")]
        [SerializeField, Min(0f)] private float _sideGrip = 18f;

        [Tooltip("Emitters at the exhaust pipes' mouths: black smoke, the jet growing with speed.")]
        [SerializeField] private ParticleSystem[] _exhaust;
        [Tooltip("Experiment: the exhaust smoke as voxel cubes; off brings the particle smoke back.")]
        [SerializeField] private VoxelExhaustSettings _voxelExhaust = new();

        [Header("Turret")]
        [SerializeField] private Transform _turretPivot;
        [SerializeField] private Transform _turretVisual;
        [Tooltip("Degrees per second.")]
        [SerializeField] private float _turretSpeed = 90f;
        [Tooltip("Main gun, left mouse button.")]
        [SerializeField] private MonoEntity _cannon;
        [Tooltip("Turret machine gun, right mouse button.")]
        [SerializeField] private MonoEntity _machineGun;
        [Tooltip("The visible barrel group that recoils on a shot, sliding along its local Z.")]
        [SerializeField] private Transform _gunVisual;
        [Tooltip("How far (m) the barrel runs back on a shot.")]
        [SerializeField] private float _gunRecoilDistance = 1.2f; // the user: twice as far into the turret (was 0.6)
        [SerializeField] private float _gunKickTime = 0f;   // the user: the barrel snaps back in one frame
        [Tooltip("Seconds the barrel stays fully back before running out again.")]
        [SerializeField] private float _gunHoldTime = 0.06f; // the user: the gun comes back faster (was 0.12)
        [Tooltip("Seconds the recuperator takes to run the barrel back into battery.")]
        [SerializeField] private float _gunReturnTime = 0.4f; // the user: twice as fast (was 0.8)
        [Tooltip("Most the visible gun nods on its trunnion (degrees) as the hull rocks.")]
        [SerializeField, Min(0f)] private float _gunSwayLimit = 12f;
        [Tooltip("The gun's own swing on the trunnion (Hz).")]
        [SerializeField, Min(0.1f)] private float _gunSwayFrequency = 1.4f;
        [Tooltip("How fast the swing dies: 1 — no overshoot.")]
        [SerializeField, Range(0f, 1.5f)] private float _gunSwayDamping = 0.14f;
        [Tooltip("Share of the hull's change of pitch the gun lags behind (0 — none, 1 — all).")]
        [SerializeField, Range(0f, 1f)] private float _gunSwayInertia = 0.35f;
        [Tooltip("Barrel tip per vertical jolt (rad per m/s² of the trunnion's acceleration).")]
        [SerializeField, Min(0f)] private float _gunSwayHeave = 0.004f;
        [Tooltip("Nod per m/s² along the barrel (rad): up when speeding up, down when braking.")]
        [SerializeField, Min(0f)] private float _gunSwaySurge = 0.015f;
        [Tooltip("Muzzle flip on a shot: the gun's upward swing speed (degrees/s) the kick gives it.")]
        [SerializeField, Min(0f)] private float _gunSwayShotKick = 60f;
        [Tooltip("Pooled burst (HitEffectInstaller) put at the cannon's muzzle on every shot: flash, flame, smoke.")]
        [SerializeField] private MonoEntity _muzzleSmoke;
        [Tooltip("Smoke still trickling out of the barrel after a shot; restarted on every shot.")]
        [SerializeField] private ParticleSystem _muzzleWisp;
        [Tooltip("Experiment: voxel cubes as the cannon's smoke; switches for the old particle smoke.")]
        [SerializeField] private VoxelMuzzleSmokeSettings _voxelMuzzleSmoke = new();

        [Header("Body")]
        [SerializeField] private Rigidbody _rigidbody;
        [Tooltip("The hull's box (not the turret's): swept ahead for ground the nose is about to plough into.")]
        [SerializeField] private BoxCollider _hullCollider;
        [SerializeField] private Transform _hullVisual;
        [SerializeField] private Transform _cameraPoint;
        [Tooltip("Camera offset multiplier while driving: 1.1 sits the camera a tenth further out.")]
        [SerializeField] private float _cameraDistance = 1.1f;
        [SerializeField] private int _health = 1000;

        [Header("Suspension")]
        [Tooltip("Where each road wheel's spring hangs from, on the hull. The ray starts here.")]
        [SerializeField] private Transform[] _wheelMounts;
        [Tooltip("The visible road wheels, in the same order as the mounts.")]
        [SerializeField] private Transform[] _wheelVisuals;
        [SerializeField] private float _wheelRadius = 0.225f;
        [Tooltip("Spring hanging free, mount to wheel centre.")]
        [SerializeField] private float _springMaxLength = 0.41f;
        [Tooltip("The bump stop, mount to wheel centre.")]
        [SerializeField] private float _springMinLength = 0.19f;
        [Tooltip("Share of the travel the hull sinks under its own weight. The stiffness follows from it and the mass.")]
        [SerializeField, Range(0.1f, 0.9f)] private float _staticSag = 0.5f;
        [Tooltip("1 settles without overshoot; lower rocks a little before it settles.")]
        [SerializeField, Range(0f, 1.5f)] private float _dampingRatio = 0.4f;
        [Tooltip("Impulse (N·s) the cannon kicks the hull back with, at the muzzle.")]
        [SerializeField] private float _recoilImpulse = 5200f;   // the user: a third of the old kick, then +30%
        [SerializeField] private TankTrackRig _leftTrack;
        [SerializeField] private TankTrackRig _rightTrack;

        [Header("Plough")]
        [Tooltip("How hard the nose ploughs into ground it hits at speed; the sandbox switches between them (M).")]
        [SerializeField] private TankPloughConfig[] _ploughPresets;
        [SerializeField, Min(0)] private int _ploughPreset = 1;

        [Header("Crushing")]
        [Tooltip("Reports the hull's contacts, lasting ones included. Without it the tank crushes nothing it drives into.")]
        [SerializeField] private CollisionContactReceiver _contacts;
        [Tooltip("Enemies the tank runs into fast enough die under it: blood from under the tracks, splashes on the skin.")]
        [SerializeField] private TankCrushConfig _crush = new();

        [Header("Destruction")]
        [SerializeField] private MonoEntity _explosionVfx;
        [SerializeField] private CameraShakeArgs _destroyShake;

        private TankPloughBehaviour _plough;

        // usecase-ok: public API below (Cannon, TurretCentreLocal, MuzzleSmoke, ExplosionVfx, PloughPreset, Plough,
        // NextPloughPreset) is read by the camera, the pool prewarm and the sandbox; it forwards to UseCases. Wave 2b's debt.

        /// <summary>The main gun. For CombatPoolPrewarm: the muzzle smoke comes as often as it fires.</summary>
        public MonoEntity Cannon => _cannon;

        /// <summary>
        /// The middle of the turret's own meshes (not the gun's), in the hull's frame: the third-person camera orbits it.
        /// The turret pivot's spot when there are no meshes.
        /// </summary>
        public Vector3 TurretCentreLocal() => TankTurretUseCase.CentreLocal(transform, _turretVisual, _turretPivot, _gunVisual);

        /// <summary>
        /// Pooled particle burst put at the muzzle on every shot of the cannon, or null while it is switched off
        /// (Muzzle Smoke (voxel) → Particle Burst; the voxel fire and smoke replace it). For CombatPoolPrewarm.
        /// </summary>
        public MonoEntity MuzzleSmoke => TankMuzzleSmokeUseCase.UsesParticleBurst(_voxelMuzzleSmoke) ? _muzzleSmoke : null;

        /// <summary>Pooled blast the tank goes up in. For CombatPoolPrewarm.</summary>
        public MonoEntity ExplosionVfx => _explosionVfx;

        /// <summary>The plough preset in use, or null without one.</summary>
        public TankPloughConfig PloughPreset => CycleUseCase.At(_ploughPresets, _ploughPreset);

        /// <summary>The nose's ploughing, or null without a hull collider or a preset. For tests.</summary>
        public TankPloughBehaviour Plough => _plough;

        /// <summary>The next plough preset, round and round. For the sandbox.</summary>
        public void NextPloughPreset()
        {
            _ploughPreset = CycleUseCase.Next(_ploughPreset, _ploughPresets != null ? _ploughPresets.Length : 0);
            if (_plough != null)
                _plough.Config = PloughPreset;
        }

        /// <summary>
        /// Puts the tank together from its parts — Drive, Suspension, Gun, Vfx, Audio — each with its own installer in
        /// its folder. Values and behaviours go on in the order they always did: the behaviours tick in it (the
        /// suspension before the drive, the drive before the plough, the track view before the ruts).
        /// </summary>
        public override void Install(IEntity entity)
        {
            GameContext gameContext = GameContext.Instance;
            var drive = new TankDriveInstaller
            {
                MoveSpeed = _moveSpeed, TurnSpeed = _turnSpeed, Acceleration = _acceleration, Braking = _braking,
                TurnAcceleration = _turnAcceleration, PitchLean = _pitchLean, BoostMultiplier = _boostMultiplier,
                DriftSpeed = _driftSpeed, SideGrip = _sideGrip, Body = _rigidbody, Hull = _hullCollider,
                Plough = PloughPreset, Contacts = _contacts, Crush = _crush
            };
            var suspension = new TankSuspensionInstaller
            {
                Mounts = _wheelMounts, Visuals = _wheelVisuals, WheelRadius = _wheelRadius, MaxLength = _springMaxLength,
                MinLength = _springMinLength, StaticSag = _staticSag, DampingRatio = _dampingRatio
            };
            var gun = new TankGunInstaller
            {
                TurretPivot = _turretPivot, TurretVisual = _turretVisual, TurretSpeed = _turretSpeed, Cannon = _cannon,
                MachineGun = _machineGun, RecoilImpulse = _recoilImpulse, GunVisual = _gunVisual,
                GunRecoilDistance = _gunRecoilDistance, GunKickTime = _gunKickTime, GunHoldTime = _gunHoldTime,
                GunReturnTime = _gunReturnTime, GunSwayLimit = _gunSwayLimit, GunSwayFrequency = _gunSwayFrequency,
                GunSwayDamping = _gunSwayDamping, GunSwayInertia = _gunSwayInertia, GunSwayHeave = _gunSwayHeave,
                GunSwaySurge = _gunSwaySurge, GunSwayShotKick = _gunSwayShotKick, MuzzleSmoke = _muzzleSmoke,
                MuzzleWisp = _muzzleWisp, VoxelMuzzleSmoke = _voxelMuzzleSmoke, Hull = _hullCollider, Body = _rigidbody
            };

            // Core
            entity.AddVehicleTag();
            entity.AddDamageableTag();
            entity.AddGameObject(gameObject);
            entity.AddTransform(transform);
            entity.AddRiggedBody(_rigidbody);
            HealthUseCase.AddHealthWithEvents(entity, _health);

            drive.InstallValues(entity);
            suspension.InstallValues(entity);
            gun.InstallValues(entity, transform.forward);

            // Camera and visuals
            entity.AddCameraPoint(_cameraPoint);
            entity.AddCameraDistance(_cameraDistance);
            entity.AddHullVisual(_hullVisual);

            // Behaviours, in tick order. The suspension goes first: the drive reads what it found under the wheels
            // in the same physics step.
            TankEngine engine = drive.InstallEngine(entity);
            suspension.InstallBehaviours(entity);
            _plough = drive.InstallBehaviours(entity);
            gun.InstallBehaviours(entity, gameContext);
            new TankVfxInstaller
            {
                BoostMultiplier = _boostMultiplier, Acceleration = _acceleration, LeftTrack = _leftTrack,
                RightTrack = _rightTrack, Exhaust = _exhaust, VoxelExhaust = _voxelExhaust
            }.Install(entity, engine);
            entity.AddBehaviour(new TankDestroyBehaviour(gameContext, _explosionVfx, _destroyShake));
            TankAudioInstaller.Install(entity);
        }


        private void OnEnable()
        {
            if (!s_live.Contains(this))
                s_live.Add(this);
        }

        private void OnDisable() => s_live.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => s_live.Clear();
    }
}
