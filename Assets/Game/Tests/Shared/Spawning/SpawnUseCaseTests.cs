using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SpawnUseCaseTests
    {
        private const string BulletId = "Bullet_01";

        private MonoEntity _prefab;
        private GameObject _poolsParent;
        private GameObject _firePointObject;
        private GameFactory _factory;
        private IEntity _pooledBullet;

        /// <summary>
        /// A factory whose bullet pool holds one bullet that has already flown: it carries the
        /// values the bullet installer gives it, and two bounces from its last flight.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            _prefab = MonoEntity.Create<MonoEntity>(name: "Bullet");
            _poolsParent = new GameObject("Pools");
            _factory = new GameFactory(_poolsParent.transform);
            _factory.RegisterNewPrefab(_prefab, BulletId);

            _pooledBullet = _factory.Create(BulletId);
            _pooledBullet.AddEntityID(BulletId);
            _pooledBullet.AddTransform(MonoEntity.Cast(_pooledBullet).transform);
            _pooledBullet.AddMoveDirection(new ReactiveVariable<Vector3>());
            _pooledBullet.AddRicochetCount(2);
            _pooledBullet.AddDamage(new ReactiveInt(1));
            _factory.Destroy(_pooledBullet);

            _firePointObject = new GameObject("FirePoint");
            _firePointObject.transform.SetPositionAndRotation(new Vector3(1f, 2f, 3f), Quaternion.Euler(0f, 90f, 0f));
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_poolsParent);
            Object.DestroyImmediate(_prefab.gameObject);
            Object.DestroyImmediate(_firePointObject);

            foreach (Object extra in _extra)
                if (extra != null)
                    Object.DestroyImmediate(extra);
            _extra.Clear();
        }

        private readonly System.Collections.Generic.List<Object> _extra = new();

        private T Extra<T>(T item) where T : Object
        {
            _extra.Add(item);
            return item;
        }

        private IEntity Weapon(int damage, float spread = 0f)
        {
            IEntity weapon = new Entity();
            weapon.AddBulletPrefab(_prefab);
            weapon.AddDamage(new ReactiveInt(damage));
            if (spread > 0f)
                weapon.AddSpread(new Const<float>(spread));
            return weapon;
        }

        [Test]
        public void SpawnBullet_ReusesThePooledBullet_AtTheFirePoint_FlyingItsWay()
        {
            Transform firePoint = _firePointObject.transform;

            IEntity bullet = SpawnUseCase.SpawnBullet(Weapon(5), _factory, firePoint);

            Assert.That(bullet, Is.SameAs(_pooledBullet));
            Assert.That(Vector3.Distance(bullet.GetTransform().position, firePoint.position), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(bullet.GetMoveDirection().Value, firePoint.forward), Is.LessThan(1e-4f));
        }

        [Test]
        public void SpawnBullet_CarriesTheWeaponsDamage_AndForgetsItsOldBounces()
        {
            IEntity weapon = Weapon(5);

            IEntity bullet = SpawnUseCase.SpawnBullet(weapon, _factory, _firePointObject.transform);

            Assert.That(bullet.GetDamage().Value, Is.EqualTo(5));
            Assert.That(bullet.GetRicochetCount(), Is.Zero);
        }

        [Test]
        public void SpawnBullet_Spread_TurnsTheShotWithinTheCone_AndLessUpAndDown()
        {
            Transform firePoint = _firePointObject.transform;

            IEntity bullet = SpawnUseCase.SpawnBullet(Weapon(5, spread: 10f), _factory, firePoint);

            Vector3 direction = bullet.GetMoveDirection().Value;
            // Sideways up to the spread, up and down up to 0.6 of it (SpawnUseCase.VERTICAL_SPREAD).
            Assert.That(Vector3.Angle(direction, firePoint.forward), Is.LessThanOrEqualTo(11.7f));
            float pitch = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            Assert.That(Mathf.Abs(pitch), Is.LessThanOrEqualTo(6.01f), "up and down: at most 0.6 of the spread");
        }

        [Test]
        public void UnSpawnEntity_SendsItBackToItsPool()
        {
            IEntity bullet = SpawnUseCase.SpawnBullet(Weapon(5), _factory, _firePointObject.transform);

            SpawnUseCase.UnSpawnEntity(_factory, bullet);

            Assert.That(_factory.Pools[BulletId].Count, Is.EqualTo(1));
            Assert.That(MonoEntity.Cast(bullet).gameObject.activeSelf, Is.False);
        }

        // ---- SpawnCharacter ----

        /// <summary>
        /// A character prefab whose pool holds one instance that carries its Transform value (the character
        /// installer's job), so SpawnCharacter's Create rents it back.
        /// </summary>
        private MonoEntity PooledCharacter(out IEntity pooled)
        {
            MonoEntity prefab = MonoEntity.Create<MonoEntity>(name: "Character");
            Extra(prefab.gameObject);

            pooled = _factory.Create(prefab);
            pooled.AddEntityID("Character");
            pooled.AddTransform(MonoEntity.Cast(pooled).transform);
            _factory.Destroy(pooled);
            return prefab;
        }

        [Test]
        public void SpawnCharacter_PlacesItAtTheSpawnPoint_AndAddsItToTheWorld()
        {
            MonoEntity prefab = PooledCharacter(out IEntity pooled);
            var world = new EntityWorld();
            Transform spawnPoint = _firePointObject.transform;

            SpawnUseCase.SpawnCharacter(prefab, spawnPoint, world, _factory);

            Assert.That(world.Count, Is.EqualTo(1));
            Assert.That(world.Contains(pooled), Is.True);
            Assert.That(Vector3.Distance(pooled.GetTransform().position, spawnPoint.position), Is.LessThan(1e-4f));
            Assert.That(MonoEntity.Cast(pooled).gameObject.activeSelf, Is.True);
        }

        [Test]
        public void SpawnCharacter_TakesOnlyThePosition_NotTheRotation()
        {
            MonoEntity prefab = PooledCharacter(out IEntity pooled);
            pooled.GetTransform().rotation = Quaternion.identity;

            SpawnUseCase.SpawnCharacter(prefab, _firePointObject.transform, new EntityWorld(), _factory);

            Assert.That(Quaternion.Angle(pooled.GetTransform().rotation, Quaternion.identity), Is.LessThan(1e-3f));
        }

        [Test]
        public void SpawnCharacter_IntoAWorldThatAlreadyHasEntities_AddsOneMore()
        {
            MonoEntity prefab = PooledCharacter(out IEntity pooled);
            var world = new EntityWorld();
            world.Add(new Entity());

            SpawnUseCase.SpawnCharacter(prefab, _firePointObject.transform, world, _factory);

            Assert.That(world.Count, Is.EqualTo(2));
            Assert.That(world.Contains(pooled), Is.True);
        }

        // ---- SpawnShell ----

        private Transform ShellPoint()
        {
            GameObject point = Extra(new GameObject("ShellPoint"));
            point.transform.SetPositionAndRotation(new Vector3(-4f, 1.5f, 2f), Quaternion.Euler(10f, 45f, 0f));
            return point.transform;
        }

        /// <summary>
        /// A weapon whose casing prefab's pool holds one casing with a rigidbody, carrying the values the
        /// casing installer gives it; <paramref name="spin"/> above zero adds a ShellSpin.
        /// </summary>
        private IEntity ShellWeapon(float spin, out IEntity pooled)
        {
            MonoEntity prefab = MonoEntity.Create<MonoEntity>(name: "Casing");
            Extra(prefab.gameObject);
            Rigidbody prefabBody = prefab.gameObject.AddComponent<Rigidbody>();
            prefabBody.useGravity = false;

            pooled = _factory.Create(prefab);
            MonoEntity casing = MonoEntity.Cast(pooled);
            pooled.AddEntityID("Casing");
            pooled.AddTransform(casing.transform);
            pooled.AddRiggedBody(casing.GetComponent<Rigidbody>());
            if (spin > 0f)
                pooled.AddShellSpin(spin);
            _factory.Destroy(pooled);

            IEntity weapon = new Entity();
            weapon.AddShellPrefab(prefab);
            return weapon;
        }

        [Test]
        public void SpawnShell_PlacesTheCasingAndItsBodyAtTheShellPoint()
        {
            IEntity weapon = ShellWeapon(0f, out IEntity pooled);
            Transform point = ShellPoint();

            SpawnUseCase.SpawnShell(_factory, weapon, point, 0f);

            Transform casing = pooled.GetTransform();
            Rigidbody body = pooled.GetRiggedBody();
            Assert.That(Vector3.Distance(casing.position, point.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(casing.rotation, point.rotation), Is.LessThan(1e-2f));
            Assert.That(Vector3.Distance(body.position, point.position), Is.LessThan(1e-4f));
            Assert.That(Quaternion.Angle(body.rotation, point.rotation), Is.LessThan(1e-2f));
        }

        [Test]
        public void SpawnShell_NoImpulse_LeavesNoOldVelocity()
        {
            IEntity weapon = ShellWeapon(0f, out IEntity pooled);
            Transform point = ShellPoint();

            SpawnUseCase.SpawnShell(_factory, weapon, point, 0f);
            pooled.GetRiggedBody().linearVelocity = new Vector3(3f, -7f, 1f);
            _factory.Destroy(pooled);

            SpawnUseCase.SpawnShell(_factory, weapon, point, 0f);

            Assert.That(pooled.GetRiggedBody().linearVelocity.magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void SpawnShell_WithoutSpin_LeavesStill()
        {
            IEntity weapon = ShellWeapon(0f, out IEntity pooled);

            SpawnUseCase.SpawnShell(_factory, weapon, ShellPoint(), 2f);

            Assert.That(pooled.GetRiggedBody().angularVelocity.magnitude, Is.LessThan(1e-4f));
        }

        [Test]
        public void SpawnShell_WithSpin_TumblesAtTheSpin_NeverAboutItsLength()
        {
            // Under the default max angular velocity (7 rad/s).
            IEntity weapon = ShellWeapon(5f, out IEntity pooled);
            Transform point = ShellPoint();

            SpawnUseCase.SpawnShell(_factory, weapon, point, 0f);

            Vector3 spin = pooled.GetRiggedBody().angularVelocity;
            Assert.That(spin.magnitude, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(Mathf.Abs(Vector3.Dot(spin.normalized, point.forward)), Is.LessThan(1e-3f));
            Assert.That(Vector3.Dot(spin.normalized, point.up), Is.GreaterThan(0.8f), "mostly about the point's up");
        }

        [Test]
        public void SpawnShell_ZeroOrNegativeSpin_LeavesStill()
        {
            IEntity weapon = ShellWeapon(0f, out IEntity pooled);
            pooled.AddShellSpin(-3f);

            SpawnUseCase.SpawnShell(_factory, weapon, ShellPoint(), 0f);

            Assert.That(pooled.GetRiggedBody().angularVelocity.magnitude, Is.LessThan(1e-4f));
        }
    }
}
