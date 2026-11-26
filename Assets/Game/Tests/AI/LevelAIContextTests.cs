using System.Collections.Generic;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The level's AI entity is a value of the GameContext (AIContextAPI), not a static: whoever needs it is handed the
    /// context and reads it there (<see cref="LevelAIUseCase"/>).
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

            MonoEntity level = Track(LevelAIUseCase.Ensure(game));

            Assert.IsTrue(game.TryGetLevelAI(out IEntity kept));
            Assert.That(kept, Is.SameAs(level));
            Assert.IsTrue(LevelAIUseCase.TryGet(game, out IEntity current));
            Assert.That(current, Is.SameAs(level));
            Assert.That(LevelAIUseCase.Ensure(game), Is.SameAs(level), "the same one again");
        }

        [Test]
        public void ALevelAIDestroyedWithItsScene_IsNoLongerTheLevels()
        {
            GameContext game = Context();
            MonoEntity level = Track(LevelAIUseCase.Ensure(game));

            Object.DestroyImmediate(level.gameObject);

            Assert.IsFalse(LevelAIUseCase.TryGet(game, out _));
        }

        [Test]
        public void WithoutAContext_EnsureFindsTheScenesOneAgain()
        {
            GameContext game = null;
            MonoEntity level = Track(LevelAIUseCase.Ensure(game));

            Assert.That(LevelAIUseCase.Ensure(game), Is.SameAs(level));
            Assert.IsFalse(LevelAIUseCase.TryGet(game, out _), "nothing keeps it without a GameContext");
        }
    }
}
