using System;
using NUnit.Framework;
using ScreenNavigation;
using UnityEngine;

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

        private sealed class FakePause : IPauseService
        {
            public int Pauses;
            public int Resumes;
            public bool IsPaused => Pauses > Resumes;
            public event Action<bool> PauseChanged { add { } remove { } }
            public void Pause() => Pauses++;
            public void Resume() => Resumes++;
        }

        private sealed class FakeInput : IGameInput
        {
            public bool Gameplay = true;
            public GameControls Controls => null;
            public float LookSensitivity { get; set; }
            public void LoadOverrides(string json) { }
            public string SaveOverrides() => string.Empty;
            public void SetGameplayEnabled(bool enabled) => Gameplay = enabled;
        }

        private readonly FakeScreen _hud = new();
        private readonly FakeScreen _pause = new();
        private FakePause _gamePause;
        private FakeInput _input;
        private CursorLockMode _lock;
        private bool _visible;

        [SetUp]
        public void SetUp()
        {
            _gamePause = new FakePause();
            _input = new FakeInput();
            _lock = Cursor.lockState;
            _visible = Cursor.visible;
        }

        [TearDown]
        public void TearDown()
        {
            Cursor.lockState = _lock;
            Cursor.visible = _visible;
        }

        [Test]
        public void IsBareHud_OnlyTheHudInTheStack()
        {
            var stack = new ScreenStack();
            stack.Push(_hud);
            Assert.IsTrue(BattleUseCase.IsBareHud(stack, _hud));
            stack.Push(_pause);
            Assert.IsFalse(BattleUseCase.IsBareHud(stack, _hud));
            Assert.IsFalse(BattleUseCase.IsBareHud(new ScreenStack(), _hud));
        }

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
            Assert.IsTrue(BattleUseCase.CanChooseSkill(false, _pause, _pause));
            Assert.IsFalse(BattleUseCase.CanChooseSkill(false, _hud, _pause));
            Assert.IsFalse(BattleUseCase.CanChooseSkill(true, _pause, _pause));
        }

        [Test]
        public void StopGame_PausesOnce_TurnsGameplayOff_FreesTheCursor()
        {
            Assert.IsTrue(BattleUseCase.StopGame(false, _gamePause, _input));
            Assert.IsTrue(BattleUseCase.StopGame(true, _gamePause, _input));
            Assert.AreEqual(1, _gamePause.Pauses);
            Assert.IsFalse(_input.Gameplay);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
        }

        [Test]
        public void ResumeGame_ResumesOnlyAStoppedGame_TurnsGameplayOn()
        {
            Assert.IsFalse(BattleUseCase.ResumeGame(false, _gamePause, _input));
            Assert.AreEqual(0, _gamePause.Resumes);
            _input.Gameplay = false;
            Assert.IsFalse(BattleUseCase.ResumeGame(true, _gamePause, _input));
            Assert.AreEqual(1, _gamePause.Resumes);
            Assert.IsTrue(_input.Gameplay);
        }

        [Test]
        public void ReleaseGame_LeavesNothingTaken()
        {
            _input.Gameplay = false;
            BattleUseCase.ReleaseGame(true, _gamePause, _input);
            Assert.AreEqual(1, _gamePause.Resumes);
            Assert.IsTrue(_input.Gameplay);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            BattleUseCase.ReleaseGame(false, _gamePause, _input);
            Assert.AreEqual(1, _gamePause.Resumes);
        }

        [Test]
        public void ShowInPlaceOfHud_LeavesOnlyTheResults()
        {
            var results = new FakeScreen();
            var stack = new ScreenStack();
            stack.Push(_hud);
            stack.Push(_pause);
            BattleUseCase.ShowInPlaceOfHud(stack, results);
            Assert.AreEqual(1, stack.Count);
            Assert.AreSame(results, stack.Top);
        }

        [Test]
        public void ResultSound_VictoryOrDefeat()
        {
            Assert.AreEqual(UiSound.Victory, BattleUseCase.ResultSound(true));
            Assert.AreEqual(UiSound.Defeat, BattleUseCase.ResultSound(false));
        }
    }
}
