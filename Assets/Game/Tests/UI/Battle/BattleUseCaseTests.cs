using NUnit.Framework;
using ScreenNavigation;

namespace Game.Tests
{
    public sealed class BattleUseCaseTests
    {
        private sealed class FakeScreen : IScreen
        {
            public bool IsOverlay => false;
            public bool CanGoBack => true;
            public void Open() { }
            public void Close() { }
            public void Show() { }
            public void Hide() { }
            public void Focus() { }
            public void Blur() { }
        }

        private readonly FakeScreen _hud = new();
        private readonly FakeScreen _choice = new();

        [Test]
        public void CanOpenPause_FromTheBareHudOfARunningBattle_NotInTheFrameItClosed()
        {
            Assert.IsTrue(BattleUseCase.CanOpenPause(false, false, true, 10, 9));
            Assert.IsFalse(BattleUseCase.CanOpenPause(false, false, true, 10, 10));
            Assert.IsFalse(BattleUseCase.CanOpenPause(true, false, true, 10, 9));
            Assert.IsFalse(BattleUseCase.CanOpenPause(false, true, true, 10, 9));
            Assert.IsFalse(BattleUseCase.CanOpenPause(false, false, false, 10, 9));
        }

        [Test]
        public void CanCancel_OverTheHud_NotInTheFrameThePauseOpened()
        {
            Assert.IsTrue(BattleUseCase.CanCancel(false, false, 10, 9));
            Assert.IsFalse(BattleUseCase.CanCancel(false, false, 10, 10));
            Assert.IsFalse(BattleUseCase.CanCancel(false, true, 10, 9));
            Assert.IsFalse(BattleUseCase.CanCancel(true, false, 10, 9));
        }

        [Test]
        public void IsBackOnHud_OnlyWhenTheGameStoodAndTheBattleGoesOn()
        {
            Assert.IsTrue(BattleUseCase.IsBackOnHud(false, true, true));
            Assert.IsFalse(BattleUseCase.IsBackOnHud(false, true, false));
            Assert.IsFalse(BattleUseCase.IsBackOnHud(true, true, true));
            Assert.IsFalse(BattleUseCase.IsBackOnHud(false, false, true));
        }

        [Test]
        public void CanChooseSkill_OnlyWhileTheChoiceIsOnTop()
        {
            Assert.IsTrue(BattleUseCase.CanChooseSkill(false, _choice, _choice));
            Assert.IsFalse(BattleUseCase.CanChooseSkill(false, _hud, _choice));
            Assert.IsFalse(BattleUseCase.CanChooseSkill(true, _choice, _choice));
        }

        [Test]
        public void ResultSound_VictoryOrDefeat()
        {
            Assert.AreEqual(UiSound.Victory, BattleUseCase.ResultSound(true));
            Assert.AreEqual(UiSound.Defeat, BattleUseCase.ResultSound(false));
        }
    }
}
