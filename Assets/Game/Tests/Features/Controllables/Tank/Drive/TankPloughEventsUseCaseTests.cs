using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A plough impact is the GameContext's event (TankPloughEventsUseCase), not a static one.</summary>
    public sealed class TankPloughEventsUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void Ploughed_ReachesItsContextsListeners_InOrder()
        {
            var context = new TestContext();
            var other = new TestContext();
            var heard = new List<string>();
            using Subscription<Vector3, float> a = TankPloughEventsUseCase.Ploughed(context).Subscribe((p, s) => heard.Add("a " + p.x));
            using Subscription<Vector3, float> b = TankPloughEventsUseCase.Ploughed(context).Subscribe((p, s) => heard.Add("b " + p.x));
            using Subscription<Vector3, float> elsewhere = TankPloughEventsUseCase.Ploughed(other).Subscribe((_, _) => heard.Add("other"));

            TankPloughEventsUseCase.RaisePloughed(context, new Vector3(2f, 0f, 0f), 1f);

            Assert.That(heard, Is.EqualTo(new[] { "a 2", "b 2" }));
            Assert.That(TankPloughEventsUseCase.Ploughed(context), Is.SameAs(TankPloughEventsUseCase.Ploughed(context)));
        }

        [Test]
        public void RaisePloughed_WithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() => TankPloughEventsUseCase.RaisePloughed(null, Vector3.zero, 1f));
        }
    }
}
