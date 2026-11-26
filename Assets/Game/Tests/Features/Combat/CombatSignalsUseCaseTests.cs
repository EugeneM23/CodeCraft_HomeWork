using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The combat signals are the GameContext's events (CombatSignalsUseCase). Experience picked up is one event with
    /// its amount; the pickup sound listens to it too (it used to have a second, GameSignals.XpPicked).
    /// </summary>
    public sealed class CombatSignalsUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        private readonly List<string> _heard = new();
        private TestContext _context;
        private TestContext _other;

        [SetUp]
        public void SetUp()
        {
            _heard.Clear();
            _context = new TestContext();
            _other = new TestContext();
        }

        [Test]
        public void CannonFired_ReachesItsContextsListeners()
        {
            using Subscription<Vector3, float> a = CombatSignalsUseCase.CannonFired(_context).Subscribe((p, t) => _heard.Add(p.x + " " + t));
            using Subscription<Vector3, float> other = CombatSignalsUseCase.CannonFired(_other).Subscribe((_, _) => _heard.Add("other"));

            CombatSignalsUseCase.RaiseCannonFired(_context, new Vector3(1f, 0f, 0f), 3f);

            Assert.That(_heard, Is.EqualTo(new[] { "1 3" }));
        }

        [Test]
        public void TankStunned_ReachesItsContextsListeners()
        {
            using Subscription<float> a = CombatSignalsUseCase.TankStunned(_context).Subscribe(s => _heard.Add("" + s));
            using Subscription<float> other = CombatSignalsUseCase.TankStunned(_other).Subscribe(_ => _heard.Add("other"));

            CombatSignalsUseCase.RaiseTankStunned(_context, 2f);

            Assert.That(_heard, Is.EqualTo(new[] { "2" }));
        }

        [Test]
        public void TankStunUseCase_Stun_RaisesTankStunned()
        {
            using Subscription<float> a = CombatSignalsUseCase.TankStunned(_context).Subscribe(s => _heard.Add("" + s));

            TankStunUseCase.Stun(_context, new Entity(), 4f);

            Assert.That(_heard, Is.EqualTo(new[] { "4" }));
        }

        [Test]
        public void XpPicked_ReachesEveryListenerOnce_InTheOrderTheySubscribed()
        {
            using Subscription<Vector3, int> run = CombatSignalsUseCase.XpPicked(_context).Subscribe((p, v) => _heard.Add("run " + p.x + " " + v));
            using Subscription<Vector3, int> sound = CombatSignalsUseCase.XpPicked(_context).Subscribe((_, _) => _heard.Add("sound"));
            using Subscription<Vector3, int> other = CombatSignalsUseCase.XpPicked(_other).Subscribe((_, _) => _heard.Add("other"));

            CombatSignalsUseCase.RaiseXpPicked(_context, new Vector3(5f, 0f, 0f), 3);

            Assert.That(_heard, Is.EqualTo(new[] { "run 5 3", "sound" }));
        }

        [Test]
        public void SmokeDeployed_ReachesItsContextsListeners()
        {
            using Subscription<Vector3, float> a = CombatSignalsUseCase.SmokeDeployed(_context).Subscribe((p, r) => _heard.Add(p.x + " " + r));
            using Subscription<Vector3, float> other = CombatSignalsUseCase.SmokeDeployed(_other).Subscribe((_, _) => _heard.Add("other"));

            CombatSignalsUseCase.RaiseSmokeDeployed(_context, new Vector3(7f, 0f, 0f), 9f);

            Assert.That(_heard, Is.EqualTo(new[] { "7 9" }));
        }

        [Test]
        public void RaisingWithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() =>
            {
                CombatSignalsUseCase.RaiseCannonFired(null, Vector3.zero, 0f);
                CombatSignalsUseCase.RaiseTankStunned(null, 1f);
                CombatSignalsUseCase.RaiseXpPicked(null, Vector3.zero, 1);
                CombatSignalsUseCase.RaiseSmokeDeployed(null, Vector3.zero, 1f);
                TankStunUseCase.Stun(null, new Entity(), 1f);
            });
        }
    }
}
