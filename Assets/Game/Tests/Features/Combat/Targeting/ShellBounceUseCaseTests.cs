using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The ricochet skill (ShellBounceUseCase.TryBounce): after a blast a new shell leaves 0.5 m up towards the nearest
    /// enemy outside the blast, while the tank's skill allows more bounces than the shell has made. The level's targets
    /// come from a GameContext made here (FakeEnemyTargetSource); the new shell is the one parked in the factory's pool.
    /// </summary>
    public sealed class ShellBounceUseCaseTests
    {
        private const string BulletId = "BounceShell";
        private static readonly Vector3 Blast = new(-2500f, 0f, 2500f);

        private MonoEntity _prefab;
        private GameObject _poolsParent;
        private GameFactory _factory;
        private GameContext _context;
        private FakeEnemyTargetSource _enemies;
        private IEntity _parked;
        private const float RANGE = 15f;

        [SetUp]
        public void SetUp()
        {
            _prefab = MonoEntity.Create<MonoEntity>(name: "Shell");
            _poolsParent = new GameObject("Pools");
            _factory = new GameFactory(_poolsParent.transform);
            _factory.RegisterNewPrefab(_prefab, BulletId);

            // One shell that has flown and bounced once: parked with the values its installer gives it.
            _parked = _factory.Create(BulletId);
            _parked.AddEntityID(BulletId);
            _parked.AddTransform(MonoEntity.Cast(_parked).transform);
            _parked.AddMoveDirection(new ReactiveVector3(Vector3.forward));
            _parked.AddDamage(new ReactiveInt(1));
            _parked.AddRicochetCount(1);
            _factory.Destroy(_parked);

            _enemies = new FakeEnemyTargetSource();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject made in _made)
                Object.DestroyImmediate(made);
            _made.Clear();
            if (_context != null)
                Object.DestroyImmediate(_context.gameObject);
            Object.DestroyImmediate(_poolsParent);
            Object.DestroyImmediate(_prefab.gameObject);
        }

        /// <summary>The level's targets: the fake source behind a real EnemyTargets, on a GameContext.</summary>
        private void Level()
        {
            _context = MonoEntity.Create<GameContext>(new MonoEntity.CreateArgs { name = "BounceGameContext" });
            var targets = new EnemyTargets();
            targets.Register(_enemies);
            _context.AddEnemyTargets(targets);
        }

        private IEntity Weapon(IEntity owner)
        {
            IEntity weapon = new Entity();
            weapon.AddBulletPrefab(_prefab);
            weapon.AddDamage(new ReactiveInt(80));
            if (owner != null)
                weapon.AddWeaponOwner(owner);
            return weapon;
        }

        private static IEntity Tank(int bounces)
        {
            IEntity tank = new Entity();
            tank.AddCombatModifiers(new CombatModifiers { RicochetBounces = bounces });
            return tank;
        }

        private static IEntity Shell(IEntity weapon, int done = 0, int damage = 120)
        {
            IEntity shell = new Entity();
            shell.AddDamage(new ReactiveInt(damage));
            shell.AddExplosionRadius(4f);
            if (weapon != null)
                shell.AddBulletWeapon(new Variable<IEntity>(weapon));
            if (done > 0)
                shell.AddValue(TargetingAPI.ShellBounces, new Variable<int>(done));
            return shell;
        }

        private int Parked => _factory.Pools[BulletId].Count;

        private static int Bounces(IEntity shell) =>
            shell.TryGetShellBounces(out IVariable<int> bounces) ? bounces.Value : -1;

        // ---------- ShouldBounce ----------

        [TestCase(1, 0, true)]
        [TestCase(3, 2, true)]
        [TestCase(1, 1, false)]
        [TestCase(0, 0, false)]
        [TestCase(2, 5, false)]
        public void ShouldBounce_WhileTheSkillAllowsMore(int allowed, int done, bool expected)
        {
            Assert.That(ShellBounceUseCase.ShouldBounce(allowed, done), Is.EqualTo(expected));
        }

        // ---------- A bounce ----------

        [Test]
        public void Bounce_SendsANewShellUpFromTheBlast_AtTheNearestEnemyOutsideIt()
        {
            Level();
            _enemies.Add(Blast + new Vector3(2f, 0f, 0f)); // inside the 4 m blast
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));
            _enemies.Add(Blast + new Vector3(-12f, 0.5f, 0f));
            IEntity weapon = Weapon(Tank(2));
            IEntity shell = Shell(weapon);

            ShellBounceUseCase.TryBounce(shell, Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.Zero, "the parked shell flies again");
            Vector3 start = Blast + Vector3.up * 0.5f;
            Assert.That(Vector3.Distance(_parked.GetTransform().position, start), Is.LessThan(1e-4f));
            Assert.That(Vector3.Angle(_parked.GetMoveDirection().Value, Vector3.forward), Is.LessThan(0.01f));
            Assert.That(Vector3.Angle(_parked.GetTransform().forward, Vector3.forward), Is.LessThan(0.01f));
            Assert.That(_parked.GetDamage().Value, Is.EqualTo(120), "the shell's damage");
            Assert.That(_parked.GetRicochetCount(), Is.Zero, "its old ricochets forgotten");
            Assert.That(Bounces(_parked), Is.EqualTo(1));
            Assert.That(_parked.TryGetBulletWeapon(out IVariable<IEntity> holder) && holder.Value == weapon, Is.True);
        }

        [Test]
        public void Bounce_CountsOnFromTheShellsBounces()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(3)), done: 2), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.Zero);
            Assert.That(Bounces(_parked), Is.EqualTo(3));
        }

        // ---------- No bounce ----------

        [Test]
        public void NoBounce_WhenTheSkillIsSpent()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2)), done: 2), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());
            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(0))), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void NoBounce_WithoutAnEnemyOutsideTheBlastInRange()
        {
            Level();
            _enemies.Add(Blast + new Vector3(2f, 0f, 0f));
            _enemies.Add(Blast + new Vector3(0f, 0f, 30f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void Bounce_ReachesAsFarAsTheGivenRange()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 20f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());
            Assert.That(Parked, Is.EqualTo(1), "20 m: past the 15 m range");

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, 25f, _factory, TankAmmoConfig.Load());
            Assert.That(Parked, Is.Zero, "within a 25 m range");
        }

        [Test]
        public void RandomBounce_WithoutAnEnemyInRange_WhenAllowed()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0f, 30f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load(), randomWhenAlone: true);

            Assert.That(Parked, Is.Zero, "off to a random side");
            Assert.That(_parked.GetMoveDirection().Value.y, Is.GreaterThan(0f), "a little up");
            Assert.That(Bounces(_parked), Is.EqualTo(1));
        }

        [Test]
        public void NoBounce_WithoutTheLevelsTargets()
        {
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void NoBounce_WithoutAShooterWithTheSkill()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            ShellBounceUseCase.TryBounce(Shell(null), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());
            ShellBounceUseCase.TryBounce(Shell(Weapon(null)), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());
            ShellBounceUseCase.TryBounce(Shell(Weapon(new Entity())), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            IEntity nullWeapon = new Entity();
            nullWeapon.AddBulletWeapon(new Variable<IEntity>(null));
            ShellBounceUseCase.TryBounce(nullWeapon, Blast, 4f, RANGE, _factory, TankAmmoConfig.Load());

            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void NoBounce_WithoutAPrefab()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));
            IEntity weapon = new Entity();
            weapon.AddWeaponOwner(Tank(2));

            Assert.DoesNotThrow(() => ShellBounceUseCase.TryBounce(Shell(weapon), Blast, 4f, RANGE, _factory, TankAmmoConfig.Load()));
            Assert.That(Parked, Is.EqualTo(1));
        }

        [Test]
        public void NullShellOrFactory_DoesNothing()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            Assert.DoesNotThrow(() => ShellBounceUseCase.TryBounce(null, Blast, 4f, RANGE, _factory, TankAmmoConfig.Load()));
            Assert.DoesNotThrow(() => ShellBounceUseCase.TryBounce(Shell(Weapon(Tank(2))), Blast, 4f, RANGE, null, TankAmmoConfig.Load()));
            Assert.That(Parked, Is.EqualTo(1));
        }

        // ---------- Which way ----------

        [Test]
        public void BounceWay_RoundTheHorizon_LiftedAndNormalized()
        {
            Vector3 way = ShellBounceUseCase.BounceWay(new Vector2(0f, 3f), 0.2f);

            Assert.That(way.magnitude, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(way.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(way.y, Is.GreaterThan(0f));
            Assert.That(way.z, Is.GreaterThan(0.9f));
        }

        [Test]
        public void BounceWay_NoFlatWay_GoesAlongX()
        {
            Assert.That(ShellBounceUseCase.BounceWay(Vector2.zero, 0f), Is.EqualTo(Vector3.right));
        }

        [Test]
        public void PickWay_AtTheEnemyFound()
        {
            Assert.That(ShellBounceUseCase.PickWay(true, new Vector3(0f, 0f, 4f), false, Vector3.right, out Vector3 way), Is.True);
            Assert.That(way, Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void PickWay_NoneFound_RandomWhenAllowed_ElseNoBounce()
        {
            Assert.That(ShellBounceUseCase.PickWay(false, Vector3.zero, true, new Vector3(2f, 0f, 0f), out Vector3 way), Is.True);
            Assert.That(way, Is.EqualTo(Vector3.right));
            Assert.That(ShellBounceUseCase.PickWay(false, Vector3.zero, false, Vector3.right, out _), Is.False);
        }

        [Test]
        public void PickWay_EnemyRightAtTheStart_NoBounce()
        {
            Assert.That(ShellBounceUseCase.PickWay(true, Vector3.zero, true, Vector3.right, out _), Is.False);
        }

        // ---------- A machine-gun bullet ----------

        [Test]
        public void Redirect_Off_OrSpent_DoesNothing()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0.5f, 9f));

            Assert.That(ShellBounceUseCase.TryRedirect(Bullet(Weapon(Tank(2))), Blast, RANGE, false, true), Is.False, "the switch off");
            Assert.That(ShellBounceUseCase.TryRedirect(Bullet(Weapon(Tank(0))), Blast, RANGE, true, true), Is.False, "no skill");
        }

        [Test]
        public void Redirect_TurnsTheBulletAtTheNextEnemy_AndCountsTheBounce()
        {
            Level();
            _enemies.Add(Blast + new Vector3(0f, 0f, 9f));
            IEntity bullet = Bullet(Weapon(Tank(2)));

            Assert.That(ShellBounceUseCase.TryRedirect(bullet, Blast, RANGE, true, false), Is.True);
            Assert.That(Vector3.Angle(bullet.GetMoveDirection().Value, Vector3.forward), Is.LessThan(0.01f));
            Assert.That(Bounces(bullet), Is.EqualTo(1));
        }

        private IEntity Bullet(IEntity weapon)
        {
            IEntity bullet = Shell(weapon);
            bullet.AddTransform(new GameObject("Bullet").transform);
            _made.Add(bullet.GetTransform().gameObject);
            bullet.AddMoveDirection(new ReactiveVector3(Vector3.back));
            return bullet;
        }

        private readonly System.Collections.Generic.List<GameObject> _made = new();
    }
}
