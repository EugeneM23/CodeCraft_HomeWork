using System.Collections.Generic;
using Atomic.Elements;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Every interface string by key (UiStringTable) in the current language. Screens fetch a text once (Awake,
    /// Open, a click), never per frame; static labels follow LanguageChanged through UiLocalizedText.
    /// A missing key comes back as "[key]" with one warning per key.
    /// The language, the keys already warned about and LanguageChanged are the AppContext's (UiContextAPI), made on
    /// first use: each Play starts in English with fresh warnings and listeners. Without the app (a sandbox Play
    /// outside the catalog, tests) the interface is in English and a missing key warns each time it is fetched.
    /// </summary>
    public static class UiStrings
    {
        /// <summary>The app's interface language: English without the app.</summary>
        public static UiLanguage Language
        {
            get => LanguageOf(App());
            set => SetLanguage(App(), value);
        }

        public static string Get(string key) => Get(App(), key);

        /// <summary>Whether the current language's table has this key.</summary>
        public static bool Has(string key) => key != null && UiStringTable.For(LanguageOf(App())).ContainsKey(key);

        /// <summary><paramref name="app"/>'s interface language; English without one.</summary>
        public static UiLanguage LanguageOf(IAppContext app) =>
            app != null && app.TryGetUiLanguage(out UiLanguageState state) ? state.Language : UiLanguage.English;

        /// <summary>Raised after the language of <paramref name="app"/> changed: static labels refresh themselves.</summary>
        public static IEvent LanguageChanged(IAppContext app) =>
            ContextValueUseCase.GetOrAdd(app, UiContextAPI.LanguageChangedEvent, static () => new Atomic.Elements.Event());

        /// <summary>Sets <paramref name="app"/>'s language; a change raises LanguageChanged. Nothing without the app.</summary>
        public static void SetLanguage(IAppContext app, UiLanguage language)
        {
            if (app == null)
                return;

            UiLanguageState state = State(app);
            if (state.Language == language)
                return;

            state.Language = language;
            LanguageChanged(app).Invoke();
        }

        /// <summary>The text of <paramref name="key"/> in <paramref name="app"/>'s language, "[key]" if it has none.</summary>
        public static string Get(IAppContext app, string key)
        {
            UiLanguage language = LanguageOf(app);
            if (key != null && UiStringTable.For(language).TryGetValue(key, out string text))
                return text;

            if (app == null || State(app).Reported.Add(key ?? string.Empty))
                Debug.LogWarning($"[UiStrings] No text for key '{key}' in {language}");
            return "[" + key + "]";
        }

        private static UiLanguageState State(IAppContext app) =>
            ContextValueUseCase.GetOrAdd(app, UiContextAPI.UiLanguage, static () => new UiLanguageState());

        // The app if it is up (AppContext.TryGet searches the scenes only while there is none).
        private static IAppContext App() => AppContext.TryGet(out AppContext app) ? app : null;
    }

    /// <summary>The app's interface language and the keys already warned about (UiStrings).</summary>
    public sealed class UiLanguageState
    {
        public UiLanguage Language = UiLanguage.English;
        public readonly HashSet<string> Reported = new();
    }
}
