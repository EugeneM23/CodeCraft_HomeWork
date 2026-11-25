using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// The player's controls off the Input System: the Tank map of the game's GameControls (keys rebound in
    /// the settings). While a menu covers the battle the map is off and everything reads as released. Look
    /// is the mouse delta scaled like the old "Mouse X/Y" axes, times the player's sensitivity.
    /// </summary>
    public sealed class InputSystemPlayerInput : IPlayerInput
    {
        // The old Input Manager's "Mouse X/Y" sensitivity: keeps the camera's turn speed meaning what it meant.
        private const float LEGACY_AXIS_SCALE = 0.1f;

        private static GameControls.TankActions Tank => AppServices.Input.Controls.Tank;

        /// <summary>
        /// Prototype: the keys are taken by something else (the spider driven from the debug panel, SpiderPilot) — the
        /// tank gets no drive, boost, fire, special or look until it is handed back.
        /// </summary>
        public static bool TankHandedOff { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => TankHandedOff = false;

        public Vector2 Drive => TankHandedOff ? Vector2.zero : Tank.Drive.ReadValue<Vector2>();
        public bool Boost => !TankHandedOff && Tank.Boost.IsPressed();
        public bool FireMain => !TankHandedOff && Tank.FireMain.IsPressed();
        public bool FireSecondary => !TankHandedOff && Tank.FireSecondary.IsPressed();
        public Vector2 Pointer => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        public Vector2 Look => TankHandedOff ? Vector2.zero : Tank.Look.ReadValue<Vector2>() * (LEGACY_AXIS_SCALE * AppServices.Input.LookSensitivity);
        public bool ResetLookPressed => Tank.ResetCamera.WasPressedThisFrame();
        public bool FreeCursorPressed => Tank.Pause.WasPressedThisFrame();
        public bool HoldCursorPressed => Tank.FireMain.WasPressedThisFrame() || Tank.FireSecondary.WasPressedThisFrame();
        public bool SpecialPressed => !TankHandedOff && Tank.Special.WasPressedThisFrame();
    }
}
