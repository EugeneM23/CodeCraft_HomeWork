using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The burrow rules of an arena as pure functions: far and near picks, busy burrows, emerging, the stand-in arena.</summary>
    public sealed class ArenaBurrowUseCaseTests
    {
        private sealed class FakeHorde : IArenaHorde
        {
            public readonly List<(EnemyKind kind, Vector3 at, float health, float damage)> Spawns = new();
            public readonly List<Vector3> Opened = new();
            public bool Refuse;

            public int AliveCount => Spawns.Count;
            public float EmergeSeconds => 1f;

            public bool Spawn(EnemyKind kind, Vector3 at, float healthScale, float damageScale)
            {
                if (Refuse)
                    return false;
                Spawns.Add((kind, at, healthScale, damageScale));
                return true;
            }

            public void BurrowOpened(Vector3 at) => Opened.Add(at);

            public void WaveStarted()
            {
            }

            public void ResetForArena()
            {
            }
        }

        private static float[] Free(int count)
        {
            var busy = new float[count];
            for (int i = 0; i < count; i++)
                busy[i] = float.MinValue;
            return busy;
        }

        [Test]
        public void CloseAll_ClosesAndFreesTheFirstBurrows()
        {
            bool[] opened = { true, true, true };
            float[] busy = { 5f, 5f, 5f };
            ArenaBurrowUseCase.CloseAll(opened, busy, 2);
            CollectionAssert.AreEqual(new[] { false, false, true }, opened);
            CollectionAssert.AreEqual(new[] { float.MinValue, float.MinValue, 5f }, busy);
        }

        [Test]
        public void PickFar_FarthestFreeBurrow_NeverNearer15m()
        {
            Vector3[] points = { new(5f, 0f, 0f), new(20f, 0f, 0f), new(30f, 0f, 0f), new(0f, 100f, 10f) };
            float[] busy = Free(4);
            Assert.AreEqual(2, ArenaBurrowUseCase.PickFar(points, busy, 0f, true, Vector3.zero), "the farthest");

            busy[2] = 1f;
            Assert.AreEqual(1, ArenaBurrowUseCase.PickFar(points, busy, 0f, true, Vector3.zero), "the farthest free one");
            Assert.AreEqual(2, ArenaBurrowUseCase.PickFar(points, busy, 1f, true, Vector3.zero), "free again once it emerged");

            busy[1] = 1f;
            busy[2] = 1f;
            Assert.AreEqual(-1, ArenaBurrowUseCase.PickFar(points, busy, 0f, true, Vector3.zero),
                "the rest are nearer than 15 m (height does not count)");
        }

        [Test]
        public void PickFar_WithoutATank_TheFirstFree_WithoutBurrows_None()
        {
            Vector3[] points = { new(5f, 0f, 0f), new(20f, 0f, 0f) };
            float[] busy = Free(2);
            busy[0] = 1f;
            Assert.AreEqual(1, ArenaBurrowUseCase.PickFar(points, busy, 0f, false, Vector3.zero));
            Assert.AreEqual(-1, ArenaBurrowUseCase.PickFar(null, busy, 0f, true, Vector3.zero));
            Assert.AreEqual(-1, ArenaBurrowUseCase.PickFar(points, new float[0], 0f, false, Vector3.zero), "no busy table: none");
        }

        [Test]
        public void PickNear_NearestFreeBurrow()
        {
            Vector3[] points = { new(10f, 0f, 0f), new(2f, 50f, 0f), new(-4f, 0f, 0f) };
            float[] busy = Free(3);
            Assert.AreEqual(1, ArenaBurrowUseCase.PickNear(points, busy, 0f, Vector3.zero), "the nearest (height does not count)");

            busy[1] = 1f;
            Assert.AreEqual(2, ArenaBurrowUseCase.PickNear(points, busy, 0f, Vector3.zero));

            busy[0] = busy[2] = 1f;
            Assert.AreEqual(-1, ArenaBurrowUseCase.PickNear(points, busy, 0f, Vector3.zero), "all busy");
            Assert.AreEqual(-1, ArenaBurrowUseCase.PickNear(null, busy, 0f, Vector3.zero));
        }

        [Test]
        public void TryEmerge_OpensTheBurrowOnce_OnlyWhenAMonsterComesOut()
        {
            EdgeBurrowsLayout layout = EdgeBurrowsLayout.Around(Vector3.zero, 40f, 4);
            var opened = new bool[4];
            float[] busy = Free(4);
            var horde = new FakeHorde { Refuse = true };

            Assert.IsFalse(ArenaBurrowUseCase.TryEmerge(horde, layout, opened, busy, 3f, EnemyKind.Crawler, 1, 1.5f, out bool unsupported));
            Assert.IsFalse(unsupported, "refused: the horde is full");
            Assert.AreEqual(0, layout.OpenedCount, "no crater for a monster that did not come");
            Assert.IsFalse(opened[1]);
            Assert.AreEqual(float.MinValue, busy[1]);

            horde.Refuse = false;
            Assert.IsTrue(ArenaBurrowUseCase.TryEmerge(horde, layout, opened, busy, 3f, EnemyKind.Crawler, 1, 1.5f, out unsupported));
            Assert.IsFalse(unsupported);
            Assert.AreEqual(layout.BurrowPoints[1], horde.Spawns[0].at);
            Assert.AreEqual(1.5f, horde.Spawns[0].health);
            Assert.AreEqual(1.5f, horde.Spawns[0].damage);
            Assert.AreEqual(4f, busy[1], 1e-6f, "busy until the monster has emerged");
            Assert.IsTrue(opened[1]);
            Assert.AreEqual(1, layout.OpenedCount);
            Assert.AreEqual(1, horde.Opened.Count, "the opening heard");

            Assert.IsTrue(ArenaBurrowUseCase.TryEmerge(horde, layout, opened, busy, 5f, EnemyKind.Spitter, 1, 1f, out _));
            Assert.AreEqual(1, horde.Opened.Count, "an open burrow is heard once");
            Assert.AreEqual(layout.BurrowPoints[1], horde.Spawns[1].at);
        }

        [Test]
        public void TryEmerge_KindTheHordeLacks_IsUnsupported_NoHorde_Fails()
        {
            EdgeBurrowsLayout layout = EdgeBurrowsLayout.Around(Vector3.zero, 40f, 4);
            var opened = new bool[4];
            float[] busy = Free(4);
            var horde = new FakeHorde();

            Assert.IsFalse(ArenaBurrowUseCase.TryEmerge(horde, layout, opened, busy, 0f, EnemyKind.Exploder, 0, 1f, out bool unsupported));
            Assert.IsTrue(unsupported);
            Assert.AreEqual(0, horde.Spawns.Count);
            Assert.IsFalse(opened[0]);

            Assert.IsFalse(ArenaBurrowUseCase.TryEmerge(null, layout, opened, busy, 0f, EnemyKind.Crawler, 0, 1f, out unsupported));
            Assert.IsFalse(unsupported);
            Assert.AreEqual(0, layout.OpenedCount);
        }

        [Test]
        public void StandInArea_ASquareRoundTheTank()
        {
            var tank = new Vector3(100f, 3f, -50f);
            Bounds area = ArenaBurrowUseCase.StandInArea(tank, 40f);
            Assert.AreEqual(EdgeBurrowsLayout.Around(tank, 40f, 1).Bounds, area);
            Assert.AreEqual(100f, area.center.x, 1e-4f);
            Assert.AreEqual(-50f, area.center.z, 1e-4f);
            Assert.AreEqual(40f, area.size.x, 1e-4f);
            Assert.AreEqual(40f, area.size.z, 1e-4f);
            Assert.AreEqual(3f, area.min.y, 1e-4f, "on the tank's ground");
        }
    }
}
