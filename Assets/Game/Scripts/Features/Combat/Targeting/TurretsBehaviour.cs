using System;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>
    /// The turret skill (GDD §3): up to three small machine-gun boxes on the hull — rear left, rear right, roof rear —
    /// shown by <see cref="CombatModifiers.TurretCount"/>, each aiming like the machine gun
    /// (<see cref="AutoTargetTracker"/>, the player's focus included) and firing the machine gun's bullet prefab
    /// through the pool every <c>turretInterval</c>, at <c>turretDamage × TurretDamageFactor</c>. The mounts and
    /// their weapon entities are made once at attach and only shown or hidden afterwards. They fire while the hull is
    /// intact, somebody drives and the tank is not stunned. On the tank; added by <see cref="TargetingSetup"/>.
    /// The rules are <see cref="TurretsUseCase"/>'s.
    /// </summary>
    public sealed class TurretsBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        private sealed class Turret
        {
            public GameObject Mount;
            public Transform Muzzle;
            public IEntity Weapon;
            public AutoTargetTracker Tracker;
            public float NextShot;
        }

        private readonly IEnemyTargets _targets;
        private readonly WeaponSettings _settings;
        private readonly Turret[] _turrets = new Turret[TurretsUseCase.MAX_TURRETS];

        private IEntity _tank;
        private CombatModifiers _modifiers;
        private Action _onModifiersChanged;
        private Health _health;
        private IReactiveVariable<IEntity> _driver;
        private GameFactory _factory;
        private TankAmmoConfig _ammo;
        private ReactiveInt _damage;
        private int _shown;
        private Rigidbody _body;

        public TurretsBehaviour(IEnemyTargets targets, WeaponSettings settings)
        {
            _targets = targets;
            _settings = settings;
        }

        /// <summary>Where the turrets throw their casings (experiment); null throws none. Set before the tank inits it.</summary>
        public CasingField Casings { get; set; }

        public void Init(IEntity tank)
        {
            _tank = tank;
            if (!tank.TryGetCombatModifiers(out _modifiers) || _modifiers == null)
                return;
            if (!GameContext.TryGetInstance(out GameContext context) || !context.TryGetGameFactory(out _factory) ||
                !context.TryGetAmmoConfig(out _ammo))
                return;

            MonoEntity bullet = TurretsUseCase.FindBulletPrefab(tank);
            if (bullet == null || !tank.TryGetTransform(out Transform root) || root == null)
                return;

            tank.TryGetHealth(out _health);
            tank.TryGetDriver(out _driver);
            _damage = new ReactiveInt(0);

            Collider[] hull = TurretsUseCase.HullColliders(root);
            Bounds bounds = TurretsUseCase.HullBounds(root);
            Transform parent = tank.TryGetHullVisual(out Transform hullVisual) && hullVisual != null ? hullVisual : root;
            tank.TryGetTurretVisual(out Transform turretVisual);
            Material material = TurretsUseCase.HullMaterial(tank, root);
            for (int i = 0; i < TurretsUseCase.MAX_TURRETS; i++)
                _turrets[i] = Build(i, root, parent, turretVisual, bounds, material, bullet, hull);
            tank.TryGetRiggedBody(out _body);

            _onModifiersChanged = Apply;
            _modifiers.Changed += _onModifiersChanged;
            Apply();
        }

        public void Dispose(IEntity tank)
        {
            if (_modifiers != null && _onModifiersChanged != null)
                _modifiers.Changed -= _onModifiersChanged;

            for (int i = 0; i < TurretsUseCase.MAX_TURRETS; i++)
            {
                Turret turret = _turrets[i];
                if (turret?.Mount != null)
                    Object.Destroy(turret.Mount);
                _turrets[i] = null;
            }

            _shown = 0;
        }

        public void Tick(IEntity tank, float deltaTime)
        {
            if (_shown == 0 || !TurretsUseCase.CanFire(_health, _driver, _tank))
                return;

            float now = GameTicks.Time;
            for (int i = 0; i < _shown; i++)
            {
                Turret turret = _turrets[i];
                Vector3 muzzle = turret.Muzzle.position;
                if (!turret.Tracker.TryGetAimPoint(muzzle, deltaTime, out Vector3 aim))
                    continue;

                TurretsUseCase.Aim(turret.Mount.transform, muzzle, aim, _settings.maxPitch);
                if (!TimerUseCase.TryFire(ref turret.NextShot, now, _settings.turretInterval))
                    continue;

                BulletShotUseCase.Fire(turret.Weapon, _factory, turret.Muzzle, _ammo);
                TurretsUseCase.EjectCasing(Casings, turret.Mount.transform, _settings.turretSize, _body);
            }
        }

        /// <summary>Shows as many turrets as the skill gives and sets their damage.</summary>
        private void Apply()
        {
            int count = TurretsUseCase.ShownCount(_modifiers.TurretCount);
            _damage.Value = TurretsUseCase.Damage(_settings.turretDamage, _modifiers.TurretDamageFactor);

            for (int i = 0; i < TurretsUseCase.MAX_TURRETS; i++)
            {
                Turret turret = _turrets[i];
                if (turret == null)
                    continue;
                bool show = i < count;
                if (turret.Mount.activeSelf != show)
                    turret.Mount.SetActive(show);
                if (show && i >= _shown)
                    turret.NextShot = TurretsUseCase.FirstShot(GameTicks.Time, _settings.turretInterval, i);
            }

            _shown = count;
        }

        private Turret Build(int i, Transform root, Transform parent, Transform turretVisual, Bounds hull,
            Material material, MonoEntity bullet, Collider[] hullColliders)
        {
            GameObject mount = TurretsUseCase.SpawnMount(i, root, parent, turretVisual, hull, _settings.turretSize,
                material, out Transform muzzle);
            IEntity weapon = TurretsUseCase.MakeWeapon(_tank, mount.transform, muzzle, bullet, _damage,
                _settings.turretSpread, hullColliders);
            var tracker = new AutoTargetTracker(_settings.turretRange, _settings.retargetInterval);
            tracker.Bind(_targets);
            return new Turret { Mount = mount, Muzzle = muzzle, Weapon = weapon, Tracker = tracker };
        }

        /// <summary>The hull's solid colliders on the tank's body (<see cref="TurretsUseCase.HullColliders"/>).</summary>
        internal static Collider[] HullColliders(Transform root) => TurretsUseCase.HullColliders(root);
    }
}
