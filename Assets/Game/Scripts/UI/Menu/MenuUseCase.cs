using ScreenNavigation;

namespace Game
{
    /// <summary>The 3D hangar's framing a menu screen asks for.</summary>
    public enum MenuStageView { Keep, Menu, Hangar }

    /// <summary>
    /// The main menu's own rules: the screen the game flow asked to come back to, the 3D hangar's framing for the
    /// screen on top, and the purchase's question and sound. Moving between screens is <see cref="ScreenNavigationUseCase"/>.
    /// </summary>
    public static class MenuUseCase
    {
        /// <summary>The screen the game flow asked the menu to open over the main menu; null for none.</summary>
        public static IScreen RequestedScreen(string requested, IScreen hangar, IScreen chapterSelect)
        {
            if (requested == MenuScreens.HANGAR)
                return hangar;
            return requested == MenuScreens.CHAPTER_SELECT ? chapterSelect : null;
        }

        /// <summary>
        /// The hangar framing for the hangar and its overlays, the menu framing otherwise; the Yes/No dialog keeps the
        /// framing of the screen it sits over.
        /// </summary>
        public static MenuStageView StageView(IScreen top, IScreen dialog, IScreen hangar, IScreen slotAssembly,
            IScreen upgrade)
        {
            if (ReferenceEquals(top, dialog))
                return MenuStageView.Keep;

            bool hangarView = ReferenceEquals(top, hangar) || ReferenceEquals(top, slotAssembly) || ReferenceEquals(top, upgrade);
            return hangarView ? MenuStageView.Hangar : MenuStageView.Menu;
        }

        /// <summary>The purchase question: the module, its price and what is left after it (of both currencies when it costs samples).</summary>
        public static string BuyQuestion(string moduleName, int priceMarks, int priceSamples, int marks, int samples)
        {
            int marksLeft = marks - priceMarks;
            if (priceSamples > 0)
            {
                string both = string.Format(UiStrings.Get("hangar.price_both_format"), priceMarks, priceSamples);
                return string.Format(UiStrings.Get("hangar.buy_text_both_format"), moduleName, both, marksLeft,
                    samples - priceSamples);
            }

            string price = string.Format(UiStrings.Get("hangar.price_marks_format"), priceMarks);
            return string.Format(UiStrings.Get("hangar.buy_text_format"), moduleName, price, marksLeft);
        }

        /// <summary>The purchase's one sound: bought, or refused.</summary>
        public static UiSound PurchaseSound(PurchaseResult result) => result == PurchaseResult.Done ? UiSound.Purchase : UiSound.Error;
    }
}
