using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ScreenNavigation;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    public sealed class ScreenNavigationUseCaseTests
    {
        private sealed class FakeScreen : IScreen
        {
            public bool IsOverlay => false;
            public bool CanGoBack { get; set; } = true;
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

        private readonly List<string> _answers = new();
        private GameObject _dialogObject;
        private ConfirmDialog _dialog;
        private ScreenFlow _flow;
        private FakeScreen _main;
        private FakeScreen _hangar;
        private FakeScreen _shop;
        private FakePause _pause;
        private FakeInput _input;
        private CursorLockMode _lock;
        private bool _visible;

        [SetUp]
        public void SetUp()
        {
            _answers.Clear();
            _dialogObject = new GameObject("Dialog");
            _dialog = _dialogObject.AddComponent<ConfirmDialog>();
            foreach (string field in new[] { "_title", "_text", "_yesLabel", "_noLabel" })
            {
                var label = new GameObject(field);
                label.transform.SetParent(_dialogObject.transform);
                typeof(ConfirmDialog).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                    .SetValue(_dialog, label.AddComponent<TextMeshProUGUI>());
            }

            _flow = new ScreenFlow(_dialog);
            _main = new FakeScreen { CanGoBack = false };
            _hangar = new FakeScreen();
            _shop = new FakeScreen();
            _flow.Push(_main);
            _pause = new FakePause();
            _input = new FakeInput();
            _lock = Cursor.lockState;
            _visible = Cursor.visible;
        }

        [TearDown]
        public void TearDown()
        {
            _flow.Dispose();
            Object.DestroyImmediate(_dialogObject);
            Cursor.lockState = _lock;
            Cursor.visible = _visible;
        }

        [Test]
        public void Open_PushesANewScreen()
        {
            ScreenNavigationUseCase.Open(_flow, false, _hangar);
            Assert.AreSame(_hangar, _flow.Stack.Top);
        }

        [Test]
        public void Open_AScreenAlreadyInTheStack_PopsBackToIt()
        {
            ScreenNavigationUseCase.Open(_flow, false, _hangar);
            ScreenNavigationUseCase.Open(_flow, false, _shop);
            ScreenNavigationUseCase.Open(_flow, false, _hangar);
            Assert.AreSame(_hangar, _flow.Stack.Top);
            Assert.AreEqual(2, _flow.Stack.Count);
        }

        [Test]
        public void Open_WhileBusy_DoesNothing()
        {
            ScreenNavigationUseCase.Open(_flow, true, _hangar);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void Back_GoesBack_UnlessBusy()
        {
            ScreenNavigationUseCase.Open(_flow, false, _hangar);
            ScreenNavigationUseCase.Back(_flow, true);
            Assert.AreSame(_hangar, _flow.Stack.Top);
            ScreenNavigationUseCase.Back(_flow, false);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void Close_PopsTheOverlay_UnlessBusy()
        {
            ScreenNavigationUseCase.Open(_flow, false, _shop);
            ScreenNavigationUseCase.Close(_flow, true);
            Assert.AreSame(_shop, _flow.Stack.Top);
            ScreenNavigationUseCase.Close(_flow, false);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void IsOnly_TheScreenAloneInTheStack()
        {
            Assert.IsTrue(ScreenNavigationUseCase.IsOnly(_flow.Stack, _main));
            ScreenNavigationUseCase.Open(_flow, false, _shop);
            Assert.IsFalse(ScreenNavigationUseCase.IsOnly(_flow.Stack, _main));
            Assert.IsFalse(ScreenNavigationUseCase.IsOnly(new ScreenStack(), _main));
        }

        [Test]
        public void ReplaceAll_LeavesOnlyTheNewScreen()
        {
            var stack = new ScreenStack();
            stack.Push(_hangar);
            stack.Push(_shop);
            var results = new FakeScreen();
            ScreenNavigationUseCase.ReplaceAll(stack, results);
            Assert.AreEqual(1, stack.Count);
            Assert.AreSame(results, stack.Top);
        }

        [Test]
        public void Ask_ShowsTheQuestion_AndEscAnswersNo()
        {
            ScreenNavigationUseCase.Ask(_flow, "main.quit_title", "main.quit_text", "main.quit_yes", Record);
            AssertAskedThenNo();
        }

        [Test]
        public void AskText_ShowsTheQuestion_AndEscAnswersNo()
        {
            ScreenNavigationUseCase.AskText(_flow, "hangar.buy_title", "Buy it?", "hangar.shop.buy", Record);
            AssertAskedThenNo();
        }

        [Test]
        public void CoverGame_PausesOnce_TurnsGameplayOff_FreesTheCursor()
        {
            Assert.IsTrue(ScreenNavigationUseCase.CoverGame(_input, _pause, false));
            Assert.IsTrue(ScreenNavigationUseCase.CoverGame(_input, _pause, true));
            Assert.AreEqual(1, _pause.Pauses);
            Assert.IsFalse(_input.Gameplay);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
        }

        [Test]
        public void CoverGame_WithoutAPause_OnlyTakesTheInput()
        {
            Assert.IsFalse(ScreenNavigationUseCase.CoverGame(_input, null, false));
            Assert.IsFalse(_input.Gameplay);
        }

        [Test]
        public void UncoverGame_ReleasesAHeldPause_AndGivesGameplayBackWhenAsked()
        {
            _input.Gameplay = false;
            Assert.IsFalse(ScreenNavigationUseCase.UncoverGame(_input, _pause, false, false, CursorLockMode.None, true));
            Assert.AreEqual(0, _pause.Resumes);
            Assert.IsFalse(_input.Gameplay);

            Assert.IsFalse(ScreenNavigationUseCase.UncoverGame(_input, _pause, true, true, CursorLockMode.None, true));
            Assert.AreEqual(1, _pause.Resumes);
            Assert.IsTrue(_input.Gameplay);
        }

        private void Record(bool yes) => _answers.Add(yes ? "yes" : "no");

        private void AssertAskedThenNo()
        {
            Assert.AreSame(_dialog, _flow.Stack.Top);
            _flow.Back();
            CollectionAssert.AreEqual(new[] { "no" }, _answers);
        }
    }
}
