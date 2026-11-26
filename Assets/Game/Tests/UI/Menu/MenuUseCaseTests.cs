using NUnit.Framework;
using ScreenNavigation;

namespace Game.Tests
{
    public sealed class MenuUseCaseTests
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

        private readonly FakeScreen _main = new();
        private readonly FakeScreen _hangar = new();
        private readonly FakeScreen _chapters = new();
        private readonly FakeScreen _dialog = new();

        [Test]
        public void RequestedScreen_HangarOrChapterSelectOrNone()
        {
            Assert.AreSame(_hangar, MenuUseCase.RequestedScreen(MenuScreens.HANGAR, _hangar, _chapters));
            Assert.AreSame(_chapters, MenuUseCase.RequestedScreen(MenuScreens.CHAPTER_SELECT, _hangar, _chapters));
            Assert.IsNull(MenuUseCase.RequestedScreen(null, _hangar, _chapters));
            Assert.IsNull(MenuUseCase.RequestedScreen("Other", _hangar, _chapters));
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
        public void BuyQuestion_NamesTheModuleAndWhatIsLeft()
        {
            string marksOnly = MenuUseCase.BuyQuestion("Gun", 300, 0, 1000, 5);
            StringAssert.Contains("Gun", marksOnly);
            StringAssert.Contains("700", marksOnly);

            string both = MenuUseCase.BuyQuestion("Gun", 300, 2, 1000, 5);
            StringAssert.Contains("700", both);
        }

        [Test]
        public void PurchaseSound_DoneOrError()
        {
            Assert.AreEqual(UiSound.Purchase, MenuUseCase.PurchaseSound(PurchaseResult.Done));
            Assert.AreEqual(UiSound.Error, MenuUseCase.PurchaseSound(PurchaseResult.NotEnoughMarks));
        }
    }
}
