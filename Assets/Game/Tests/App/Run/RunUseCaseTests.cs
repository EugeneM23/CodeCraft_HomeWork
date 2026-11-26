using System.Collections.Generic;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class RunUseCaseTests
    {
        private static readonly ChapterId Second = new("second");
        private static readonly ChapterId Missing = new("missing");

        private readonly List<Object> _assets = new();
        private readonly List<RunService> _runs = new();
        private GameCatalog _catalog;
        private TestContext _context;

        private sealed class TestContext : Entity, IGameContext
        {
            public TestContext() : base("Context")
            {
            }
        }

        [SetUp]
        public void SetUp()
        {
            _context = new TestContext();
            _catalog = Make<GameCatalog>();
            _catalog.Configure(new[] { Tank(TankIds.Tiger) }, new ModuleConfig[0], new SkillConfig[0],
                new[] { Chapter(ChapterIds.Outskirts), Chapter(Second) });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (RunService run in _runs)
                run.Dispose();
            _runs.Clear();
            foreach (Object asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [Test]
        public void InstallDeaths_AddsAFeedOfItsOwn()
        {
            EnemyDeaths deaths = RunUseCase.InstallDeaths(_context, out bool owns);
            Assert.IsTrue(owns);
            Assert.AreSame(deaths, _context.GetEnemyDeaths());
        }

        [Test]
        public void InstallDeaths_KeepsCombatsFeed()
        {
            var existing = new EnemyDeaths();
            _context.AddEnemyDeaths(existing);
            Assert.AreSame(existing, RunUseCase.InstallDeaths(_context, out bool owns));
            Assert.IsFalse(owns);
        }

        [Test]
        public void CreateRun_MakesARunOfTheCatalog_WithTheSkillOffersAsAsked()
        {
            RunService run = Track(RunUseCase.CreateRun(_context, _catalog, new EnemyDeaths(), RunTimings.Default, null,
                null, null, false));
            Assert.IsNotNull(run);
            Assert.IsFalse(run.OffersSkills);
        }

        [Test]
        public void InstallRun_ReplacesTheStandIn()
        {
            RunService standIn = Track(NewRun());
            _context.AddRun(standIn);
            RunService run = Track(NewRun());

            RunUseCase.InstallRun(_context, run, null);

            Assert.AreSame(run, _context.GetRun());
        }

        [Test]
        public void UninstallRun_TakesOutTheRunAndOnlyOurOwnFeed()
        {
            RunService run = Track(NewRun());
            var deaths = new EnemyDeaths();
            _context.AddRun(run);
            _context.AddEnemyDeaths(deaths);

            RunUseCase.UninstallRun(_context, run, deaths, false);
            Assert.IsFalse(_context.HasRun());
            Assert.IsTrue(_context.HasEnemyDeaths());

            RunUseCase.UninstallRun(_context, null, deaths, true);
            Assert.IsFalse(_context.HasEnemyDeaths());
            Assert.DoesNotThrow(() => RunUseCase.UninstallRun(null, run, deaths, true));
        }

        [Test]
        public void PickChapter_TheFlowsChapterWhenTheCatalogHasIt_ElseTheFirst()
        {
            Assert.AreEqual(Second, RunUseCase.PickChapter(Second, _catalog));
            Assert.AreEqual(ChapterIds.Outskirts, RunUseCase.PickChapter(Missing, _catalog));
            Assert.AreEqual(ChapterIds.Outskirts, RunUseCase.PickChapter(default, _catalog));
        }

        [Test]
        public void PickChapter_AnEmptyCatalogHasNone()
        {
            GameCatalog empty = Make<GameCatalog>();
            empty.Configure(new TankConfig[0], new ModuleConfig[0], new SkillConfig[0], new ChapterConfig[0]);
            Assert.IsTrue(RunUseCase.PickChapter(Second, empty).IsNone);
        }

        [Test]
        public void PickTank_TheSelectedOne_ElseTheTiger()
        {
            Assert.AreEqual(TankIds.Tiger, RunUseCase.PickTank(null));
            Assert.AreEqual(TankIds.Hound, RunUseCase.PickTank(new FakeMetaProgress { SelectedTank = TankIds.Hound }));
            Assert.AreEqual(TankIds.Tiger, RunUseCase.PickTank(new FakeMetaProgress { SelectedTank = default }));
        }

        [Test]
        public void HasWaitedTooLong_AfterTheWait()
        {
            Assert.IsFalse(RunUseCase.HasWaitedTooLong(RunUseCase.CONTEXT_WAIT_SECONDS));
            Assert.IsTrue(RunUseCase.HasWaitedTooLong(RunUseCase.CONTEXT_WAIT_SECONDS + 0.1f));
        }

        private RunService NewRun() => new(_catalog, new EnemyDeaths());

        private RunService Track(RunService run)
        {
            _runs.Add(run);
            return run;
        }

        private T Make<T>() where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        private ChapterConfig Chapter(ChapterId id)
        {
            ArenaConfig arena = Make<ArenaConfig>();
            arena.Configure(new ArenaId(id + "_a1"), ArenaKind.Horde);
            ChapterConfig chapter = Make<ChapterConfig>();
            chapter.Configure(id, null, 1f, 1f, 1000, 10, null, arena);
            return chapter;
        }

        private TankConfig Tank(TankId id)
        {
            TankConfig tank = Make<TankConfig>();
            tank.Configure(id, true, 1, 1);
            return tank;
        }
    }
}
