using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    /// <summary>The interface language and its LanguageChanged are the AppContext's (UiStrings, UiContextAPI), not statics.</summary>
    public sealed class UiLanguageContextTests
    {
        private sealed class TestApp : Entity, IAppContext
        {
        }

        [Test]
        public void AnAppStartsInEnglish_AndWithoutOneItIsEnglish()
        {
            Assert.That(UiStrings.LanguageOf(new TestApp()), Is.EqualTo(UiLanguage.English));
            Assert.That(UiStrings.LanguageOf(null), Is.EqualTo(UiLanguage.English));
            Assert.That(UiStrings.Get(null, "game.title"), Is.EqualTo(UiStringTable.English["game.title"]));
        }

        [Test]
        public void SetLanguage_ChangesTheAppsTexts_AndRaisesLanguageChangedOncePerChange()
        {
            var app = new TestApp();
            int changed = 0;
            using Subscription listener = UiStrings.LanguageChanged(app).Subscribe(() => changed++);

            UiStrings.SetLanguage(app, UiLanguage.Russian);
            UiStrings.SetLanguage(app, UiLanguage.Russian);

            Assert.That(changed, Is.EqualTo(1), "the same language again is no change");
            Assert.That(UiStrings.LanguageOf(app), Is.EqualTo(UiLanguage.Russian));
            Assert.That(UiStrings.Get(app, "game.title"), Is.EqualTo(UiStringTable.Russian["game.title"]));
            Assert.That(UiStrings.LanguageOf(new TestApp()), Is.EqualTo(UiLanguage.English), "another app keeps its own");
        }

        [Test]
        public void SetLanguage_WithoutAnApp_DoesNothing()
        {
            Assert.DoesNotThrow(() => UiStrings.SetLanguage(null, UiLanguage.Russian));
            Assert.That(UiStrings.LanguageOf(null), Is.EqualTo(UiLanguage.English));
        }

        [Test]
        public void AMissingKey_WarnsOncePerApp()
        {
            var app = new TestApp();
            LogAssert.Expect(LogType.Warning, "[UiStrings] No text for key 'tests.missing_once' in English");

            UiStrings.Get(app, "tests.missing_once");
            UiStrings.Get(app, "tests.missing_once");

            LogAssert.NoUnexpectedReceived();
        }
    }
}
