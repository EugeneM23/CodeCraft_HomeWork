using Atomic.Elements;
using Atomic.Entities;
using Game.Horde;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde as one Atomic entity: the bridge to its Burst simulation. Owns the flow field to the tank, the crowd
    /// simulation with its kinds (Crawler, Spitter: <see cref="HordeKinds"/>) and the monsters on the tank
    /// (<see cref="HordeRiders"/>); walks the level's shared navigation grid (<see cref="LevelNav"/>, owned by the level AI
    /// entity, which keeps it up to date with the digging). The rules are <see cref="HordeUseCase"/>'s,
    /// <see cref="HordeEliteUseCase"/>'s and <see cref="HordeCorpseUseCase"/>'s; what is seen and heard is the entity's
    /// views (<see cref="HordeRenderView"/>, <see cref="HordeCorpseView"/>, <see cref="HordeGoreView"/>,
    /// <see cref="HordeSoundView"/>), which this behaviour calls in the frame's fixed order: they read the step's arrays,
    /// which only this tick may touch (between Complete and Schedule), and the blood draws from UnityEngine.Random in
    /// that order. Frame: <see cref="CompleteFrame"/> (start of the frame, <see cref="LevelAIEarlyUpdate"/>, before the
    /// grid takes in its new heights) takes the step of the last frame; <see cref="Tick"/> reads the tank, hands out the
    /// deaths (corpses, budgeted blood, kills, <see cref="IEnemyDeaths"/>), the shots (sound, splashes), damages the tank,
    /// spawns what was asked, sounds, draws, and schedules the field and the next step.
    /// <para>
    /// For the arena director it is the level's <see cref="IArenaHorde"/> (<see cref="HordeAPI.LevelHorde"/> on the level
    /// AI entity); for combat an <see cref="IEnemyTargetSource"/> (<see cref="Targets"/>, registered in the level's
    /// <see cref="IEnemyTargets"/> once there is one). Blasts (the GameContext's blasts, <see cref="ExplosionEventsUseCase.Exploded"/>) only shove: blast
    /// damage comes from the weapons through the target source. No managed allocations per frame.
    /// </para>
    /// </summary>
    public sealed class HordeBehaviour : IEntityInit, IEntityDispose, IEntityTick, IArenaHorde
    {
        private const int MAX_PENDING = 32768;

        private static readonly ProfilerMarker TickMarker = new("Horde.Tick");
        private static readonly ProfilerMarker DeathsMarker = new("Horde.Deaths");

        private readonly HordeArtConfig _art;
        private readonly HordeOptions _options;
        private readonly HordeRenderView _renderView;
        private readonly HordeCorpseView _corpseView;
        private readonly HordeGoreView _goreView;
        private readonly HordeSoundView _soundView;
        private readonly HordePendingSpawn[] _pending = new HordePendingSpawn[MAX_PENDING];
        private readonly HordeTargets _targets = new();

        private LevelNav _nav;
        private int _gridGeneration;
        private HordeNavGrid _grid;
        private HordeFlowField _flow;
        private HordeSimulation _simulation;
        private global::AIKit.Crowd.CrowdRuleTable _crowdRules;   // its melee monsters' crowd rules (AI Kit), compiled once
        /// <summary>Monsters on the tank (HordeRiders.cs).</summary>
        private HordeRiders _riders;

        private readonly IGameContext _game;   // keeps the level AI (null: none, tests)
        private IEntity _level;
        private Subscription<Vector3, float> _blasts; // the GameContext's blasts (ExplosionEventsUseCase)
        private IReactiveVariable<int> _alive;
        private IReactiveVariable<int> _kills;
        private IReactiveVariable<int> _population;
        private IEvent<Vector3> _killed;
        private IReactiveVariable<int> _damage;
        private TakeDamageArgs _damageArgs;
        private IEnemyTargets _registeredTargets;
        private int _targetsId = -1;

        private IEntity _tank;
        private Transform _tankTransform;
        private Rigidbody _tankBody;
        private Vector3 _hullCenter;
        private Vector3 _hullHalf;

        private Unity.Mathematics.Random _random;
        private Bounds _worldBounds;
        private float _damageOwed;
        private float _flowTimer;
        private int2 _flowCell = HordeUseCase.NO_CELL;
        private float _groundHeight;
        private int _queuedWave;
        private int _pendingCount;
        private HordeEliteTrack _elite = HordeEliteTrack.None;

        public HordeBehaviour(HordeArtConfig art, HordeOptions options, HordeRenderView renderView, HordeCorpseView corpseView,
            HordeGoreView goreView, HordeSoundView soundView, IGameContext game)
        {
            _art = art;
            _options = options ?? new HordeOptions();
            _renderView = renderView;
            _corpseView = corpseView;
            _goreView = goreView;
            _soundView = soundView;
            _game = game;
        }

        /// <summary>The level's AI entity it works in (null before Init).</summary>
        public IEntity Level => _level;

        public HordeSimulation Simulation => _simulation;
        public HordeNavGrid Grid => _grid;
        public HordeFlowField FlowField => _flow;

        /// <summary>Monsters leaping onto, riding and falling off the tank (null before Init).</summary>
        public HordeRiders Riders => _riders;

        /// <summary>Corpses of the kind row <paramref name="row"/>.</summary>
        public HordeCorpses CorpsesOf(int row) => _corpseView.Of(row);

        /// <summary>The horde for combat's targeting (valid before Init too: an empty horde).</summary>
        public HordeTargets Targets => _targets;

        /// <summary>Crowd shadows (measured separately: off by default).</summary>
        public bool CastShadows
        {
            get => _renderView.CastShadows;
            set => _renderView.CastShadows = value;
        }

        /// <summary>Scale of the monsters' damage to the tank (0: immune).</summary>
        public float TankDamageScale
        {
            get => _options.tankDamageScale;
            set => _options.tankDamageScale = value;
        }

        /// <summary>No speed reaches it: <see cref="HordeUseCase.NO_CRUSH"/> (kept here for <see cref="HordeOptions.ToSettings"/>).</summary>
        public const float NO_CRUSH = HordeUseCase.NO_CRUSH;

        /// <summary>
        /// Horizontal tank speed from which the hull crushes the monsters under it, m/s, as the simulation uses it: the
        /// player's vehicle's own threshold (<see cref="HordeUseCase.CrushSpeedOf"/>), read every frame.
        /// </summary>
        public float CrushSpeed => _simulation != null ? _simulation.Settings.CrushSpeed : NO_CRUSH;

        /// <summary>
        /// Live monsters, the asked-for ones not yet in the crowd and the dead whose deaths are not handed out yet
        /// (the step frees them at the start of the frame, <see cref="HandleDeaths"/> reports them in the tick): an arena
        /// is not cleared before its last deaths are reported.
        /// </summary>
        public int AliveCount => (_simulation?.AliveOrUnreported ?? 0) + _pendingCount;

        public float EmergeSeconds => _options.emergeTime;

        /// <summary>The player's vehicle as held now (no vehicle: a null root).</summary>
        private HordeTankHull Hull => new(_tankTransform, _tankBody, _hullCenter, _hullHalf);

        public void Init(IEntity entity)
        {
            _alive = entity.GetHordeAlive();
            _kills = entity.GetHordeKills();
            _population = entity.GetHordePopulation();
            _killed = entity.GetHordeMonsterKilled();
            _damage = entity.GetDamage();
            _damageArgs = new TakeDamageArgs(entity);
            _random = new Unity.Mathematics.Random(0x5EED1234u);

            // The level's one grid: made here (from the horde's map) only if the level has no AI entity yet.
            var navOptions = new LevelNavOptions
            {
                mapMin = _options.mapMin,
                mapMax = _options.mapMax,
                rayTop = _options.rayTop,
                rayLength = _options.rayLength
            };
            _level = LevelAIUseCase.Ensure(_game, navOptions);
            _nav = _level.GetLevelNavigation();
            BindGrid();
            _riders = new HordeRiders(_options.riders, _art, _options, HordeUseCase.BodyScaleOf(_art));

            _level.SetLevelHorde(this);
            bool inLevel = GameContext.TryGetInstance(out GameContext game);
            _elite.Hud = inLevel ? game : null;
            if (inLevel)
                _blasts = ExplosionEventsUseCase.Exploded(game).Subscribe(OnExploded);
            LevelAIEarlyUpdate.Add(this);
        }

        public void Dispose(IEntity entity)
        {
            _blasts.Dispose();
            _blasts = default;
            LevelAIEarlyUpdate.Remove(this);
            if (_registeredTargets != null)
                _registeredTargets.Unregister(_targetsId);
            _registeredTargets = null;
            _targetsId = -1;
            if (_level != null && _level.TryGetLevelHorde(out IArenaHorde current) && ReferenceEquals(current, this))
                _level.DelLevelHorde();
            _level = null;
            _targets.Simulation = null;
            _simulation?.Dispose();
            _crowdRules?.Dispose();
            _crowdRules = null;
            _flow?.Dispose();
            _riders?.Dispose();
            _riders = null;
            _simulation = null;
            _flow = null;
            _grid = null;
        }

        /// <summary>
        /// The game is paused: the loop does not tick the horde, so nothing would draw it. Draws the crowd as it stood
        /// (the instance buffers keep the last upload), the corpses and the acid, without moving anything.
        /// </summary>
        public void DrawPaused()
        {
            if (_simulation == null)
                return;
            float time = GameTicks.Time;
            for (int k = 0; k < HordeKinds.COUNT; k++)
            {
                _corpseView.DrawPaused(k, _worldBounds, time);
                _renderView.DrawKindPaused(k, _worldBounds);
            }

            _renderView.DrawShotsPaused(_worldBounds);
            _riders?.DrawPaused(_worldBounds);
        }

        /// <summary>
        /// Start of the frame: the jobs of the last frame are taken in (step, flow field). The level's grid takes in its
        /// rays after this (<see cref="LevelAIEarlyUpdate"/>): the step reads the heights on a worker.
        /// </summary>
        public void CompleteFrame()
        {
            if (_simulation == null)
                return;
            _simulation.Complete();
            _flow.Complete();
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            if (_simulation == null)
                return;

            using (TickMarker.Auto())
            {
                CompleteFrame(); // no-op when the early hook already ran
                if (_nav.Generation != _gridGeneration || !ReferenceEquals(_nav.Grid, _grid))
                    ResetForArena(); // the level grid was rebuilt for a new arena
                RegisterTargets();
                ReadTank(out HordeTank tank);
                HordeUseCase.SyncCrushSpeed(_simulation, _tank);
                _riders?.Tick(_simulation, _grid, deltaTime); // before the deaths: it moves its dead off the hull
                HandleDeaths();
                SquashCorpses();
                HordeEliteUseCase.ReportHealth(ref _elite, _simulation, deltaTime);
                HandleShots(deltaTime);
                DamageTank();
                SpawnAsked(tank);
                Show(deltaTime);
                ScheduleStep(tank, deltaTime);
            }
        }

        // ------------------------------------------------------------------ arena

        public bool Spawn(EnemyKind kind, Vector3 at, float healthScale, float damageScale)
        {
            if (!HordeUseCase.CanSpawn(_simulation) || !HordeKinds.TryGetRow(kind, out int row)
                || !QueueSpawn(new HordePendingSpawn { Position = at, Row = row, HealthScale = healthScale, DamageScale = damageScale }))
                return false;
            if (!_simulation.IsRunning)
            {
                ReadTank(out HordeTank tank);
                FlushPending(tank);
            }

            return true;
        }

        /// <summary>
        /// A crawler that walks out at <paramref name="at"/> at once, toward the tank (a house's stream:
        /// HouseZombies), no burrow. False: no room.
        /// </summary>
        public bool SpawnWalking(Vector3 at) =>
            HordeUseCase.CanSpawn(_simulation) && HordeKinds.TryGetRow(EnemyKind.Crawler, out int row)
            && QueueSpawn(new HordePendingSpawn { Position = at, Row = row, HealthScale = 1f, DamageScale = 1f, Walking = true });

        /// <summary>
        /// A crawler born in a house's hole at <paramref name="at"/> (its height kept) that jumps out with <paramref name="jump"/>
        /// (out along XZ, up along Y, m/s) and drops to the ground, then runs (HordeState.Dropping: HouseZombies). False: no room.
        /// </summary>
        public bool SpawnDropping(Vector3 at, Vector3 jump) =>
            HordeUseCase.CanSpawn(_simulation) && HordeKinds.TryGetRow(EnemyKind.Crawler, out int row)
            && QueueSpawn(new HordePendingSpawn { Position = at, Row = row, HealthScale = 1f, DamageScale = 1f, Drop = true, Jump = jump });

        void IArenaHorde.WaveStarted() => _soundView.WaveStarted();

        /// <summary>A burrow opened at <paramref name="at"/> (its sound).</summary>
        public void BurrowOpened(Vector3 at) => _soundView.BurrowOpened(at);

        public void ResetForArena()
        {
            if (_simulation == null)
                return;
            CompleteFrame();
            if (_nav != null && (!ReferenceEquals(_nav.Grid, _grid) || _nav.Generation != _gridGeneration))
                BindGrid(); // a new grid (a new arena elsewhere): a fresh flow field and simulation
            else
                _simulation.Clear();
            _riders?.Clear();
            _corpseView.Clear();
            _renderView.Clear();
            HordeEliteUseCase.Forget(ref _elite);
            _pendingCount = 0;
            _queuedWave = 0;
            _damageOwed = 0f;
            _flowCell = HordeUseCase.NO_CELL;
            _groundHeight = HordeUseCase.LowestGround(_grid);
            if (_alive.Value != 0)
                _alive.Value = 0;
        }

        /// <summary>
        /// Releases <paramref name="count"/> crawlers on walkable ground at least
        /// <see cref="HordeOptions.spawnDistance"/> from the tank (as a wave: the audio hears it).
        /// Returns how many found room. While the step runs on the workers the wave is queued for the next tick (and 0
        /// is returned).
        /// </summary>
        public int SpawnWave(int count)
        {
            if (!HordeUseCase.CanSpawn(_simulation) || count <= 0)
                return 0;
            if (_simulation.IsRunning)
            {
                _queuedWave += count;
                return 0;
            }

            ReadTank(out HordeTank tank);
            int spawned = HordeUseCase.SpawnFar(_simulation, _grid, _flow, ref _random, count, tank, _groundHeight, _options.spawnDistance);
            if (spawned > 0)
                _soundView.WaveStarted();
            return spawned;
        }

        /// <summary>Kills every live monster (deaths go through the usual corpses and events next tick).</summary>
        public void KillAll()
        {
            if (_simulation == null)
                return;
            CompleteFrame();
            HordeUseCase.KillAll(_simulation);
        }

        // ------------------------------------------------------------------ steps

        /// <summary>
        /// (Re)makes what walks the level's grid: the flow field and the simulation (its hash covers the grid), and the
        /// draw bounds. At Init, and when the grid was replaced for a new arena (behind the curtain; it allocates).
        /// </summary>
        private void BindGrid()
        {
            // Versions stay monotonic across simulations: the target source stays registered with combat, so a handle
            // taken from the old simulation must not match a monster of the new one.
            int versionBase = _simulation != null ? _simulation.MaxVersion() + 1 : 0;
            _simulation?.Dispose();
            _flow?.Dispose();
            _grid = _nav.Grid;
            _gridGeneration = _nav.Generation;
            _groundHeight = HordeUseCase.LowestGround(_grid);
            _flow = new HordeFlowField(_grid);
            _simulation = HordeUseCase.CreateSimulation(_options, _art, _grid, _flow, versionBase, ref _crowdRules);
            _targets.Simulation = _simulation;
            _worldBounds = HordeUseCase.WorldBoundsOf(_grid.Settings);
        }

        private void RegisterTargets()
        {
            if (_registeredTargets == null && HordeUseCase.TryRegisterTargets(_targets, out IEnemyTargets registry, out int id))
            {
                _registeredTargets = registry;
                _targetsId = id;
            }
        }

        private bool QueueSpawn(in HordePendingSpawn spawn) =>
            HordeUseCase.TryQueueSpawn(_pending, ref _pendingCount, spawn, AliveCount, _simulation.Capacity);

        private void FlushPending(in HordeTank tank) =>
            HordeUseCase.SpawnPending(_simulation, _grid, _pending, ref _pendingCount, tank, ref _elite);

        /// <summary>The asked-for monsters, a wave asked for while the step ran, and the kept population.</summary>
        private void SpawnAsked(in HordeTank tank)
        {
            FlushPending(tank);
            if (_queuedWave > 0)
            {
                int wave = _queuedWave;
                _queuedWave = 0;
                SpawnWave(wave);
            }

            HordeUseCase.KeepPopulation(_simulation, _grid, _flow, ref _random, tank, _population.Value, _groundHeight, _options);
        }

        /// <summary>The count of the living, the horde's sound, the draw.</summary>
        private void Show(float deltaTime)
        {
            int alive = _simulation.AliveCount;
            if (_alive.Value != alive)
                _alive.Value = alive;
            _soundView.Hear(_simulation, alive, deltaTime);
            Draw();
        }

        private void Draw()
        {
            float time = GameTicks.Time;
            NativeArray<HordeInstance> visible = _simulation.Visible;
            for (int k = 0; k < HordeKinds.COUNT; k++)
            {
                _corpseView.Draw(k, _worldBounds, time);
                _renderView.DrawKind(_simulation, visible, k, _worldBounds);
            }

            _renderView.DrawShots(_simulation, _worldBounds);
            _riders?.Draw(_worldBounds);
        }

        /// <summary>The flow field when due, the camera's culling, and the next step on the workers.</summary>
        private void ScheduleStep(in HordeTank tank, float deltaTime)
        {
            HordeUseCase.TryScheduleFlow(_flow, _grid, tank, ref _flowTimer, ref _flowCell, deltaTime);
            _renderView.Cull(_simulation);
            _simulation.UseRules = HordeCrowdRules.Enabled;
            _simulation.Schedule(deltaTime, tank);
        }

        private void ReadTank(out HordeTank tank)
        {
            IEntity current = HordeUseCase.FindPlayerVehicle();
            if (!ReferenceEquals(current, _tank))
                BindTank(current);
            HordeUseCase.ReadPose(Hull, out tank);
        }

        /// <summary>The player's vehicle changed: find its transform, body and hull box (an event, may allocate).</summary>
        private void BindTank(IEntity tank)
        {
            _tank = tank;
            _tankTransform = null;
            _tankBody = null;
            _riders?.Bind(null, null, null, default, default); // the old tank's riders fall off
            if (tank == null)
                return;

            _tankTransform = HordeUseCase.TransformOf(tank);
            if (_tankTransform == null)
                return;
            _tankBody = _tankTransform.GetComponentInParent<Rigidbody>();
            HordeUseCase.MeasureHull(tank, _tankTransform, out _hullCenter, out _hullHalf);
            _riders?.Bind(tank, _tankTransform, _tankBody, _hullCenter, _hullHalf);
        }

        /// <summary>
        /// The step's deaths handed out: the goo queued by the last frames first, then each death's chunks or corpse, its
        /// spill, and its report to the game; the kills counted.
        /// </summary>
        private void HandleDeaths()
        {
            int sprays = _goreView.SpillQueued();
            NativeArray<HordeDeathEvent> deaths = _simulation.Deaths;
            if (deaths.Length == 0)
                return;

            using (DeathsMarker.Auto())
            {
                IEnemyDeaths feed = HordeUseCase.FindDeathFeed();
                float time = GameTicks.Time;
                for (int i = 0; i < deaths.Length; i++)
                {
                    HordeDeathEvent death = deaths[i];
                    int row = HordeUseCase.RowOf(death.Kind);
                    Vector3 shot = _simulation.TornDirection(death.Index);
                    float power = _simulation.TornPower(death.Index);
                    bool torn = _simulation.IsTorn(death.Index);
                    if (torn)
                        _goreView.TearApart(death.Position, row, shot, power, _tankTransform); // a shell's direct hit: big chunks, no whole corpse
                    if (HordeCorpseUseCase.LeavesCorpse(torn, death.Cause, Voxels.VoxelSpray.TornChunks))
                        _corpseView.Add(row, death.Position, death.Heading, time);
                    Vector3 at = HordeUseCase.DeathPoint(death.Position);
                    _goreView.Spill(death, torn, at, shot, power, Hull, ref sprays);
                    HordeUseCase.ReportDeath(_killed, feed, death, row, at, ref _elite, _simulation);
                }

                _kills.Value += deaths.Length;
                _simulation.ClearDeaths();
            }
        }

        /// <summary>
        /// Corpses under the moving tank's hull burst from under its tracks: gone at once (HordeCorpses.Squash), each a
        /// short splash of goo thrown out to its side.
        /// </summary>
        private void SquashCorpses()
        {
            if (!HordeCorpseUseCase.TryGetSquash(Hull, out HordeSquash squash))
                return;
            float time = GameTicks.Time;
            for (int k = 0; k < HordeKinds.COUNT; k++)
                if (_corpseView.Squash(k, squash, time) > 0)
                    _goreView.SpillSquashed(_corpseView.Squashed, squash);
        }

        /// <summary>Shots fired and ended in the last step: spit and hit sounds (hits throttled), splashes on the ground (budgeted).</summary>
        private void HandleShots(float deltaTime)
        {
            _soundView.BeginShots(deltaTime);
            NativeArray<HordeShotEvent> events = _simulation.ShotEvents;
            int splashes = 0;
            for (int i = 0; i < events.Length; i++)
            {
                HordeShotEvent e = events[i];
                _soundView.Shot(e);
                _goreView.SplashAcid(e, ref splashes);
            }
        }

        /// <summary>The bite and acid damage of the step goes into the tank's health by whole points, one hit a frame at most.</summary>
        private void DamageTank()
        {
            float riders = _riders != null ? _riders.TakeDamage() : 0f;
            if (!HordeUseCase.TryTakeWholeDamage(ref _damageOwed, _simulation.StepDamage, riders, _options.tankDamageScale,
                    _tank != null, out int whole))
                return;
            _damage.Value = whole;
            DamageUseCase.TakeDamage(_tank, _damageArgs);
        }

        private void OnExploded(Vector3 point, float radius) =>
            _simulation?.AddKnockback(point, radius, _options.explosionPush);
    }
}
