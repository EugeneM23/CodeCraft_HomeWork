using ScreenNavigation;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The battle UI's rules behind <see cref="BattleFlow"/>: when Esc opens the pause or goes back (one press does one
    /// thing), when the player is back on the bare HUD, stopping and resuming the game around the screens over the
    /// HUD, the skill choice's click, and the run results in place of the HUD.
    /// </summary>
    public static class BattleUseCase
    {
        /// <summary>Only the HUD is in the stack.</summary>
        public static bool IsBareHud(ScreenStack stack, IScreen hud) => stack.Count == 1 && ReferenceEquals(stack.Top, hud);

        /// <summary>
        /// Tank.Pause opens the pause only from the bare HUD of a running battle, and not in the frame the pause closed
        /// (the Esc that closed it must not reopen it).
        /// </summary>
        public static bool CanOpenPause(bool busy, bool finished, bool onBareHud, int frame, int pauseClosedFrame) =>
            !busy && !finished && onBareHud && frame != pauseClosedFrame;

        /// <summary>UI.Cancel goes back only when the HUD is not on top, and not in the frame the pause opened.</summary>
        public static bool CanCancel(bool busy, bool hudOnTop, int frame, int pauseOpenedFrame) =>
            !busy && !hudOnTop && frame != pauseOpenedFrame;

        /// <summary>The stack changed to the bare HUD while the game stood: the battle may go on (or the next offer shows).</summary>
        public static bool IsBackOnHud(bool finished, bool onBareHud, bool gameStopped) => !finished && onBareHud && gameStopped;

        /// <summary>A card of the skill choice counts only while the choice is on top.</summary>
        public static bool CanChooseSkill(bool busy, IScreen top, IScreen skillChoice) => !busy && ReferenceEquals(top, skillChoice);

        /// <summary>
        /// Something covers the HUD: the game pauses (once), the gameplay maps go off and the cursor is free. Returns
        /// the new stopped state (true).
        /// </summary>
        public static bool StopGame(bool gameStopped, IPauseService pause, IGameInput input)
        {
            if (!gameStopped)
                pause.Pause();
            input.SetGameplayEnabled(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return true;
        }

        /// <summary>Back on the bare HUD: the game runs, the tank drives, the cursor is locked. Returns the new stopped state (false).</summary>
        public static bool ResumeGame(bool gameStopped, IPauseService pause, IGameInput input)
        {
            if (gameStopped)
                pause.Resume();
            input.SetGameplayEnabled(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            return false;
        }

        /// <summary>Leaving the level: the player's pause, the game-wide input and the cursor must not stay taken.</summary>
        public static void ReleaseGame(bool gameStopped, IPauseService pause, IGameInput input)
        {
            if (gameStopped)
                pause.Resume();
            input.SetGameplayEnabled(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>The run results take the HUD's place: everything over the HUD goes, then the HUD is replaced.</summary>
        public static void ShowInPlaceOfHud(ScreenStack stack, IScreen results)
        {
            while (stack.Count > 1)
                stack.Pop();
            stack.Replace(results);
        }

        /// <summary>The sound of the run's end.</summary>
        public static UiSound ResultSound(bool victory) => victory ? UiSound.Victory : UiSound.Defeat;
    }
}
