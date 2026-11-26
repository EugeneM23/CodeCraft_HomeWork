using NUnit.Framework;

namespace Game.Tests
{
    public sealed class TimerUseCaseTests
    {
        [Test]
        public void TryFire_OnlyWhenDue_ThenAnIntervalOn()
        {
            float next = 5f;
            Assert.IsFalse(TimerUseCase.TryFire(ref next, 4.9f, 0.5f));
            Assert.AreEqual(5f, next);
            Assert.IsTrue(TimerUseCase.TryFire(ref next, 5.2f, 0.5f));
            Assert.AreEqual(5.7f, next, 1e-6f);
        }

        [Test]
        public void Repeat_FiresEachPeriod_AndStartsOver()
        {
            float elapsed = 0f;
            Assert.IsFalse(TimerUseCase.Repeat(ref elapsed, 0.6f, 1f));
            Assert.IsTrue(TimerUseCase.Repeat(ref elapsed, 0.6f, 1f));
            Assert.AreEqual(0f, elapsed);
            Assert.IsFalse(TimerUseCase.Repeat(ref elapsed, 0.6f, 1f));
        }

        [Test]
        public void Elapse_TrueOnceTheDurationHasPassed_KeepsCounting()
        {
            float elapsed = 0f;
            Assert.IsFalse(TimerUseCase.Elapse(ref elapsed, 1f, 2.5f));
            Assert.IsFalse(TimerUseCase.Elapse(ref elapsed, 1f, 2.5f));
            Assert.IsTrue(TimerUseCase.Elapse(ref elapsed, 1f, 2.5f));
            Assert.IsTrue(TimerUseCase.Elapse(ref elapsed, 1f, 2.5f));
            Assert.AreEqual(4f, elapsed);
        }

        [Test]
        public void Progress_IsTheSharePassed_ClampedAndZeroDurationIsDone()
        {
            Assert.AreEqual(0.5f, TimerUseCase.Progress(0.45f, 0.9f), 1e-5f);
            Assert.AreEqual(1f, TimerUseCase.Progress(2f, 0.9f));
            Assert.AreEqual(0f, TimerUseCase.Progress(-1f, 1f));
            Assert.AreEqual(1f, TimerUseCase.Progress(0f, 0f));
        }

        [Test]
        public void Pace_LetsSeveralOutAFrame_CarriesTheLeftover_SavesNoBacklog()
        {
            float left = 0f;
            int released = 0;
            TimerUseCase.Pace(ref left, 0.25f);
            while (TimerUseCase.IsDue(left))
            {
                released++;
                TimerUseCase.Rearm(ref left, 0.1f);
            }
            Assert.AreEqual(3, released, "-0.25 → -0.15 → -0.05 → 0.05");
            Assert.AreEqual(0.05f, left, 1e-6f);

            left = -3f;   // nothing could go out for a while
            TimerUseCase.DropBacklog(ref left);
            Assert.AreEqual(0f, left);
            left = 0.2f;
            TimerUseCase.DropBacklog(ref left);
            Assert.AreEqual(0.2f, left);
            Assert.IsTrue(TimerUseCase.IsDue(0f));
            Assert.IsFalse(TimerUseCase.IsDue(0.01f));
        }
    }
}
