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
    }
}
