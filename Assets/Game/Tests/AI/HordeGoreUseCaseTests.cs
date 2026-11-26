using Game.Horde;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// Rules of the horde's blood and slime (<see cref="HordeGoreUseCase"/>): which spill a death gets and the frame's
    /// budget, a torn body's size and throw, a run-over corpse's goo, the torn skins, the acid splashes.
    /// </summary>
    public sealed class HordeGoreUseCaseTests
    {
        private GameObject _tank;

        [TearDown]
        public void TearDown()
        {
            if (_tank != null)
                Object.DestroyImmediate(_tank);
        }

        [Test]
        public void HasOwnGoo_WhenTheOptionsGiveAPalette()
        {
            Assert.IsFalse(HordeGoreUseCase.HasOwnGoo(null));
            Assert.IsFalse(HordeGoreUseCase.HasOwnGoo(new Color[0]));
            Assert.IsTrue(HordeGoreUseCase.HasOwnGoo(new[] { Color.yellow }));
        }

        [Test]
        public void GooDrops_AtLeastTheMinimum()
        {
            Assert.AreEqual(HordeGoreUseCase.GOO_MIN_DROPS, HordeGoreUseCase.GooDrops(10));
            Assert.AreEqual(HordeGoreUseCase.GOO_MIN_DROPS + 12, HordeGoreUseCase.GooDrops(HordeGoreUseCase.GOO_MIN_DROPS + 12));
        }

        [Test]
        public void HasSprayLeft_WhileUnderTheBudget()
        {
            Assert.IsTrue(HordeGoreUseCase.HasSprayLeft(2, 3));
            Assert.IsFalse(HordeGoreUseCase.HasSprayLeft(3, 3));
            Assert.IsFalse(HordeGoreUseCase.HasSprayLeft(0, 0));
        }

        [Test]
        public void PickSpill_ByCause_OwnGoo_AndTheBudget()
        {
            Assert.AreEqual(HordeSpill.UnderHull, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Crushed, false, 9, 3));
            Assert.AreEqual(HordeSpill.UnderHull, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Crushed, true, 0, 3));
            Assert.AreEqual(HordeSpill.Goo, HordeGoreUseCase.PickSpill(true, HordeDeathCause.Crushed, false, 0, 3), "torn: a shell's goo");
            Assert.AreEqual(HordeSpill.None, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Fell, false, 0, 3));
            Assert.AreEqual(HordeSpill.None, HordeGoreUseCase.PickSpill(true, HordeDeathCause.Fell, true, 0, 3));
            Assert.AreEqual(HordeSpill.Splat, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Damaged, true, 9, 3), "no budget for a splat");
            Assert.AreEqual(HordeSpill.Goo, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Damaged, false, 2, 3));
            Assert.AreEqual(HordeSpill.Queued, HordeGoreUseCase.PickSpill(false, HordeDeathCause.Killed, false, 3, 3));
            Assert.That(() => { HordeGoreUseCase.PickSpill(false, HordeDeathCause.Damaged, false, 1, 3); }, NoAllocation.Constraint);
        }

        [Test]
        public void TornHeight_IsTwiceTheBodyAtTheKindsAndTheModelsSize()
        {
            Assert.AreEqual(HordeTargets.BODY_HEIGHT * 2f, HordeGoreUseCase.TornHeight(1f, 1f), 1e-6f);
            Assert.AreEqual(HordeTargets.BODY_HEIGHT * 2f * 1.5f * 2f, HordeGoreUseCase.TornHeight(1.5f, 2f), 1e-5f);
        }

        [Test]
        public void TearThrow_OnTheShellsWay_ElseAwayFromTheTank_ElseNowhere()
        {
            var at = new Vector3(3f, 1f, 4f);
            Vector3 way = HordeGoreUseCase.TearThrow(at, new Vector3(3f, 2f, 4f), 1f, null, out float push);
            AssertNear(new Vector3(0.6f, 0f, 0.8f), way);
            Assert.Greater(push, 0f, "the shell throws them");
            HordeGoreUseCase.TearThrow(at, new Vector3(3f, 2f, 4f), 2f, null, out float harder);
            Assert.AreEqual(push * 2f, harder, 1e-5f, "«Мощный фугас» throws them harder");

            _tank = new GameObject("GoreTank");
            way = HordeGoreUseCase.TearThrow(at, new Vector3(0f, 5f, 0f), 1f, _tank.transform, out push);
            AssertNear(new Vector3(0.6f, 0f, 0.8f), way);
            Assert.AreEqual(0f, push, "no shell's way: no push");

            way = HordeGoreUseCase.TearThrow(at, Vector3.zero, 1f, null, out push);
            AssertNear(Vector3.zero, way);
            Assert.AreEqual(0f, push);
            Assert.That(() => { HordeGoreUseCase.TearThrow(at, Vector3.forward, 1f, null, out _); }, NoAllocation.Constraint);
        }

        [Test]
        public void SquashThrow_UpAndOutToTheCorpsesSideOfTheHull()
        {
            var squash = new HordeSquash(new Vector3(0f, 1f, 0f), Vector3.zero, Quaternion.identity, new float3(1f, 0.9f, 2f),
                Vector3.right, Vector3.forward);

            Vector3 way = HordeGoreUseCase.SquashThrow(new Vector3(2f, 0f, 0f), squash, out Vector3 at);
            AssertNear(new Vector3(2f, 0.3f, 0f), at);
            AssertNear(new Vector3(0.7f, 1f, 0f), way);

            way = HordeGoreUseCase.SquashThrow(new Vector3(-2f, 0f, 1f), squash, out at);
            AssertNear(new Vector3(-2f, 0.3f, 1f), at);
            AssertNear(new Vector3(-0.7f, 1f, 0f), way);
            Assert.That(() => { HordeGoreUseCase.SquashThrow(Vector3.one, squash, out _); }, NoAllocation.Constraint);
        }

        [Test]
        public void FleshOf_IsTheTorsosSkin_OrTheFallback()
        {
            var fallback = new Color32[] { Color.green };
            var torso = new Color32[] { Color.red };

            Assert.AreSame(fallback, HordeGoreUseCase.FleshOf(null, fallback));
            Assert.AreSame(fallback, HordeGoreUseCase.FleshOf(new[] { torso }, fallback), "no torso");
            Assert.AreSame(fallback, HordeGoreUseCase.FleshOf(new Color32[][] { torso, null }, fallback));
            Assert.AreSame(fallback, HordeGoreUseCase.FleshOf(new[] { torso, new Color32[0] }, fallback));
            Assert.AreSame(torso, HordeGoreUseCase.FleshOf(new[] { fallback, torso }, fallback));
        }

        [Test]
        public void SplashesAcid_OnTheGround_WhileTheBudgetLasts()
        {
            Assert.IsTrue(HordeGoreUseCase.SplashesAcid(HordeShotEventType.HitGround, 1, 2));
            Assert.IsFalse(HordeGoreUseCase.SplashesAcid(HordeShotEventType.HitGround, 2, 2));
            Assert.IsFalse(HordeGoreUseCase.SplashesAcid(HordeShotEventType.HitTank, 0, 2));
            Assert.IsFalse(HordeGoreUseCase.SplashesAcid(HordeShotEventType.Fired, 0, 2));
        }

        [Test]
        public void QueuedGoo_ARing_TheOldestFirst_WhileTheBudgetLasts()
        {
            int head = 0, count = 0;
            Assert.AreEqual(0, HordeGoreUseCase.QueueSlot(ref head, ref count, 4));
            Assert.AreEqual(1, HordeGoreUseCase.QueueSlot(ref head, ref count, 4));
            Assert.AreEqual(2, HordeGoreUseCase.QueueSlot(ref head, ref count, 4));
            Assert.AreEqual(3, count);

            Assert.IsTrue(HordeGoreUseCase.TryTakeQueued(ref head, ref count, 4, 0, 2, out int slot));
            Assert.AreEqual(0, slot, "the oldest first");
            Assert.IsTrue(HordeGoreUseCase.TryTakeQueued(ref head, ref count, 4, 1, 2, out slot));
            Assert.AreEqual(1, slot);
            Assert.IsFalse(HordeGoreUseCase.TryTakeQueued(ref head, ref count, 4, 2, 2, out slot), "the frame's budget is spent");
            Assert.AreEqual(1, count, "the rest waits");
            Assert.IsTrue(HordeGoreUseCase.TryTakeQueued(ref head, ref count, 4, 0, 2, out slot));
            Assert.AreEqual(2, slot);
            Assert.IsFalse(HordeGoreUseCase.TryTakeQueued(ref head, ref count, 4, 0, 2, out _), "none left");
        }

        [Test]
        public void QueueSlot_AFullRing_TheOldestGivesWay()
        {
            int head = 0, count = 0;
            for (int k = 0; k < 4; k++)
                HordeGoreUseCase.QueueSlot(ref head, ref count, 4);

            Assert.AreEqual(0, HordeGoreUseCase.QueueSlot(ref head, ref count, 4), "into the oldest's place");
            Assert.AreEqual(1, head, "the oldest is now the next one");
            Assert.AreEqual(4, count);
            Assert.That(() => { HordeGoreUseCase.QueueSlot(ref head, ref count, 4); }, NoAllocation.Constraint);
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f, "x");
            Assert.AreEqual(expected.y, actual.y, 1e-4f, "y");
            Assert.AreEqual(expected.z, actual.z, 1e-4f, "z");
        }
    }
}
