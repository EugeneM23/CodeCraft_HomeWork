using Game.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// A light rain over the sandbox (the user): the voxel rain (VoxelRain) thinned out - fewer, fainter drops - and
    /// without its own gloom, the mood (SandboxAtmosphere) already sets the light. On from the start; N turns it off and on.
    /// None by day (SandboxDaylight): it comes back with the night as N last left it.
    /// </summary>
    public sealed class SandboxRain : MonoBehaviour
    {
        private const int DROPS = 225;   // the user: halved twice more
        private const float FALL = 11f;
        private static readonly Color DROP = new(0.7f, 0.75f, 0.82f, 0.22f);
        private static readonly Color SPLASH = new(0.75f, 0.8f, 0.88f, 0.35f);

        private VoxelRain _rain;
        private bool _wanted = true;   // N's choice; the day hides the rain without changing it

        /// <summary>It is raining now (N on and not the day).</summary>
        public bool Raining => _rain != null && _rain.enabled;

        private void Start()
        {
            GameObject go = new("SandboxRain");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            _rain = go.AddComponent<VoxelRain>();
            _rain.Configure(DROPS, DROP, SPLASH, FALL, 1f);
            go.SetActive(true);
        }

        private void Update() // perf-ok: only the N key, read every frame and under the pause; the rain ticks itself (VoxelRain)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.nKey.wasPressedThisFrame)
                _wanted = !_wanted;
            bool on = _wanted && !SandboxDaylight.Day;
            if (_rain != null && _rain.enabled != on)
                _rain.enabled = on;
        }
    }
}
