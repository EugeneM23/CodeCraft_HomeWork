using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.AudioEngine.Adapters.Tests
{
    public sealed class WeaponAudioUseCaseTests
    {
        private GameObject _gun;
        private GameObject _muzzle;

        [SetUp]
        public void SetUp()
        {
            _gun = new GameObject("Gun");
            _gun.transform.position = new Vector3(1f, 0f, 0f);
            _muzzle = new GameObject("Muzzle");
            _muzzle.transform.position = new Vector3(0f, 2f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gun);
            Object.DestroyImmediate(_muzzle);
        }

        [Test]
        public void FindMuzzle_PrefersTheFirePoint()
        {
            var weapon = new Entity("Weapon");
            weapon.AddTransform(_gun.transform);
            weapon.AddFirePoint(_muzzle.transform);
            Assert.AreSame(_muzzle.transform, WeaponAudioUseCase.FindMuzzle(weapon));
        }

        [Test]
        public void FindMuzzle_WithoutAFirePoint_IsTheGunItself()
        {
            var weapon = new Entity("Weapon");
            weapon.AddTransform(_gun.transform);
            Assert.AreSame(_gun.transform, WeaponAudioUseCase.FindMuzzle(weapon));
        }

        [Test]
        public void FindMuzzle_WithNothing_IsNull() =>
            Assert.IsNull(WeaponAudioUseCase.FindMuzzle(new Entity("Weapon")));

        [Test]
        public void ReloadCooldown_TakesALongCooldown()
        {
            var weapon = new Entity("Weapon");
            var cooldown = new CooldownTimer(WeaponAudioUseCase.MIN_RELOAD);
            weapon.AddWeaponCooldown(cooldown);
            Assert.AreSame(cooldown, WeaponAudioUseCase.ReloadCooldown(weapon));
        }

        [Test]
        public void ReloadCooldown_IgnoresARateOfFire()
        {
            var weapon = new Entity("Weapon");
            weapon.AddWeaponCooldown(new CooldownTimer(0.1f));
            Assert.IsNull(WeaponAudioUseCase.ReloadCooldown(weapon));
        }

        [Test]
        public void ReloadCooldown_WithoutOne_IsNull() =>
            Assert.IsNull(WeaponAudioUseCase.ReloadCooldown(new Entity("Weapon")));

        [Test]
        public void IsReloadDone_OnlyAfterAShot_OnceTheCooldownRanOut()
        {
            var expired = new CooldownTimer(1f);
            var running = new CooldownTimer(1f, 1f);
            Assert.IsTrue(WeaponAudioUseCase.IsReloadDone(true, expired));
            Assert.IsFalse(WeaponAudioUseCase.IsReloadDone(false, expired));
            Assert.IsFalse(WeaponAudioUseCase.IsReloadDone(true, running));
            Assert.IsFalse(WeaponAudioUseCase.IsReloadDone(true, null));
        }

        [Test]
        public void SoundPoint_IsTheMuzzle_OrTheHull()
        {
            Assert.AreEqual(_muzzle.transform.position, WeaponAudioUseCase.SoundPoint(_muzzle.transform, _gun.transform));
            Assert.AreEqual(_gun.transform.position, WeaponAudioUseCase.SoundPoint(null, _gun.transform));
        }
    }
}
