using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;

namespace Game.Tests
{
    /// <summary><see cref="SpawnUseCase"/>'s waves and groups: a random spot in a rect or a disc, ground fit to come out on, the median ground.</summary>
    public sealed class SpawnWaveTests
    {
        [Test]
        public void PointInRect_WithinTheRect_TheSameForTheSameSeed()
        {
            var a = new Random(7);
            var b = new Random(7);
            var centre = new float2(-20f, -60f);
            var size = new float2(18f, 22f);
            for (int k = 0; k < 200; k++)
            {
                float2 p = SpawnUseCase.PointInRect(ref a, centre, size);
                Assert.That(p.x, Is.InRange(-29f, -11f));
                Assert.That(p.y, Is.InRange(-71f, -49f));
                Assert.AreEqual(p, SpawnUseCase.PointInRect(ref b, centre, size));
            }
        }

        [Test]
        public void PointInDisc_WithinTheRadius_EvenOverTheDisc()
        {
            var random = new Random(3);
            var centre = new float2(20f, 20f);
            int inner = 0;
            const int N = 4000;
            for (int k = 0; k < N; k++)
            {
                float2 p = SpawnUseCase.PointInDisc(ref random, centre, 8f);
                float r = math.distance(p, centre);
                Assert.LessOrEqual(r, 8f + 1e-4f);
                if (r < 8f * 0.70710678f)
                    inner++;
            }

            Assert.AreEqual(0.5f, inner / (float)N, 0.05f, "half the area, half the points");
        }

        [Test]
        public void IsGroundSpot_GroundNotTooHighNorTooLow()
        {
            Assert.IsTrue(SpawnUseCase.IsGroundSpot(0.5f, 0f, 0.6f, 2f));
            Assert.IsFalse(SpawnUseCase.IsGroundSpot(0.7f, 0f, 0.6f, 2f), "a roof");
            Assert.IsFalse(SpawnUseCase.IsGroundSpot(-2.5f, 0f, 0.6f, 2f), "a pit");
            Assert.IsFalse(SpawnUseCase.IsGroundSpot(float.NaN, 0f, 0.6f, 2f), "no ground");
            Assert.IsTrue(SpawnUseCase.IsGroundSpot(-2f, 0f, 0.6f, 2f), "right at the edge");
        }

        [Test]
        public void MedianOf_TheMiddle_OrTheFallbackWhenEmpty()
        {
            var heights = new List<float> { 6f, 0f, 0.1f, 0f, 0.2f };
            Assert.AreEqual(0.1f, SpawnUseCase.MedianOf(heights, 9f));
            Assert.AreEqual(9f, SpawnUseCase.MedianOf(new List<float>(), 9f));
        }
    }
}
