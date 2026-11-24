using System;
using ScreenNavigation;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A screen's show and hide played by the UI pack's own Animator Controller (Interface Apocalypse HUD): the
    /// generic event fade for windows, the HUD's corner slide-in, the level-up pop for the skill choice. The
    /// prefab builder gives the screen the child names the pack's clips animate ("Content", "ScreenSpace/Top
    /// Left"…). Input opens at ShowReadyAt seconds, before the clip's idle tail; the Animator sleeps after each clip.
    /// </summary>
    [RequireComponent(typeof(UiPackAnimator))]
    public sealed class UiPackScreenTransition : ScreenTransition
    {
        [Tooltip("State of the pack's controller played on show")]
        [SerializeField] private string _showState = "In";
        [Tooltip("State played on hide")]
        [SerializeField] private string _hideState = "Out";
        [Tooltip("Seconds after which a shown screen takes input (the pack's In clips idle after their motion)")]
        [SerializeField] private float _showReadyAt = 0.35f;

        private UiPackAnimator _player;

        private UiPackAnimator Player => _player != null ? _player : _player = GetComponent<UiPackAnimator>();

        public override void Play(bool show, Action done) =>
            Player.Play(show ? _showState : _hideState, done, show ? _showReadyAt : -1f);
    }
}
