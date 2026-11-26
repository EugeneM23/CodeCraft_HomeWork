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
    }
}
