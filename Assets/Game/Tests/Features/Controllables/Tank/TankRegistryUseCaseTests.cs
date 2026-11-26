using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The tanks enabled in the scene, kept in the GameContext (TankRegistryUseCase).</summary>
    public sealed class TankRegistryUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void Register_OnceEach_TheFirstMakesTheList()
        {
            var context = new TestContext();
            var tank = new Entity();

            Assert.That(TankRegistryUseCase.Tanks(context), Is.Empty);
            TankRegistryUseCase.Register(context, tank);
            TankRegistryUseCase.Register(context, tank);

            Assert.That(TankRegistryUseCase.Tanks(context), Is.EqualTo(new IEntity[] { tank }));
        }

        [Test]
        public void Unregister_TakesItOut()
        {
            var context = new TestContext();
            var tank = new Entity();
            var other = new Entity();
            TankRegistryUseCase.Register(context, tank);
            TankRegistryUseCase.Register(context, other);

            TankRegistryUseCase.Unregister(context, tank);

            Assert.That(TankRegistryUseCase.Tanks(context), Is.EqualTo(new IEntity[] { other }));
            Assert.DoesNotThrow(() => TankRegistryUseCase.Unregister(new TestContext(), tank), "no list yet");
        }

        [Test]
        public void Tanks_NoneWithoutAContext()
        {
            Assert.That(TankRegistryUseCase.Tanks(null), Is.Empty);
        }

        [Test]
        public void TryGetBody_OnlyAPutTogetherTank()
        {
            var body = new GameObject("Tank");
            try
            {
                var tank = new Entity();
                Assert.IsFalse(TankRegistryUseCase.TryGetBody(tank, out _), "not installed yet");
                tank.AddTransform(body.transform);
                Assert.IsTrue(TankRegistryUseCase.TryGetBody(tank, out Transform found));
                Assert.That(found, Is.SameAs(body.transform));
                Assert.IsFalse(TankRegistryUseCase.TryGetBody(null, out _));
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }
    }
}
