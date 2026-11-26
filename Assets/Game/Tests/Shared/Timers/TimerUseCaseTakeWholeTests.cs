using NUnit.Framework;

namespace Game.Tests
{
    public sealed class TimerUseCaseTakeWholeTests
    {
        [Test]
        public void TakeWhole_GivesWholeOnesAndCarriesTheFraction()
        {
            float owed = 0f;
            Assert.That(TimerUseCase.TakeWhole(ref owed, 1.5f), Is.EqualTo(1));
            Assert.That(owed, Is.EqualTo(0.5f).Within(1e-6f));
            Assert.That(TimerUseCase.TakeWhole(ref owed, 2.75f), Is.EqualTo(3));
            Assert.That(owed, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(TimerUseCase.TakeWhole(ref owed, 0.5f), Is.EqualTo(0));
        }
    }
}
