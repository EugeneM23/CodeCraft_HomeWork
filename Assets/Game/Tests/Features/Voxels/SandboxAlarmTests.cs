using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The sandbox's alarm (SandboxAlarm): its state lives in the GameContext, not in statics.</summary>
    public sealed class SandboxAlarmTests
    {
        [Test]
        public void Attacked_NoContext_NoAlarm()
        {
            Assume.That(GameContext.TryGetInstance(out _), Is.False, "a GameContext is open in the editor");

            Assert.IsFalse(SandboxAlarm.Attacked(null));
        }

        [Test]
        public void Refresh_OncePerFrame()
        {
            var state = new SandboxAlarmState { Entity = new Entity(), Until = 5f };

            SandboxAlarm.Refresh(state, null, 1f, 7);
            Assert.That(state.Frame, Is.EqualTo(7));
            Assert.That(state.Entity, Is.Null, "nobody is the player now: the watch starts over");
            Assert.That(state.Until, Is.EqualTo(0f));

            state.Until = 3f;
            SandboxAlarm.Refresh(state, null, 1f, 7);
            Assert.That(state.Until, Is.EqualTo(3f), "the same frame: nothing looked at again");
        }

        [Test]
        public void Refresh_AHitHoldsTheAlarm()
        {
            var health = new Health(10, 10);
            var state = new SandboxAlarmState { Health = health, Last = 10 };

            health.Reduce(3);
            SandboxAlarm.Refresh(state, null, 2f, 1);

            Assert.That(state.Until, Is.GreaterThan(2f));
            Assert.That(state.Last, Is.EqualTo(7));
        }
    }
}
