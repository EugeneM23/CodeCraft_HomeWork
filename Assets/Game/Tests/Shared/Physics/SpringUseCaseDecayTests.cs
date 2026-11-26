using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SpringUseCaseDecayTests
    {
        [Test]
        public void Decay_IsTheExponentialShareLeft()
        {
            Assert.That(SpringUseCase.Decay(0.5f, 2f), Is.EqualTo(Mathf.Exp(-1f)).Within(1e-6f));
            Assert.That(SpringUseCase.Decay(0f, 9f), Is.EqualTo(1f));
        }

        [Test]
        public void SmoothRate_IsTheShareGoneAtARate()
        {
            Assert.That(SpringUseCase.SmoothRate(0.5f, 2f), Is.EqualTo(1f - Mathf.Exp(-1f)).Within(1e-6f));
            Assert.That(SpringUseCase.SmoothRate(0f, 25f), Is.EqualTo(0f));
            Assert.That(SpringUseCase.SmoothRate(0.1f, 10f), Is.EqualTo(SpringUseCase.SmoothFactor(0.1f, 0.1f)).Within(1e-6f));
        }
    }
}
