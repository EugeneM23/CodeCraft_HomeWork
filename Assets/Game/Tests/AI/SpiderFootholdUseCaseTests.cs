using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderFootholdUseCase"/>: where a spider's foot can stand.</summary>
    public sealed class SpiderFootholdUseCaseTests
    {
        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        // The front left leg's layout (SpiderBoss): hip on the left flank, rest spot ahead and out.
        private static readonly Vector3 HIP = new(-0.45f, 0f, 0.85f);
        private static readonly Vector3 REST = new(-2.6f * 1.12f, -1.45f, 3.8f * 1.12f);
        private static Vector3 RestDir => new Vector3(REST.x - HIP.x, 0f, REST.z - HIP.z).normalized;

        [Test]
        public void Fits_OnItsBearingInReach_NotTooFar_NotAcrossTheBody_NotSteeplyUp()
        {
            Vector3 hip = HIP;
            Quaternion body = Quaternion.identity;
            Assert.IsTrue(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, REST, false), "its rest spot");
            Assert.IsFalse(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, hip + RestDir * 7f, false), "out of reach");
            Assert.IsFalse(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, hip + RestDir * 1f, false), "folded at the hip");
            Assert.IsFalse(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, new Vector3(3f, -1.45f, 3f), false), "across the body");
            Assert.IsFalse(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, hip + Vector3.up * 4f + RestDir, false), "steeply over the hip");
            Vector3 aside = hip + Quaternion.AngleAxis(-40f, Vector3.up) * RestDir * 4f;
            Assert.IsFalse(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, aside, false), "far off its bearing");
            Assert.IsTrue(SpiderFootholdUseCase.Fits(HIP, REST, RestDir, 5.8f, hip, body, aside, true), "the wide search takes it");
        }

        [Test]
        public void Score_NearerIsBetter_AWallAheadFirst()
        {
            Assert.AreEqual(4f, SpiderFootholdUseCase.Score(new Vector3(2f, 0f, 0f), Vector3.up, Vector3.zero, false, Vector3.back), 1e-6f);
            Assert.AreEqual(4f * 0.15f, SpiderFootholdUseCase.Score(new Vector3(2f, 0f, 0f), Vector3.back, Vector3.zero, true, Vector3.back), 1e-6f);
            Assert.AreEqual(4f, SpiderFootholdUseCase.Score(new Vector3(2f, 0f, 0f), Vector3.up, Vector3.zero, true, Vector3.back), 1e-6f);
        }

        [Test]
        public void Target_OnFlatGround_NearItsRestSpot()
        {
            _rig.Ground();
            SpiderLeg[] legs = _rig.MakeLegs();
            for (int i = 0; i < legs.Length; i++)
            {
                Assert.IsTrue(SpiderFootholdUseCase.Target(_rig.State, _rig.Search, legs[i], 0f, out Vector3 at, out Vector3 normal), "leg " + i);
                Assert.AreEqual(SpiderTestRig.Origin.y, at.y, 1e-3f);
                Assert.That(Vector3.Distance(at, _rig.Root.TransformPoint(legs[i].RestLocal)), Is.LessThan(0.8f), "leg " + i);
                Assert.That(Vector3.Angle(normal, Vector3.up), Is.LessThan(0.1f));
                Assert.IsFalse(_rig.Search.lastLoose);
            }
        }

        [Test]
        public void Target_NothingInReach_HangsAtTheRestSpot()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            Assert.IsFalse(SpiderFootholdUseCase.Target(_rig.State, _rig.Search, legs[0], 0f, out Vector3 at, out Vector3 normal, true));
            Assert.That(Vector3.Distance(at, _rig.Root.TransformPoint(legs[0].RestLocal)), Is.LessThan(0.6f));
            Assert.AreEqual(Vector3.up, normal);
        }
    }
}
