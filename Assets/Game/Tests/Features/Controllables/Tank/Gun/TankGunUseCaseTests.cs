using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>When the tank fires its guns (TankGunUseCase.CanFire).</summary>
    public sealed class TankGunUseCaseTests
    {
        private static IEntity Tank(int health, bool driven)
        {
            var tank = new Entity();
            tank.AddHealth(new Health(health, 10));
            tank.AddDriver(new ReactiveVariable<IEntity>(driven ? new Entity() : null));
            return tank;
        }

        private static IEntity Weapon(bool ready)
        {
            var weapon = new Entity();
            weapon.AddFireCondition(new AndExpression(new ExpressionMember<bool>(() => ready)));
            return weapon;
        }

        [Test]
        public void CanFire_DrivenIntactAndTheWeaponReady()
        {
            Assert.IsTrue(TankGunUseCase.CanFire(Tank(10, true), Weapon(true)));
        }

        [Test]
        public void CanFire_NotWithoutADriver_AWreckOrAWeaponNotReady()
        {
            Assert.IsFalse(TankGunUseCase.CanFire(Tank(10, false), Weapon(true)), "nobody drives it");
            Assert.IsFalse(TankGunUseCase.CanFire(Tank(0, true), Weapon(true)), "the hull is gone");
            Assert.IsFalse(TankGunUseCase.CanFire(Tank(10, true), Weapon(false)), "the weapon is not ready");
        }

        [Test]
        public void CanFire_ADisposedTank_FiresNothing()
        {
            var tank = new Entity();

            Assert.IsFalse(TankGunUseCase.CanFire(tank, Weapon(true)));
        }

        [Test]
        public void CanFire_TheWeaponIsNotAskedOnceTheTankCannot()
        {
            bool asked = false;
            var weapon = new Entity();
            weapon.AddFireCondition(new AndExpression(new ExpressionMember<bool>(() => asked = true)));

            TankGunUseCase.CanFire(Tank(10, false), weapon);

            Assert.IsFalse(asked);
        }
    }
}
