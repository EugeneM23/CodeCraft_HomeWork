using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The generic light steps: hum, swell, blinks, a fit's level and when fits come, fade, tremor.</summary>
    public sealed class LightFlickerUseCaseTests
    {
        private const float EPS = 1e-4f;

        [Test]
        public void HumLevel_IsFull_WithNoDepth_AndLessByTheNoise()
        {
            Assert.AreEqual(1f, LightFlickerUseCase.HumLevel(0f, 1.3f, 2f, 3f), 1e-6f);
            float expected = 1f - 0.2f * Mathf.PerlinNoise(1.3f, 6f);
            Assert.AreEqual(expected, LightFlickerUseCase.HumLevel(0.2f, 1.3f, 2f, 3f), 1e-6f);
        }

        [Test]
        public void BlinkLevel_OnForTheFirstPartOfThePeriod()
        {
            Assert.AreEqual(1f, LightFlickerUseCase.BlinkLevel(0.3f, 0f, 1.2f, 0.6f));
            Assert.AreEqual(0f, LightFlickerUseCase.BlinkLevel(0.9f, 0f, 1.2f, 0.6f));
            Assert.AreEqual(0f, LightFlickerUseCase.BlinkLevel(0.3f, 0.5f, 1.2f, 0.6f), "0.8 s into the period with the phase");
            Assert.AreEqual(1f, LightFlickerUseCase.BlinkLevel(1.5f, 0f, 1.2f, 0.6f), "0.3 s into the second period");
        }

        [Test]
        public void RollFitLevel_DarkBrownoutOrFlare_ByTheShares()
        {
            Random.InitState(7);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(0f, LightFlickerUseCase.RollFitLevel(1.01f, 1.02f, 0.15f, 0.4f, 1.05f, 1.8f), "always dark");
                float brown = LightFlickerUseCase.RollFitLevel(-1f, 2f, 0.15f, 0.4f, 1.05f, 1.8f);
                Assert.That(brown, Is.InRange(0.15f, 0.4f), "always a brownout");
                float flare = LightFlickerUseCase.RollFitLevel(-1f, -1f, 0.15f, 0.4f, 1.05f, 1.8f);
                Assert.That(flare, Is.InRange(1.05f, 1.8f), "always a flare");
            }
        }


        [Test]
        public void Fade_MovesByTheStep()
        {
            Assert.AreEqual(0.7f, LightFlickerUseCase.Fade(0.5f, true, 0.2f), EPS);
            Assert.AreEqual(0f, LightFlickerUseCase.Fade(0.1f, false, 0.2f), EPS);
            Assert.AreEqual(1f, LightFlickerUseCase.Fade(0.95f, true, 0.2f), EPS);
        }

        [Test]
        public void SwellLevel_HumLevel_NoiseBlink_OnPerlin()
        {
            float n = Mathf.PerlinNoise(3f, 2f * 1.5f);
            Assert.AreEqual(Mathf.Lerp(0.55f, 1f, n), LightFlickerUseCase.SwellLevel(3f, 2f, 1.5f, 0.55f), EPS);
            Assert.AreEqual(1f - 0.2f * n, LightFlickerUseCase.HumLevel(0.2f, 3f, 2f, 1.5f), EPS);
            Assert.AreEqual(n < 0.3f, LightFlickerUseCase.NoiseBlink(3f, 2f, 1.5f, 0.3f));
            Assert.IsTrue(LightFlickerUseCase.NoiseBlink(3f, 2f, 1.5f, 1.01f));
            Assert.IsFalse(LightFlickerUseCase.NoiseBlink(3f, 2f, 1.5f, -0.01f));
        }

        [Test]
        public void TryStartFit_OnlyOnceTheGapAndTheFitAreOver()
        {
            float next = 5f, until = 0f;
            Assert.IsFalse(LightFlickerUseCase.TryStartFit(4f, ref next, ref until, 1f, 2f, 3f, 4f));
            Assert.AreEqual(5f, next);

            Assert.IsTrue(LightFlickerUseCase.TryStartFit(6f, ref next, ref until, 1f, 2f, 3f, 4f));
            Assert.That(until, Is.InRange(7f, 8f));
            Assert.That(next, Is.InRange(until + 3f, until + 4f));

            float stillOn = until - 0.1f;
            float nextWas = next;
            next = 0f;
            Assert.IsFalse(LightFlickerUseCase.TryStartFit(stillOn, ref next, ref until, 1f, 2f, 3f, 4f), "the fit is not over");
            Assert.AreNotEqual(nextWas, next);
        }

        [Test]
        public void Tremor_HalfAUnitEachWay()
        {
            Vector3 tremor = LightFlickerUseCase.Tremor(0.5f, 9f);
            Assert.AreEqual(Mathf.PerlinNoise(4.5f, 1.3f) - 0.5f, tremor.x, EPS);
            Assert.AreEqual(Mathf.PerlinNoise(4.5f, 4.7f) - 0.5f, tremor.y, EPS);
            Assert.AreEqual(Mathf.PerlinNoise(4.5f, 8.1f) - 0.5f, tremor.z, EPS);
        }
    }
}
