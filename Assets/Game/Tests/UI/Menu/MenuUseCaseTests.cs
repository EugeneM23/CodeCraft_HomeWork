using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ScreenNavigation;
using TMPro;
using UnityEngine;

namespace Game.Tests
{
    public sealed class MenuUseCaseTests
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

        private readonly List<string> _asked = new();
        private GameObject _dialogObject;
        private ConfirmDialog _dialog;
        private ScreenFlow _flow;
        private FakeScreen _main;
        private FakeScreen _hangar;
        private FakeScreen _shop;

        [SetUp]
        public void SetUp()
        {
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
        }

        [TearDown]
        public void TearDown()
        {
            _flow.Dispose();
            Object.DestroyImmediate(_dialogObject);
        }

        [Test]
        public void Open_PushesANewScreen()
        {
            MenuUseCase.Open(_flow, false, _hangar);
            Assert.AreSame(_hangar, _flow.Stack.Top);
        }

        [Test]
        public void Open_AScreenAlreadyInTheStack_PopsBackToIt()
        {
            MenuUseCase.Open(_flow, false, _hangar);
            MenuUseCase.Open(_flow, false, _shop);
            MenuUseCase.Open(_flow, false, _hangar);
            Assert.AreSame(_hangar, _flow.Stack.Top);
            Assert.AreEqual(2, _flow.Stack.Count);
        }

        [Test]
        public void Open_WhileBusy_DoesNothing()
        {
            MenuUseCase.Open(_flow, true, _hangar);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void Back_GoesBack_UnlessBusy()
        {
            MenuUseCase.Open(_flow, false, _hangar);
            MenuUseCase.Back(_flow, true);
            Assert.AreSame(_hangar, _flow.Stack.Top);
            MenuUseCase.Back(_flow, false);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void Close_PopsTheOverlay_UnlessBusy()
        {
            MenuUseCase.Open(_flow, false, _shop);
            MenuUseCase.Close(_flow, true);
            Assert.AreSame(_shop, _flow.Stack.Top);
            MenuUseCase.Close(_flow, false);
            Assert.AreSame(_main, _flow.Stack.Top);
        }

        [Test]
        public void RequestedScreen_HangarOrChapterSelectOrNone()
        {
            Assert.AreSame(_hangar, MenuUseCase.RequestedScreen(MenuScreens.HANGAR, _hangar, _shop));
            Assert.AreSame(_shop, MenuUseCase.RequestedScreen(MenuScreens.CHAPTER_SELECT, _hangar, _shop));
            Assert.IsNull(MenuUseCase.RequestedScreen(null, _hangar, _shop));
            Assert.IsNull(MenuUseCase.RequestedScreen("Other", _hangar, _shop));
        }

        [Test]
        public void StageView_HangarScreensFrameTheHangar_TheDialogKeepsTheFraming()
        {
            var slot = new FakeScreen();
            var upgrade = new FakeScreen();
            Assert.AreEqual(MenuStageView.Hangar, MenuUseCase.StageView(_hangar, _dialog, _hangar, slot, upgrade));
            Assert.AreEqual(MenuStageView.Hangar, MenuUseCase.StageView(slot, _dialog, _hangar, slot, upgrade));
            Assert.AreEqual(MenuStageView.Hangar, MenuUseCase.StageView(upgrade, _dialog, _hangar, slot, upgrade));
            Assert.AreEqual(MenuStageView.Menu, MenuUseCase.StageView(_main, _dialog, _hangar, slot, upgrade));
            Assert.AreEqual(MenuStageView.Keep, MenuUseCase.StageView(_dialog, _dialog, _hangar, slot, upgrade));
        }

        [Test]
        public void AskNewGame_ShowsTheQuestion_AndPassesTheAnswerOn() =>
            AssertAsks(answer => MenuUseCase.AskNewGame(_flow, answer));

        [Test]
        public void AskQuit_ShowsTheQuestion_AndPassesTheAnswerOn() =>
            AssertAsks(answer => MenuUseCase.AskQuit(_flow, answer));

        [Test]
        public void AskBuy_ShowsTheQuestion_AndPassesTheAnswerOn() =>
            AssertAsks(answer => MenuUseCase.AskBuy(_flow, "text", answer));

        [Test]
        public void BuyQuestion_NamesTheModuleAndWhatIsLeft()
        {
            string marksOnly = MenuUseCase.BuyQuestion("Gun", 300, 0, 1000, 5);
            StringAssert.Contains("Gun", marksOnly);
            StringAssert.Contains("700", marksOnly);

            string both = MenuUseCase.BuyQuestion("Gun", 300, 2, 1000, 5);
            StringAssert.Contains("700", both);
            StringAssert.Contains("3", both);
        }

        [Test]
        public void PurchaseSound_DoneOrError()
        {
            Assert.AreEqual(UiSound.Purchase, MenuUseCase.PurchaseSound(PurchaseResult.Done));
            Assert.AreEqual(UiSound.Error, MenuUseCase.PurchaseSound(PurchaseResult.NotEnoughMarks));
        }

        // The dialog is on top; Esc (Back) answers No.
        private void AssertAsks(System.Action<System.Action<bool>> ask)
        {
            _asked.Clear();
            ask(yes => _asked.Add(yes ? "yes" : "no"));
            Assert.AreSame(_dialog, _flow.Stack.Top);
            _flow.Back();
            CollectionAssert.AreEqual(new[] { "no" }, _asked);
        }
    }
}
