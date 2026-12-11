using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Shows the camera's shake preset by name for a moment after it changes, and a hint of the keys.
    /// A view only: it reads the camera's ShakePreset and draws a label.
    /// </summary>
    public sealed class ShakePresetLabelView : MonoBehaviour
    {
        [SerializeField] private MonoEntity _camera;
        [Tooltip("How long the preset's name stays on screen after a change, s.")]
        [SerializeField, Min(0)] private float _showSeconds = 2.5f;

        private IReactiveVariable<CameraShakeConfig> _preset;
        private float _shownUntil;
        private GUIStyle _style;

        private void Start()
        {
            _preset = _camera.GetShakePreset();
            _preset.OnEvent += OnPresetChanged;
            _shownUntil = Time.unscaledTime + _showSeconds;
        }

        private void OnDestroy()
        {
            if (_preset != null)
                _preset.OnEvent -= OnPresetChanged;
        }

        private void OnPresetChanged(CameraShakeConfig preset) => _shownUntil = Time.unscaledTime + _showSeconds;

        private void OnGUI()
        {
            if (_preset == null || Time.unscaledTime > _shownUntil)
                return;

            _style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            string name = _preset.Value != null ? _preset.Value.name : "none";
            GUI.Label(new Rect(20f, 20f, 900f, 40f), $"Camera shake: {name}   (F1–F4)", _style);
        }
    }
}
