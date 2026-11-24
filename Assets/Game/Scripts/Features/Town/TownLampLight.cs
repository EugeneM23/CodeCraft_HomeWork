using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The light in a town lamp's glass (SandboxAtmosphere puts it there at night): it goes out when the lamp is
    /// broken — its voxel body gone or lost a good part of itself to a shell or a tank.
    /// </summary>
    public sealed class TownLampLight : MonoBehaviour
    {
        private const float CHECK_EVERY = 0.5f;
        private const float BROKEN_SHARE = 0.85f;

        private Light _light;
        private TownProp _lamp;
        private int _whole;
        private float _next;

        public void Init(Light light, TownProp lamp)
        {
            _light = light;
            _lamp = lamp;
        }

        private void Update() // perf-ok: prototype, a cheap check twice a second per lamp
        {
            if (Time.time < _next)
                return;
            _next = Time.time + CHECK_EVERY;
            VoxelBody body = _lamp != null ? _lamp.Body : null;
            if (body != null && _whole == 0)
                _whole = body.SolidCount;
            if (_lamp == null || (_whole > 0 && (body == null || body.SolidCount < _whole * BROKEN_SHARE)))
            {
                _light.enabled = false;
                enabled = false;
            }
        }
    }
}
