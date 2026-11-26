using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Playables;

namespace Game.Tests
{
    public sealed class KnockdownUseCaseTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("Body");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        [Test]
        public void CanKnock_OnlyAnUpBodyWithAFallAndAnAnimator()
        {
            var fall = new AnimationClip();
            Animator animator = _root.AddComponent<Animator>();
            try
            {
                Assert.IsTrue(KnockdownUseCase.CanKnock(false, fall, animator));
                Assert.IsFalse(KnockdownUseCase.CanKnock(true, fall, animator), "down already");
                Assert.IsFalse(KnockdownUseCase.CanKnock(false, null, animator), "no fall");
                Assert.IsFalse(KnockdownUseCase.CanKnock(false, fall, null), "no Animator");
            }
            finally
            {
                Object.DestroyImmediate(fall);
            }
        }

        [Test]
        public void Stop_ZeroesTheMoveDirection()
        {
            var entity = new Entity("Body");
            var direction = new ReactiveVariable<Vector3>(Vector3.forward);
            entity.AddMoveDirection(direction);
            KnockdownUseCase.Stop(entity);
            Assert.AreEqual(Vector3.zero, direction.Value);

            Assert.DoesNotThrow(() => KnockdownUseCase.Stop(new Entity("NoMove")));
        }

        [Test]
        public void IgnoreVehicle_TurnsContactsOffAndBackOn()
        {
            Collider own = _root.AddComponent<BoxCollider>();
            var hull = new GameObject("Hull");
            try
            {
                Collider vehicle = hull.AddComponent<BoxCollider>();
                KnockdownUseCase.IgnoreVehicle(new[] { own }, new[] { vehicle }, true);
                Assert.IsTrue(Physics.GetIgnoreCollision(own, vehicle));
                KnockdownUseCase.IgnoreVehicle(new[] { own }, new[] { vehicle }, false);
                Assert.IsFalse(Physics.GetIgnoreCollision(own, vehicle));
                Assert.DoesNotThrow(() => KnockdownUseCase.IgnoreVehicle(new[] { own }, null, true));
            }
            finally
            {
                Object.DestroyImmediate(hull);
            }
        }

        [Test]
        public void PinAndUnpin_KinematicWhileDown_ThenAsBefore()
        {
            Rigidbody body = _root.AddComponent<Rigidbody>();
            body.isKinematic = false;
            bool was = true;
            KnockdownUseCase.Pin(body, ref was);
            Assert.IsTrue(body.isKinematic);
            Assert.IsFalse(was);
            KnockdownUseCase.Unpin(body, was);
            Assert.IsFalse(body.isKinematic);

            bool untouched = true;
            Assert.DoesNotThrow(() => KnockdownUseCase.Pin(null, ref untouched));
            Assert.IsTrue(untouched);
            Assert.DoesNotThrow(() => KnockdownUseCase.Unpin(null, false));
        }

        [Test]
        public void PlayFallAndStopFall_MakeAndDestroyTheGraph()
        {
            Animator animator = _root.AddComponent<Animator>();
            var fall = new AnimationClip();
            var graph = new PlayableGraph();
            try
            {
                KnockdownUseCase.PlayFall(animator, fall, ref graph);
                Assert.IsTrue(graph.IsValid());
                KnockdownUseCase.StopFall(ref graph);
                Assert.IsFalse(graph.IsValid());
                Assert.DoesNotThrow(() => KnockdownUseCase.StopFall(ref graph), "a second stop does nothing");
            }
            finally
            {
                if (graph.IsValid())
                    graph.Destroy();
                Object.DestroyImmediate(fall);
            }
        }

        [Test]
        public void Hold_PutsTheBodyBackWhereItWentDown()
        {
            var at = new Vector3(1f, 0f, 2f);
            _root.transform.position = new Vector3(3f, 0f, 2f);
            KnockdownUseCase.Hold(_root.transform, at);
            Assert.AreEqual(at, _root.transform.position);
            Assert.DoesNotThrow(() => KnockdownUseCase.Hold(null, at));
        }

        [Test]
        public void LieOn_GetsUpOnceTheLieTimeHasPassed()
        {
            float lying = 0f;
            Assert.IsFalse(KnockdownUseCase.LieOn(ref lying, 1f, 2.5f));
            Assert.IsFalse(KnockdownUseCase.LieOn(ref lying, 1f, 2.5f));
            Assert.IsTrue(KnockdownUseCase.LieOn(ref lying, 1f, 2.5f));
            Assert.AreEqual(3f, lying);
        }

        [Test]
        public void IsDead_OnlyWithHealthAtZero()
        {
            var alive = new Entity("Alive");
            alive.AddHealth(new Health(5, 5));
            var dead = new Entity("Dead");
            dead.AddHealth(new Health(0, 5));
            Assert.IsFalse(KnockdownUseCase.IsDead(alive));
            Assert.IsTrue(KnockdownUseCase.IsDead(dead));
            Assert.IsFalse(KnockdownUseCase.IsDead(new Entity("NoHealth")), "no health: not dead");
        }
    }
}
