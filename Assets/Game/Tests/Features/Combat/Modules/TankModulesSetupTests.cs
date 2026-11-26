using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class TankModulesSetupTests
    {
        private TankModulesSetup _setup;

        [SetUp]
        public void SetUp() => _setup = new TankModulesSetup();

        [TearDown]
        public void TearDown() => _setup.UninstallContext(null);

        [Test]
        public void Launcher_KeptForTheTank_AcrossLeavingAndReEntering()
        {
            IEntity tank = new Entity();
            var screen = new SmokeScreen();

            SmokeLauncherModule first = _setup.GetOrCreateLauncher(tank, null, screen, 12f, 30f);
            SmokeLauncherModule again = _setup.GetOrCreateLauncher(tank, null, screen, 10f, 25f);

            Assert.AreSame(first, again, "the same launcher, its reload going on");
            Assert.AreEqual(10f, again.Duration, 1e-4f);
            Assert.AreEqual(25f, again.Cooldown, 1e-4f);
        }

        [Test]
        public void Launcher_OnePerTank()
        {
            var screen = new SmokeScreen();

            SmokeLauncherModule a = _setup.GetOrCreateLauncher(new Entity(), null, screen, 12f, 30f);
            SmokeLauncherModule b = _setup.GetOrCreateLauncher(new Entity(), null, screen, 12f, 30f);

            Assert.AreNotSame(a, b);
        }

        [Test]
        public void Launcher_NewForAnotherSmokeScreen_OrAfterUninstall()
        {
            IEntity tank = new Entity();
            var screen = new SmokeScreen();
            SmokeLauncherModule first = _setup.GetOrCreateLauncher(tank, null, screen, 12f, 30f);

            var other = new SmokeScreen();
            SmokeLauncherModule second = _setup.GetOrCreateLauncher(tank, null, other, 12f, 30f);
            Assert.AreNotSame(first, second);
            Assert.AreSame(other, second.Screen);

            _setup.UninstallContext(null);
            Assert.AreNotSame(second, _setup.GetOrCreateLauncher(tank, null, other, 12f, 30f));
        }

        [Test]
        public void Launcher_NotSharedBetweenLevels()
        {
            IEntity tank = new Entity();
            var screen = new SmokeScreen();
            SmokeLauncherModule ours = _setup.GetOrCreateLauncher(tank, null, screen, 12f, 30f);
            Assert.AreNotSame(ours, new TankModulesSetup().GetOrCreateLauncher(tank, null, screen, 12f, 30f),
                "each level's setup keeps its own");
        }
    }
}
