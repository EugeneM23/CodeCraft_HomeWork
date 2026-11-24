using UnityEngine;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// A button in the Interface Apocalypse HUD look: its colour tint drives the highlight (the pack's grunge
    /// border, hidden at rest, yellow on hover and selection), the label group dims when disabled, and hover,
    /// selection and press play the pack's icon-button pop (AC_Button_Icon_Generic scales the "ICON" child) once,
    /// with the Animator asleep in between. Still a Button for every screen that wires one.
    /// </summary>
    public sealed class UiPackButton : Button
    {
        private const float DISABLED_ALPHA = 0.35f;

        [Tooltip("The label and icon group the pack's clip scales; dimmed when the button is disabled")]
        [SerializeField] private CanvasGroup _content;
        [Tooltip("Plays the pack's pop; empty — no motion")]
        [SerializeField] private UiPackAnimator _motion;

        private SelectionState _shown = SelectionState.Normal;

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);

            if (_content != null)
                _content.alpha = state == SelectionState.Disabled ? DISABLED_ALPHA : 1f;

            SelectionState previous = _shown;
            _shown = state;
            if (instant || _motion == null || !Application.isPlaying || state == previous)
                return;
            if (state == SelectionState.Pressed)
                _motion.Play("Pressed");
            else if ((state == SelectionState.Highlighted || state == SelectionState.Selected) &&
                     previous != SelectionState.Highlighted && previous != SelectionState.Selected &&
                     previous != SelectionState.Pressed)
                _motion.Play("Highlighted");
        }
    }
}
