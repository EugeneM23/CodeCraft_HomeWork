using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class BoundsUseCaseTests
    {
        [Test]
        public void Corner_WalksTheEightCorners()
        {
            var box = new Bounds(new Vector3(1f, 1f, 1f), new Vector3(2f, 4f, 6f));
            Assert.That(BoundsUseCase.Corner(box, 0), Is.EqualTo(new Vector3(0f, -1f, -2f)));
            Assert.That(BoundsUseCase.Corner(box, 1), Is.EqualTo(new Vector3(2f, -1f, -2f)));
            Assert.That(BoundsUseCase.Corner(box, 6), Is.EqualTo(new Vector3(0f, 3f, 4f)));
            Assert.That(BoundsUseCase.Corner(box, 7), Is.EqualTo(new Vector3(2f, 3f, 4f)));
        }
    }
}
