using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>A tank's armour reports its hits to the level's GameContext events (TankArmourEventsUseCase), not static ones.</summary>
    public sealed class TankArmourEventsUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        private TestContext _context;
        private TankArmour _armour;
        private readonly List<string> _heard = new();

        [SetUp]
        public void SetUp()
        {
            _heard.Clear();
            _context = new TestContext();
            _armour = new GameObject("Tank").AddComponent<TankArmour>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_armour.gameObject);

        private static ArmourHit ModuleHit(string zone) =>
            new() { Zone = zone, Result = new ArmourResult { Outcome = ArmourOutcome.ModuleHit } };

        [Test]
        public void Report_RaisesHit_ThenModuleDamaged_WithTheTally()
        {
            using Subscription<ArmourHit> hits = TankArmourEventsUseCase.Hit(_context).Subscribe(h => _heard.Add("hit " + h.Zone));
            using Subscription<TankArmour, string, int> modules = TankArmourEventsUseCase.ModuleDamaged(_context)
                .Subscribe((armour, zone, count) => _heard.Add((armour == _armour ? "this " : "other ") + zone + " " + count));

            _armour.Report(_context, ModuleHit("Ammo"));
            _armour.Report(_context, ModuleHit("Ammo"));

            Assert.That(_heard, Is.EqualTo(new[] { "hit Ammo", "this Ammo 1", "hit Ammo", "this Ammo 2" }));
        }

        [Test]
        public void APlateHit_IsReported_ButDamagesNoModule()
        {
            using Subscription<ArmourHit> hits = TankArmourEventsUseCase.Hit(_context).Subscribe(h => _heard.Add("hit"));
            using Subscription<TankArmour, string, int> modules = TankArmourEventsUseCase.ModuleDamaged(_context)
                .Subscribe((_, _, _) => _heard.Add("module"));

            _armour.Report(_context, new ArmourHit { Zone = "Hull", Result = new ArmourResult { Outcome = ArmourOutcome.Ricochet } });

            Assert.That(_heard, Is.EqualTo(new[] { "hit" }));
        }

        [Test]
        public void TheEvents_AreOnePerContext()
        {
            var other = new TestContext();
            Assert.That(TankArmourEventsUseCase.Hit(_context), Is.SameAs(TankArmourEventsUseCase.Hit(_context)));
            Assert.That(TankArmourEventsUseCase.Hit(_context), Is.Not.SameAs(TankArmourEventsUseCase.Hit(other)));
            Assert.That(TankArmourEventsUseCase.ModuleDamaged(_context), Is.Not.SameAs(TankArmourEventsUseCase.ModuleDamaged(other)));
        }

        [Test]
        public void Report_WithoutAContext_StillTalliesTheModule()
        {
            _armour.Report(null, ModuleHit("Ammo"));

            Assert.That(_armour.ModuleHits["Ammo"], Is.EqualTo(1));
        }
    }
}
