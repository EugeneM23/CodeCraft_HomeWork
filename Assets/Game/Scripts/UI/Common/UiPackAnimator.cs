using System;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Plays one state of a UI pack Animator Controller on unscaled time (menus run while the game is paused) and
    /// puts the Animator to sleep when the clip has played: an Animator left running rewrites its UI properties
    /// every frame and dirties the canvas. The last pose stays (keepAnimatorStateOnDisable). Done is called once
    /// the clip has played through, or earlier at DoneAt seconds when given (a screen takes input before its
    /// long tail ends); a new Play drops the old done.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class UiPackAnimator : MonoBehaviour
    {
        private Animator _animator;
        private int _state;
        private float _time;
        private float _length;
        private float _doneAt;
        private Action _done;
        private bool _playing;

        private Animator Animator
        {
            get
            {
                if (_animator != null)
                    return _animator;
                _animator = GetComponent<Animator>();
                _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                _animator.keepAnimatorStateOnDisable = true;
                return _animator;
            }
        }

        public bool IsPlaying => _playing;

        private void Awake()
        {
            if (!_playing)
                Animator.enabled = false;
        }

        private void OnDisable()
        {
            // A switched-off object has no frames to finish on: end at once, so the caller is never stuck.
            if (_playing)
                Finish();
        }

        /// <summary>Plays the state from its start; done (optional) at its end or at doneAt seconds.</summary>
        public void Play(string state, Action done = null, float doneAt = -1f)
        {
            Animator animator = Animator;
            _done = done;
            _state = Animator.StringToHash(state);
            if (!animator.HasState(0, _state) || !isActiveAndEnabled)
            {
                Finish();
                return;
            }

            animator.enabled = true;
            animator.Play(_state, 0, 0f);
            animator.Update(0f); // the first frame now: no flash of the old pose
            _length = Mathf.Max(0.01f, animator.GetCurrentAnimatorStateInfo(0).length);
            _doneAt = doneAt >= 0f ? Mathf.Min(doneAt, _length) : _length;
            _time = 0f;
            _playing = true;
        }

        private void Update()
        {
            if (!_playing)
                return;

            _time += Time.unscaledDeltaTime;
            if (_done != null && _time >= _doneAt)
            {
                Action done = _done;
                _done = null;
                done();
            }
            if (_time >= _length)
                Finish();
        }

        private void Finish()
        {
            _playing = false;
            if (_animator != null && _animator.enabled)
            {
                // Land exactly on the last frame before sleeping.
                if (_animator.isActiveAndEnabled)
                {
                    _animator.Play(_state, 0, 1f);
                    _animator.Update(0f);
                }
                _animator.enabled = false;
            }
            Action done = _done;
            _done = null;
            done?.Invoke();
        }
    }
}
