using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game
{
    /// <summary>
    /// One line of the key table: the action's name, its key on a button and a reset button. A click on the key
    /// waits for a new one (PerformInteractiveRebinding); Esc cancels. While it waits every map of the asset is
    /// off, so the key pressed does not also click the menu or fire the tank. Conflicts are solved by the tab.
    /// </summary>
    public sealed class RebindRow : MonoBehaviour
    {
        private const float FLASH_SECONDS = 0.8f;
        private const string WAITING_TEXT = "…";

        /// <summary>The key changed (a rebind finished or the row was reset); the string is the key it had before.</summary>
        public event Action<RebindRow, string> Rebound;

        /// <summary>A rebind started on this row.</summary>
        public event Action<RebindRow> RebindStarted;

        /// <summary>The rebind ended, by a key or by Esc.</summary>
        public event Action<RebindRow> RebindEnded;

        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Button _keyButton;
        [SerializeField] private TMP_Text _keyText;
        [SerializeField] private Button _resetButton;

        private InputAction _action;
        private int _bindingIndex = -1;
        private InputActionRebindingExtensions.RebindingOperation _operation;
        private bool[] _mapsWereEnabled;
        private string _pathBefore;
        private Color _backgroundColor;
        private float _flashLeft;

        public InputAction Action => _action;
        public int BindingIndex => _bindingIndex;
        public string Label => _label.text;
        public bool IsRebinding => _operation != null;

        public void Setup(string label, InputAction action, int bindingIndex)
        {
            _label.text = label;
            _action = action;
            _bindingIndex = bindingIndex;
            if (_background != null)
                _backgroundColor = _background.color;
            Refresh();
        }

        public void Refresh()
        {
            if (!KeyRebindUseCase.CanEdit(_action, _bindingIndex))
                return;

            _keyText.text = KeyNameUseCase.OfBinding(_action, _bindingIndex); // the physical key, not the layout's letter
        }

        /// <summary>Lights the row up for a moment: its key was taken by another row and swapped.</summary>
        public void Flash() => _flashLeft = FLASH_SECONDS;

        public void StartRebind()
        {
            if (_operation != null || !KeyRebindUseCase.CanEdit(_action, _bindingIndex))
                return;

            _pathBefore = _action.bindings[_bindingIndex].effectivePath;
            _mapsWereEnabled = KeyRebindUseCase.DisableMaps(_action.actionMap.asset, _mapsWereEnabled);
            _keyText.text = WAITING_TEXT;

            _operation = KeyRebindUseCase.CreateRebind(_action, _bindingIndex, HandleComplete, HandleCancel);

            RebindStarted?.Invoke(this);
            _operation.Start();
        }

        public void CancelRebind() => _operation?.Cancel();

        /// <summary>Back to the asset's key; the tab then swaps out a row that holds the same key.</summary>
        public void ResetToDefault()
        {
            if (!KeyRebindUseCase.CanEdit(_action, _bindingIndex) || _operation != null)
                return;

            string before = _action.bindings[_bindingIndex].effectivePath;
            _action.RemoveBindingOverride(_bindingIndex);
            Refresh();
            Rebound?.Invoke(this, before);
        }

        private void OnEnable()
        {
            _keyButton.onClick.AddListener(StartRebind);
            _resetButton.onClick.AddListener(ResetToDefault);
        }

        private void OnDisable()
        {
            _keyButton.onClick.RemoveListener(StartRebind);
            _resetButton.onClick.RemoveListener(ResetToDefault);
            CancelRebind();
            StopFlash();
        }

        private void Update() // perf-ok: ticks during pause (settings menu row flash)
        {
            if (_flashLeft <= 0f || _background == null)
                return;

            _flashLeft -= Time.unscaledDeltaTime;
            if (_flashLeft <= 0f)
            {
                StopFlash();
                return;
            }
            _background.color = KeyRebindUseCase.FlashColor(_backgroundColor, UiStyle.Accent, _flashLeft, FLASH_SECONDS);
        }

        private void HandleComplete(InputActionRebindingExtensions.RebindingOperation operation)
        {
            string before = _pathBefore;
            Finish();
            Rebound?.Invoke(this, before);
        }

        private void HandleCancel(InputActionRebindingExtensions.RebindingOperation operation) => Finish();

        private void Finish()
        {
            _operation?.Dispose();
            _operation = null;
            KeyRebindUseCase.RestoreMaps(_action.actionMap.asset, _mapsWereEnabled);
            Refresh();
            RebindEnded?.Invoke(this);
        }

        private void StopFlash()
        {
            _flashLeft = 0f;
            if (_background != null && _action != null)
                _background.color = _backgroundColor;
        }
    }
}
