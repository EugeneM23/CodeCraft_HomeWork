using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;

namespace Game.Tests
{
    /// <summary>The elite's bar is the GameContext's (EliteStatusUseCase): its state and its three events, per level.</summary>
    public sealed class EliteStatusUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        private TestContext _context;
        private readonly List<string> _heard = new();
        private Subscription _appeared;
        private Subscription<float> _health;
        private Subscription _died;

        [SetUp]
        public void SetUp()
        {
            _heard.Clear();
            _context = new TestContext();
            _appeared = EliteStatusUseCase.Appeared(_context).Subscribe(() => _heard.Add("appeared"));
            _health = EliteStatusUseCase.HealthChanged(_context).Subscribe(h => _heard.Add("health " + (int)(h * 100f)));
            _died = EliteStatusUseCase.Died(_context).Subscribe(() => _heard.Add("died"));
        }

        [TearDown]
        public void TearDown()
        {
            _appeared.Dispose();
            _health.Dispose();
            _died.Dispose();
        }

        [Test]
        public void AnEliteComes_LosesHealth_AndDies()
        {
            EliteStatusUseCase.ReportAppeared(_context, 1f);
            Assert.IsTrue(EliteStatusUseCase.IsAlive(_context));
            Assert.That(EliteStatusUseCase.Health01(_context), Is.EqualTo(1f));

            EliteStatusUseCase.ReportHealth(_context, 0.5f);
            Assert.That(EliteStatusUseCase.Health01(_context), Is.EqualTo(0.5f));

            EliteStatusUseCase.ReportDied(_context);
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_context));
            Assert.That(EliteStatusUseCase.Health01(_context), Is.Zero);

            Assert.That(_heard, Is.EqualTo(new[] { "appeared", "health 50", "died" }));
        }

        [Test]
        public void HealthAndDeath_WithoutAnEliteAlive_AreNotHeard()
        {
            EliteStatusUseCase.ReportHealth(_context, 0.5f);
            EliteStatusUseCase.ReportDied(_context);

            Assert.IsEmpty(_heard);
        }

        [Test]
        public void TheSameHealthAgain_IsNotHeard()
        {
            EliteStatusUseCase.ReportAppeared(_context, 1f);
            EliteStatusUseCase.ReportHealth(_context, 1f);

            Assert.That(_heard, Is.EqualTo(new[] { "appeared" }));
        }

        [Test]
        public void EachLevel_HasItsOwnBar()
        {
            var other = new TestContext();
            EliteStatusUseCase.ReportAppeared(_context, 1f);

            Assert.IsFalse(EliteStatusUseCase.IsAlive(other));
            Assert.IsFalse(EliteStatusUseCase.IsAlive(null), "none without a level");
            Assert.That(EliteStatusUseCase.Health01(null), Is.Zero);
        }

        [Test]
        public void ReportingWithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() =>
            {
                EliteStatusUseCase.ReportAppeared(null, 1f);
                EliteStatusUseCase.ReportHealth(null, 0.5f);
                EliteStatusUseCase.ReportDied(null);
            });
        }
    }
}
