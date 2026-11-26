using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The ricochet skill's rules (ShellBounceUseCase): when it bounces, and which way.</summary>
    public sealed class ShellBounceUseCaseTests
    {
        [Test]
        public void ShouldBounce_WhileTheSkillAllowsMore()
        {
            Assert.That(ShellBounceUseCase.ShouldBounce(2, 1), Is.True);
            Assert.That(ShellBounceUseCase.ShouldBounce(1, 1), Is.False);
            Assert.That(ShellBounceUseCase.ShouldBounce(0, 0), Is.False);
        }

        [Test]
        public void BounceWay_RoundTheHorizon_LiftedAndNormalized()
        {
            Vector3 way = ShellBounceUseCase.BounceWay(new Vector2(0f, 3f), 0.2f);

            Assert.That(way.magnitude, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(way.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(way.y, Is.GreaterThan(0f));
            Assert.That(way.z, Is.GreaterThan(0.9f));
        }

        [Test]
        public void BounceWay_NoFlatWay_GoesAlongX()
        {
            Assert.That(ShellBounceUseCase.BounceWay(Vector2.zero, 0f), Is.EqualTo(Vector3.right));
        }

        [Test]
        public void PickWay_AtTheEnemyFound()
        {
            Assert.That(ShellBounceUseCase.PickWay(true, new Vector3(0f, 0f, 4f), false, Vector3.right, out Vector3 way), Is.True);
            Assert.That(way, Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void PickWay_NoneFound_RandomWhenAllowed_ElseNoBounce()
        {
            Assert.That(ShellBounceUseCase.PickWay(false, Vector3.zero, true, new Vector3(2f, 0f, 0f), out Vector3 way), Is.True);
            Assert.That(way, Is.EqualTo(Vector3.right));
            Assert.That(ShellBounceUseCase.PickWay(false, Vector3.zero, false, Vector3.right, out _), Is.False);
        }

        [Test]
        public void PickWay_EnemyRightAtTheStart_NoBounce()
        {
            Assert.That(ShellBounceUseCase.PickWay(true, Vector3.zero, true, Vector3.right, out _), Is.False);
        }
    }
}
