using NUnit.Framework;
using UnityEngine;
using UC = Game.TankTrackMarksUseCase;

namespace Game.Tests
{
    public sealed class TankTrackMarksUseCaseTests
    {
        [Test]
        public void TrackSpeed_TurnSpeedsUpTheOuterTrack_JitterIsZero()
        {
            // Right turn (positive yaw about up): the left track (-1) runs faster.
            Assert.That(UC.TrackSpeed(2f, -1, 1f, 1f), Is.EqualTo(3f));
            Assert.That(UC.TrackSpeed(2f, 1, 1f, 1f), Is.EqualTo(1f));
            Assert.That(UC.TrackSpeed(0.04f, 1, 0f, 1f), Is.EqualTo(0f));
        }

        [Test]
        public void ClumpsToThrow_PerMetreAndATrickle()
        {
            float owed = 0f;
            Assert.That(UC.ClumpsToThrow(ref owed, 10f, 0.5f), Is.EqualTo(4));
            owed = 0f;
            Assert.That(UC.ClumpsToThrow(ref owed, 0f, 1f), Is.EqualTo(0));
            Assert.That(owed, Is.EqualTo(UC.MIN_CLUMPS_PER_SECOND).Within(1e-6f));
        }

        [Test]
        public void Outward_PointsToTheTracksSide()
        {
            Assert.That(UC.Outward(Vector3.up, Vector3.forward, 1), Is.EqualTo(Vector3.right));
            Assert.That(UC.Outward(Vector3.up, Vector3.forward, -1), Is.EqualTo(Vector3.left));
        }

        [Test]
        public void ThrownClump_FliesBackAndUp()
        {
            Random.InitState(7);
            for (int i = 0; i < 50; i++)
            {
                UC.ThrownClump(Vector3.zero, Vector3.up, Vector3.right, Vector3.back, 2f, 0.5f, out Vector3 at, out Vector3 velocity);
                Assert.That(at.y, Is.EqualTo(0.15f).Within(1e-5f));
                Assert.That(velocity.z, Is.LessThan(0f));
                Assert.That(velocity.y, Is.InRange(UC.THROW_UP_MIN + 0.1f, UC.THROW_UP_MAX + 0.1f));
            }
        }

        [Test]
        public void Slides_OnlyInATurn()
        {
            Assert.That(UC.Slides(0.04f), Is.False);
            Assert.That(UC.Slides(-0.5f), Is.True);
        }

        [Test]
        public void EndSlide_FrontEndSlidesSidewaysFlat()
        {
            Vector3 slide = UC.EndSlide(new Vector3(0f, 0.5f, 2f), Vector3.zero, Vector3.up, 1f);
            Assert.That(slide.x, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(slide.y, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void ClumpsToScrape_PerMetreSlid()
        {
            float owed = 0f;
            Assert.That(UC.ClumpsToScrape(ref owed, 2f), Is.EqualTo(2));
            Assert.That(owed, Is.EqualTo(0.4f).Within(1e-5f));
        }

        [Test]
        public void ScrapedClump_LeavesOutward()
        {
            Random.InitState(3);
            UC.ScrapedClump(Vector3.zero, Vector3.forward, 1f, Vector3.up, Vector3.forward, Vector3.right, 0.5f,
                out Vector3 from, out Vector3 velocity);
            Assert.That(from.x, Is.InRange(0.2f, 0.35f));
            Assert.That(velocity.x, Is.InRange(UC.SCRAPE_OUT + UC.CLUMP_OUT_MIN, UC.SCRAPE_OUT + UC.CLUMP_OUT_MAX));
            Assert.That(velocity.z, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void Dirt_ByMetresRolledAndSlid()
        {
            float dirt = UC.Dirt(-2f, 0.5f, 1f);
            Assert.That(dirt, Is.EqualTo(UC.DIRT_PER_ROLLED_METRE + UC.DIRT_PER_SLID_METRE).Within(1e-6f));
        }
    }
}
