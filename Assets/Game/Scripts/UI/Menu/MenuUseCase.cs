using System;
using ScreenNavigation;

namespace Game
{
    /// <summary>The 3D hangar's framing a menu screen asks for.</summary>
    public enum MenuStageView { Keep, Menu, Hangar }

    /// <summary>
    /// The main menu's moves between screens behind <see cref="MenuFlow"/>: opening a screen (or going back to it),
    /// Back and an overlay's own close, the screen the game flow asked to come back to, the hangar's framing, the
    /// Yes/No questions and the purchase's text and sound. Nothing moves while the game flow loads a scene (busy).
    /// </summary>
    public static class MenuUseCase
    {
        /// <summary>
        /// Pushes the screen, or, when it is already in the stack (hangar → shop → … ), pops back to it: the stack
        /// does not take one screen twice.
        /// </summary>
        public static void Open(ScreenFlow flow, bool busy, IScreen screen)
        {
            if (busy)
                return;

            ScreenStack stack = flow.Stack;
            if (!stack.Contains(screen))
            {
                flow.Push(screen);
                return;
            }

            while (!ReferenceEquals(stack.Top, screen))
                stack.Pop();
        }

        /// <summary>Esc or a Back button: the flow's Back.</summary>
        public static void Back(ScreenFlow flow, bool busy)
        {
            if (!busy)
                flow.Back();
        }

        /// <summary>An overlay's own close button: pops it with the Close sound (the Esc path plays the flow's Back).</summary>
        public static void Close(ScreenFlow flow, bool busy)
        {
            if (!busy && flow.Stack.Pop())
                AppServices.UiSounds.Play(UiSound.Close);
        }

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

        /// <summary>Asks before a new game wipes the save.</summary>
        public static void AskNewGame(ScreenFlow flow, Action<bool> answer) =>
            flow.Ask(UiStrings.Get("hangar.new_game_title"), UiStrings.Get("hangar.new_game_text"),
                UiStrings.Get("hangar.new_game_yes"), UiStrings.Get("common.cancel"), answer);

        /// <summary>Asks before quitting the game.</summary>
        public static void AskQuit(ScreenFlow flow, Action<bool> answer) =>
            flow.Ask(UiStrings.Get("main.quit_title"), UiStrings.Get("main.quit_text"), UiStrings.Get("main.quit_yes"),
                UiStrings.Get("common.cancel"), answer);

        /// <summary>Asks before a purchase, with the text from <see cref="BuyQuestion"/>.</summary>
        public static void AskBuy(ScreenFlow flow, string text, Action<bool> answer) =>
            flow.Ask(UiStrings.Get("hangar.buy_title"), text, UiStrings.Get("hangar.shop.buy"), UiStrings.Get("common.cancel"),
                answer);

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
