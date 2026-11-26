using Atomic.Entities;
using Game.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// VoxelSandbox: the Sandbox/Plough key (M) switches the tank's plough preset; the HUD shows which. The presets are
    /// the tank entity's (TankAPI.PloughPresets, TankPloughUseCase).
    /// </summary>
    public sealed class VoxelSandboxPloughSwitch : MonoBehaviour
    {
        [Tooltip("The scene's tank: its entity's plough presets are switched.")]
        [SerializeField] private TankInstaller _tank;

        private IEntity _entity;
        private System.Func<string> _hudLine;
        private string _hudText;
        private TankPloughConfig _shown;

        private void OnEnable()
        {
            _hudLine ??= HudLine;
            VoxelHudLines.Add(_hudLine);
        }

        private void OnDisable() => VoxelHudLines.Remove(_hudLine);

        private void Update() // perf-ok: the sandbox key reads input every frame; one flag check
        {
            if (Tank() != null && AppServices.Input.Controls.Sandbox.Plough.WasPressedThisFrame())
                TankPloughUseCase.NextPreset(_entity);
        }

        // The tank's entity, looked up once off the scene's reference.
        private IEntity Tank()
        {
            if (_entity == null && _tank != null && _tank.TryGetComponent(out MonoEntity entity))
                _entity = entity;
            return _entity;
        }

        // Rebuilt only when the preset changes: no allocation otherwise.
        private string HudLine()
        {
            TankPloughConfig preset = Tank() != null ? TankPloughUseCase.Preset(_entity) : null;
            if (_hudText != null && preset == _shown)
                return _hudText;
            _shown = preset;
            string key = AppServices.Input.Controls.Sandbox.Plough.GetBindingDisplayString();
            _hudText = $"{key} — tank plough preset (now {(preset != null ? preset.DisplayName : "none")})";
            return _hudText;
        }
    }
}
