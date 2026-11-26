using Atomic.Elements;
using Atomic.Entities;

namespace Game
{
    /// <summary>AppContext keys of the interface strings (UiStrings).</summary>
    [EntityExtensionsAPI]
    public static partial class UiContextAPI
    {
        /// <summary>The interface language and the missing keys already warned about.</summary>
        public static readonly ValueKey<IAppContext, UiLanguageState> UiLanguage = new(nameof(UiLanguage));

        /// <summary>Raised after the language changed: static labels refresh themselves (UiLocalizedText).</summary>
        public static readonly ValueKey<IAppContext, IEvent> LanguageChangedEvent = new(nameof(LanguageChangedEvent));
    }
}
