using NUnit.Framework;
using UnityEngine;
using UC = Game.VoxelBlastSmokeUseCase;

namespace Game.Tests
{
    public sealed class VoxelBlastSmokeUseCaseTests
    {
        [SetUp]
        public void SetUp() => Random.InitState(1234);

        [Test]
        public void RollCloud_WithinItsRanges()
        {
            for (int i = 0; i < 50; i++)
            {
                UC.Cloud c = UC.RollCloud();
                Assert.That(c.Drift.magnitude, Is.LessThanOrEqualTo(0.25f + 1e-5f));
                Assert.That(c.Height, Is.InRange(0.8f, 1.2f));
                Assert.That(c.CapWidth, Is.InRange(0.75f, 1.3f));
                Assert.That(c.Tilt.magnitude, Is.LessThanOrEqualTo(0.22f + 1e-5f));
                Assert.That(c.Lobes, Is.InRange(2, 3));
                Assert.That(c.Waves.x, Is.InRange(0.1f, 0.3f));
            }
        }

        [Test]
        public void CapLump_SizedByRadiusAndCappedByWhatIsLeft()
        {
            UC.Lump lump = UC.CapLump(3.4f, 100);
            Assert.That(lump.Count, Is.InRange(8, 15));
            Assert.That(lump.Size, Is.InRange(0.35f, 0.6f));
            Assert.That(lump.Tube, Is.InRange(0.35f, 1f));
            Assert.That(UC.CapLump(3.4f, 3).Count, Is.EqualTo(3));
            Assert.That(UC.CapLump(6.8f, 100).Size, Is.InRange(0.7f, 1.2f));
        }

        [Test]
        public void StemLump_AHeightUpTheStem()
        {
            UC.Lump lump = UC.StemLump(3.4f, 100);
            Assert.That(lump.Theta, Is.InRange(0.05f, 0.95f));
            Assert.That(lump.Count, Is.InRange(6, 11));
            Assert.That(lump.Size, Is.InRange(0.25f, 0.45f));
        }

        [Test]
        public void SkirtLump_ReachesOutFromTheAxis()
        {
            UC.Lump lump = UC.SkirtLump(3.4f, 2);
            Assert.That(lump.Tube, Is.InRange(Mathf.Sqrt(0.02f), 1f));
            Assert.That(lump.Count, Is.EqualTo(2));
            Assert.That(lump.Size, Is.InRange(0.45f, 0.8f));
        }

        [Test]
        public void CubeSpinAndSkirtTheta_InRange()
        {
            Assert.That(UC.CubeSpin(), Is.InRange(0.8f, 1.2f));
            Assert.That(UC.SkirtTheta(), Is.InRange(0f, 1f));
        }

        [Test]
        public void Scatter_WithinTheLump() => Assert.That(UC.Scatter(0.5f).magnitude, Is.LessThanOrEqualTo(0.5f + 1e-5f));

        [Test]
        public void JitterPhi_ALittleOff() => Assert.That(UC.JitterPhi(1f), Is.InRange(0.88f, 1.12f));

        [Test]
        public void Life_CapLongest()
        {
            Assert.That(UC.Life(UC.ROLE_CAP), Is.InRange(UC.LIFETIME * 0.75f, UC.LIFETIME));
            Assert.That(UC.Life(UC.ROLE_STEM), Is.InRange(UC.LIFETIME * 0.6f, UC.LIFETIME * 0.9f));
            Assert.That(UC.Life(UC.ROLE_SKIRT), Is.InRange(UC.LIFETIME * 0.6f, UC.LIFETIME * 0.95f));
        }

        [Test]
        public void Size_StemSmaller()
        {
            Assert.That(UC.Size(UC.ROLE_STEM), Is.InRange(0.25f, 0.45f));
            Assert.That(UC.Size(UC.ROLE_CAP), Is.InRange(0.35f, 0.6f));
        }
    }
}
