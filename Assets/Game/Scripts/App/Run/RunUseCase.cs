using System;
using Atomic.Entities;
using Ticking;

namespace Game
{
    /// <summary>
    /// The steps of putting a run into a level, behind <see cref="RunBootstrap"/>: the deaths feed and the run in the
    /// GameContext (a stand-in from Combat gives way), which chapter and which tank the run starts with, how long the
    /// run waits for a GameContext that wakes in another scene, and taking it all out again.
    /// </summary>
    public static class RunUseCase
    {
        /// <summary>Menu screen the run leaves to.</summary>
        public const string HANGAR_SCREEN = "Hangar";

        /// <summary>Seconds the run waits for the level's GameContext before it gives up.</summary>
        public const float CONTEXT_WAIT_SECONDS = 5f;

        /// <summary>
        /// The level's deaths feed. Combat may have installed first: its feed is kept (its listeners are already on
        /// it). Otherwise a new one replaces whatever is there; <paramref name="owns"/> says it is ours to take out.
        /// </summary>
        public static EnemyDeaths InstallDeaths(IGameContext context, out bool owns)
        {
            if (context.HasEnemyDeaths() && context.GetEnemyDeaths() is EnemyDeaths existing)
            {
                owns = false;
                return existing;
            }

            var deaths = new EnemyDeaths();
            if (context.HasEnemyDeaths())
                context.DelEnemyDeaths();
            context.AddEnemyDeaths(deaths);
            owns = true;
            return deaths;
        }

        /// <summary>
        /// A run of the catalog on the level's deaths, reading the meta progress (completed chapters, best arenas)
        /// and leaving to the hangar through the game flow; either may be null.
        /// </summary>
        public static RunService CreateRun(IGameContext context, GameCatalog catalog, EnemyDeaths deaths, RunTimings timings,
            IGameLoop loop, IMetaProgress meta, GameFlow flow, bool offersSkills)
        {
            Func<ChapterId, bool> isCompleted = null;
            Func<ChapterId, int> bestArenaOf = null;
            Action leaveToHangar = null;
            if (meta != null)
            {
                isCompleted = c => meta.GetChapter(c).Completed;
                bestArenaOf = c => meta.GetChapter(c).BestArena;
            }

            if (flow != null)
                leaveToHangar = () => flow.ReturnToMenu(HANGAR_SCREEN);

            return new RunService(catalog, deaths, new Random(), timings, new ArenaServiceBuilder(context), loop, isCompleted,
                bestArenaOf, leaveToHangar) { OffersSkills = offersSkills };
        }

        /// <summary>
        /// Puts the run into the context in place of a stand-in (disposed; a pause it held is released) and lets a
        /// Combat that attached the tank before the run bind its defeat and skill effects now.
        /// </summary>
        public static void InstallRun(IGameContext context, RunService run, IGameLoop loop)
        {
            if (context.TryGetRun(out IRunService standIn))
            {
                (standIn as IDisposable)?.Dispose();
                loop?.Resume(standIn); // a pause the stand-in held must not outlive it
                context.DelRun();
            }
            context.AddRun(run);

            if (context.TryGetBehaviour(out CombatBehaviour combat))
                combat.RebindRun();
        }

        /// <summary>Takes the run (when there is one) and our own deaths feed out of the context.</summary>
        public static void UninstallRun(IGameContext context, RunService run, EnemyDeaths deaths, bool ownsDeaths)
        {
            if (context == null)
                return;

            if (run != null)
                context.DelRun();
            if (deaths != null && ownsDeaths)
                context.DelEnemyDeaths();
        }

        /// <summary>The game flow's chapter when the catalog has it, otherwise the catalog's first; none without any.</summary>
        public static ChapterId PickChapter(ChapterId requested, GameCatalog catalog)
        {
            if (!requested.IsNone && catalog.FindChapter(requested) != null)
                return requested;

            foreach (ChapterConfig chapter in catalog.Chapters)
            {
                if (chapter != null)
                    return chapter.Id;
            }

            return default;
        }

        /// <summary>The tank picked in the hangar, the Tiger without one.</summary>
        public static TankId PickTank(IMetaProgress meta) =>
            meta != null && !meta.SelectedTank.IsNone ? meta.SelectedTank : TankIds.Tiger;

        /// <summary>The level's GameContext has not come up in time: the run is off.</summary>
        public static bool HasWaitedTooLong(float waited) => waited > CONTEXT_WAIT_SECONDS;
    }
}
