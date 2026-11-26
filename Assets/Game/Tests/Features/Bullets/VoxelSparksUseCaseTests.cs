using NUnit.Framework;
using UnityEngine;
using UC = Game.VoxelSparksUseCase;

namespace Game.Tests
{
    public sealed class VoxelSparksUseCaseTests
    {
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
    }
}
