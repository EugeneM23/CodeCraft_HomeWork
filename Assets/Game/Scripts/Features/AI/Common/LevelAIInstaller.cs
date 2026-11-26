using AIKit;
using AIKit.Entities;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Makes a <see cref="MonoEntity"/> the level's AI: the shared navigation grid (<see cref="LevelNav"/>,
    /// <see cref="LevelNavBehaviour"/>), the AIKit world with its agents (AIKit.Atomic's <see cref="AIWorldInstaller"/>, at most
    /// <see cref="MAX_DECISIONS_PER_STEP"/> decisions a step) and the player's vehicle as the AI sees it. One per level;
    /// <see cref="LevelAIUseCase.Ensure"/> makes one when the scene has none. The GameContext that keeps it is the one
    /// <see cref="Bind"/> gave, else the scene's (looked up once, at install).
    /// </summary>
    public sealed class LevelAIInstaller : MonoEntityInstaller
    {
        public const int MAX_DECISIONS_PER_STEP = 8;

        [SerializeField]
        private LevelNavOptions _navigation = new();

        [SerializeField, Tooltip("Seed of the AIKit world: agents with seed 0 take theirs from it, so a level replays.")]
        private int _seed = 1;

        [SerializeField, Tooltip("Waves of the run's arenas by number for the arena director (Assets/Game/Configs/AI/Arenas/ArenaWavesTable).")]
        private ArenaWavesTable _arenaWaves;

        private IGameContext _game;
        private bool _bound;

        public LevelNavOptions Navigation => _navigation;

        /// <summary>The GameContext that keeps this level AI (null: none, tests); set before <see cref="Install"/>.</summary>
        public void Bind(IGameContext game)
        {
            _game = game;
            _bound = true;
        }

        /// <summary>Sets the grid's options before <see cref="Install"/> (a level AI made from code).</summary>
        public void Configure(LevelNavOptions navigation, ArenaWavesTable arenaWaves = null)
        {
            _navigation = navigation ?? new LevelNavOptions();
            if (arenaWaves != null)
                _arenaWaves = arenaWaves;
        }

        public override void Install(IEntity entity)
        {
            entity.AddAILevelTag();
            entity.AddLevelNavigation(new LevelNav(_navigation));
            var world = new AIWorld(_seed);
            world.Scheduler.MaxDecisionsPerStep = MAX_DECISIONS_PER_STEP;
            entity.AddPlayerVehicle(new PlayerTank());
            entity.AddBehaviour(new LevelNavBehaviour());
            entity.AddBehaviour(new PlayerTankBehaviour());   // the vehicle read once, before the agents step
            AIWorldInstaller.Install(entity, world);           // AIKit.Atomic: the agent list and the world's step
            var director = new ArenaDirector(_arenaWaves);
            entity.AddLevelArenaDirector(director);
            entity.AddBehaviour(director);
            if (!_bound)
                Bind(GameContext.TryGetInstance(out GameContext game) ? game : null);
            if (entity is MonoEntity mono)
                LevelAIUseCase.Register(_game, mono);
        }

        private void OnDestroy()
        {
            if (TryGetComponent(out MonoEntity mono))
                LevelAIUseCase.Unregister(_game, mono);
        }
    }
}
