using System.Collections.Generic;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The level's AI entity and the sandbox's tank spawner are values of the GameContext (AIContextAPI), not statics:
    /// LevelAI and EnemyTankSpawner.Active read them there.
    /// </summary>
    public sealed class LevelAIContextTests
    {
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _objects.Clear();
        }

        private GameContext Context()
        {
            var game = new GameObject("GameContext").AddComponent<GameContext>();
            _objects.Add(game.gameObject);
            Assert.IsTrue(GameContext.TryGetInstance(out GameContext found) && found == game);
            return game;
        }

        private MonoEntity Track(IEntity entity)
        {
            var mono = (MonoEntity)entity;
            _objects.Add(mono.gameObject);
            return mono;
        }

        [Test]
        public void Ensure_MakesTheLevelAI_AndTheContextKeepsIt()
        {
            GameContext game = Context();

            MonoEntity level = Track(LevelAI.Ensure());

            Assert.IsTrue(game.TryGetLevelAI(out IEntity kept));
            Assert.That(kept, Is.SameAs(level));
            Assert.That(LevelAI.Current, Is.SameAs(level));
            Assert.That(LevelAI.Ensure(), Is.SameAs(level), "the same one again");
        }

        [Test]
        public void ALevelAIDestroyedWithItsScene_IsNoLongerTheLevels()
        {
            Context();
            MonoEntity level = Track(LevelAI.Ensure());

            Object.DestroyImmediate(level.gameObject);

            Assert.IsNull(LevelAI.Current);
        }

        [Test]
        public void WithoutAContext_EnsureFindsTheScenesOneAgain()
        {
            MonoEntity level = Track(LevelAI.Ensure());

            Assert.That(LevelAI.Ensure(), Is.SameAs(level));
            Assert.IsNull(LevelAI.Current, "nothing keeps it without a GameContext");
        }

        [Test]
        public void EnemyTankSpawner_Active_IsTheContexts()
        {
            Assert.IsNull(EnemyTankSpawner.Active, "no context");
            GameContext game = Context();
            Assert.IsNull(EnemyTankSpawner.Active, "none set");

            var spawner = new GameObject("Spawner").AddComponent<EnemyTankSpawner>();
            _objects.Add(spawner.gameObject);
            game.SetEnemyTankSpawner(spawner);
            Assert.That(EnemyTankSpawner.Active, Is.SameAs(spawner));

            game.DelEnemyTankSpawner();
            Assert.IsNull(EnemyTankSpawner.Active);
        }
    }
}
