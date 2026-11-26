using NUnit.Framework;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>How loud and how often the horde is heard (<see cref="HordeSoundUseCase"/>).</summary>
    public sealed class HordeSoundUseCaseTests
    {
        [Test]
        public void DensityOf_IsTheShareNearTheTank_AndNoneWithNoneAlive()
        {
            Assert.AreEqual(0f, HordeSoundUseCase.DensityOf(0, 5));
            Assert.AreEqual(0.4f, HordeSoundUseCase.DensityOf(10, 4), 1e-6f);
            Assert.AreEqual(1f, HordeSoundUseCase.DensityOf(10, 10));
            Assert.That(() => { HordeSoundUseCase.DensityOf(10, 4); }, NoAllocation.Constraint);
        }

        [Test]
        public void IsAliveNews_OnlyOnAChange()
        {
            Assert.IsFalse(HordeSoundUseCase.IsAliveNews(5, 5));
            Assert.IsTrue(HordeSoundUseCase.IsAliveNews(5, -1), "never heard yet");
            Assert.IsTrue(HordeSoundUseCase.IsAliveNews(4, 5));
        }

        [Test]
        public void TryThrottle_AtMostOnceAnInterval_OnlyWhenWanted()
        {
            float throttle = 0f;
            Assert.IsFalse(HordeSoundUseCase.TryThrottle(ref throttle, 0.1f, true), "too soon");
            Assert.IsFalse(HordeSoundUseCase.TryThrottle(ref throttle, 0.2f, false), "not wanted: the throttle runs on");
            Assert.AreEqual(0.3f, throttle, 1e-6f);
            Assert.IsTrue(HordeSoundUseCase.TryThrottle(ref throttle, 0.01f, true));
            Assert.AreEqual(0f, throttle, "starts over");
            Assert.That(() => { HordeSoundUseCase.TryThrottle(ref throttle, 0.01f, true); }, NoAllocation.Constraint);
        }

        [Test]
        public void TryTellAlive_AChangedCount_Throttled()
        {
            float throttle = 0.3f;
            int heard = 5;
            Assert.IsFalse(HordeSoundUseCase.TryTellAlive(ref throttle, ref heard, 5, 0.1f), "no change");
            Assert.IsTrue(HordeSoundUseCase.TryTellAlive(ref throttle, ref heard, 4, 0.1f));
            Assert.AreEqual(4, heard);
            Assert.AreEqual(0f, throttle);
            Assert.IsFalse(HordeSoundUseCase.TryTellAlive(ref throttle, ref heard, 3, 0.1f), "too soon after the last");
            Assert.AreEqual(4, heard);
        }

        [Test]
        public void AcidHits_TheFramesFirst_WhenTheThrottleRanOut()
        {
            float throttle = 0.2f;
            bool due = HordeSoundUseCase.BeginAcidHits(ref throttle, 0.1f);
            Assert.IsTrue(due);
            Assert.IsTrue(HordeSoundUseCase.TryAcidHit(ref due, ref throttle));
            Assert.AreEqual(0f, throttle);
            Assert.IsFalse(HordeSoundUseCase.TryAcidHit(ref due, ref throttle), "only the frame's first");

            due = HordeSoundUseCase.BeginAcidHits(ref throttle, 0.1f);
            Assert.IsFalse(due, "the next frame is too soon");
            Assert.IsFalse(HordeSoundUseCase.TryAcidHit(ref due, ref throttle));
        }
    }
}
