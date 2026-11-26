using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A town lamp's character, fits, traffic light cycle and when it counts as broken.</summary>
    public sealed class TownLampUseCaseTests
    {
        [Test]
        public void PickMood_AtTheOrigin_RollsZero_SteadyLampAndWorkingSignals()
        {
            Assert.AreEqual(TownLampLight.Mood.Steady, TownLampUseCase.PickMood(Vector3.zero, false));
            Assert.AreEqual(TownLampLight.Mood.Signals, TownLampUseCase.PickMood(Vector3.zero, true));
            Assert.AreEqual(TownLampUseCase.PickMood(Vector3.zero, false), TownLampLight.MoodOf(Vector3.zero, false), "the forwarder");
        }

        [Test]
        public void PickMood_LampsNeverSignal_TrafficLightsNeverBurnSteady()
        {
            for (int i = 0; i < 200; i++)
            {
                var at = new Vector3(i * 1.7f, 0f, i * -2.3f);
                TownLampLight.Mood lamp = TownLampUseCase.PickMood(at, false);
                TownLampLight.Mood traffic = TownLampUseCase.PickMood(at, true);
                Assert.IsFalse(lamp is TownLampLight.Mood.Signals or TownLampLight.Mood.BlinkingAmber);
                Assert.AreNotEqual(TownLampLight.Mood.Steady, traffic);
                Assert.AreEqual(lamp, TownLampUseCase.PickMood(at, false), "the same place, the same character");
            }
        }

        [Test]
        public void IsDark_DeadAndSparking()
        {
            Assert.IsTrue(TownLampUseCase.IsDark(TownLampLight.Mood.Dead));
            Assert.IsTrue(TownLampUseCase.IsDark(TownLampLight.Mood.Sparking));
            Assert.IsFalse(TownLampUseCase.IsDark(TownLampLight.Mood.Steady));
            Assert.IsFalse(TownLampUseCase.IsDark(TownLampLight.Mood.Sick));
            Assert.IsFalse(TownLampUseCase.IsDark(TownLampLight.Mood.Signals));
        }

        [Test]
        public void RollFits_ByPlace_InTheirRanges()
        {
            var at = new Vector3(3.2f, 0f, -7.5f);
            TownLampUseCase.Fits a = TownLampUseCase.RollFits(at, 10f);
            TownLampUseCase.Fits b = TownLampUseCase.RollFits(at, 10f);
            Assert.AreEqual(a.Hum, b.Hum, "the same place, the same traits");
            Assert.AreEqual(1f, a.Level);
            Assert.That(a.NextFit, Is.InRange(10.5f, 16f));
            Assert.That(a.Snap, Is.InRange(0.15f, 0.5f));
            Assert.That(a.Flare, Is.InRange(1.1f, 1.8f));
            Assert.That(a.Hum, Is.InRange(1.5f, 6f));
            Assert.That(a.HumDepth, Is.InRange(0.05f, 0.2f));
            Assert.That(a.Die, Is.InRange(0f, 0.5f));
        }

        [Test]
        public void CheckBroken_GoneOrLostASixthOfItself()
        {
            int whole = 0;
            Assert.IsFalse(TownLampUseCase.CheckBroken(true, false, 0, ref whole), "no body yet: not counted");
            Assert.AreEqual(0, whole);
            Assert.IsFalse(TownLampUseCase.CheckBroken(true, true, 100, ref whole));
            Assert.AreEqual(100, whole, "counted whole when first seen");
            Assert.IsFalse(TownLampUseCase.CheckBroken(true, true, 86, ref whole), "86 of 100 is still a lamp");
            Assert.IsTrue(TownLampUseCase.CheckBroken(true, true, 85, ref whole), "85 < 100 * 0.85f (85.0000024 in floats): broken");
            Assert.IsTrue(TownLampUseCase.CheckBroken(true, false, 0, ref whole), "its body gone");
            Assert.IsTrue(TownLampUseCase.CheckBroken(false, true, 100, ref whole), "the lamp gone");
        }

        [Test]
        public void HumLevel_IsTheGenericHum_AtItsPlaceAndRate()
        {
            var fits = new TownLampUseCase.Fits { HumDepth = 0.2f, Hum = 3f };
            float expected = 1f - 0.2f * Mathf.PerlinNoise(2f * 3.1f, 5f * 3f);
            Assert.AreEqual(expected, TownLampUseCase.HumLevel(fits, 2f, 5f), 1e-6f);
        }

        [Test]
        public void TryStartSparks_OnlyWhenDue()
        {
            Random.InitState(3);
            var fits = new TownLampUseCase.Fits { NextFit = 5f };
            Assert.IsFalse(TownLampUseCase.TryStartSparks(4f, ref fits, out int none));
            Assert.AreEqual(0, none);
            Assert.AreEqual(5f, fits.NextFit);

            Assert.IsTrue(TownLampUseCase.TryStartSparks(5f, ref fits, out int count));
            Assert.That(count, Is.InRange(6, 15));
            Assert.That(fits.NextFit, Is.InRange(5.6f, 9f));
        }

        [Test]
        public void StepSick_DarkWhileDead_HumsBetweenFits_SnapsInAFit()
        {
            Random.InitState(11);
            var dead = new TownLampUseCase.Fits { DeadUntil = 10f, Level = 1f };
            Assert.IsFalse(TownLampUseCase.StepSick(5f, 0f, ref dead, out _));
            Assert.AreEqual(0f, dead.Level);

            var calm = new TownLampUseCase.Fits { NextFit = 100f, Level = 0f, HumDepth = 0.1f, Hum = 2f };
            Assert.IsFalse(TownLampUseCase.StepSick(5f, 1f, ref calm, out _));
            Assert.AreEqual(1f - 0.1f * Mathf.PerlinNoise(3.1f, 10f), calm.Level, 1e-6f);

            var fit = new TownLampUseCase.Fits { Snap = 2f, Flare = 1.8f, Die = 0f };
            bool sparks = TownLampUseCase.StepSick(5f, 0f, ref fit, out int count);
            Assert.That(fit.FitUntil, Is.InRange(5.3f, 7.2f), "a fit started");
            Assert.That(fit.NextFit, Is.InRange(fit.FitUntil + 1.5f, fit.FitUntil + 12f));
            Assert.AreEqual(0f, fit.DeadUntil, "no dying with Die 0");
            Assert.IsTrue(fit.Level == 0f || (fit.Level >= 0.15f && fit.Level <= 0.4f) || (fit.Level >= 1.05f && fit.Level <= 1.8f));
            if (fit.Level > 1f)
                Assert.IsTrue(sparks, "a flare always sparks");
            if (sparks)
                Assert.That(count, Is.InRange(5, 11));
        }

        [Test]
        public void PickSignal_Red6_Green6_Amber2()
        {
            TownLampUseCase.PickSignal(0f, out int head, out Color colour);
            Assert.AreEqual(0, head);
            Assert.AreEqual(TownLampUseCase.Red, colour);
            TownLampUseCase.PickSignal(7f, out head, out colour);
            Assert.AreEqual(2, head);
            Assert.AreEqual(TownLampUseCase.Green, colour);
            TownLampUseCase.PickSignal(13f, out head, out colour);
            Assert.AreEqual(1, head);
            Assert.AreEqual(TownLampUseCase.Amber, colour);
            TownLampUseCase.PickSignal(15f, out head, out _);
            Assert.AreEqual(0, head, "round again");
        }

        [Test]
        public void BlinkAmber_On06Off06_ShiftedByItsHum()
        {
            var still = new TownLampUseCase.Fits { Hum = 0f };
            Assert.AreEqual(1f, TownLampUseCase.BlinkAmber(still, 0.3f));
            Assert.AreEqual(0f, TownLampUseCase.BlinkAmber(still, 0.9f));
            var shifted = new TownLampUseCase.Fits { Hum = 0.5f };
            Assert.AreEqual(0f, TownLampUseCase.BlinkAmber(shifted, 0.3f));
        }

        [Test]
        public void HeadPosition_JustInFrontOfTheGlass()
        {
            var lamp = new GameObject("Lamp");
            try
            {
                lamp.transform.position = new Vector3(1f, 2f, 3f);
                Vector3 at = TownLampUseCase.HeadPosition(lamp.transform, new Vector3(0f, 1f, 0f));
                Assert.AreEqual(1f, at.x, 1e-5f);
                Assert.AreEqual(3f, at.y, 1e-5f);
                Assert.AreEqual(2.65f, at.z, 1e-5f);
            }
            finally
            {
                Object.DestroyImmediate(lamp);
            }
        }

        [Test]
        public void EmitSparks_NothingWithoutALampOrGlass()
        {
            Assert.IsFalse(TownLampUseCase.EmitSparks(null, new[] { Vector3.zero }, 5, null));
            var lamp = new GameObject("Lamp");
            try
            {
                Assert.IsFalse(TownLampUseCase.EmitSparks(lamp.transform, new Vector3[0], 5, null));
            }
            finally
            {
                Object.DestroyImmediate(lamp);
            }
        }
    }
}
