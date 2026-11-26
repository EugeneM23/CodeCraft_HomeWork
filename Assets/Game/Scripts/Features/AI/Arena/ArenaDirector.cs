using System;
using Atomic.Entities;
using Unity.Profiling;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The arena director (GDD §13, AI milestone-1 spec §3): a behaviour of the level's AI entity, ticked by its world
    /// (the GameLoop: pause and the skill choice stop it). Sends an arena's <see cref="ArenaWaves"/> out of its burrows:
    /// <list type="bullet">
    /// <item>a wave joins the queue when its delay (from the end of the lull) is up — <see cref="AIEventsUseCase.WaveStarted"/>;</item>
    /// <item>the queue empties while live enemies are under 70 % of the live limit, then refills up to the limit
    /// (live: the horde's, the big one included);</item>
    /// <item>each monster comes out of the burrow farthest from the tank of those at least 15 m from it, never two
    /// emerging from one burrow at a time; the first monster of a burrow opens it (its crater, its sound);</item>
    /// <item>health and damage × <see cref="Strength"/>: the run's EnemyStrength, or the chapter's multiplier
    /// × (1 + 0.06·(arena − 1)) without a run;</item>
    /// <item>EliteRegax entries are the horde's big kind (<see cref="HordeKinds.BRUTE"/>): a monster like the others;</item>
    /// <item>every wave out and nothing alive: the arena is cleared once — <c>IRunService.MarkArenaCleared</c>
    /// with a run, <see cref="AIEventsUseCase.ArenaCleared"/> without.</item>
    /// </list>
    /// While an arena runs it is the level's <see cref="IArenaReinforcements"/> (<see cref="AIAPI.ArenaReinforcements"/>):
    /// summoned monsters come out of the burrows nearest the given point, over the limit if need be.
    /// <para>
    /// With a run in the GameContext it follows it, in the contract's order: the arena service's Built (inside Build)
    /// rebuilds the grid over the new arena and clears the horde, ArenaStarted clears the horde, FightStarted starts the
    /// waves of that arena from <see cref="Table"/> (the run's lull is the lull) — rebuilding the grid only for an arena
    /// whose Built was missed, or over a stand-in arena round the tank when there is no arena service. Without a run
    /// (sandbox, tests, bench) <see cref="Begin"/> does all of it with a lull of its own.
    /// </para>
    /// No managed allocations per frame (an arena's start allocates its queue).
    /// </summary>
    public sealed class ArenaDirector : IEntityInit, IEntityDispose, IEntityTick, IArenaReinforcements
    {
        public const float LULL = 2f;
        public const float MIN_BURROW_DISTANCE = 15f;
        public const float REFILL_SHARE = 0.7f;
        public const float ARENA_STRENGTH_STEP = 0.06f;
        public const int DEFAULT_LIVE_LIMIT = 40;
        /// <summary>Seconds between two summoned monsters.</summary>
        public const float SUMMON_INTERVAL = 0.15f;
        private const int MAX_SUMMONS = 128;
        /// <summary>Burrows of the stand-in arena made when a run fights without an arena service.</summary>
        private const int FALLBACK_BURROWS = 12;
        private const float FALLBACK_SIZE = 40f;
        private const float BIND_INTERVAL = 1f;

        private static readonly ProfilerMarker TickMarker = new("Horde.Director");

        private readonly SummonRequest[] _summons = new SummonRequest[MAX_SUMMONS];

        private IEntity _entity;
        private IRunService _run;
        private IArenaService _arenaService;
        private ArenaServiceBurrows _serviceBurrows;
        private IArenaHorde _horde;

        private ArenaWaves _waves;
        private IArenaBurrows _burrows;
        private EnemyKind[] _queue = new EnemyKind[64];
        private bool[] _opened = Array.Empty<bool>();
        private float[] _busyUntil = Array.Empty<float>();
        private int _queueHead;
        private int _queueTail;
        private int _summonHead;
        private int _summonCount;
        private int _nextWave;
        private float _clock;
        private float _lull;
        private float _interval;
        private float _releaseTimer;
        private float _summonTimer;
        private bool _refilling;
        private bool _running;
        private bool _cleared;
        private bool _warnedNoWaves;
        private float _bindTimer;
        /// <summary>The arena plan the grid was last rebuilt over (null: none yet).</summary>
        private ArenaPlan _appliedPlan;
        /// <summary>Bumped by every arena start: a wave's listeners may start another arena or stop this one.</summary>
        private int _arenaSerial;

        private struct SummonRequest
        {
            public EnemyKind Kind;
            public Vector3 Near;
        }

        public ArenaDirector(ArenaWavesTable table = null) => Table = table;

        /// <summary>The waves of a run's arenas by number (used when the run starts a fight).</summary>
        public ArenaWavesTable Table { get; set; }

        /// <summary>The horde to spawn into; null: the level's (<see cref="HordeAPI.LevelHorde"/>).</summary>
        public IArenaHorde Horde
        {
            get => _horde ?? (_entity != null && _entity.TryGetLevelHorde(out IArenaHorde h) ? h : null);
            set => _horde = value;
        }

        /// <summary>Follows the run and the arena service of the GameContext (off in tests without a scene).</summary>
        public bool UseGameContext { get; set; } = true;

        /// <summary>
        /// Where the director's own signals go (AIEventsUseCase.WaveStarted, ArenaCleared); null: the scene's GameContext
        /// while <see cref="UseGameContext"/>, else nowhere.
        /// </summary>
        public IGameContext Signals { get; set; }

        public bool IsRunning => _running;

        /// <summary>The arena running (1-based), 0 before the first.</summary>
        public int ArenaNumber { get; private set; }

        /// <summary>Health and damage multiplier of this arena's enemies.</summary>
        public float Strength { get; private set; } = 1f;

        public int LiveLimit => ArenaWaveUseCase.LiveLimit(_waves);

        /// <summary>Waves started so far.</summary>
        public int WavesStarted => _nextWave;

        /// <summary>Enemies of started waves still waiting to come out.</summary>
        public int Queued => _queueTail - _queueHead;

        /// <summary>Summoned monsters still waiting to come out.</summary>
        public int SummonsQueued => _summonCount;

        /// <summary>Live enemies as the limit counts them.</summary>
        public int Live => Horde?.AliveCount ?? 0;

        public bool IsCleared => _cleared;

        public IArenaBurrows Burrows => _burrows;

        public void Init(IEntity entity)
        {
            _entity = entity;
            BindServices();
        }

        public void Dispose(IEntity entity)
        {
            if (_run != null)
            {
                _run.ArenaStarted -= OnRunArenaStarted;
                _run.FightStarted -= OnRunFightStarted;
            }

            if (_arenaService != null)
                _arenaService.Built -= OnArenaBuilt;
            _run = null;
            _arenaService = null;
            End();
            _entity = null;
        }

        // ------------------------------------------------------------------ arena

        /// <summary>
        /// Starts arena <paramref name="arenaIndex"/> (1-based) without a run: the level grid is rebuilt over the arena,
        /// the horde cleared, then after a <see cref="LULL"/> the waves come; strength = the waves' chapter multiplier
        /// × (1 + 0.06·(arena − 1)).
        /// </summary>
        public void Begin(int arenaIndex, ArenaWaves waves, IArenaBurrows layout)
        {
            ResetForArena(layout?.Bounds);
            StartArena(arenaIndex, waves, layout, LULL, ArenaWaveUseCase.Strength(waves, arenaIndex));
        }

        /// <summary>
        /// Stops the arena and clears the stage: the level grid is read again (moved over <paramref name="area"/> when
        /// given), the horde loses every monster, shot and corpse.
        /// </summary>
        public void ResetForArena(Bounds? area = null)
        {
            End();
            if (_entity != null && _entity.TryGetLevelNavigation(out LevelNav nav) && nav != null)
                nav.Rebuild(area);
            Horde?.ResetForArena();
        }

        /// <summary>Stops sending monsters (those out stay) and takes the reinforcements door off the level.</summary>
        public void End()
        {
            _running = false;
            _queueHead = _queueTail = 0;
            _summonHead = _summonCount = 0;
            if (_entity != null && _entity.TryGetArenaReinforcements(out IArenaReinforcements door) && ReferenceEquals(door, this))
                _entity.DelArenaReinforcements();
        }

        /// <summary>Monsters outside the waves (the elite's roar): out of the burrows nearest <paramref name="near"/>, over the limit if need be.</summary>
        public void Summon(EnemyKind kind, int count, Vector3 near)
        {
            if (!_running || kind == EnemyKind.EliteRegax || kind == EnemyKind.Boss)
                return;
            for (int i = 0; i < count && _summonCount < MAX_SUMMONS; i++)
            {
                _summons[(_summonHead + _summonCount) % MAX_SUMMONS] = new SummonRequest { Kind = kind, Near = near };
                _summonCount++;
            }
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            using (TickMarker.Auto())
            {
                _bindTimer -= deltaTime;
                BindServices();
                if (!_running)
                    return;

                _clock += deltaTime;
                if (_clock < _lull)
                    return;

                float fight = _clock - _lull;
                ArenaWave[] waves = _waves != null ? _waves.waves : null;
                int waveCount = waves?.Length ?? 0;
                int serial = _arenaSerial;
                while (ArenaWaveUseCase.IsWaveDue(waves, waveCount, _nextWave, fight))
                {
                    StartWave(waves[_nextWave], _nextWave++);
                    if (!_running || serial != _arenaSerial)
                        return; // a listener of the wave stopped this arena or started another
                }

                IArenaHorde horde = Horde;
                bool hasTank = TryGetTank(out Vector3 tank);
                ReleaseSummons(horde, deltaTime);
                ReleaseQueue(horde, hasTank, tank, deltaTime);

                if (!_cleared && ArenaWaveUseCase.IsCleared(_nextWave, waveCount, Queued, _summonCount, horde))
                {
                    _cleared = true;
                    End();
                    if (_run != null)
                        _run.MarkArenaCleared();
                    else
                        AIEventsUseCase.RaiseArenaCleared(SignalsContext());
                }
            }
        }

        // ------------------------------------------------------------------ steps

        private void StartArena(int arenaIndex, ArenaWaves waves, IArenaBurrows burrows, float lull, float strength)
        {
            End();
            _arenaSerial++;
            ArenaNumber = arenaIndex;
            Strength = strength;
            _waves = waves;
            _burrows = burrows;
            _lull = lull;
            _clock = 0f;
            _nextWave = 0;
            _releaseTimer = 0f;
            _summonTimer = 0f;
            _interval = 0.35f;
            _refilling = true;
            _cleared = false;

            int total = waves != null ? waves.TotalCount : 0;
            int capacity = ArenaWaveUseCase.QueueCapacity(_queue.Length, total);
            if (capacity != _queue.Length)
                _queue = new EnemyKind[capacity];
            int burrowCount = burrows?.BurrowPoints?.Count ?? 0;
            if (_opened.Length != burrowCount)
            {
                _opened = new bool[burrowCount];
                _busyUntil = new float[burrowCount];
            }

            ArenaBurrowUseCase.CloseAll(_opened, _busyUntil, burrowCount);

            if (waves == null && !_warnedNoWaves)
            {
                _warnedNoWaves = true;
                Debug.LogWarning("ArenaDirector: no waves for arena " + arenaIndex + "; it clears once nothing is alive.");
            }

            if (_entity != null)
                _entity.SetArenaReinforcements(this);
            _running = true;
        }

        private void StartWave(ArenaWave wave, int index)
        {
            if (wave != null)
            {
                _interval = ArenaWaveUseCase.SpawnInterval(wave);
                ArenaWaveUseCase.Enqueue(wave, _queue, ref _queueTail);
            }

            AIEventsUseCase.RaiseWaveStarted(SignalsContext(), index);
            Horde?.WaveStarted();
        }

        private void ReleaseQueue(IArenaHorde horde, bool hasTank, Vector3 tank, float deltaTime)
        {
            int live = Live;
            int limit = LiveLimit;
            _refilling = ArenaWaveUseCase.Refill(_refilling, live, limit);

            TimerUseCase.Pace(ref _releaseTimer, deltaTime);
            while (_queueHead < _queueTail && _refilling && TimerUseCase.IsDue(_releaseTimer))
            {
                EnemyKind kind = _queue[_queueHead];
                int burrow = ArenaBurrowUseCase.PickFar(_burrows?.BurrowPoints, _busyUntil, _clock, hasTank, tank);
                if (burrow < 0)
                    break;
                if (!ArenaBurrowUseCase.TryEmerge(horde, _burrows, _opened, _busyUntil, _clock, kind, burrow, Strength, out bool unsupported)
                    && !unsupported)
                    break; // the horde is full: try again next frame
                _queueHead++;
                if (unsupported)
                    continue;
                TimerUseCase.Rearm(ref _releaseTimer, _interval);
                if (++live >= limit)
                    _refilling = false;
            }

            TimerUseCase.DropBacklog(ref _releaseTimer); // waiting (limit, burrows) does not save up a burst
        }

        private void ReleaseSummons(IArenaHorde horde, float deltaTime)
        {
            TimerUseCase.Pace(ref _summonTimer, deltaTime);
            while (_summonCount > 0 && TimerUseCase.IsDue(_summonTimer))
            {
                SummonRequest s = _summons[_summonHead];
                int burrow = ArenaBurrowUseCase.PickNear(_burrows?.BurrowPoints, _busyUntil, _clock, s.Near);
                if (burrow < 0)
                    break;
                if (!ArenaBurrowUseCase.TryEmerge(horde, _burrows, _opened, _busyUntil, _clock, s.Kind, burrow, Strength, out bool unsupported)
                    && !unsupported)
                    break;
                _summonHead = (_summonHead + 1) % MAX_SUMMONS;
                _summonCount--;
                TimerUseCase.Rearm(ref _summonTimer, SUMMON_INTERVAL);
            }

            TimerUseCase.DropBacklog(ref _summonTimer);
        }

        private bool TryGetTank(out Vector3 position)
        {
            position = default;
            if (_entity == null || !_entity.TryGetPlayerVehicle(out PlayerTank tank) || tank?.Transform == null)
                return false;
            position = tank.Transform.position;
            return true;
        }

        // ------------------------------------------------------------------ the run, the arena, the deaths

        // A wave starts or the arena clears a few times a level: the scene's context is looked up then.
        private IGameContext SignalsContext() =>
            Signals ?? (UseGameContext && GameContext.TryGetInstance(out GameContext context) ? context : null);

        /// <summary>Hooks up to the run and the arena service as soon as the GameContext has them.</summary>
        private void BindServices()
        {
            if (!UseGameContext || (_run != null && _arenaService != null))
                return;
            // Looked for at most once a second until found (a scene search while the context is missing).
            if (_bindTimer > 0f)
                return;
            _bindTimer = BIND_INTERVAL;
            if (!GameContext.TryGetInstance(out GameContext context) || context == null)
                return;

            context.TryGetRun(out IRunService run);
            context.TryGetArena(out IArenaService arena);
            Bind(run, arena);
        }

        /// <summary>
        /// Hooks up to <paramref name="run"/> and <paramref name="arena"/> (either may be null; one already bound is kept).
        /// The GameContext's are found by the tick; tests and tools pass their own.
        /// </summary>
        public void Bind(IRunService run, IArenaService arena)
        {
            if (_run == null && run != null)
            {
                _run = run;
                _run.ArenaStarted += OnRunArenaStarted;
                _run.FightStarted += OnRunFightStarted;
            }

            if (_arenaService == null && arena != null)
            {
                _arenaService = arena;
                _serviceBurrows = new ArenaServiceBurrows(arena);
                _arenaService.Built += OnArenaBuilt;
            }

            // Bound late, in the middle of a fight: join it.
            if (_run != null && !_running && _run.State == RunState.Fight && _run.ArenaNumber > 0 && ArenaNumber != _run.ArenaNumber)
                OnRunFightStarted(_run.ArenaNumber);
        }

        /// <summary>
        /// The contract's order is Built (inside the arena's Build) → ArenaStarted → FightStarted: the grid was rebuilt
        /// over the new arena already, so this only stops the old arena and clears the horde. Without an arena service
        /// the grid is rebuilt at FightStarted, over the stand-in arena round the tank.
        /// </summary>
        private void OnRunArenaStarted(int number)
        {
            End();
            Horde?.ResetForArena();
        }

        private void OnArenaBuilt(ArenaPlan plan)
        {
            ResetForArena(_arenaService.Bounds);
            _appliedPlan = plan;
        }

        private void OnRunFightStarted(int number)
        {
            // The arena was built before this director heard of the service (its first arena): the grid moves over it
            // now. An arena whose Built was heard is not rebuilt again (a sync rebuild is a hitch at the fight's start).
            if (_arenaService != null && _arenaService.IsBuilt && !ReferenceEquals(_appliedPlan, _arenaService.Plan))
            {
                ResetForArena(_arenaService.Bounds);
                _appliedPlan = _arenaService.Plan;
            }

            IArenaBurrows burrows = _serviceBurrows;
            if (burrows == null)
            {
                // No arena service: a stand-in arena round the tank, the grid rebuilt over it first (its burrows stand
                // on the new grid's ground).
                TryGetTank(out Vector3 tank);
                Bounds area = ArenaBurrowUseCase.StandInArea(tank, FALLBACK_SIZE);
                ResetForArena(area);
                GroundOf(out Func<Vector3, float> ground);
                burrows = new EdgeBurrowsLayout(area, FALLBACK_BURROWS, ground);
            }

            StartArena(number, Table != null ? Table.For(number) : null, burrows, 0f, _run.EnemyStrength);
        }

        private void GroundOf(out Func<Vector3, float> ground)
        {
            ground = null;
            if (_entity != null && _entity.TryGetLevelNavigation(out LevelNav nav) && nav != null)
            {
                Game.Horde.HordeNavGrid grid = nav.Grid;
                ground = p => grid.HeightAt(p);
            }
        }
    }
}
