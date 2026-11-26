using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>The arena director's signals are the GameContext's events (AIEventsUseCase), not static ones.</summary>
    public sealed class AIEventsUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void WaveStarted_ReachesItsContextsListeners_InOrder()
        {
            var context = new TestContext();
            var other = new TestContext();
            var heard = new List<string>();
            using Subscription<int> a = AIEventsUseCase.WaveStarted(context).Subscribe(w => heard.Add("a " + w));
            using Subscription<int> b = AIEventsUseCase.WaveStarted(context).Subscribe(w => heard.Add("b " + w));
            using Subscription<int> elsewhere = AIEventsUseCase.WaveStarted(other).Subscribe(_ => heard.Add("other"));

            AIEventsUseCase.RaiseWaveStarted(context, 2);

            Assert.That(heard, Is.EqualTo(new[] { "a 2", "b 2" }));
        }

        [Test]
        public void ArenaCleared_ReachesItsContextsListeners()
        {
            var context = new TestContext();
            int cleared = 0;
            int elsewhere = 0;
            using Subscription a = AIEventsUseCase.ArenaCleared(context).Subscribe(() => cleared++);
            using Subscription b = AIEventsUseCase.ArenaCleared(new TestContext()).Subscribe(() => elsewhere++);

            AIEventsUseCase.RaiseArenaCleared(context);

            Assert.That(cleared, Is.EqualTo(1));
            Assert.That(elsewhere, Is.Zero);
            Assert.That(AIEventsUseCase.ArenaCleared(context), Is.SameAs(AIEventsUseCase.ArenaCleared(context)));
        }

        [Test]
        public void RaisingWithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() =>
            {
                AIEventsUseCase.RaiseWaveStarted(null, 0);
                AIEventsUseCase.RaiseArenaCleared(null);
            });
        }
    }
}
