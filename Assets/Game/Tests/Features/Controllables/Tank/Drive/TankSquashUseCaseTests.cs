using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>How flesh bursts under the tracks (TankSquashUseCase).</summary>
    public sealed class TankSquashUseCaseTests
    {
        [Test]
        public void IsRunningOver_OnlyWhileMoving()
        {
            Assert.IsTrue(TankSquashUseCase.IsRunningOver(new Vector3(0f, 0f, 1f)));
            Assert.IsTrue(TankSquashUseCase.IsRunningOver(new Vector3(0f, 0f, TankSquashUseCase.MIN_SPEED)));
            Assert.IsFalse(TankSquashUseCase.IsRunningOver(new Vector3(0.2f, 0f, 0.2f)));
        }

        [Test]
        public void Bursts_NotALoneDrop()
        {
            Assert.IsTrue(TankSquashUseCase.Bursts(TankSquashUseCase.MIN_BURST_CUBES));
            Assert.IsFalse(TankSquashUseCase.Bursts(TankSquashUseCase.MIN_BURST_CUBES - 1));
        }

        [Test]
        public void Band_FromUnderTheBottomToAboveIt_PastTheFrontAndBack()
        {
            TankSquashUseCase.Band(new Vector3(0f, 1f, 0f), new Vector3(1f, 0.5f, 2f), Vector3.up,
                out Vector3 centre, out Vector3 half);

            // The bottom at y = 0.5; the band from 0.1 to 1.4.
            Assert.That(centre.y - half.y, Is.EqualTo(0.5f - TankSquashUseCase.BELOW).Within(1e-5f));
            Assert.That(centre.y + half.y, Is.EqualTo(0.5f + TankSquashUseCase.ABOVE).Within(1e-5f));
            Assert.That(half.x, Is.EqualTo(1f));
            Assert.That(half.z, Is.EqualTo(2f + TankSquashUseCase.AHEAD).Within(1e-5f));
        }

        [Test]
        public void Side_IsTheHullsSideThePieceLiesOn()
        {
            Assert.That(TankSquashUseCase.Side(new Vector3(0.5f, 0f, 3f), Vector3.zero, Vector3.right), Is.EqualTo(Vector3.right));
            Assert.That(TankSquashUseCase.Side(new Vector3(-0.5f, 0f, -3f), Vector3.zero, Vector3.right), Is.EqualTo(Vector3.left));
        }

        [Test]
        public void Drops_ByVolume_WithinTheBounds()
        {
            Assert.That(TankSquashUseCase.Drops(1f), Is.EqualTo(60));
            Assert.That(TankSquashUseCase.Drops(0.01f), Is.EqualTo(TankSquashUseCase.MIN_DROPS));
            Assert.That(TankSquashUseCase.Drops(10f), Is.EqualTo(TankSquashUseCase.MAX_DROPS));
        }

        [Test]
        public void BurstReach_HalfThePiecesSize_AtMostAThird()
        {
            Assert.That(TankSquashUseCase.BurstReach(0.008f), Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(TankSquashUseCase.BurstReach(1f), Is.EqualTo(0.3f));
            Assert.That(TankSquashUseCase.BurstReach(0f), Is.GreaterThan(0f));
        }

        [Test]
        public void Goo_IsReadOnly()
        {
            Assert.That(TankSquashUseCase.Goo.Count, Is.EqualTo(6));
            Assert.That(((System.Collections.Generic.IList<Color32>)TankSquashUseCase.Goo).IsReadOnly, Is.True);
        }

        [Test]
        public void SquashPiece_BloodiesTheTrack()
        {
            TankBloodStains.Clear();
            try
            {
                TankSquashUseCase.SquashPiece(new Bounds(new Vector3(0.8f, 0.2f, 0f), Vector3.one * 0.4f), Vector3.zero,
                    Vector3.right, Vector3.forward);
                Assert.That(TankBloodStains.Count, Is.EqualTo(1));
            }
            finally
            {
                TankBloodStains.Clear();
            }
        }

        [Test]
        public void BurstPiece_BloodiesTheTrack()
        {
            TankBloodStains.Clear();
            try
            {
                TankSquashUseCase.BurstPiece(new Vector3(-0.8f, 0.2f, 0f), 0.05f, Vector3.zero, Vector3.right, Vector3.forward);
                Assert.That(TankBloodStains.Count, Is.EqualTo(1));
            }
            finally
            {
                TankBloodStains.Clear();
            }
        }

        [Test]
        public void Stain_AHeavyPieceStainsInFull()
        {
            Assert.That(TankSquashUseCase.Stain(TankSquashUseCase.HEAVY_VOLUME), Is.EqualTo(1f));
            Assert.That(TankSquashUseCase.Stain(TankSquashUseCase.HEAVY_VOLUME * 0.5f), Is.EqualTo(0.5f));
        }
    }
}
