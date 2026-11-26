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
        public void StepCoolingFlashes_CoolsThenGoesOff()
        {
            var go = new GameObject("flash", typeof(Light));
            try
            {
                VfxUseCase.FlashRing ring = VfxUseCase.NewFlashRing(1, 0.3f);
                ring.Lights[0] = go.GetComponent<Light>();
                VfxUseCase.TakeFlash(ref ring, 1f, 4f);
                ring.Lights[0].enabled = true;
                UC.StepCoolingFlashes(ring, 0.5f);
                Assert.That(ring.Lights[0].intensity, Is.EqualTo(4f * UC.Cooling(0.5f).a).Within(1e-5f));
                Assert.That(ring.Lights[0].color.r, Is.EqualTo(UC.Cooling(0.5f).r).Within(1e-5f));
                UC.StepCoolingFlashes(ring, 0.6f);
                Assert.That(ring.Lights[0].enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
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
