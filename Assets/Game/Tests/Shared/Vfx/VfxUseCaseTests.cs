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
        public void Cone_StaysNearTheAxis_OneUnitSphereDraw()
        {
            Random.InitState(42);
            for (int i = 0; i < 50; i++)
                Assert.That(Vector3.Angle(VfxUseCase.Cone(Vector3.forward, 0.28f), Vector3.forward), Is.LessThan(20f));

            Random.InitState(3);
            Vector3 cone = VfxUseCase.Cone(Vector3.forward * 2f, 0.3f);
            Random.InitState(3);
            Vector3 expected = (Vector3.forward + Random.insideUnitSphere * 0.3f).normalized;
            Assert.That(cone, Is.EqualTo(expected));
        }

        [Test]
        public void SurfaceNormal_UpWhenNone()
        {
            Assert.That(VfxUseCase.SurfaceNormal(Vector3.zero), Is.EqualTo(Vector3.up));
            Assert.That(VfxUseCase.SurfaceNormal(Vector3.right * 3f), Is.EqualTo(Vector3.right));
        }

        [Test]
        public void Ricochet_ReflectsOffTheSurface()
        {
            VfxUseCase.Ricochet(Vector3.up * 2f, new Vector3(1f, -1f, 0f), out Vector3 n, out Vector3 bounce);
            Assert.That(n, Is.EqualTo(Vector3.up));
            Assert.That(bounce.y, Is.GreaterThan(0f));
            Assert.That(bounce.x, Is.GreaterThan(0f));
        }

        [Test]
        public void Ricochet_ZeroInputsFallBack()
        {
            VfxUseCase.Ricochet(Vector3.zero, Vector3.zero, out Vector3 n, out Vector3 bounce);
            Assert.That(n, Is.EqualTo(Vector3.up));
            Assert.That(bounce, Is.EqualTo(Vector3.up));
        }

        [Test]
        public void Fall_SlowsFallsAndMoves()
        {
            Vector3 p = Vector3.zero, v = new(10f, 0f, 0f);
            VfxUseCase.Fall(ref p, ref v, 0.5f, VfxUseCase.SPARK_GRAVITY, 0.1f);
            Assert.That(v.x, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(v.y, Is.EqualTo(-VfxUseCase.SPARK_GRAVITY * 0.1f).Within(1e-5f));
            Assert.That(p.x, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(p.y, Is.EqualTo(-VfxUseCase.SPARK_GRAVITY * 0.01f).Within(1e-5f));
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

        [Test]
        public void NewFlashRing_AllOut()
        {
            VfxUseCase.FlashRing ring = VfxUseCase.NewFlashRing(3, 0.2f);
            Assert.That(ring.Lights.Length, Is.EqualTo(3));
            Assert.That(ring.Age[2], Is.EqualTo(0.2f));
            Assert.That(ring.Life[2], Is.EqualTo(0.2f));
            Assert.That(ring.Next, Is.EqualTo(0));
        }

        [Test]
        public void TakeFlash_TakesTheNextAndWrapsRound()
        {
            VfxUseCase.FlashRing ring = VfxUseCase.NewFlashRing(2, 0.2f);
            Assert.That(VfxUseCase.TakeFlash(ref ring, 0.5f, 90f), Is.EqualTo(0));
            Assert.That(ring.Age[0], Is.EqualTo(0f));
            Assert.That(ring.Life[0], Is.EqualTo(0.5f));
            Assert.That(ring.Peak[0], Is.EqualTo(90f));
            Assert.That(VfxUseCase.TakeFlash(ref ring, 0.5f, 90f), Is.EqualTo(1));
            Assert.That(VfxUseCase.TakeFlash(ref ring, 0.5f, 90f), Is.EqualTo(0));
        }

        [Test]
        public void AgeFlash_OnlyWhileBurning()
        {
            VfxUseCase.FlashRing ring = VfxUseCase.NewFlashRing(1, 0.2f);
            Assert.That(VfxUseCase.AgeFlash(ring, 0, 0.1f), Is.False);
            Assert.That(ring.Age[0], Is.EqualTo(0.2f));
            VfxUseCase.TakeFlash(ref ring, 0.2f, 1f);
            Assert.That(VfxUseCase.AgeFlash(ring, 0, 0.1f), Is.True);
            Assert.That(ring.Age[0], Is.EqualTo(0.1f));
        }

        [Test]
        public void StepFadingFlashes_FadeAndGoOff_CountLit()
        {
            var a = new GameObject("a", typeof(Light));
            var b = new GameObject("b", typeof(Light));
            try
            {
                VfxUseCase.FlashRing ring = VfxUseCase.NewFlashRing(2, 1f);
                ring.Lights[0] = a.GetComponent<Light>();
                ring.Lights[1] = b.GetComponent<Light>();
                ring.Lights[1].enabled = false;
                VfxUseCase.TakeFlash(ref ring, 1f, 100f);
                ring.Lights[0].enabled = true;
                Assert.That(VfxUseCase.CountLit(ring), Is.EqualTo(1));

                VfxUseCase.StepFadingFlashes(ring, 0.5f);
                Assert.That(ring.Lights[0].intensity, Is.EqualTo(25f).Within(1e-4f));
                Assert.That(ring.Lights[0].enabled, Is.True);

                VfxUseCase.StepFadingFlashes(ring, 0.6f);
                Assert.That(ring.Lights[0].enabled, Is.False);
                Assert.That(VfxUseCase.CountLit(ring), Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }
    }
}
