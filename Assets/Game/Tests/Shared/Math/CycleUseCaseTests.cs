using NUnit.Framework;

namespace Game.Tests
{
    public sealed class CycleUseCaseTests
    {
        [Test]
        public void At_WrapsPastTheEnd_DefaultWithNoItems()
        {
            var items = new[] { "a", "b", "c" };

            Assert.That(CycleUseCase.At(items, 1), Is.EqualTo("b"));
            Assert.That(CycleUseCase.At(items, 4), Is.EqualTo("b"));
            Assert.That(CycleUseCase.At(new string[0], 2), Is.Null);
            Assert.That(CycleUseCase.At<string>(null, 0), Is.Null);
        }

        [Test]
        public void Next_RoundAndRound_UnchangedWithNone()
        {
            Assert.That(CycleUseCase.Next(0, 3), Is.EqualTo(1));
            Assert.That(CycleUseCase.Next(2, 3), Is.EqualTo(0));
            Assert.That(CycleUseCase.Next(5, 0), Is.EqualTo(5));
        }
    }
}
