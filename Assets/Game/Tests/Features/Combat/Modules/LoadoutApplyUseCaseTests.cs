using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class LoadoutApplyUseCaseTests
    {
        private const float EPS = 1e-4f;

        private static TankCombatStats Stats() => new()
        {
            Health = 1000f,
            Speed = 6f,
            BoostSpeed = 10.8f,
            TurretSpeed = 90f,
            CannonDamage = 150.6f,
            CannonRadius = 5f,
            CannonReload = 2f,
            CannonPierce = 3,
            MgDamage = 10.4f,
            MgInterval = 0.16f,
            MgSpread = 4f,
            MgRange = 18f,
            CrushSpeed = 1.2f,
            CrushWidthFactor = 1.3f,
            SpecialDuration = 12f,
            SpecialCooldown = 30f
        };

        // ---- ApplyHealth ----

        [Test]
        public void ApplyHealth_NoHealth_DoesNothing()
        {
            IEntity tank = new Entity();

            Assert.DoesNotThrow(() => LoadoutApplyUseCase.ApplyHealth(tank, 1200));
            Assert.That(tank.HasHealth(), Is.False);
        }

        [Test]
        public void ApplyHealth_Grows_HealsByTheGain()
        {
            var health = new Health(500, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 1200);

            Assert.That(health.GetMax(), Is.EqualTo(1200));
            Assert.That(health.GetCurrent(), Is.EqualTo(700));
        }

        [Test]
        public void ApplyHealth_Grows_FromFull_StaysFull()
        {
            var health = new Health(1000, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 1150);

            Assert.That(health.GetCurrent(), Is.EqualTo(1150));
            Assert.That(health.IsFull(), Is.True);
        }

        [Test]
        public void ApplyHealth_Shrinks_CutsCurrentToTheNewMax()
        {
            var health = new Health(1000, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 800);

            Assert.That(health.GetMax(), Is.EqualTo(800));
            Assert.That(health.GetCurrent(), Is.EqualTo(800));
        }

        [Test]
        public void ApplyHealth_Shrinks_AboveCurrent_LeavesCurrent()
        {
            var health = new Health(300, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 800);

            Assert.That(health.GetMax(), Is.EqualTo(800));
            Assert.That(health.GetCurrent(), Is.EqualTo(300));
        }

        [Test]
        public void ApplyHealth_Same_ChangesNothing()
        {
            var health = new Health(400, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 1000);

            Assert.That(health.GetMax(), Is.EqualTo(1000));
            Assert.That(health.GetCurrent(), Is.EqualTo(400));
        }

        [Test]
        public void ApplyHealth_DeadTank_GrowsTheMax_ButIsNotHealed()
        {
            var health = new Health(0, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, 1200);

            Assert.That(health.GetMax(), Is.EqualTo(1200));
            Assert.That(health.GetCurrent(), Is.Zero);
        }

        [TestCase(0)]
        [TestCase(-50)]
        public void ApplyHealth_ZeroOrNegative_MaxIsAtLeastOne(int max)
        {
            var health = new Health(500, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.ApplyHealth(tank, max);

            Assert.That(health.GetMax(), Is.EqualTo(1));
            Assert.That(health.GetCurrent(), Is.EqualTo(1));
        }

        // ---- Apply ----

        [Test]
        public void Apply_NullTank_DoesNothing()
        {
            Assert.DoesNotThrow(() => LoadoutApplyUseCase.Apply(null, Stats(), new CombatModifiers()));
        }

        [Test]
        public void Apply_BareTank_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => LoadoutApplyUseCase.Apply(new Entity(), Stats(), null));
        }

        [Test]
        public void Apply_Health_TakesTheModifiersFactor_Rounded()
        {
            var health = new Health(1000, 1000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.Apply(tank, Stats(), new CombatModifiers { MaxHealthFactor = 1.15f });

            Assert.That(health.GetMax(), Is.EqualTo(1150));
            Assert.That(health.GetCurrent(), Is.EqualTo(1150));
        }

        [Test]
        public void Apply_NoModifiers_HealthAsTheStats()
        {
            var health = new Health(1000, 2000);
            IEntity tank = new Entity();
            tank.AddHealth(health);

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(health.GetMax(), Is.EqualTo(1000));
        }

        [Test]
        public void Apply_ZeroHealthStat_MaxIsOne()
        {
            var health = new Health(10, 10);
            IEntity tank = new Entity();
            tank.AddHealth(health);
            TankCombatStats stats = Stats();
            stats.Health = 0f;

            LoadoutApplyUseCase.Apply(tank, stats, null);

            Assert.That(health.GetMax(), Is.EqualTo(1));
        }

        [Test]
        public void Apply_SpeedAndBoost()
        {
            IEntity tank = new Entity();
            var speed = new ReactiveFloat(1f);
            var drive = new TankDriveBehaviour(1f, 1f, 1f);
            tank.AddMoveSpeed(speed);
            tank.AddBehaviour(drive);

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(speed.Value, Is.EqualTo(6f).Within(EPS));
            Assert.That(drive.BoostMultiplier, Is.EqualTo(1.8f).Within(EPS));
        }

        [Test]
        public void Apply_ZeroSpeed_LeavesTheBoostAsItWas()
        {
            IEntity tank = new Entity();
            var speed = new ReactiveFloat(5f);
            var drive = new TankDriveBehaviour(1f, 1f, 1f, boostMultiplier: 1.5f);
            tank.AddMoveSpeed(speed);
            tank.AddBehaviour(drive);
            TankCombatStats stats = Stats();
            stats.Speed = 0f;

            LoadoutApplyUseCase.Apply(tank, stats, null);

            Assert.That(speed.Value, Is.Zero);
            Assert.That(drive.BoostMultiplier, Is.EqualTo(1.5f).Within(EPS));
        }

        [Test]
        public void Apply_TurretSpeed_SetOnAVariable()
        {
            IEntity tank = new Entity();
            var turret = new Variable<float>(10f);
            tank.AddTurretRotationSpeed(turret);

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(turret.Value, Is.EqualTo(90f).Within(EPS));
        }

        [Test]
        public void Apply_TurretSpeed_AConstant_IsLeftAlone()
        {
            IEntity tank = new Entity();
            tank.AddTurretRotationSpeed(new Const<float>(10f));

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(tank.GetTurretRotationSpeed().Value, Is.EqualTo(10f).Within(EPS));
        }

        [Test]
        public void Apply_Cannon_DamageCooldownRadiusPierce_AddedWhenMissing()
        {
            IEntity tank = new Entity();
            IEntity cannon = new Entity();
            var damage = new ReactiveInt(1);
            var cooldown = new CooldownTimer(9f);
            cannon.AddDamage(damage);
            cannon.AddWeaponCooldown(cooldown);
            tank.AddWeapon(new ReactiveVariable<IEntity>(cannon));

            LoadoutApplyUseCase.Apply(tank, Stats(), new CombatModifiers { CannonReloadFactor = 0.5f });

            Assert.That(damage.Value, Is.EqualTo(151));
            Assert.That(cooldown.Duration, Is.EqualTo(1f).Within(EPS));
            Assert.That(cannon.GetShellRadius().Value, Is.EqualTo(5f).Within(EPS));
            Assert.That(cannon.GetShellPierce().Value, Is.EqualTo(3));
        }

        [Test]
        public void Apply_Cannon_RadiusAndPierce_SetInPlaceWhenPresent()
        {
            IEntity tank = new Entity();
            IEntity cannon = new Entity();
            var radius = new Variable<float>(1f);
            var pierce = new Variable<int>(0);
            cannon.AddShellRadius(radius);
            cannon.AddShellPierce(pierce);
            tank.AddWeapon(new ReactiveVariable<IEntity>(cannon));

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(cannon.GetShellRadius(), Is.SameAs(radius));
            Assert.That(radius.Value, Is.EqualTo(5f).Within(EPS));
            Assert.That(pierce.Value, Is.EqualTo(3));
        }

        [Test]
        public void Apply_Cannon_ReloadNeverUnderTheFloor()
        {
            IEntity tank = new Entity();
            IEntity cannon = new Entity();
            var cooldown = new CooldownTimer(9f);
            cannon.AddWeaponCooldown(cooldown);
            tank.AddWeapon(new ReactiveVariable<IEntity>(cannon));
            TankCombatStats stats = Stats();
            stats.CannonReload = 0f;

            LoadoutApplyUseCase.Apply(tank, stats, null);

            Assert.That(cooldown.Duration, Is.EqualTo(0.05f).Within(EPS));
        }

        [Test]
        public void Apply_EmptyWeaponSlots_AreSkipped()
        {
            IEntity tank = new Entity();
            tank.AddWeapon(new ReactiveVariable<IEntity>(null));
            tank.AddSecondaryWeapon(new ReactiveVariable<IEntity>(null));

            Assert.DoesNotThrow(() => LoadoutApplyUseCase.Apply(tank, Stats(), null));
        }

        [Test]
        public void Apply_MachineGun_DamageIntervalRange_AndConstSpreadReplacedByAVariable()
        {
            IEntity tank = new Entity();
            IEntity mg = new Entity();
            var damage = new ReactiveInt(1);
            var cooldown = new CooldownTimer(1f);
            mg.AddDamage(damage);
            mg.AddWeaponCooldown(cooldown);
            mg.AddSpread(new Const<float>(9f));
            tank.AddSecondaryWeapon(new ReactiveVariable<IEntity>(mg));

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(damage.Value, Is.EqualTo(10));
            Assert.That(cooldown.Duration, Is.EqualTo(0.16f).Within(EPS));
            Assert.That(mg.GetSpread(), Is.InstanceOf<IVariable<float>>());
            Assert.That(mg.GetSpread().Value, Is.EqualTo(4f).Within(EPS));
            Assert.That(mg.GetWeaponRange().Value, Is.EqualTo(18f).Within(EPS));
        }

        [Test]
        public void Apply_MachineGun_VariableSpreadAndRange_SetInPlace()
        {
            IEntity tank = new Entity();
            IEntity mg = new Entity();
            var spread = new Variable<float>(9f);
            var range = new Variable<float>(1f);
            mg.AddSpread(spread);
            mg.AddWeaponRange(range);
            tank.AddSecondaryWeapon(new ReactiveVariable<IEntity>(mg));

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(mg.GetSpread(), Is.SameAs(spread));
            Assert.That(spread.Value, Is.EqualTo(4f).Within(EPS));
            Assert.That(range.Value, Is.EqualTo(18f).Within(EPS));
        }

        [Test]
        public void Apply_MachineGun_NoSpread_IsAdded()
        {
            IEntity tank = new Entity();
            IEntity mg = new Entity();
            tank.AddSecondaryWeapon(new ReactiveVariable<IEntity>(mg));

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(mg.GetSpread().Value, Is.EqualTo(4f).Within(EPS));
        }

        [Test]
        public void Apply_MachineGun_ZeroDamageAndInterval_ClampedToTheFloors()
        {
            IEntity tank = new Entity();
            IEntity mg = new Entity();
            var damage = new ReactiveInt(5);
            var cooldown = new CooldownTimer(1f);
            mg.AddDamage(damage);
            mg.AddWeaponCooldown(cooldown);
            tank.AddSecondaryWeapon(new ReactiveVariable<IEntity>(mg));
            TankCombatStats stats = Stats();
            stats.MgDamage = 0f;
            stats.MgInterval = 0f;

            LoadoutApplyUseCase.Apply(tank, stats, null);

            Assert.That(damage.Value, Is.EqualTo(1));
            Assert.That(cooldown.Duration, Is.EqualTo(0.01f).Within(EPS));
        }

        [Test]
        public void Apply_Crush_ThresholdAndWidth()
        {
            IEntity tank = new Entity();
            var crush = new TankCrushBehaviour(null, null, new TankCrushConfig { minSpeed = 3f });
            tank.AddBehaviour(crush);

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(crush.MinSpeed, Is.EqualTo(1.2f).Within(EPS));
            Assert.That(crush.WidthFactor, Is.EqualTo(1.3f).Within(EPS));
        }

        [Test]
        public void Apply_SmokeLauncher_DurationAndCooldown()
        {
            IEntity tank = new Entity();
            var smoke = new SmokeLauncherModule(null, new SmokeScreen(), 1f, 1f);
            tank.AddSpecialModule(smoke);

            LoadoutApplyUseCase.Apply(tank, Stats(), null);

            Assert.That(smoke.Duration, Is.EqualTo(12f).Within(EPS));
            Assert.That(smoke.Cooldown, Is.EqualTo(30f).Within(EPS));
        }
    }
}
