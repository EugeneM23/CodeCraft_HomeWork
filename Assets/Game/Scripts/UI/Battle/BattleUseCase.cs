using ScreenNavigation;

namespace Game
{
    /// <summary>
    /// The battle UI's own rules: when Esc opens the pause or goes back (one press does one thing), when the game may
    /// go on back on the bare HUD, the skill choice's click and the sound of the run's end. Moving between screens and
    /// covering the game are <see cref="ScreenNavigationUseCase"/>.
    /// </summary>
    public static class BattleUseCase
    {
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

        /// <summary>The sound of the run's end.</summary>
        public static UiSound ResultSound(bool victory) => victory ? UiSound.Victory : UiSound.Defeat;
    }
}
