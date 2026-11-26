using NUnit.Framework;
using UnityEngine;
using UC = Game.VoxelMuzzleSmokeUseCase;

namespace Game.Tests
{
    public sealed class VoxelMuzzleSmokeUseCaseTests
    {
        [Test]
        public void JetLengthAndTipRadius_HaveFloors()
        {
            var s = new VoxelMuzzleSmokeSettings { JetLength = 0f, RadiusEnd = 0f };
            Assert.That(UC.JetLength(s), Is.EqualTo(0.1f));
            Assert.That(UC.TipRadius(s), Is.EqualTo(0.01f));
            s.JetLength = 5f;
            Assert.That(UC.JetLength(s), Is.EqualTo(5f));
        }

        [Test]
        public void ReachProbe_TakesMostOfTheCap() => Assert.That(UC.ReachProbe(5f, 1f), Is.EqualTo(5.6f).Within(1e-5f));

        [Test]
        public void ShortenToWall_EndsShortOfIt_NeverUnderAFloor()
        {
            Assert.That(UC.ShortenToWall(5f, 1f, 3f), Is.EqualTo(2.4f).Within(1e-5f));
            Assert.That(UC.ShortenToWall(5f, 1f, 100f), Is.EqualTo(5f));
            Assert.That(UC.ShortenToWall(5f, 1f, 0f), Is.EqualTo(0.3f));
        }

        [Test]
        public void MakeJetCube_LiesAlongTheBarrelWithinTheJet()
        {
            var s = new VoxelMuzzleSmokeSettings();
            Random.InitState(11);
            float length = UC.JetLength(s);
            float tip = UC.TipRadius(s);
            for (int i = 0; i < 200; i++)
            {
                UC.JetCube cube = UC.MakeJetCube(s, length, tip, Vector3.forward, Vector3.right, Vector3.up);
                Assert.That(cube.Local.z, Is.InRange(-tip, length + tip));
                Assert.That(cube.Life, Is.InRange(s.Lifetime * 0.6f, s.Lifetime));
                Assert.That(cube.Extend, Is.GreaterThanOrEqualTo(0.02f));
                Assert.That(cube.Burst, Is.InRange(s.BurstAtMuzzle, 1f));
            }
        }

        [Test]
        public void MakeJetCube_AllCapCubesBurstFully()
        {
            var s = new VoxelMuzzleSmokeSettings { TipShare = 1f };
            Random.InitState(5);
            UC.JetCube cube = UC.MakeJetCube(s, 5f, 1f, Vector3.forward, Vector3.right, Vector3.up);
            Assert.That(cube.Burst, Is.EqualTo(1f));
        }

        [Test]
        public void WispOwed_ThinsAsItRunsOut()
        {
            Assert.That(UC.WispOwed(1f, 1f, 90f, 0.1f), Is.EqualTo(9f).Within(1e-4f));
            Assert.That(UC.WispOwed(0.5f, 1f, 90f, 0.1f), Is.EqualTo(4.5f).Within(1e-4f));
        }

        [Test]
        public void WispCube_GoesForwardAndUp()
        {
            var s = new VoxelMuzzleSmokeSettings();
            Random.InitState(2);
            UC.WispCube(s, Vector3.forward, out Vector3 v, out float life, out float size);
            Assert.That(v.z, Is.GreaterThan(0.1f));
            Assert.That(v.y, Is.GreaterThan(0.04f));
            Assert.That(life, Is.InRange(s.Lifetime * 0.4f, s.Lifetime * 0.7f));
            Assert.That(size, Is.InRange(s.WispSize * 0.7f, s.WispSize * 1.3f));
        }

        [Test]
        public void ClampLife_HasAFloor()
        {
            Assert.That(UC.ClampLife(0f), Is.EqualTo(0.05f));
            Assert.That(UC.ClampLife(2f), Is.EqualTo(2f));
        }
    }
}
