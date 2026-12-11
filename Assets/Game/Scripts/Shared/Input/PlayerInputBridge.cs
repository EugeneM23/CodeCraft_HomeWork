using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// The Unity-to-entities bridge for the player's controls. Every frame it reads the Input System:
    /// - move turns into a world direction by the camera's yaw;
    /// - the buttons and the mouse go to the character's and the camera's input values.
    /// The cursor is locked while playing: Esc frees it, a click takes it back.
    /// </summary>
    public sealed class PlayerInputBridge : MonoBehaviour
    {
        [SerializeField] private MonoEntity _character;
        [SerializeField] private MonoEntity _camera;
        [SerializeField] private InputActionReference _move;
        [SerializeField] private InputActionReference _look;
        [SerializeField] private InputActionReference _jump;
        [SerializeField] private InputActionReference _sprint;
        [SerializeField] private InputActionReference _crouch;
        [SerializeField] private InputActionReference _attack;

        private IVariable<Vector3> _moveInput;
        private IVariable<bool> _sprintInput;
        private IVariable<bool> _crouchInput;
        private IVariable<Vector2> _lookInput;
        private IVariable<float> _cameraYaw;

        private void OnEnable()
        {
            SetActionsEnabled(true);
            LockCursor(true);
        }

        private void OnDisable()
        {
            SetActionsEnabled(false);
            LockCursor(false);
        }

        private void Start()
        {
            _moveInput = _character.GetMoveInput();
            _sprintInput = _character.GetSprintInput();
            _crouchInput = _character.GetCrouchInput();
            _lookInput = _camera.GetLookInput();
            _cameraYaw = _camera.GetCameraYaw();
        }

        private void Update()
        {
            // A click that only takes the cursor back is not an attack.
            bool playing = Cursor.lockState == CursorLockMode.Locked;
            UpdateCursor();
            if (playing && _attack != null && _attack.action.WasPressedThisFrame())
                CharacterAttackUseCase.RequestAttack(_character);
            _moveInput.Value = LocomotionUseCase.ToWorldDirection(_move.action.ReadValue<Vector2>(), _cameraYaw.Value);
            _sprintInput.Value = _sprint.action.IsPressed();
            _crouchInput.Value = _crouch.action.IsPressed();
            if (_jump.action.WasPressedThisFrame())
                JumpUseCase.RequestJump(_character);
            if (Cursor.lockState == CursorLockMode.Locked)
                _lookInput.Value += _look.action.ReadValue<Vector2>();
        }

        private static void UpdateCursor()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                LockCursor(false);
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                LockCursor(true);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void SetActionsEnabled(bool enabled)
        {
            SetEnabled(_move, enabled);
            SetEnabled(_look, enabled);
            SetEnabled(_jump, enabled);
            SetEnabled(_sprint, enabled);
            SetEnabled(_crouch, enabled);
            SetEnabled(_attack, enabled);
        }

        private static void SetEnabled(InputActionReference reference, bool enabled)
        {
            if (reference == null || reference.action == null)
                return;
            if (enabled)
                reference.action.Enable();
            else
                reference.action.Disable();
        }
    }
}
