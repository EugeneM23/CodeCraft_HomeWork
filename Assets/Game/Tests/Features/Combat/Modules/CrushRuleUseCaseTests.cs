using NUnit.Framework;

namespace Game.Tests
{
    public sealed class CrushRuleUseCaseTests
    {
        [Test]
        public void AHordeMonster_IsCrushedAtTheThresholdSpeedAndAbove()
        {
            Assert.That(CrushRuleUseCase.CanCrush(1.5f, 1.5f, 1f), Is.True);
            Assert.That(CrushRuleUseCase.CanCrush(6f, 1.5f, 1f), Is.True);
            Assert.That(CrushRuleUseCase.CanCrush(1.49f, 1.5f, 1f), Is.False);
        }

        [Test]
        public void WithoutAMark_AnyHealthIsCrushable()
        {
            Assert.That(CrushRuleUseCase.CanCrush(3f, 1.5f, 1f, CrushRuleUseCase.NO_MARK), Is.True);
            Assert.That(CrushRuleUseCase.CanCrush(3f, 1.5f, 0.6f), Is.True);
        }

        [TestCase(1f, false)]
        [TestCase(0.26f, false)]
        [TestCase(0.25f, true)]
        [TestCase(0.1f, true)]
        public void TheElite_IsCrushedOnlyAtOrBelowItsMark(float healthPercent, bool crushed)
        {
            Assert.That(CrushRuleUseCase.CanCrush(3f, 1.5f, healthPercent, 0.25f), Is.EqualTo(crushed));
        }

        [Test]
        public void TheElite_BelowItsMark_StillNeedsTheSpeed()
        {
            Assert.That(CrushRuleUseCase.CanCrush(1f, 1.5f, 0.1f, 0.25f), Is.False);
        }

        [TestCase(0.25f, 0.25f, true)]
        [TestCase(0.2f, 0.25f, true)]
        [TestCase(0.3f, 0.25f, false)]
        [TestCase(0f, 0.25f, true)]
        [TestCase(0f, 0f, true)]
        [TestCase(0.01f, 0f, false)]
        [TestCase(1f, CrushRuleUseCase.NO_MARK, true)]
        [TestCase(0.5f, CrushRuleUseCase.NO_MARK, true)]
        [TestCase(0f, CrushRuleUseCase.NO_MARK, true)]
        public void IsCrushable_AtOrBelowTheMark(float healthPercent, float mark, bool crushable)
        {
            Assert.That(CrushRuleUseCase.IsCrushable(healthPercent, mark), Is.EqualTo(crushable));
        }

        [Test]
        public void IsCrushable_NegativeMark_NothingIsCrushable()
        {
            Assert.That(CrushRuleUseCase.IsCrushable(0f, -0.1f), Is.False);
            Assert.That(CrushRuleUseCase.IsCrushable(0.5f, -0.1f), Is.False);
        }

        [Test]
        public void IsCrushable_HealthOverFull_AboveNoMark_IsNot()
        {
            Assert.That(CrushRuleUseCase.IsCrushable(1.01f, CrushRuleUseCase.NO_MARK), Is.False);
        }

        [Test]
        public void IsCrushable_NaNHealth_IsNot()
        {
            Assert.That(CrushRuleUseCase.IsCrushable(float.NaN, CrushRuleUseCase.NO_MARK), Is.False);
        }
    }
}
