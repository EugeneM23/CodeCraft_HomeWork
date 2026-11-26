using System.Collections.Generic;
using Atomic.Entities;
using Game.Horde;
using Unity.Mathematics;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The sandbox's live horde, on the horde entity next to <see cref="HordeBehaviour"/>: keeps the level grid over the
    /// whole sandbox map, releases a group of crawlers on open ground a short drive from the tank (they rise out of the
    /// ground, come at the tank and leap on it, HordeRiders), and a new group <see cref="SandboxHordeConfig.respawnDelay"/>
    /// after the last one is wiped out. Off (<see cref="SandboxHorde.Enabled"/>): the horde is cleared without deaths and
    /// nothing comes. The rules are <see cref="HordeGroupUseCase"/>'s and <see cref="HordeMapUseCase"/>'s. No allocations per frame.
    /// </summary>
    public sealed class SandboxHordeBehaviour : IEntityInit, IEntityTick, IEntityDispose
    {
        private readonly SandboxHordeConfig _config;
        private readonly HordeBehaviour _horde;
        private readonly List<float> _heights = new(25);
        private Unity.Mathematics.Random _random = new(0x5A9D80u);
        private float _timer;
        private bool _wasOn = true;
        private HouseZombies _houses;
        private readonly IGameContext _game;   // keeps it while it lives (AIContextAPI.SandboxHorde); null: none
        private DebugEntry[] _debug;           // its lines on the debug panel, gone with it

        /// <summary>The houses' zombies (HouseZombies): their stocks and streams.</summary>
        public HouseZombies Houses => _houses;

        public SandboxHordeBehaviour(SandboxHordeConfig config, HordeBehaviour horde, IGameContext game)
        {
            _config = config;
            _horde = horde;
            _game = game;
        }

        /// <summary>Its lines on the debug panel (SandboxHorde.Create): taken off when it goes.</summary>
        public void Own(DebugEntry[] debug) => _debug = debug;

        public HordeBehaviour Horde => _horde;

        public SandboxHordeConfig Config => _config;

        /// <summary>Monsters of the sandbox horde alive (asked-for ones included).</summary>
        public int Alive => _horde.AliveCount;

        /// <summary>Seconds until the next group, or -1 while one is still alive (or the horde is off).</summary>
        public float NextGroupIn => !SandboxHorde.Enabled || _horde.AliveCount > 0 ? -1f : math.max(_timer, 0f);

        /// <summary>Groups released so far.</summary>
        public int Groups { get; private set; }

        /// <summary>How many times the level grid was moved back over the map.</summary>
        public int NavRestores { get; private set; }

        // The context is there and not destroyed (it may go first when the scene unloads).
        private bool HasGame() => _game != null && !(_game is UnityEngine.Object unity && unity == null);

        public void Init(IEntity entity)
        {
            _timer = _config.firstDelay;
            _houses = new HouseZombies(_horde);
            if (HasGame())
                _game.SetSandboxHorde(this);
        }

        public void Dispose(IEntity entity)
        {
            _houses?.Dispose();
            if (HasGame() && _game.TryGetSandboxHorde(out SandboxHordeBehaviour kept) && ReferenceEquals(kept, this))
                _game.DelSandboxHorde();
            if (_debug != null)
                foreach (DebugEntry line in _debug)
                    DebugPanelRegistry.Remove(line);
            _debug = null;
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            KeepGridOverMap();

            if (!SandboxHorde.Enabled)
            {
                if (_wasOn)
                {
                    _horde.ResetForArena(); // gone at once, no deaths: no experience for switching it off
                    _wasOn = false;
                }

                _timer = _config.firstDelay;
                return;
            }

            _wasOn = true;
            _houses?.Tick(deltaTime);

            // The test hotkey (the user): H releases a group (SandboxHordeConfig.groupSize) at once.
            UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
                SpawnGroup();

            // Groups on their own only with SandboxHorde.AutoGroups (off by default: the crowd comes on H).
            if (SandboxHorde.AutoGroups && HordeGroupUseCase.CountDown(ref _timer, _horde.AliveCount, _config.respawnDelay, deltaTime))
                SpawnGroup();
        }

        /// <summary>Releases a group now (the debug panel), whatever is alive.</summary>
        public int SpawnGroup()
        {
            _timer = _config.respawnDelay;
            HordeNavGrid grid = _horde.Grid;
            if (grid == null)
                return 0;

            float3 centre = HordeGroupUseCase.SpawnCentre(_config.spawnCenter);
            float baseHeight = HordeGroupUseCase.GroundHeight(grid, centre, _config.spawnRadius, _heights);
            int spawned = HordeGroupUseCase.SpawnGroup(_horde, grid, _horde.FlowField, centre, baseHeight, _config.spawnRadius,
                HordeGroupUseCase.MAX_RISE, HordeGroupUseCase.SPAWN_TRIES, SandboxHorde.GroupSize, ref _random);
            if (spawned > 0)
                Groups++;
            return spawned;
        }

        /// <summary>
        /// The run's arena director moves the level grid over its arena (in the sandbox a 40 m square in the town's
        /// middle), which leaves the tank's start off the grid: the crowd then stops at the grid's edge. Moved back over
        /// the whole map when that happens (a load-time rebuild; the horde is cleared with it).
        /// </summary>
        private void KeepGridOverMap()
        {
            IEntity level = _horde.Level;
            if (level == null || !level.TryGetLevelNavigation(out LevelNav nav) || nav == null || !nav.IsBuilt)
                return;
            if (HordeMapUseCase.CoversMap(nav.Grid.Settings, _config.mapMin, _config.mapMax))
                return;
            nav.Rebuild(HordeMapUseCase.MapBounds(_config.mapMin, _config.mapMax, _config.groundBottom, _config.groundTop), 0f);
            NavRestores++;
        }
    }
}
