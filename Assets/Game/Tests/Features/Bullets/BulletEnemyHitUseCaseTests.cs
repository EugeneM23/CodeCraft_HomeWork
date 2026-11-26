using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// A bullet or shell meeting a horde monster on its path (BulletEnemyHitUseCase): a piercing shell deals its damage
    /// and flies on, an explosive one tears the monster and bursts (back to the pool), a plain bullet deals its damage
    /// and flies on. The blood spray needs the voxel world (Play Mode): in Edit Mode it throws nothing.
    /// </summary>
    public sealed class BulletEnemyHitUseCaseTests
    {
        private const string BulletId = "EnemyHitBullet";
        private static readonly Vector3 Point = new(-2900f, 900f, -2900f);
        private static readonly EnemyRef Target = new(0, 3, 1);

        private MonoEntity _prefab;
        private GameObject _poolsParent;
        private GameFactory _factory;
        private RecordingTargets _targets;
        private CombatConfig _combat;

        [SetUp]
        public void SetUp()
        {
            _combat = CombatConfig.Load();
            _combat.Weapons.shellAreaDamage = false;
            _prefab = MonoEntity.Create<MonoEntity>(name: "Bullet");
            _poolsParent = new GameObject("Pools");
            _factory = new GameFactory(_poolsParent.transform);
            _factory.RegisterNewPrefab(_prefab, BulletId);
            _targets = new RecordingTargets();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_combat);
            Object.DestroyImmediate(_poolsParent);
            Object.DestroyImmediate(_prefab.gameObject);
            foreach (string name in new[] { "<VoxelSparks>", "<BulletHotSpots>" })
            {
                GameObject go = GameObject.Find(name);
                if (go != null)
                    Object.DestroyImmediate(go);
            }
        }

        /// <summary>A bullet rented from the factory's pool, flying +x.</summary>
        private IEntity Bullet(int damage = 40, int? pierce = null, bool explosive = false, ShellKind? kind = null)
        {
            IEntity bullet = _factory.Create(BulletId);
            bullet.AddEntityID(BulletId);
            bullet.AddTransform(MonoEntity.Cast(bullet).transform);
            bullet.AddMoveDirection(new ReactiveVector3(Vector3.right));
            if (damage > 0)
                bullet.AddDamage(new ReactiveInt(damage));
            if (pierce.HasValue)
                bullet.AddValue(TargetingAPI.BulletPierce, new Variable<int>(pierce.Value));
            if (explosive)
                bullet.AddExplosionRadius(3f);
            if (kind.HasValue)
                bullet.AddShellAmmoKind(new Variable<ShellKind>(kind.Value));
            return bullet;
        }

        private int Parked => _factory.Pools[BulletId].Count;

        // ---------- Piercing ----------

        [Test]
        public void PiercingShell_DealsItsDamage_AndFliesOn()
        {
            IEntity shell = Bullet(pierce: 2, explosive: true);

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.False);

            Assert.That(_targets.Damaged, Is.EqualTo(new[] { 40f }));
            Assert.That(_targets.LastTarget.Index, Is.EqualTo(3));
            Assert.That(_targets.LastPoint, Is.EqualTo(Point));
            Assert.That(_targets.Torn, Is.Zero, "no burst while it pierces");
            Assert.That(BulletShotUseCase.GetPierce(shell), Is.EqualTo(1), "one pierce used");
            Assert.That(Parked, Is.Zero, "still flying");
        }

        [Test]
        public void PiercingShell_WithoutDamage_DealsZero()
        {
            IEntity shell = Bullet(damage: 0, pierce: 1);

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.False);
            Assert.That(_targets.Damaged, Is.EqualTo(new[] { 0f }));
        }

        // ---------- Plain bullet ----------

        [Test]
        public void PlainBullet_DealsItsDamage_AndGoesCleanThrough()
        {
            IEntity bullet = Bullet(damage: 7);

            Assert.That(BulletEnemyHitUseCase.Hit(null, bullet, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.False);

            Assert.That(_targets.Damaged, Is.EqualTo(new[] { 7f }));
            Assert.That(_targets.Torn, Is.Zero);
            Assert.That(Parked, Is.Zero);
        }

        [Test]
        public void PlainBullet_WithNoPierceLeft_StillGoesThrough()
        {
            IEntity bullet = Bullet(damage: 7, pierce: 0);

            Assert.That(BulletEnemyHitUseCase.Hit(null, bullet, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.False);
            Assert.That(_targets.Damaged, Is.EqualTo(new[] { 7f }));
            Assert.That(BulletShotUseCase.GetPierce(bullet), Is.Zero);
        }

        // ---------- Explosive ----------

        [Test]
        public void ExplosiveShell_WithoutAreaDamage_TearsAndDamagesTheMonster_AndIsSpent()
        {
            IEntity shell = Bullet(damage: 150, pierce: 0, explosive: true);

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.True);

            Assert.That(_targets.Torn, Is.EqualTo(1));
            Assert.That(_targets.TearDirection, Is.EqualTo(Vector3.right));
            Assert.That(_targets.TearPower, Is.EqualTo(1f));
            Assert.That(_targets.Damaged, Is.EqualTo(new[] { 150f }), "the direct hit's damage");
            Assert.That(Parked, Is.EqualTo(1), "back in the pool");
        }

        [Test]
        public void ExplosiveShell_WithAreaDamage_LeavesTheDamageToTheBlast()
        {
            _combat.Weapons.shellAreaDamage = true;
            IEntity shell = Bullet(damage: 150, explosive: true);

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.True);

            Assert.That(_targets.Torn, Is.EqualTo(1));
            Assert.That(_targets.Damaged, Is.Empty);
            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void HighExplosiveShell_AlwaysLeavesTheDamageToTheBlast()
        {
            IEntity shell = Bullet(damage: 150, explosive: true, kind: ShellKind.HighExplosive);

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.True);

            Assert.That(_targets.Torn, Is.EqualTo(1));
            Assert.That(_targets.Damaged, Is.Empty, "an HE shell's blast always hits the area");
        }

        [Test]
        public void ExplosiveShell_WithNoDirection_TearsWithoutAThrow()
        {
            IEntity shell = Bullet(damage: 150, explosive: true);
            shell.DelMoveDirection();

            Assert.That(BulletEnemyHitUseCase.Hit(null, shell, _targets, Target, Point, _factory, _combat, TankAmmoConfig.Load(), null), Is.True);
            Assert.That(_targets.TearDirection, Is.EqualTo(Vector3.zero));
        }

        // ---------- SprayThrough ----------

        [Test]
        public void SprayThrough_WithoutTheVoxelWorld_ThrowsNothingAndDoesNotFail()
        {
            Assert.DoesNotThrow(() => BulletEnemyHitUseCase.SprayThrough(Point, Vector3.right));
            Assert.DoesNotThrow(() => BulletEnemyHitUseCase.SprayThrough(Point, Vector3.up), "straight up: no flat part");
            Assert.DoesNotThrow(() => BulletEnemyHitUseCase.SprayThrough(Point, Vector3.zero));
        }

        /// <summary>An IEnemyTargets that records what the hit asked of it.</summary>
        private sealed class RecordingTargets : IEnemyTargets
        {
            public readonly List<float> Damaged = new();
            public EnemyRef LastTarget = EnemyRef.None;
            public Vector3 LastPoint;
            public int Torn;
            public Vector3 TearDirection = new(float.NaN, 0f, 0f);
            public float TearPower;

            public int Register(IEnemyTargetSource source) => 0;

            public void Unregister(int source)
            {
            }

            public int AliveCount => 1;

            public bool TryFindNearest(Vector3 from, float range, out EnemyRef target, out Vector3 position)
            {
                target = EnemyRef.None;
                position = default;
                return false;
            }

            public bool TryFindDensest(Vector3 from, float range, float clusterRadius, out Vector3 point)
            {
                point = from;
                return false;
            }

            public bool IsAlive(in EnemyRef target) => true;

            public Vector3 GetPosition(in EnemyRef target) => Vector3.zero;

            public bool Raycast(Vector3 from, Vector3 to, float radius, out EnemyRef target, out Vector3 point)
            {
                target = EnemyRef.None;
                point = to;
                return false;
            }

            public void Damage(in EnemyRef target, float damage, Vector3 hitPoint)
            {
                Damaged.Add(damage);
                LastTarget = target;
                LastPoint = hitPoint;
            }

            public void Tear(in EnemyRef target, Vector3 direction, float power = 1f)
            {
                Torn++;
                TearDirection = direction;
                TearPower = power;
            }

            public void DamageArea(Vector3 center, float radius, float damage, float minFactor)
            {
            }
        }
    }
}
