using NUnit.Framework;

namespace Game.Tests
{
    public sealed class PoolPrewarmUseCaseTests
    {
        [Test]
        public void CountAhead_SteadyFire_AliveAtOncePlusOne()
        {
            // 2 a second living 1.6 s: 3.2 alive, rounded up to 4, plus one.
            Assert.That(PoolPrewarmUseCase.CountAhead(2f, 1.6f, 1, 24), Is.EqualTo(5));
        }

        [Test]
        public void CountAhead_Burst_TheWholeClusterOnTop()
        {
            // The air strike: 6 fireballs every 5 s, each living 7.1 s: 8.52 alive -> 9, plus the 6 of one blast.
            Assert.That(PoolPrewarmUseCase.CountAhead(6f / 5f, 7.1f, 6, 24), Is.EqualTo(15));
        }

        [Test]
        public void CountAhead_NoBurst_CountsAsOne()
        {
            Assert.That(PoolPrewarmUseCase.CountAhead(0f, 1f, 0, 24), Is.EqualTo(1));
        }

        [Test]
        public void CountAhead_Capped()
        {
            Assert.That(PoolPrewarmUseCase.CountAhead(60f, 2f, 6, 24), Is.EqualTo(24));
        }

        [Test]
        public void TryRaise_Nothing_Grew_KeepsBoth()
        {
            float rate = 2f;
            int burst = 6;
            Assert.That(PoolPrewarmUseCase.TryRaise(ref rate, ref burst, 1f, 1), Is.False);
            Assert.That(rate, Is.EqualTo(2f));
            Assert.That(burst, Is.EqualTo(6));
        }

        [Test]
        public void TryRaise_BiggerBurstOnly_KeepsTheHigherRate()
        {
            float rate = 2f;
            int burst = 1;
            Assert.That(PoolPrewarmUseCase.TryRaise(ref rate, ref burst, 1.2f, 6), Is.True);
            Assert.That(rate, Is.EqualTo(2f));
            Assert.That(burst, Is.EqualTo(6));
        }

        [Test]
        public void TryRaise_HigherRateOnly_KeepsTheBiggerBurst()
        {
            float rate = 1.2f;
            int burst = 6;
            Assert.That(PoolPrewarmUseCase.TryRaise(ref rate, ref burst, 2f, 1), Is.True);
            Assert.That(rate, Is.EqualTo(2f));
            Assert.That(burst, Is.EqualTo(6));
        }
    }
}
