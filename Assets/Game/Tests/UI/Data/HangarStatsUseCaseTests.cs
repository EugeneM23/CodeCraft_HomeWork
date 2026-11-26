using NUnit.Framework;

namespace Game.Tests
{
    public sealed class HangarStatsUseCaseTests
    {
        private const float TOLERANCE = 1e-4f;

        private static HangarModuleStats Module(HangarTankStats bonus, HangarTankStats percent, HangarTankStats levelPercent) =>
            new() { moduleId = "test", bonus = bonus, percent = percent, levelPercent = levelPercent };

        private static void AreEqual(HangarTankStats expected, HangarTankStats actual)
        {
            for (int i = 0; i < HangarTankStats.COUNT; i++)
                Assert.AreEqual(expected[i], actual[i], TOLERANCE, $"stat {i}");
        }

        // ---------------------------------------------------------------- Add

        [Test]
        public void Add_LevelOne_AddsBonusAndPercent_NoLevelPercent()
        {
            HangarModuleStats module = Module(new HangarTankStats(10f, 0f, 100f, 0f), new HangarTankStats(40f, -8f, 0f, 0f),
                new HangarTankStats(15f, 15f, 15f, 15f));
            HangarTankStats bonus = default;
            HangarTankStats percent = default;

            HangarStatsUseCase.Add(module, 1, ref bonus, ref percent);

            AreEqual(new HangarTankStats(10f, 0f, 100f, 0f), bonus);
            AreEqual(new HangarTankStats(40f, -8f, 0f, 0f), percent);
        }

        [Test]
        public void Add_LevelThree_AddsTheLevelPercentForEachLevelAboveOne()
        {
            HangarModuleStats module = Module(new HangarTankStats(5f, 1f, 0f, 0f), new HangarTankStats(10f, 0f, 0f, -15f),
                new HangarTankStats(15f, 0f, 15f, 0f));
            HangarTankStats bonus = default;
            HangarTankStats percent = default;

            HangarStatsUseCase.Add(module, 3, ref bonus, ref percent);

            AreEqual(new HangarTankStats(5f, 1f, 0f, 0f), bonus);
            AreEqual(new HangarTankStats(40f, 0f, 30f, -15f), percent);
        }

        [Test]
        public void Add_TwoModules_SumUp()
        {
            HangarModuleStats gun = Module(new HangarTankStats(0f, 0f, 100f, 0f), default, new HangarTankStats(0f, 0f, 15f, 0f));
            HangarModuleStats screens = Module(default, new HangarTankStats(40f, -8f, 0f, 0f), new HangarTankStats(15f, 0f, 0f, 0f));
            HangarTankStats bonus = default;
            HangarTankStats percent = default;

            HangarStatsUseCase.Add(gun, 2, ref bonus, ref percent);
            HangarStatsUseCase.Add(screens, 1, ref bonus, ref percent);

            AreEqual(new HangarTankStats(0f, 0f, 100f, 0f), bonus);
            AreEqual(new HangarTankStats(40f, -8f, 15f, 0f), percent);
        }

