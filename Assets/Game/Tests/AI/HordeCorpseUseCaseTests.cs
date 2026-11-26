using Game.Horde;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// Rules of the horde's corpses (<see cref="HordeCorpseUseCase"/>): which deaths leave one, how deep it sinks, and the
    /// band under the moving hull where the tracks run them over.
    /// </summary>
    public sealed class HordeCorpseUseCaseTests
    {
        private GameObject _tank;

        [TearDown]
        public void TearDown()
        {
            if (_tank != null)
                Object.DestroyImmediate(_tank);
        }

        [Test]
        public void LeavesCorpse_UnlessTornOrPoppedUnderTheHull()
        {
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(false, HordeDeathCause.Damaged, true));
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(false, HordeDeathCause.Killed, true));
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(false, HordeDeathCause.Explosion, true));
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(false, HordeDeathCause.Fell, true));
            Assert.IsFalse(HordeCorpseUseCase.LeavesCorpse(false, HordeDeathCause.Crushed, true), "popped under the hull");
            Assert.IsFalse(HordeCorpseUseCase.LeavesCorpse(true, HordeDeathCause.Damaged, true), "torn into chunks");
        }

        [Test]
        public void LeavesCorpse_TornToo_WhileTheChunksAreOff()
        {
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(true, HordeDeathCause.Damaged, false), "no chunks: the body stays");
            Assert.IsTrue(HordeCorpseUseCase.LeavesCorpse(true, HordeDeathCause.Explosion, false));
            Assert.IsFalse(HordeCorpseUseCase.LeavesCorpse(true, HordeDeathCause.Crushed, false), "popped under the hull");
        }

        [Test]
        public void SinkDepth_GrowsWithTheKindAndTheModel()
        {
            Assert.AreEqual(1.2f, HordeCorpseUseCase.SinkDepth(1f, 1f), 1e-6f);
            Assert.AreEqual(3.6f, HordeCorpseUseCase.SinkDepth(1.5f, 2f), 1e-5f);
        }

        [Test]
        public void TryGetSquash_NeedsAMovingTankWithABody()
        {
            Assert.IsFalse(HordeCorpseUseCase.TryGetSquash(default, out _), "no tank");

            _tank = new GameObject("CorpseSquashTank");
            Assert.IsFalse(HordeCorpseUseCase.TryGetSquash(new HordeTankHull(_tank.transform, null, Vector3.up, Vector3.one), out _),
                "no body");

            Rigidbody body = Body(new Vector3(0f, 0f, 0.3f));
            Assert.IsFalse(HordeCorpseUseCase.TryGetSquash(new HordeTankHull(_tank.transform, body, Vector3.up, Vector3.one), out _),
                "slower than the squash speed");
        }

        [Test]
        public void TryGetSquash_IsTheBandRoundTheHullsBottom()
        {
            _tank = new GameObject("CorpseSquashTank");
            _tank.transform.SetPositionAndRotation(new Vector3(2f, 0f, 3f), Quaternion.Euler(0f, 90f, 0f));
            Rigidbody body = Body(new Vector3(2f, 0f, 0f));
            var hull = new HordeTankHull(_tank.transform, body, new Vector3(0f, 1f, 0f), new Vector3(1.5f, 1f, 3f));

            Assert.IsTrue(HordeCorpseUseCase.TryGetSquash(hull, out HordeSquash squash));

            AssertNear(new Vector3(2f, 1f, 3f), squash.Centre);
            AssertNear(new Vector3(2f, 0f, 3f), squash.Bottom);
            AssertNear(new Vector3(1.5f, HordeCorpseUseCase.SQUASH_BAND, 3.3f), squash.Band);
            AssertNear(new Vector3(0f, 0f, -1f), squash.Right);
            AssertNear(new Vector3(2f, 0f, 0f), squash.Velocity);
            Assert.That(() => { HordeCorpseUseCase.TryGetSquash(hull, out _); }, NoAllocation.Constraint);
        }

        private Rigidbody Body(Vector3 velocity)
        {
            var body = _tank.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = velocity;
            return body;
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f, "x");
            Assert.AreEqual(expected.y, actual.y, 1e-4f, "y");
            Assert.AreEqual(expected.z, actual.z, 1e-4f, "z");
        }
    }
}
