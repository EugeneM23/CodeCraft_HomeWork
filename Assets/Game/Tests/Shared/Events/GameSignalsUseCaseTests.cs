using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The gameplay signals are the GameContext's events (GameSignalsUseCase): each raise reaches that context's listeners only.</summary>
    public sealed class GameSignalsUseCaseTests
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
        public void ShellExploded_ReachesItsContextsListeners()
        {
            using Subscription<Vector3> a = GameSignalsUseCase.ShellExploded(_context).Subscribe(p => _heard.Add("a " + p.x));
            using Subscription<Vector3> b = GameSignalsUseCase.ShellExploded(_context).Subscribe(p => _heard.Add("b " + p.x));
            using Subscription<Vector3> other = GameSignalsUseCase.ShellExploded(_other).Subscribe(_ => _heard.Add("other"));

            GameSignalsUseCase.RaiseShellExploded(_context, new Vector3(2f, 0f, 0f));

            Assert.That(_heard, Is.EqualTo(new[] { "a 2", "b 2" }), "in the order they subscribed");
        }

        [Test]
        public void MudHit_ReachesItsContextsListeners()
        {
            using Subscription<Vector3, float> a = GameSignalsUseCase.MudHit(_context).Subscribe((p, s) => _heard.Add(p.x + " " + s));
            using Subscription<Vector3, float> other = GameSignalsUseCase.MudHit(_other).Subscribe((_, _) => _heard.Add("other"));

            GameSignalsUseCase.RaiseMudHit(_context, new Vector3(1f, 0f, 0f), 3f);

            Assert.That(_heard, Is.EqualTo(new[] { "1 3" }));
        }

        [Test]
        public void Crushed_ReachesItsContextsListeners()
        {
            using Subscription<Vector3, float> a = GameSignalsUseCase.Crushed(_context).Subscribe((p, s) => _heard.Add(p.x + " " + s));
            using Subscription<Vector3, float> other = GameSignalsUseCase.Crushed(_other).Subscribe((_, _) => _heard.Add("other"));

            GameSignalsUseCase.RaiseCrushed(_context, new Vector3(4f, 0f, 0f), 6f);

            Assert.That(_heard, Is.EqualTo(new[] { "4 6" }));
        }

        [Test]
        public void AirStrikeCalled_ReachesItsContextsListeners()
        {
            using Subscription a = GameSignalsUseCase.AirStrikeCalled(_context).Subscribe(() => _heard.Add("called"));
            using Subscription other = GameSignalsUseCase.AirStrikeCalled(_other).Subscribe(() => _heard.Add("other"));

            GameSignalsUseCase.RaiseAirStrikeCalled(_context);

            Assert.That(_heard, Is.EqualTo(new[] { "called" }));
        }

        [Test]
        public void AirBombDropped_ReachesItsContextsListeners()
        {
            Transform bomb = new GameObject("Bomb").transform;
            try
            {
                Transform heard = null;
                using Subscription<Transform> a = GameSignalsUseCase.AirBombDropped(_context).Subscribe(t => heard = t);
                using Subscription<Transform> other = GameSignalsUseCase.AirBombDropped(_other).Subscribe(_ => _heard.Add("other"));

                GameSignalsUseCase.RaiseAirBombDropped(_context, bomb);

                Assert.That(heard, Is.SameAs(bomb));
                Assert.IsEmpty(_heard);
            }
            finally
            {
                Object.DestroyImmediate(bomb.gameObject);
            }
        }

        [Test]
        public void EachEvent_IsOnePerContext_MadeWhenFirstAskedFor()
        {
            Assert.That(GameSignalsUseCase.Crushed(_context), Is.SameAs(GameSignalsUseCase.Crushed(_context)));
            Assert.That(GameSignalsUseCase.Crushed(_context), Is.Not.SameAs(GameSignalsUseCase.Crushed(_other)));
            Assert.IsFalse(_context.HasShellExplodedEvent(), "not before it is asked for");
            GameSignalsUseCase.ShellExploded(_context);
            Assert.IsTrue(_context.HasShellExplodedEvent());
        }

        [Test]
        public void RaisingWithoutAContext_DoesNothing()
        {
            Assert.DoesNotThrow(() =>
            {
                GameSignalsUseCase.RaiseShellExploded(null, Vector3.zero);
                GameSignalsUseCase.RaiseMudHit(null, Vector3.zero, 1f);
                GameSignalsUseCase.RaiseCrushed(null, Vector3.zero, 1f);
                GameSignalsUseCase.RaiseAirStrikeCalled(null);
                GameSignalsUseCase.RaiseAirBombDropped(null, null);
            });
        }
    }
}
