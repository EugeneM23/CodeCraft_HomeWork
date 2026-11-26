using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>A context's value made on first use (ContextValueUseCase.GetOrAdd).</summary>
    public sealed class ContextValueUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        /// <summary>A blast far from any house, so the glass breaker finds nothing to break.</summary>
        private static readonly UnityEngine.Vector3 Far = new(0f, -10000f, 0f);

        [Test]
        public void GetOrAdd_MakesTheValueOnce_AndKeepsIt()
        {
            var context = new TestContext();
            int made = 0;

            List<IEntity> first = ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, () => { made++; return new List<IEntity>(); });
            List<IEntity> second = ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, () => { made++; return new List<IEntity>(); });

            Assert.That(second, Is.SameAs(first));
            Assert.That(made, Is.EqualTo(1));
            Assert.IsTrue(context.TryGetTanks(out List<IEntity> kept) && ReferenceEquals(kept, first), "kept in the context");
        }

        [Test]
        public void GetOrAdd_AgainAndRaising_AllocateNothing()
        {
            var context = new TestContext();
            int heard = 0;
            using Subscription<UnityEngine.Vector3, float> listener =
                ExplosionEventsUseCase.Exploded(context).Subscribe((_, _) => heard++);
            void Calls()
            {
                ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, static () => new List<IEntity>());
                ExplosionEventsUseCase.Raise(context, Far, 1f);
                GameSignalsUseCase.RaiseCrushed(context, Far, 1f);
            }

            // Warm up: the first call makes the value, the events and this file's cached static lambda.
            Calls();

            // Unity's own count: GC.GetAllocatedBytesForCurrentThread reads 0 in this editor whatever is allocated.
            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++)
                    Calls();
            }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(
                UnityEngine.TestTools.Constraints.Is.Not), "a value already there and a raise make no garbage");
            Assert.That(heard, Is.EqualTo(101));
        }

        [Test]
        public void GetOrAdd_ReturnsAValueAlreadyThere()
        {
            var context = new TestContext();
            var there = new List<IEntity>();
            context.AddTanks(there);

            Assert.That(ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, () => new List<IEntity>()), Is.SameAs(there));
        }
    }
}
