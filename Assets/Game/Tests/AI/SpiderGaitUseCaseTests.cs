using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderGaitUseCase"/>: when a spider's foot lifts and where it is carried.</summary>
    public sealed class SpiderGaitUseCaseTests
    {
        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        private SpiderLeg[] PlantedOnGround()
        {
            _rig.Ground();
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderGaitUseCase.PlantAll(_rig.State, _rig.Search, legs);
            return legs;
        }

        [Test]
        public void PlantAll_OnGround_EveryFootDown()
        {
            SpiderLeg[] legs = PlantedOnGround();
            foreach (SpiderLeg leg in legs)
            {
                Assert.IsTrue(leg.Planted);
                Assert.AreEqual(SpiderTestRig.Origin.y, leg.Foot.y, 1e-3f);
            }
        }

        [Test]
        public void PlantAll_InTheAir_FeetHeldAtTheirSpots()
        {
            SpiderLeg[] hanging = _rig.MakeLegs();
            SpiderGaitUseCase.PlantAll(_rig.State, _rig.Search, hanging);
            Assert.IsFalse(hanging[0].Planted);
            Assert.AreEqual(_rig.Root.TransformPoint(hanging[0].RestLocal), hanging[0].Foot);
        }

        [Test]
        public void Strain_JustSet_Holds_LeftBehind_Lifts()
        {
            SpiderLeg[] legs = PlantedOnGround();
            SpiderLeg leg = legs[0];
            leg.PlantedFor = 0.1f;
            leg.Foot -= Vector3.forward * 4f;
            Assert.AreEqual(0f, SpiderGaitUseCase.Strain(_rig.State, leg, false, 0f), "just set down: it holds");
            leg.PlantedFor = 1f;
            Assert.That(SpiderGaitUseCase.Strain(_rig.State, leg, false, 0f), Is.GreaterThanOrEqualTo(1f));
            legs[2].PlantedFor = 1f;
            Assert.That(SpiderGaitUseCase.Strain(_rig.State, legs[2], false, 0f), Is.LessThan(1f), "at its spot: no strain");
        }

        [Test]
        public void Lift_OnGround_StepsTheFootToANewSpot()
        {
            SpiderLeg[] legs = PlantedOnGround();
            _rig.State.velocity = Vector3.forward * 3f;
            SpiderLeg leg = legs[2];
            leg.Foot -= Vector3.forward * 2f;
            SpiderGaitUseCase.Lift(_rig.State, _rig.Search, leg);
            Assert.IsTrue(leg.Stepping);
            Assert.IsFalse(leg.Planted);
        }

        [Test]
        public void Walk_ALegFarBehind_IsTheOneLifted()
        {
            SpiderLeg[] legs = PlantedOnGround();
            foreach (SpiderLeg l in legs)
                l.PlantedFor = 1f;
            legs[4].Foot -= Vector3.forward * 3f;
            SpiderGaitUseCase.Walk(_rig.State, _rig.Search, legs, 0.02f, 1, 10f);
            Assert.IsTrue(legs[4].Stepping);
            int stepping = 0;
            foreach (SpiderLeg l in legs)
                if (l.Stepping)
                    stepping++;
            Assert.AreEqual(1, stepping, "one at a time");
        }

        [Test]
        public void LeadFor_StandingStill_OnlyTheSwing_Walking_AheadOfIt()
        {
            Assert.AreEqual(0.2f, SpiderGaitUseCase.LeadFor(0f, 0.2f), 1e-6f);
            Assert.AreEqual(0.2f + SpiderTuning.LandAhead / 2f, SpiderGaitUseCase.LeadFor(2f, 0.2f), 1e-6f);
            Assert.AreEqual(0.2f + 1.2f, SpiderGaitUseCase.LeadFor(0.5f, 0.2f), 1e-6f, "at most 1.2 s ahead");
        }

        [Test]
        public void Duration_ByTheFootSpeed_Clamped()
        {
            Assert.AreEqual(SpiderTuning.StepMin, SpiderGaitUseCase.Duration(Vector3.zero, Vector3.zero), 1e-6f);
            Assert.AreEqual(SpiderTuning.StepMax, SpiderGaitUseCase.Duration(Vector3.zero, Vector3.right * 100f), 1e-6f);
            float mid = (SpiderTuning.StepMin + SpiderTuning.StepMax) * 0.5f;
            Assert.AreEqual(mid, SpiderGaitUseCase.Duration(Vector3.zero, Vector3.right * (mid * SpiderTuning.FootSpeed)), 1e-5f);
        }

        [Test]
        public void Outward_AwayFromTheHip_OnThePlane()
        {
            Vector3 o = SpiderGaitUseCase.Outward(Vector3.zero, new Vector3(-3f, -1f, 0f), new Vector3(-3f, -1f, 2f), Vector3.up);
            Assert.That(Vector3.Distance(o, new Vector3(-3f, 0f, 1f).normalized), Is.LessThan(1e-5f));
            Assert.AreEqual(Vector3.zero, SpiderGaitUseCase.Outward(Vector3.zero, Vector3.down, Vector3.down, Vector3.up));
        }

        [Test]
        public void RestVelocity_WalkingAndTurning()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = Vector3.forward * 2f + Vector3.up;
            Assert.That(Vector3.Distance(SpiderGaitUseCase.RestVelocity(s, new Vector3(3f, 0f, 0f)), Vector3.forward * 2f), Is.LessThan(1e-5f));
            s.velocity = Vector3.zero;
            s.spin = Vector3.up; // 1 rad/s left
            Vector3 v = SpiderGaitUseCase.RestVelocity(s, new Vector3(3f, 0f, 0f));
            Assert.That(Vector3.Distance(v, Vector3.back * 3f), Is.LessThan(1e-4f));
        }

        [Test]
        public void Torn_PastItsReach()
        {
            Assert.IsFalse(SpiderGaitUseCase.Torn(Vector3.zero, Vector3.right * 5f, 5f));
            Assert.IsTrue(SpiderGaitUseCase.Torn(Vector3.zero, Vector3.right * 5.3f, 5f));
        }

        [Test]
        public void WallCalls_AFrontFoot_AWallInReach_OncePerSecond()
        {
            SpiderBodyState s = _rig.State;
            Vector3 front = new(-2.9f, -1.45f, 4.2f);
            Assert.IsFalse(SpiderGaitUseCase.WallCalls(s, front, Vector3.up, 5.8f, -10f, Vector3.zero, 0f), "no wall");
            s.wallDistance = 2f;
            s.wallNormal = Vector3.back;
            s.wallPoint = new Vector3(0f, 0f, 3f);
            Assert.IsTrue(SpiderGaitUseCase.WallCalls(s, front, Vector3.up, 5.8f, -10f, Vector3.zero, 0f));
            Assert.IsFalse(SpiderGaitUseCase.WallCalls(s, front, Vector3.back, 5.8f, -10f, Vector3.zero, 0f), "already on the wall");
            Assert.IsFalse(SpiderGaitUseCase.WallCalls(s, front, Vector3.up, 5.8f, -0.5f, Vector3.zero, 0f), "tried just now");
            Assert.IsFalse(SpiderGaitUseCase.WallCalls(s, new Vector3(-2.8f, -1.45f, -4f), Vector3.up, 5.8f, -10f, Vector3.zero, 0f), "a hind foot");
        }

        [Test]
        public void Tucked_InAndDownFromTheHip()
        {
            SpiderLeg leg = _rig.MakeLegs()[0];
            Vector3 local = _rig.Root.InverseTransformPoint(SpiderGaitUseCase.Tucked(_rig.Root, leg));
            Assert.That(Vector3.Distance(local, leg.HipLocal + leg.RestDir * 2f + Vector3.down * 1.6f), Is.LessThan(1e-4f));
        }

        [Test]
        public void InTheOpen_ShortOfAWall()
        {
            SpiderLeg leg = _rig.MakeLegs()[0];
            Vector3 hip = _rig.Root.TransformPoint(leg.HipLocal);
            Vector3 far = hip + Vector3.left * 5f;
            Assert.AreEqual(far, SpiderGaitUseCase.InTheOpen(_rig.State, leg, far), "nothing between: as asked");
            _rig.Box(new Vector3(-4f, 1.5f, leg.HipLocal.z), new Vector3(1f, 6f, 6f));   // its face 3.5 m off the middle
            Vector3 held = SpiderGaitUseCase.InTheOpen(_rig.State, leg, far);
            Assert.That(held.x, Is.GreaterThan(SpiderTestRig.Origin.x - 3.5f), "kept outside the wall");
        }

        [Test]
        public void CountLegs_PlantedSteppingHanging()
        {
            SpiderLeg[] legs = PlantedOnGround();
            legs[0].Planted = false;
            legs[1].Planted = false;
            legs[1].Stepping = true;
            SpiderGaitUseCase.CountLegs(legs, out int planted, out int stepping, out int hanging);
            Assert.AreEqual((6, 1, 1), (planted, stepping, hanging));
            SpiderGaitUseCase.CountLegs(null, out planted, out stepping, out hanging);
            Assert.AreEqual((0, 0, 0), (planted, stepping, hanging));
        }
    }
}
