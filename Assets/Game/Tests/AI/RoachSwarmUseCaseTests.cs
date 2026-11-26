using System.Collections.Generic;
using Game.Horde;
using NUnit.Framework;
using Unity.Mathematics;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The sandbox's cockroaches (<see cref="RoachSwarmUseCase"/>): their horde's options and a swarm let out.</summary>
    public sealed class RoachSwarmUseCaseTests
    {
        [Test]
        public void OptionsOf_TheRoachsBody_ClimbingAndRiding_OnACopy()
        {
            var source = new HordeOptions();
            float sourceSpeed = source.crawler.speed;

            HordeOptions options = RoachSwarmUseCase.OptionsOf(source);

            Assert.AreNotSame(source, options, "a copy: the zombies' options stay as they are");
            Assert.AreEqual(sourceSpeed, source.crawler.speed);
            Assert.AreEqual(0.7f, options.crawler.renderScale);
            Assert.AreEqual(6f, options.crawler.speed);
            Assert.AreEqual(0.28f, options.crawler.radius);
            Assert.AreEqual(12f, options.crawler.health);
            Assert.AreEqual(3f, options.crawler.biteDps);
            Assert.AreEqual(0f, options.crawler.jerk);
            Assert.AreEqual(4.5f, options.crawler.climbSpeed);
            Assert.AreEqual(0.85f, options.crawler.overrun);
            Assert.AreEqual(0.4f, options.crawler.weave);
            Assert.AreEqual(0f, options.crawlShare);
            Assert.AreEqual(3, options.bloodPalette.Length, "a yellowish goo, not blood");
            Assert.AreEqual(4096, options.capacity);
            Assert.IsTrue(options.riders.enabled);
            Assert.IsTrue(options.riders.alwaysLeap);
            Assert.AreEqual(48, options.riders.Settings.MaxRiders);
            Assert.AreEqual(14, options.riders.Settings.Scurriers);
            Assert.AreEqual(3f, options.riders.Settings.TurnThreshold);
        }

        [Test]
        public void OptionsOf_NoSourceOptions_TheDefaultsWithTheRoachsBody()
        {
            HordeOptions options = RoachSwarmUseCase.OptionsOf(null);
            Assert.AreEqual(6f, options.crawler.speed);
            Assert.AreEqual(4096, options.capacity);
        }

        [Test]
        public void Release_ASwarmOnTheGroundRoundThePoint()
        {
            using HordeNavGrid grid = HordeGroupUseCaseTests.FlatGrid(40, 40);
            var horde = new HordeGroupUseCaseTests.FakeHorde();
            var random = new Unity.Mathematics.Random(977);
            var centre = new float3(20f, 0f, 20f);

            int spawned = RoachSwarmUseCase.Release(horde, grid, centre, 4.5f, new List<float>(), ref random);

            Assert.AreEqual(RoachSwarmUseCase.SWARM, spawned);
            foreach (UnityEngine.Vector3 at in horde.Spawned)
                Assert.LessOrEqual(math.distance(new float2(at.x, at.z), centre.xz), RoachSwarmUseCase.RADIUS + 1e-4f);
        }
    }
}
