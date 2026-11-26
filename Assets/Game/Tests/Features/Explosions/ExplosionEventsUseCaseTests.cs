using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The level's blasts are the GameContext's event (ExplosionEventsUseCase), not a static one.</summary>
    public sealed class ExplosionEventsUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void Exploded_IsOnePerContext()
        {
            var a = new TestContext();
            var b = new TestContext();

            Assert.That(ExplosionEventsUseCase.Exploded(a), Is.SameAs(ExplosionEventsUseCase.Exploded(a)));
            Assert.That(ExplosionEventsUseCase.Exploded(a), Is.Not.SameAs(ExplosionEventsUseCase.Exploded(b)));
            Assert.IsTrue(a.TryGetExplodedEvent(out IEvent<Vector3, float> kept) && kept == ExplosionEventsUseCase.Exploded(a));
        }

        [Test]
        public void Raise_ReachesTheContextsListeners_InTheOrderTheySubscribed_AndNoOtherContexts()
        {
            var context = new TestContext();
            var other = new TestContext();
            var heard = new List<string>();
            using Subscription<Vector3, float> first = ExplosionEventsUseCase.Exploded(context).Subscribe((p, r) => heard.Add($"1 {p.x} {r}"));
            using Subscription<Vector3, float> second = ExplosionEventsUseCase.Exploded(context).Subscribe((p, r) => heard.Add($"2 {p.x} {r}"));
            using Subscription<Vector3, float> elsewhere = ExplosionEventsUseCase.Exploded(other).Subscribe((_, _) => heard.Add("other"));

            ExplosionEventsUseCase.Raise(context, new Vector3(3f, 0f, 0f), 5f);

            Assert.That(heard, Is.EqualTo(new[] { "1 3 5", "2 3 5" }));
        }

        [Test]
        public void Raise_WithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() => ExplosionEventsUseCase.Raise(null, Vector3.zero, 5f));
        }

        [Test]
        public void ADisposedListener_HearsNoMore()
        {
            var context = new TestContext();
            int heard = 0;
            Subscription<Vector3, float> listener = ExplosionEventsUseCase.Exploded(context).Subscribe((_, _) => heard++);

            listener.Dispose();
            ExplosionEventsUseCase.Raise(context, Vector3.zero, 5f);

            Assert.That(heard, Is.Zero);
        }

        [Test]
        public void Raise_OnceTheEventIsMade_AllocatesNothing()
        {
            var context = new TestContext();
            int heard = 0;
            using Subscription<Vector3, float> listener = ExplosionEventsUseCase.Exploded(context).Subscribe((_, _) => heard++);
            var far = new Vector3(0f, -10000f, 0f);
            ExplosionEventsUseCase.Raise(context, far, 1f);

            // Unity's own count: GC.GetAllocatedBytesForCurrentThread reads 0 in this editor whatever is allocated.
            Assert.That(() =>
            {
                for (int i = 0; i < 100; i++)
                    ExplosionEventsUseCase.Raise(context, far, 1f);
            }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(
                UnityEngine.TestTools.Constraints.Is.Not), "a blast makes no new Func or other garbage");
            Assert.That(heard, Is.EqualTo(101));
        }
    }
}
