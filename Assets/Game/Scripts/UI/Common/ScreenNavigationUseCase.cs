using System;
using ScreenNavigation;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Moves between screens for every screen owner (MenuFlow, BattleFlow, the debug panel): open or go back to a
    /// screen, Back, an overlay's own close, a Yes/No question, a screen in place of all others, and a screen covering
    /// the game (gameplay input off, cursor free, the game paused when a pause is given) and uncovering it. Nothing
    /// moves while the game flow loads a scene (busy).
    /// </summary>
    public static class ScreenNavigationUseCase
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

        /// <summary>The screen is the only one in the stack (the bare HUD, say).</summary>
        public static bool IsOnly(ScreenStack stack, IScreen screen) => stack.Count == 1 && ReferenceEquals(stack.Top, screen);

        /// <summary>The screen takes the place of all others: everything over the root goes, then the root is replaced.</summary>
        public static void ReplaceAll(ScreenStack stack, IScreen screen)
        {
            while (stack.Count > 1)
                stack.Pop();
            stack.Replace(screen);
        }

        /// <summary>A Yes/No question from UiStrings keys; «No» is common.cancel. Esc counts as No.</summary>
        public static void Ask(ScreenFlow flow, string titleKey, string textKey, string yesKey, Action<bool> answer) =>
            AskText(flow, titleKey, UiStrings.Get(textKey), yesKey, answer);

        /// <summary>A Yes/No question whose text is already made (a price, a name in it).</summary>
        public static void AskText(ScreenFlow flow, string titleKey, string text, string yesKey, Action<bool> answer) =>
            flow.Ask(UiStrings.Get(titleKey), text, UiStrings.Get(yesKey), UiStrings.Get("common.cancel"), answer);

        /// <summary>
        /// A screen covers the game: the gameplay maps go off (the mouse clicks the screen, not the cannon), the cursor
        /// is free and, when a pause is given, the game stands (once). Returns the paused state now.
        /// </summary>
        public static bool CoverGame(IGameInput input, IPauseService pause, bool paused)
        {
            if (pause != null && !paused)
            {
                pause.Pause();
                paused = true;
            }

            input.SetGameplayEnabled(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return paused;
        }

        /// <summary>
        /// The game is uncovered: a pause it held is released, the gameplay maps go back on when asked and the cursor
        /// takes the given state. Returns the paused state now (false when a pause was given).
        /// </summary>
        public static bool UncoverGame(IGameInput input, IPauseService pause, bool paused, bool gameplay,
            CursorLockMode cursor, bool cursorVisible)
        {
            if (pause != null && paused)
            {
                pause.Resume();
                paused = false;
            }

            if (gameplay)
                input.SetGameplayEnabled(true);
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
            return paused;
        }
    }
}
