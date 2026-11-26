using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class VfxUseCaseTests
    {
        [Test]
        public void TakeSlot_NextFreeThenARandomOldOne()
        {
            int count = 0;
            Assert.That(VfxUseCase.TakeSlot(ref count, 2), Is.EqualTo(0));
            Assert.That(VfxUseCase.TakeSlot(ref count, 2), Is.EqualTo(1));
            Assert.That(VfxUseCase.TakeSlot(ref count, 2), Is.InRange(0, 1));
            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void FadeQuadratic_FromPeakToNothing()
        {
            Assert.That(VfxUseCase.FadeQuadratic(90f, 0f, 0.18f), Is.EqualTo(90f));
            Assert.That(VfxUseCase.FadeQuadratic(100f, 0.5f, 1f), Is.EqualTo(25f).Within(1e-4f));
            Assert.That(VfxUseCase.FadeQuadratic(100f, 2f, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void Streak_StretchedAlongItsFlightAndCools()
        {
            VfxUseCase.Streak(Vector3.zero, new Vector3(0f, 0f, 10f), 0.04f, 0f, 0.012f, 9f, out Matrix4x4 m, out Vector4 hot);
            Assert.That(m.lossyScale.z, Is.EqualTo(0.04f + 10f * 0.012f).Within(1e-5f));
            Assert.That(hot.x, Is.EqualTo(9f).Within(1e-4f));
            VfxUseCase.Streak(Vector3.zero, Vector3.zero, 0.04f, 1f, 0.012f, 9f, out m, out Vector4 cold);
            Assert.That(m.lossyScale.x, Is.EqualTo(0.02f).Within(1e-5f));
            Assert.That(cold.x, Is.EqualTo(0.9f * 3f).Within(1e-4f));
        }
    }
}
