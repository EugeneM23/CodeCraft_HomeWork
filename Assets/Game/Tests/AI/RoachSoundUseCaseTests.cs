using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The cockroaches' sounds (<see cref="RoachSoundUseCase"/>): how many about the tank, how loud, when a hiss and a crunch, the samples.</summary>
    public sealed class RoachSoundUseCaseTests
    {
        [Test]
        public void CountNear_TheLiveOnesWithinReach_UpToFull()
        {
            using HordeNavGrid grid = HordeGroupUseCaseTests.FlatGrid(40, 40);
            using var field = new HordeFlowField(grid);
            using var sim = new HordeSimulation(64, grid, field, HordeSettings.Default);
            sim.SetKind(0, HordeKind.Crawler);
            var tank = new float3(20f, 0f, 20f);
            for (int i = 0; i < 5; i++)
                sim.Spawn(tank + new float3(i, 0f, 0f), 0f);
            sim.Spawn(tank + new float3(15f, 0f, 0f), 0f); // out of reach

            Assert.AreEqual(5, RoachSoundUseCase.CountNear(sim, tank));
        }

        [Test]
        public void RustleVolume_EasesTowardItsShareOfTheCrowd()
        {
            Assert.AreEqual(0.08f, RoachSoundUseCase.RustleVolume(0f, 40, 0.1f), 1e-6f, "0.8 a second toward full");
            Assert.AreEqual(RoachSoundUseCase.RUSTLE_VOLUME * 0.5f, RoachSoundUseCase.RustleVolume(RoachSoundUseCase.RUSTLE_VOLUME * 0.5f, 20, 0.1f), 1e-6f);
            Assert.AreEqual(0.45f, RoachSoundUseCase.RustleVolume(0.55f, 0, 0.125f), 1e-6f, "dies down with none about");
        }

        [Test]
        public void HissDue_SomeAboutTheTank_AndItsTimeCome()
        {
            Assert.IsTrue(RoachSoundUseCase.HissDue(4, 10f, 10f));
            Assert.IsFalse(RoachSoundUseCase.HissDue(3, 10f, 0f), "three are not a crowd");
            Assert.IsFalse(RoachSoundUseCase.HissDue(10, 9f, 10f));
        }

        [Test]
        public void HissGap_SoonerTheMoreThereAre()
        {
            Assert.AreEqual(3f * (40f / 8f) * 0.5f, RoachSoundUseCase.HissGap(4, 3f), 1e-5f, "fewer than eight count as eight");
            Assert.AreEqual(3f * (40f / 40f) * 0.5f, RoachSoundUseCase.HissGap(40, 3f), 1e-5f);
        }

        [Test]
        public void CrunchDue_OneFewerAlive_WithSomeAbout_NotTooSoon()
        {
            float next = 5f;
            Assert.IsTrue(RoachSoundUseCase.CrunchDue(9, 10, 1, 5f, ref next));
            Assert.AreEqual(5f + RoachSoundUseCase.CRUNCH_GAP, next, 1e-6f, "the next not before the gap");
            Assert.IsFalse(RoachSoundUseCase.CrunchDue(9, 10, 1, 5.05f, ref next), "too soon after the last");
            next = 0f;
            Assert.IsFalse(RoachSoundUseCase.CrunchDue(10, 10, 1, 5f, ref next), "none died");
            Assert.IsFalse(RoachSoundUseCase.CrunchDue(9, 10, 0, 5f, ref next), "none about the tank");
            Assert.AreEqual(0f, next, "no crunch, no wait");
        }

        [Test]
        public void RustleSamples_TwoSecondsOfQuietClicks_TheSameEveryTime()
        {
            float[] a = RoachSoundUseCase.RustleSamples();
            float[] b = RoachSoundUseCase.RustleSamples();

            Assert.AreEqual(RoachSoundUseCase.RATE * 2, a.Length);
            CollectionAssert.AreEqual(a, b);
            AssertAudible(a);
        }

        [Test]
        public void HissSamples_UnderASecond_FadingOut()
        {
            float[] hiss = RoachSoundUseCase.HissSamples();

            Assert.AreEqual((int)(RoachSoundUseCase.RATE * 0.9f), hiss.Length);
            Assert.AreEqual(0f, hiss[hiss.Length - 1], 1e-3f, "faded out");
            AssertAudible(hiss);
        }

        [Test]
        public void CrunchSamples_Short_EachSeedItsOwn()
        {
            float[] one = RoachSoundUseCase.CrunchSamples(1);
            float[] two = RoachSoundUseCase.CrunchSamples(2);

            Assert.AreEqual((int)(RoachSoundUseCase.RATE * 0.22f), one.Length);
            CollectionAssert.AreNotEqual(one, two);
            AssertAudible(one);
        }

        private static void AssertAudible(float[] data)
        {
            float peak = 0f;
            foreach (float s in data)
            {
                Assert.IsFalse(float.IsNaN(s));
                peak = Mathf.Max(peak, Mathf.Abs(s));
            }

            Assert.Greater(peak, 0.01f);
        }
    }
}
