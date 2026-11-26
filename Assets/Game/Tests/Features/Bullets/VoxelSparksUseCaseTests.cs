using NUnit.Framework;
using UnityEngine;
using UC = Game.VoxelSparksUseCase;

namespace Game.Tests
{
    public sealed class VoxelSparksUseCaseTests
    {
        [Test]
        public void Ricochet_ReflectsOffTheSurface()
        {
            UC.Ricochet(Vector3.up * 2f, new Vector3(1f, -1f, 0f), out Vector3 n, out Vector3 bounce);
            Assert.That(n, Is.EqualTo(Vector3.up));
            Assert.That(bounce.y, Is.GreaterThan(0f));
            Assert.That(bounce.x, Is.GreaterThan(0f));
        }

        [Test]
        public void Ricochet_ZeroInputsFallBack()
        {
            UC.Ricochet(Vector3.zero, Vector3.zero, out Vector3 n, out Vector3 bounce);
            Assert.That(n, Is.EqualTo(Vector3.up));
            Assert.That(bounce, Is.EqualTo(Vector3.up));
        }

        [Test]
        public void SprayAndFlashPoints_OffTheSurface()
        {
            Assert.That(UC.SprayPoint(Vector3.zero, Vector3.up).y, Is.EqualTo(0.03f).Within(1e-6f));
            Assert.That(UC.FlashPoint(Vector3.zero, Vector3.up).y, Is.EqualTo(0.25f).Within(1e-6f));
        }

        [Test]
        public void Spark_OffTheSurfaceAlongTheRicochet_PowerScales()
        {
            Random.InitState(9);
            for (int i = 0; i < 100; i++)
            {
                UC.Spark(Vector3.up, Vector3.up, 2f, out Vector3 v, out float life, out float size);
                Assert.That(v.y, Is.GreaterThan(0f));
                Assert.That(v.magnitude, Is.InRange(10f, 34f));
                Assert.That(life, Is.InRange(0.36f, 1.1f));
                Assert.That(size, Is.InRange(0.025f * Mathf.Sqrt(2f), 0.05f * Mathf.Sqrt(2f)));
            }
        }

        [Test]
        public void Fly_SlowsAndFalls()
        {
            Vector3 p = Vector3.zero, v = new(10f, 0f, 0f);
            UC.Fly(ref p, ref v, 0.5f, 0.1f);
            Assert.That(v.x, Is.EqualTo(5f).Within(1e-5f));
            Assert.That(v.y, Is.EqualTo(-UC.GRAVITY * 0.1f).Within(1e-5f));
            Assert.That(p.x, Is.EqualTo(0.5f).Within(1e-5f));
        }
    }
}
