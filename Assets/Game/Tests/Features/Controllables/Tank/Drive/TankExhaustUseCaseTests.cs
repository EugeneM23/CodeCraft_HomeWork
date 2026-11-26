using NUnit.Framework;
using UnityEngine;
using UC = Game.TankExhaustUseCase;

namespace Game.Tests
{
    public sealed class TankExhaustUseCaseTests
    {
        [Test]
        public void SmoothAccel_MovesTowardTheMeasured()
        {
            float a = UC.SmoothAccel(0f, 10f, UC.ACCEL_TIME);
            Assert.That(a, Is.EqualTo(10f * (1f - Mathf.Exp(-1f))).Within(1e-4f));
        }

        [Test]
        public void FadeSurge_ReachesZeroInSurgeTime()
        {
            Assert.That(UC.FadeSurge(UC.SHIFT_SURGE, UC.SURGE_TIME / 2f), Is.EqualTo(UC.SHIFT_SURGE / 2f).Within(1e-5f));
            Assert.That(UC.FadeSurge(UC.SHIFT_SURGE, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void Crank_GrowsFromTheCoughToThePlume()
        {
            UC.Plume start = UC.Crank(0f, 0f);
            UC.Plume end = UC.Crank(1f, 0f);
            Assert.That(start.Size, Is.EqualTo(UC.CRANK_SIZE_FROM).Within(1e-6f));
            Assert.That(end.Size, Is.EqualTo(UC.CRANK_SIZE_TO).Within(1e-6f));
            Assert.That(end.Alpha, Is.EqualTo(UC.CRANK_ALPHA_TO).Within(1e-6f));
            Assert.That(end.Rate, Is.InRange(UC.CRANK_RATE_TO * 0.7f, UC.CRANK_RATE_TO));
        }

        [Test]
        public void Running_IdleAndFull()
        {
            Assert.That(UC.Running(0f).Rate, Is.EqualTo(UC.IDLE_RATE));
            Assert.That(UC.Running(1f).Rate, Is.EqualTo(UC.FULL_RATE));
            Assert.That(UC.Running(1f).Jet, Is.EqualTo(UC.FULL_SPEED));
        }

        [Test]
        public void Load_IdlingIsZero_FullThrottleFromStandstillIsFull()
        {
            int gear = 0;
            float surge = 0f;
            Assert.That(UC.Load(0f, 10f, 1f, 0f, 0f, 5f, ref gear, ref surge), Is.EqualTo(0f));
            Assert.That(UC.Load(0f, 10f, 1f, 1f, 3f, 5f, ref gear, ref surge), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void Load_ShiftUpWhileGainingSetsTheSurge()
        {
            int gear = 0;
            float surge = 0f;
            UC.Load(4f, 10f, 1f, 1f, 3f, 5f, ref gear, ref surge);
            Assert.That(gear, Is.EqualTo(1));
            Assert.That(surge, Is.EqualTo(UC.SHIFT_SURGE));
        }

        [Test]
        public void Load_SteadyRollIsTheCruiseLoad()
        {
            int gear = 2;
            float surge = 0f;
            float load = UC.Load(5f, 10f, 1f, 1f, 0f, 5f, ref gear, ref surge);
            Assert.That(load, Is.EqualTo(UC.CRUISE_LOAD + UC.CRUISE_LOAD_FAST * 0.5f).Within(1e-5f));
        }

        [Test]
        public void Boosting_NeedsEngineBoostAndInput()
        {
            Assert.That(UC.Boosting(true, true, Vector2.up), Is.True);
            Assert.That(UC.Boosting(false, true, Vector2.up), Is.False);
            Assert.That(UC.Boosting(true, false, Vector2.up), Is.False);
            Assert.That(UC.Boosting(true, true, Vector2.zero), Is.False);
        }

        [Test]
        public void BoostSmoke_RisesTowardTheBoost()
        {
            Assert.That(UC.BoostSmoke(1f, true, 10f), Is.EqualTo(UC.BOOST_SMOKE).Within(1e-3f));
            Assert.That(UC.BoostSmoke(1f, false, 0.1f), Is.EqualTo(1f));
        }

        [Test]
        public void Smooth_RisesFasterThanItFalls()
        {
            float up = UC.Smooth(0f, 1f, 0.1f);
            float down = 1f - UC.Smooth(1f, 0f, 0.1f);
            Assert.That(up, Is.GreaterThan(down));
        }

        [Test]
        public void SmoothRate_ZeroCutsAtOnce()
        {
            Assert.That(UC.SmoothRate(100f, 0f, 0.01f), Is.EqualTo(0f));
            Assert.That(UC.SmoothRate(0f, 100f, 0.01f), Is.GreaterThan(0f));
        }

        [Test]
        public void PerMetre_NoneWithTheEngineOff()
        {
            Assert.That(UC.PerMetre(false, 4f), Is.EqualTo(0f));
            Assert.That(UC.PerMetre(true, 2f), Is.EqualTo(UC.RATE_PER_METRE * 2f));
        }

        [Test]
        public void CubesToEmit_CarriesTheFraction()
        {
            float carry = 0f;
            Assert.That(UC.CubesToEmit(ref carry, 15f, 0.1f, 0f, 0f, 1f), Is.EqualTo(1));
            Assert.That(carry, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(UC.CubesToEmit(ref carry, 15f, 0.1f, 0f, 0f, 1f), Is.EqualTo(2));
            Assert.That(UC.CubesToEmit(ref carry, 0f, 0.1f, 16f, 1f, 0.5f), Is.EqualTo(8));
        }

        [Test]
        public void SmokeColours_LightIsFainter()
        {
            UC.SmokeColours(0.4f, out Color dark, out Color light);
            Assert.That(dark.a, Is.EqualTo(0.4f));
            Assert.That(light.a, Is.EqualTo(0.28f).Within(1e-6f));
            Assert.That(dark.r, Is.EqualTo(UC.SmokeDark.r));
        }

        [Test]
        public void CubeColours_ShareTheClampedAlpha()
        {
            UC.CubeColours(Color.black, Color.white, 0.6f, 2f, out Color dark, out Color light);
            Assert.That(dark.a, Is.EqualTo(1f));
            Assert.That(light.a, Is.EqualTo(1f));
            Assert.That(light.r, Is.EqualTo(1f));
        }
    }
}
