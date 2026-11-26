using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// What a fresh shot carries (BulletShotUseCase): the weapon that fired it, its pierce count, no skill bounces yet,
    /// the loadout's blast radius; and the pierce rule (GetPierce, TryPierce). Pooled bullets keep their holders.
    /// </summary>
    public sealed class BulletShotUseCaseTests
    {
        private const string BulletId = "ShotBullet";

        private MonoEntity _prefab;
        private GameObject _poolsParent;
        private GameObject _firePoint;
        private GameFactory _factory;

        [SetUp]
        public void SetUp()
        {
            _prefab = MonoEntity.Create<MonoEntity>(name: "Bullet");
            _poolsParent = new GameObject("Pools");
            _factory = new GameFactory(_poolsParent.transform);
            _factory.RegisterNewPrefab(_prefab, BulletId);
            _firePoint = new GameObject("FirePoint");
            _firePoint.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 90f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_poolsParent);
            Object.DestroyImmediate(_prefab.gameObject);
            Object.DestroyImmediate(_firePoint);
        }

        private IEntity Weapon(int damage = 30, int? pierce = null, float? radius = null)
        {
            IEntity weapon = new Entity();
            weapon.AddBulletPrefab(_prefab);
            weapon.AddDamage(new ReactiveInt(damage));
            if (pierce.HasValue)
                weapon.AddShellPierce(new Variable<int>(pierce.Value));
            if (radius.HasValue)
                weapon.AddShellRadius(new Variable<float>(radius.Value));
            return weapon;
        }

        private static int Bounces(IEntity bullet) =>
            bullet.TryGetShellBounces(out IVariable<int> bounces) ? bounces.Value : -1;

        private static IEntity FiredBy(IEntity bullet) =>
            bullet.TryGetBulletWeapon(out IVariable<IEntity> holder) ? holder.Value : null;

        // ---------- Fire ----------

        /// <summary>A bullet that has flown once: back in the pool with the values the installer gives it.</summary>
        private IEntity Pooled()
        {
            IEntity bullet = _factory.Create(BulletId);
            bullet.AddEntityID(BulletId);
            bullet.AddTransform(MonoEntity.Cast(bullet).transform);
            bullet.AddMoveDirection(new ReactiveVector3(Vector3.forward));
            bullet.AddDamage(new ReactiveInt(1));
            _factory.Destroy(bullet);
            return bullet;
        }

        [Test]
        public void Fire_SpawnsTheBullet_AndPreparesIt()
        {
            IEntity pooled = Pooled();
            IEntity weapon = Weapon(25, pierce: 2);

            IEntity bullet = BulletShotUseCase.Fire(weapon, _factory, _firePoint.transform, TankAmmoConfig.Load());

            Assert.That(bullet, Is.SameAs(pooled));
            Assert.That(bullet.GetDamage().Value, Is.EqualTo(25));
            Assert.That(Vector3.Distance(bullet.GetTransform().position, _firePoint.transform.position), Is.LessThan(1e-4f));
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.EqualTo(2));
            Assert.That(Bounces(bullet), Is.Zero);
            Assert.That(FiredBy(bullet), Is.SameAs(weapon));
        }

        // ---------- Prepare ----------

        [Test]
        public void Prepare_NullBullet_DoesNothing()
        {
            Assert.DoesNotThrow(() => BulletShotUseCase.Prepare(null, Weapon(), 0, TankAmmoConfig.Load()));
        }

        [Test]
        public void Prepare_CopiesTheWeaponsPierce_TheBounces_AndTheWeapon()
        {
            IEntity bullet = new Entity();
            IEntity weapon = Weapon(pierce: 3);

            BulletShotUseCase.Prepare(bullet, weapon, 2, TankAmmoConfig.Load());

            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.EqualTo(3));
            Assert.That(Bounces(bullet), Is.EqualTo(2));
            Assert.That(FiredBy(bullet), Is.SameAs(weapon));
        }

        [Test]
        public void Prepare_NegativePierce_IsZero_AndNoPierceKeyIsZero()
        {
            IEntity bullet = new Entity();
            BulletShotUseCase.Prepare(bullet, Weapon(pierce: -4), 0, TankAmmoConfig.Load());
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.Zero);

            IEntity other = new Entity();
            BulletShotUseCase.Prepare(other, Weapon(), 0, TankAmmoConfig.Load());
            Assert.That(BulletShotUseCase.GetPierce(other), Is.Zero);
        }

        [Test]
        public void Prepare_WithoutAWeapon_LeavesNoPierce_AndNoWeapon()
        {
            IEntity bullet = new Entity();
            BulletShotUseCase.Prepare(bullet, null, 1, TankAmmoConfig.Load());

            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.Zero);
            Assert.That(Bounces(bullet), Is.EqualTo(1));
            Assert.That(bullet.TryGetBulletWeapon(out IVariable<IEntity> holder), Is.True);
            Assert.That(holder.Value, Is.Null);
        }

        [Test]
        public void Prepare_APooledBullet_KeepsItsHolders_AndOverwritesThem()
        {
            IEntity bullet = new Entity();
            IEntity first = Weapon(pierce: 3);
            BulletShotUseCase.Prepare(bullet, first, 2, TankAmmoConfig.Load());
            bullet.TryGetBulletPierce(out IVariable<int> pierce);
            bullet.TryGetShellBounces(out IVariable<int> bounces);
            bullet.TryGetBulletWeapon(out IVariable<IEntity> holder);

            IEntity second = Weapon(pierce: 1);
            BulletShotUseCase.Prepare(bullet, second, 0, TankAmmoConfig.Load());

            Assert.That(bullet.TryGetBulletPierce(out IVariable<int> pierceAfter) && pierceAfter == pierce, Is.True);
            Assert.That(bullet.TryGetShellBounces(out IVariable<int> bouncesAfter) && bouncesAfter == bounces, Is.True);
            Assert.That(bullet.TryGetBulletWeapon(out IVariable<IEntity> holderAfter) && holderAfter == holder, Is.True);
            Assert.That(pierce.Value, Is.EqualTo(1));
            Assert.That(bounces.Value, Is.Zero);
            Assert.That(holder.Value, Is.SameAs(second));
        }

        [Test]
        public void Prepare_AnExplosiveShell_TakesTheLoadoutsRadius_TimesItsType()
        {
            IEntity shell = new Entity();
            shell.AddExplosionRadius(5f);
            IEntity weapon = Weapon(radius: 8f);

            BulletShotUseCase.Prepare(shell, weapon, 0, TankAmmoConfig.Load());

            float factor = TankAmmoConfig.Load().Get(AmmoUseCase.Loaded(weapon, TankAmmoConfig.Load())).radiusFactor;
            Assert.That(shell.GetExplosionRadius(), Is.EqualTo(8f * Mathf.Max(0.05f, factor)).Within(1e-4f));
            Assert.That(AmmoUseCase.IsShell(shell), Is.True, "an explosive shell takes the loaded type");
        }

        [Test]
        public void Prepare_ANonPositiveLoadoutRadius_IsIgnored()
        {
            IEntity shell = new Entity();
            shell.AddExplosionRadius(5f);
            IEntity weapon = Weapon(radius: 0f);

            BulletShotUseCase.Prepare(shell, weapon, 0, TankAmmoConfig.Load());

            float factor = TankAmmoConfig.Load().Get(AmmoUseCase.Loaded(weapon, TankAmmoConfig.Load())).radiusFactor;
            Assert.That(shell.GetExplosionRadius(), Is.EqualTo(AmmoUseCase.DEFAULT_RADIUS * Mathf.Max(0.05f, factor)).Within(1e-4f));
        }

        [Test]
        public void Prepare_APlainBullet_GetsNoBlastRadius()
        {
            IEntity bullet = new Entity();
            BulletShotUseCase.Prepare(bullet, Weapon(radius: 8f), 0, TankAmmoConfig.Load());

            Assert.That(bullet.HasExplosionRadius(), Is.False);
            Assert.That(AmmoUseCase.IsShell(bullet), Is.False);
        }

        // ---------- GetPierce / TryPierce ----------

        private static IEntity WithPierce(int pierce)
        {
            IEntity bullet = new Entity();
            bullet.AddValue(TargetingAPI.BulletPierce, new Variable<int>(pierce));
            return bullet;
        }

        [Test]
        public void GetPierce_IsTheCountLeft_OrZero()
        {
            Assert.That(BulletShotUseCase.GetPierce(WithPierce(4)), Is.EqualTo(4));
            Assert.That(BulletShotUseCase.GetPierce(new Entity()), Is.Zero);
        }

        [Test]
        public void TryPierce_UsesOnePierce_UntilNoneAreLeft()
        {
            IEntity bullet = WithPierce(2);

            Assert.That(BulletShotUseCase.TryPierce(bullet), Is.True);
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.EqualTo(1));
            Assert.That(BulletShotUseCase.TryPierce(bullet), Is.True);
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.Zero);
            Assert.That(BulletShotUseCase.TryPierce(bullet), Is.False);
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.Zero, "never below zero");
        }

        [Test]
        public void TryPierce_NoPierce_OrANegativeCount_Stops()
        {
            Assert.That(BulletShotUseCase.TryPierce(new Entity()), Is.False);

            IEntity negative = WithPierce(-1);
            Assert.That(BulletShotUseCase.TryPierce(negative), Is.False);
            Assert.That(BulletShotUseCase.GetPierce(negative), Is.EqualTo(-1), "left as it was");
        }
    }
}
