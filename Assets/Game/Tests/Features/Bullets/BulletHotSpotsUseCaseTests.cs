using NUnit.Framework;
using UnityEngine;
using UC = Game.BulletHotSpotsUseCase;

namespace Game.Tests
{
    public sealed class BulletHotSpotsUseCaseTests
    {
        [Test]
        public void Cooling_HotThenOut()
        {
            Assert.That(UC.Cooling(0f).a, Is.EqualTo(1f));
            Assert.That(UC.Cooling(0.5f).a, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(UC.Cooling(1f).a, Is.EqualTo(0f));
            Assert.That(UC.Cooling(1f).r, Is.EqualTo(UC.DullRed.r).Within(1e-6f));
        }

        [Test]
        public void Normal_UpWhenNone()
        {
            Assert.That(UC.Normal(Vector3.zero), Is.EqualTo(Vector3.up));
            Assert.That(UC.Normal(Vector3.right * 3f), Is.EqualTo(Vector3.right));
        }

        [Test]
        public void SpotAndLightPoints_ScaleWithPower()
        {
            Assert.That(UC.SpotPoint(Vector3.zero, Vector3.up, 2f).y, Is.EqualTo(UC.SIZE * 0.3f).Within(1e-6f));
            Assert.That(UC.LightPoint(Vector3.zero, Vector3.up, 2f).y, Is.EqualTo(0.4f).Within(1e-6f));
        }

        [Test]
        public void SpotSize_ShrinksAsItCools()
        {
            Assert.That(UC.SpotSize(1f, 0f), Is.EqualTo(UC.SIZE));
            Assert.That(UC.SpotSize(2f, 1f), Is.EqualTo(UC.SIZE * 2f * 0.65f).Within(1e-6f));
        }

        [Test]
        public void SpotColour_GlowsByBrightness()
        {
            Vector4 hot = UC.SpotColour(new Color(1f, 0.5f, 0f, 1f));
            Assert.That(hot.x, Is.EqualTo(UC.GLOW));
            Assert.That(hot.w, Is.EqualTo(1f));
            Assert.That(UC.SpotColour(new Color(1f, 0.5f, 0f, 0f)).x, Is.EqualTo(0.6f).Within(1e-6f));
        }
    }
}
