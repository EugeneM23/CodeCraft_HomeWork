using System;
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
            // Warm up: the first call makes the event and JITs the paths.
            ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, static () => new List<IEntity>());
            ExplosionEventsUseCase.Raise(context, UnityEngine.Vector3.zero, 1f);
            GameSignalsUseCase.RaiseCrushed(context, UnityEngine.Vector3.zero, 1f);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                ContextValueUseCase.GetOrAdd(context, TankContextAPI.Tanks, static () => new List<IEntity>());
                ExplosionEventsUseCase.Raise(context, UnityEngine.Vector3.zero, 1f);
                GameSignalsUseCase.RaiseCrushed(context, UnityEngine.Vector3.zero, 1f);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(allocated, Is.Zero, "a value already there and a raise make no garbage");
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
