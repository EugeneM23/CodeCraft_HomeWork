using NUnit.Framework;

namespace Game.Tests
{
    public sealed class ClockTextUseCaseTests
    {
        [TestCase(0f, "00:00")]
        [TestCase(59.99f, "00:59")]
        [TestCase(134.5f, "02:14")]
        [TestCase(-3f, "00:00")]
        [TestCase(100000f, "99:59")]
        public void Format(float seconds, string expected) =>
            Assert.AreEqual(expected, ClockTextUseCase.Format(seconds));

        [TestCase(0f, 0)]
        [TestCase(0.99f, 0)]
        [TestCase(59.99f, 59)]
        [TestCase(60f, 60)]
        [TestCase(134.5f, 134)]
        [TestCase(5999f, 5999)]
        [TestCase(5999.9f, 5999)]
        public void ShownSeconds_RoundsDownToWholeSeconds(float seconds, int expected) =>
            Assert.AreEqual(expected, ClockTextUseCase.ShownSeconds(seconds));

        [TestCase(-0.5f)]
        [TestCase(-3f)]
        [TestCase(-100000f)]
        public void ShownSeconds_Negative_IsZero(float seconds) =>
            Assert.AreEqual(0, ClockTextUseCase.ShownSeconds(seconds));

        [TestCase(6000f)]
        [TestCase(100000f)]
        public void ShownSeconds_PastTheLastMinute_StopsAt99_59(float seconds) =>
            Assert.AreEqual(99 * 60 + 59, ClockTextUseCase.ShownSeconds(seconds));

        [Test]
        public void Split_MinutesAndSeconds()
        {
            ClockTextUseCase.Split(134, out int minutes, out int seconds);

            Assert.AreEqual(2, minutes);
            Assert.AreEqual(14, seconds);
        }
    }
}