        [Test]
        public void Add_KeepsWhatTheSumsAlreadyHold()
        {
            HangarModuleStats module = Module(new HangarTankStats(1f, 1f, 1f, 1f), new HangarTankStats(2f, 2f, 2f, 2f), default);
            HangarTankStats bonus = new(10f, 20f, 30f, 40f);
            HangarTankStats percent = new(-5f, 0f, 5f, 10f);

            HangarStatsUseCase.Add(module, 1, ref bonus, ref percent);

            AreEqual(new HangarTankStats(11f, 21f, 31f, 41f), bonus);
            AreEqual(new HangarTankStats(-3f, 2f, 7f, 12f), percent);
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void Add_LevelBelowOne_AddsNothing(int level)
        {
            HangarModuleStats module = Module(new HangarTankStats(1f, 2f, 3f, 4f), new HangarTankStats(5f, 6f, 7f, 8f),
                new HangarTankStats(9f, 9f, 9f, 9f));
            HangarTankStats bonus = new(1f, 1f, 1f, 1f);
            HangarTankStats percent = new(2f, 2f, 2f, 2f);

            HangarStatsUseCase.Add(module, level, ref bonus, ref percent);

            AreEqual(new HangarTankStats(1f, 1f, 1f, 1f), bonus);
            AreEqual(new HangarTankStats(2f, 2f, 2f, 2f), percent);
        }

        [Test]
        public void Add_NoModule_AddsNothing()
        {
            HangarTankStats bonus = new(1f, 2f, 3f, 4f);
            HangarTankStats percent = new(5f, 6f, 7f, 8f);

            HangarStatsUseCase.Add(null, 3, ref bonus, ref percent);

            AreEqual(new HangarTankStats(1f, 2f, 3f, 4f), bonus);
            AreEqual(new HangarTankStats(5f, 6f, 7f, 8f), percent);
        }

        [Test]
        public void Add_EmptyModule_ChangesNothing()
        {
            HangarTankStats bonus = new(1f, 2f, 3f, 4f);
            HangarTankStats percent = new(5f, 6f, 7f, 8f);

            HangarStatsUseCase.Add(new HangarModuleStats(), 5, ref bonus, ref percent);

            AreEqual(new HangarTankStats(1f, 2f, 3f, 4f), bonus);
            AreEqual(new HangarTankStats(5f, 6f, 7f, 8f), percent);
        }

        // ---------------------------------------------------------------- Finish

        [Test]
        public void Finish_ScalesBasePlusBonusByThePercent()
        {
            var baseStats = new HangarTankStats(100f, 10f, 200f, 4f);
            var bonus = new HangarTankStats(50f, 0f, 100f, 0f);
            var percent = new HangarTankStats(40f, -8f, 15f, -15f);

            HangarTankStats result = HangarStatsUseCase.Finish(baseStats, bonus, percent);

            AreEqual(new HangarTankStats(210f, 9.2f, 345f, 3.4f), result);
        }

        [Test]
        public void Finish_NoBonusNoPercent_IsTheBase()
        {
            var baseStats = new HangarTankStats(100f, 10f, 200f, 4f);

            AreEqual(baseStats, HangarStatsUseCase.Finish(baseStats, default, default));
        }

        [Test]
        public void Finish_ZeroBase_IsTheBonusScaled()
        {
            var bonus = new HangarTankStats(10f, 0f, 100f, 0f);
            var percent = new HangarTankStats(50f, 50f, 50f, 50f);

            AreEqual(new HangarTankStats(15f, 0f, 150f, 0f), HangarStatsUseCase.Finish(default, bonus, percent));
        }

        [Test]
        public void Finish_MinusHundredPercent_IsZero()
        {
            var baseStats = new HangarTankStats(100f, 10f, 200f, 4f);
            var percent = new HangarTankStats(-100f, -100f, -100f, -100f);

            AreEqual(default, HangarStatsUseCase.Finish(baseStats, default, percent));
        }

        [Test]
        public void Finish_NegativeBonus_LowersTheBaseBeforeTheScale()
        {
            var baseStats = new HangarTankStats(100f, 10f, 200f, 4f);
            var bonus = new HangarTankStats(-20f, -2f, -50f, -1f);
            var percent = new HangarTankStats(100f, 100f, 100f, 100f);

            AreEqual(new HangarTankStats(160f, 16f, 300f, 6f), HangarStatsUseCase.Finish(baseStats, bonus, percent));
        }

        [Test]
        public void AddThenFinish_ModuleAtLevelTwo()
        {
            var baseStats = new HangarTankStats(1000f, 10f, 100f, 5f);
            HangarModuleStats module = Module(new HangarTankStats(0f, 0f, 100f, 0f), new HangarTankStats(0f, 0f, 0f, -10f),
                new HangarTankStats(0f, 0f, 15f, -5f));
            HangarTankStats bonus = default;
            HangarTankStats percent = default;

            HangarStatsUseCase.Add(module, 2, ref bonus, ref percent);
            HangarTankStats result = HangarStatsUseCase.Finish(baseStats, bonus, percent);

            AreEqual(new HangarTankStats(1000f, 10f, 230f, 4.25f), result);
        }
    }
}
