using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The wave rules of an arena as pure functions: strength, live limit and refill, due waves, the queue, the clear.</summary>
    public sealed class ArenaWaveUseCaseTests
    {
        private sealed class CountingHorde : IArenaHorde
        {
            public int Alive;
            public int AliveCount => Alive;
            public float EmergeSeconds => 1f;
            public bool Spawn(EnemyKind kind, Vector3 at, float healthScale, float damageScale) => true;

            public void BurrowOpened(Vector3 at)
            {
            }

            public void WaveStarted()
            {
            }

            public void ResetForArena()
            {
            }
        }

        private readonly List<Object> _assets = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        private ArenaWaves Waves(int limit, float chapter)
        {
            var asset = ScriptableObject.CreateInstance<ArenaWaves>();
            asset.liveLimit = limit;
            asset.chapterMultiplier = chapter;
            _assets.Add(asset);
            return asset;
        }

        private static ArenaWave Wave(float delay, float interval, params ArenaWaveEntry[] entries) =>
            new() { delay = delay, spawnInterval = interval, entries = entries };

        [Test]
        public void Strength_ChapterTimesSixPercentPerArena()
        {
            Assert.AreEqual(1.6f * 1.12f, ArenaWaveUseCase.Strength(Waves(40, 1.6f), 3), 1e-5f);
            Assert.AreEqual(1f, ArenaWaveUseCase.Strength(null, 1), 1e-6f, "no waves: chapter 1");
            Assert.AreEqual(1.06f, ArenaWaveUseCase.Strength(Waves(40, 0f), 2), 1e-6f, "an unset chapter multiplier counts as 1");
            Assert.AreEqual(2f, ArenaWaveUseCase.Strength(Waves(40, 2f), 0), 1e-6f, "arena 0 counts as the first");
        }

        [Test]
        public void LiveLimit_TheWavesOrTheDefault()
        {
            Assert.AreEqual(25, ArenaWaveUseCase.LiveLimit(Waves(25, 1f)));
            Assert.AreEqual(ArenaDirector.DEFAULT_LIVE_LIMIT, ArenaWaveUseCase.LiveLimit(Waves(0, 1f)));
            Assert.AreEqual(ArenaDirector.DEFAULT_LIVE_LIMIT, ArenaWaveUseCase.LiveLimit(null));
        }

        [Test]
        public void IsWaveDue_AfterItsDelay_AMissingWaveAtOnce()
        {
            ArenaWave[] waves = { Wave(2f, 0f), null };
            Assert.IsFalse(ArenaWaveUseCase.IsWaveDue(waves, 2, 0, 1.9f));
            Assert.IsTrue(ArenaWaveUseCase.IsWaveDue(waves, 2, 0, 2f));
            Assert.IsTrue(ArenaWaveUseCase.IsWaveDue(waves, 2, 1, 0f), "a missing wave is due at once");
            Assert.IsFalse(ArenaWaveUseCase.IsWaveDue(waves, 2, 2, 100f), "no waves left");
            Assert.IsFalse(ArenaWaveUseCase.IsWaveDue(null, 0, 0, 100f), "no waves at all");
        }

        [Test]
        public void QueueCapacity_KeptWhenItFits_ElseNextPowerOfTwo()
        {
            Assert.AreEqual(64, ArenaWaveUseCase.QueueCapacity(64, 10));
            Assert.AreEqual(64, ArenaWaveUseCase.QueueCapacity(64, 64));
            Assert.AreEqual(128, ArenaWaveUseCase.QueueCapacity(64, 65));
        }

        [Test]
        public void SpawnInterval_NeverNegative()
        {
            Assert.AreEqual(0.2f, ArenaWaveUseCase.SpawnInterval(Wave(0f, 0.2f)));
            Assert.AreEqual(0f, ArenaWaveUseCase.SpawnInterval(Wave(0f, -1f)));
        }

        [Test]
        public void Enqueue_Interleaved_WhatDoesNotFitIsDropped()
        {
            var queue = new EnemyKind[8];
            int tail = 1;
            ArenaWaveUseCase.Enqueue(Wave(0f, 0f, new ArenaWaveEntry(EnemyKind.Crawler, 3), new ArenaWaveEntry(EnemyKind.Spitter, 1)),
                queue, ref tail);
            Assert.AreEqual(5, tail);
            CollectionAssert.AreEqual(new[] { EnemyKind.Crawler, EnemyKind.Spitter, EnemyKind.Crawler, EnemyKind.Crawler },
                new[] { queue[1], queue[2], queue[3], queue[4] });

            var small = new EnemyKind[2];
            int smallTail = 0;
            ArenaWaveUseCase.Enqueue(Wave(0f, 0f, new ArenaWaveEntry(EnemyKind.Spitter, 5)), small, ref smallTail);
            Assert.AreEqual(2, smallTail, "a full queue drops the rest");

            int none = 0;
            ArenaWaveUseCase.Enqueue(new ArenaWave { entries = null }, small, ref none);
            Assert.AreEqual(0, none, "a wave without entries adds nothing");
        }

        [Test]
        public void Refill_OnUnderSeventyPercent_OffAtTheLimit()
        {
            Assert.IsTrue(ArenaWaveUseCase.Refill(false, 27, 40), "under 70 % (28)");
            Assert.IsFalse(ArenaWaveUseCase.Refill(false, 29, 40), "above 70 %: stays off");
            Assert.IsTrue(ArenaWaveUseCase.Refill(true, 29, 40), "above 70 %: stays on");
            Assert.IsFalse(ArenaWaveUseCase.Refill(true, 40, 40), "at the limit");
        }

        [Test]
        public void IsCleared_EveryWaveOut_NothingWaiting_NothingAlive()
        {
            var horde = new CountingHorde();
            Assert.IsTrue(ArenaWaveUseCase.IsCleared(2, 2, 0, 0, horde));
            Assert.IsTrue(ArenaWaveUseCase.IsCleared(2, 2, 0, 0, null), "no horde: nothing alive");
            Assert.IsFalse(ArenaWaveUseCase.IsCleared(1, 2, 0, 0, horde), "a wave to come");
            Assert.IsFalse(ArenaWaveUseCase.IsCleared(2, 2, 1, 0, horde), "one queued");
            Assert.IsFalse(ArenaWaveUseCase.IsCleared(2, 2, 0, 1, horde), "one summoned");
            horde.Alive = 1;
            Assert.IsFalse(ArenaWaveUseCase.IsCleared(2, 2, 0, 0, horde), "one alive");
        }
    }
}
