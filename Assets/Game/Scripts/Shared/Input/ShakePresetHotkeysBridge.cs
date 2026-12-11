using Atomic.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// Unity → camera bridge for tuning: F1, F2, F3, F4 pick the camera's shake preset by its place in the config's
    /// list. Read straight from the keyboard: these are tuning keys, not the player's controls.
    /// </summary>
    public sealed class ShakePresetHotkeysBridge : MonoBehaviour
    {
        [SerializeField] private MonoEntity _camera;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f1Key.wasPressedThisFrame)
                CameraShakeUseCase.SelectPreset(_camera, 0);
            else if (keyboard.f2Key.wasPressedThisFrame)
                CameraShakeUseCase.SelectPreset(_camera, 1);
            else if (keyboard.f3Key.wasPressedThisFrame)
                CameraShakeUseCase.SelectPreset(_camera, 2);
            else if (keyboard.f4Key.wasPressedThisFrame)
                CameraShakeUseCase.SelectPreset(_camera, 3);
        }
    }
}
