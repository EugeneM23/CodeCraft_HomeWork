using System.Collections.Generic;
using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>Groups of the horde let out round a spot (<see cref="HordeGroupUseCase"/>): where, the ground there, the spots, letting them out, the timer.</summary>
    public sealed class HordeGroupUseCaseTests
    {
        /// <summary>A horde that only records what was asked of it.</summary>
        internal sealed class FakeHorde : IArenaHorde
        {
            public readonly List<Vector3> Spawned = new();
            public bool Full;
            public int AliveCount => Spawned.Count;
            public float EmergeSeconds => 1f;

            public bool Spawn(EnemyKind kind, Vector3 at, float healthScale, float damageScale)
            {
                if (Full)
                    return false;
                Spawned.Add(at);
                return true;
            }

            public void BurrowOpened(Vector3 at) { }
            public void WaveStarted() { }
            public void ResetForArena() => Spawned.Clear();
        }

        [Test]
        public void SpawnCentre_TheFallback_WithNoSpawnSiteOnTheMap()
        {
            Assert.AreEqual(new float3(-16f, 0f, 14f), HordeGroupUseCase.SpawnCentre(new Vector3(-16f, 0f, 14f)));
        }

        [Test]
        public void GroundHeight_TheMedianRoundThePoint_SoAHouseOnItDoesNotLiftIt()
        {
            using HordeNavGrid grid = FlatGrid(40, 40);
            grid.SetHeight(new int2(20, 20), 6f); // a roof right on the point
            var heights = new List<float>();

            Assert.AreEqual(0f, HordeGroupUseCase.GroundHeight(grid, new float3(20.5f, 0f, 20.5f), 4.5f, heights));
            Assert.AreEqual(25, heights.Count, "the point and three rings of eight");
        }

        [Test]
        public void GroundHeight_OffTheGrid_ThePointsOwnHeight()
        {
            using HordeNavGrid grid = FlatGrid(10, 10);
            Assert.AreEqual(3f, HordeGroupUseCase.GroundHeight(grid, new float3(500f, 3f, 500f), 4.5f, new List<float>()));
        }

        [Test]
        public void TryPickSpot_OnTheGroundWithinTheRadius_NotOnARoof()
        {
            using HordeNavGrid grid = FlatGrid(40, 40);
            for (int x = 20; x < 40; x++)
            for (int z = 0; z < 40; z++)
                grid.SetHeight(new int2(x, z), 5f); // the east half is a roof
            var random = new Unity.Mathematics.Random(3);
            var centre = new float3(20f, 0f, 20f);

            int found = 0;
            for (int k = 0; k < 50; k++)
            {
                if (!HordeGroupUseCase.TryPickSpot(grid, null, centre, 0f, 4.5f, 0.6f, 12, ref random, out float3 at))
                    continue;
                found++;
                Assert.LessOrEqual(math.distance(at.xz, centre.xz), 4.5f + 1e-4f);
                Assert.Less(at.x, 20f, "never on the roof");
                Assert.AreEqual(0f, at.y);
            }

            Assert.Greater(found, 40);
        }

        [Test]
        public void TryPickSpot_NoGroundInReach_None()
        {
            using HordeNavGrid grid = FlatGrid(40, 40);
            for (int x = 0; x < 40; x++)
            for (int z = 0; z < 40; z++)
                grid.SetHeight(new int2(x, z), 5f);
            var random = new Unity.Mathematics.Random(3);

            Assert.IsFalse(HordeGroupUseCase.TryPickSpot(grid, null, new float3(20f, 0f, 20f), 0f, 4.5f, 0.6f, 12, ref random, out _));
        }

        [Test]
        public void SpawnGroup_TheGroupsSize_UnlessTheHordeIsFull()
        {
            using HordeNavGrid grid = FlatGrid(40, 40);
            var horde = new FakeHorde();
            var random = new Unity.Mathematics.Random(3);

            Assert.AreEqual(20, HordeGroupUseCase.SpawnGroup(horde, grid, null, new float3(20f, 0f, 20f), 0f, 4.5f, 0.6f, 12, 20, ref random));
            Assert.AreEqual(20, horde.Spawned.Count);

            horde.Full = true;
            Assert.AreEqual(0, HordeGroupUseCase.SpawnGroup(horde, grid, null, new float3(20f, 0f, 20f), 0f, 4.5f, 0.6f, 12, 20, ref random));
        }

        [Test]
        public void CountDown_HeldWhileAnyAlive_DueWhenItRunsOut()
        {
            float timer = 1f;
            Assert.IsFalse(HordeGroupUseCase.CountDown(ref timer, 3, 12f, 0.5f));
            Assert.AreEqual(12f, timer, "held at the respawn delay");

            Assert.IsFalse(HordeGroupUseCase.CountDown(ref timer, 0, 12f, 11f));
            Assert.AreEqual(1f, timer);
            Assert.IsTrue(HordeGroupUseCase.CountDown(ref timer, 0, 12f, 1f));
        }

        /// <summary>A flat grid, origin 0, 1 m cells, ground at 0.</summary>
        internal static HordeNavGrid FlatGrid(int width, int depth)
        {
            var grid = new HordeNavGrid(HordeNavGridSettings.Cover(float2.zero, new float2(width, depth), 1f));
            using var heights = new NativeArray<float>(width * depth, Allocator.Temp);
            grid.SetHeights(heights);
            return grid;
        }
    }
}
