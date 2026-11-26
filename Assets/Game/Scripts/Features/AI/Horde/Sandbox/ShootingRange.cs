using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The shooting range (the user: a scene to tune hits on zombies and the shots' effects): a horde of crawlers that
    /// do not move (speed 0, no riders, no damage to the tank), standing at random spots and random distances in a strip
    /// ahead of this object (its forward). A killed one is replaced after <see cref="_respawnDelay"/> at a new random spot.
    /// R reshuffles them all (no deaths); the «Враги» tab of the debug panel sets how many and how far.
    /// Scene: Assets/Game/Scenes/Test/ShootingRange.unity (ShootingRangeSceneBuilder).
    /// </summary>
    // usecase-ok: a test scene's harness (standing zombies to shoot at), no game rules: it only sets the horde up and respawns it.
    public sealed class ShootingRange : MonoBehaviour
    {
        private const string TAB = WorldDebugCommands.ENEMIES;
        private const int SPAWN_TRIES = 16;

        [Tooltip("Zombies standing on the range at once.")]
        [SerializeField] private int _count = 12;

        [Tooltip("Nearest and farthest distance ahead of the range's origin, m.")]
        [SerializeField] private float _near = 10f;

        [SerializeField] private float _far = 55f;

        [Tooltip("Half the strip's width, m.")]
        [SerializeField] private float _halfWidth = 14f;

        [Tooltip("Zombies stand at least this far apart, m.")]
        [SerializeField] private float _gap = 1.6f;

        [Tooltip("A killed one is replaced after this, s.")]
        [SerializeField] private float _respawnDelay = 1.5f;

        [Tooltip("Map corners (XZ) the horde's grid covers.")]
        [SerializeField] private Vector2 _mapMin = new(-40f, -40f);

        [SerializeField] private Vector2 _mapMax = new(40f, 40f);

        private HordeBehaviour _horde;
        private HordeSimulation _frozen;
        private Unity.Mathematics.Random _random;
        private float3[] _spots;
        private int _spotCount;
        private int _spotNext;
        private float _timer;
        private bool _filled;
        private DebugEntry[] _entries;

        private void Start()
        {
            var config = Resources.Load<SandboxHordeConfig>(SandboxHordeConfig.RESOURCE);
            if (config == null || config.art == null)
            {
                Debug.LogWarning("ShootingRange: no Resources/SandboxHordeConfig with the horde art: no zombies.");
                enabled = false;
                return;
            }

            // A copy of the sandbox horde's options: the same zombies, but standing still and harmless.
            var options = JsonUtility.FromJson<HordeOptions>(JsonUtility.ToJson(config.horde ?? new HordeOptions()));
            options.population = 0;
            options.crawlShare = 0f;
            options.tankDamageScale = 0f;
            options.corpseLie = 4f;
            options.mapMin = _mapMin;
            options.mapMax = _mapMax;
            options.riders.enabled = false;
            options.crawler.speed = 0f;
            options.spitter.speed = 0f;
            options.brute.speed = 0f;
            options.spitter.shotDamage = 0f;

            HordeInstaller installer = HordeSpawn.CreateInScene(config.art, options);
            installer.gameObject.name = "[ShootingRangeHorde]";
            _horde = installer.Behaviour;
            if (_horde == null)
            {
                enabled = false;
                return;
            }

            // A laser sight on the cannon, to see where we shoot (as in the sandbox).
            installer.gameObject.AddComponent<TankLaserSight>();

            _random = new Unity.Mathematics.Random((uint)System.Environment.TickCount | 1u);
            _spots = new float3[256];
            RegisterDebug();
        }

        private void OnDestroy()
        {
            if (_entries == null)
                return;
            foreach (DebugEntry entry in _entries)
                DebugPanelRegistry.Remove(entry);
            _entries = null;
        }

        private void Update() // perf-ok: one object in a test scene only
        {
            if (_horde?.Grid == null)
                return;
            Freeze();

            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                Reshuffle();

            int missing = _count - _horde.AliveCount;
            if (missing <= 0)
            {
                _timer = _respawnDelay;
                _filled = true;
                return;
            }

            // The first fill at once, then a killed one comes back after the delay.
            if (_filled)
            {
                _timer -= Time.deltaTime;
                if (_timer > 0f)
                    return;
            }

            for (int i = 0; i < missing; i++)
                SpawnOne();
            _timer = _respawnDelay;
            _filled = true;
        }

        /// <summary>
        /// Speed 0 for every kind in the simulation's own table: the horde sets the crawler's speed from the run clip
        /// whatever the options say. Again whenever the horde makes a new simulation (a grid rebuild).
        /// </summary>
        private void Freeze()
        {
            HordeSimulation simulation = _horde.Simulation;
            if (simulation == null || ReferenceEquals(simulation, _frozen))
                return;
            _horde.CompleteFrame();
            for (int row = 0; row < HordeKinds.COUNT; row++)
            {
                HordeKind kind = simulation.GetKind(row);
                kind.Speed = 0f;
                kind.ClimbSpeed = 0f;
                simulation.SetKind(row, kind);
            }

            _frozen = simulation;
        }

        /// <summary>All of them away (no deaths) and a new random set.</summary>
        public void Reshuffle()
        {
            if (_horde == null)
                return;
            _horde.ResetForArena();
            _spotCount = 0;
            _spotNext = 0;
            _filled = false;
        }

        private bool SpawnOne()
        {
            HordeNavGrid grid = _horde.Grid;
            Transform origin = transform;
            Vector3 forward = Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float near = math.min(_near, _far);
            float far = math.max(_near, _far);

            for (int attempt = 0; attempt < SPAWN_TRIES; attempt++)
            {
                float distance = _random.NextFloat(near, far);
                float side = _random.NextFloat(-_halfWidth, _halfWidth);
                var at = (float3)(origin.position + forward * distance + right * side);
                if (at.x < _mapMin.x + 1f || at.x > _mapMax.x - 1f || at.z < _mapMin.y + 1f || at.z > _mapMax.y - 1f)
                    continue;
                if (TooClose(at))
                    continue;
                float h = grid.HeightAt(at);
                if (float.IsNaN(h))
                    continue;
                at.y = h;
                if (!_horde.SpawnWalking(at))
                    return false;
                Remember(at);
                return true;
            }

            return false;
        }

        /// <summary>The last spots used (they stand still, so a spot stays taken until it is reused).</summary>
        private bool TooClose(float3 at)
        {
            float gap2 = _gap * _gap;
            int n = math.min(_spotCount, math.min(_count, _spots.Length));
            for (int i = 0; i < n; i++)
            {
                int k = (_spotNext - 1 - i + _spots.Length) % _spots.Length;
                if (math.distancesq(_spots[k].xz, at.xz) < gap2)
                    return true;
            }

            return false;
        }

        private void Remember(float3 at)
        {
            _spots[_spotNext] = at;
            _spotNext = (_spotNext + 1) % _spots.Length;
            _spotCount = math.min(_spotCount + 1, _spots.Length);
        }

        private void RegisterDebug()
        {
            _entries = new[]
            {
                DebugPanelRegistry.AddInfo(TAB, () => $"Тир: мишеней {_horde?.AliveCount ?? 0} из {_count}, {_near:0}–{_far:0} м. R — перемешать.", 1),
                DebugPanelRegistry.AddSlider(TAB, "Тир: мишеней", 1f, 200f, () => _count, v => _count = Mathf.RoundToInt(v), 2),
                DebugPanelRegistry.AddSlider(TAB, "Тир: ближе всего, м", 3f, 70f, () => _near, v => _near = v, 3),
                DebugPanelRegistry.AddSlider(TAB, "Тир: дальше всего, м", 5f, 75f, () => _far, v => _far = v, 4),
                DebugPanelRegistry.AddSlider(TAB, "Тир: ширина полосы, м", 1f, 38f, () => _halfWidth * 2f, v => _halfWidth = v * 0.5f, 5),
                DebugPanelRegistry.AddButton(TAB, "Тир: перемешать (R)", Reshuffle, 6)
            };
        }

        private void OnDrawGizmosSelected()
        {
            Transform origin = transform;
            Vector3 forward = Vector3.ProjectOnPlane(origin.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.5f)
                return;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 a = origin.position + forward * _near - right * _halfWidth;
            Vector3 b = origin.position + forward * _near + right * _halfWidth;
            Vector3 c = origin.position + forward * _far + right * _halfWidth;
            Vector3 d = origin.position + forward * _far - right * _halfWidth;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(b, c);
            Gizmos.DrawLine(c, d);
            Gizmos.DrawLine(d, a);
        }
    }
}
