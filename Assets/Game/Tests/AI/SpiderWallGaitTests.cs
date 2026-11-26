using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The spider's gait at a run and onto a wall: the body foreseen at a foot's landing (<see cref="SpiderBodyUseCase.Foresee"/>),
    /// the feet's order on a side (<see cref="LegGaitUseCase.FootBearing"/>, <see cref="LegGaitUseCase.OrderGap"/>,
    /// <see cref="LegGaitUseCase.BetweenNeighbours"/>), feet up at once on the ground and on a house
    /// (<see cref="LegGaitUseCase.MaxOff"/>), how long a leg with no clear bend holds on (<see cref="LegGaitUseCase.BlockedFor"/>)
    /// and a planted leg looked at before a wall reaches it (<see cref="LegGaitUseCase.WallComing"/>).
    /// </summary>
    public sealed class SpiderWallGaitTests
    {
        private const float EPS = 1e-3f;
        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        // ---- Foresee ----

        [Test]
        public void Foresee_NoWall_OnAlongItsPlane_TurnedAsItTurns()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(0f, 0f, 5f);
            s.spin = s.up * 1f; // rad/s about its up

            SpiderBodyUseCase.Foresee(s, 0.2f, out Vector3 position, out Quaternion rotation);

            Assert.That(Vector3.Distance(position, _rig.Root.position + new Vector3(0f, 0f, 1f)), Is.LessThan(EPS));
            Assert.That(Quaternion.Angle(rotation, _rig.Root.rotation), Is.EqualTo(0.2f * Mathf.Rad2Deg).Within(0.01f));
            Assert.That(Vector3.Distance(rotation * Vector3.up, Vector3.up), Is.LessThan(EPS), "no tilt on the flat");
        }

        [Test]
        public void Foresee_AWallBeyondTheRun_NoTilt()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(0f, 0f, 5f);
            s.wallDistance = 10f;
            s.wallNormal = Vector3.back;

            SpiderBodyUseCase.Foresee(s, 0.2f, out Vector3 position, out Quaternion rotation);

            Assert.That(Vector3.Distance(position, _rig.Root.position + new Vector3(0f, 0f, 1f)), Is.LessThan(EPS));
            Assert.That(Vector3.Distance(rotation * Vector3.up, Vector3.up), Is.LessThan(EPS));
        }

        [Test]
        public void Foresee_AWallWithinTheRun_StandsOffItAndTurnsUpOntoIt_Climbing()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(0f, 0f, 5f);
            s.wallNormal = Vector3.back;
            s.wallDistance = SpiderTuning.BodyHeight * SpiderBodyUseCase.STAND_OFF + 0.5f; // it stops 0.5 m on

            // 2.8 m run: 0.5 m to the wall, 2.3 m past it - more than the tilt's run: up the wall.
            SpiderBodyUseCase.Foresee(s, 0.56f, out Vector3 position, out Quaternion rotation);

            Assert.That(Vector3.Distance(rotation * Vector3.up, Vector3.back), Is.LessThan(EPS), "its up is the wall's");
            Assert.That(Vector3.Distance(position, _rig.Root.position + new Vector3(0f, 2.3f, 0.5f)), Is.LessThan(EPS),
                "up the wall from where it stood off it");
        }

        [Test]
        public void Foresee_AWallBehindIt_NotLookedAt()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(0f, 0f, 5f);
            s.wallNormal = Vector3.forward; // facing the same way: behind it
            s.wallDistance = 0.5f;

            SpiderBodyUseCase.Foresee(s, 0.56f, out _, out Quaternion rotation);

            Assert.That(Vector3.Distance(rotation * Vector3.up, Vector3.up), Is.LessThan(EPS));
        }

        // ---- Rolling over an edge ----

        [Test]
        public void EdgePace_BrakesWhileItRollsOverAnEdge_EasedOnAndOff()
        {
            float dt = 1f / 60f;
            float edge = SpiderBodyUseCase.EdgePace(true, 1f, dt);
            Assert.That(edge, Is.EqualTo(1f - SpiderBodyUseCase.EDGE_RATE * dt).Within(1e-5f), "it comes on gradually");
            for (int i = 0; i < 60; i++)
                edge = SpiderBodyUseCase.EdgePace(true, edge, dt);
            Assert.That(edge, Is.EqualTo(SpiderTuning.EdgePace).Within(1e-5f), "rolling over: the tuning's share");
            for (int i = 0; i < 60; i++)
                edge = SpiderBodyUseCase.EdgePace(false, edge, dt);
            Assert.That(edge, Is.EqualTo(1f).Within(1e-5f), "over it: all of its pace again");
        }

        [Test]
        public void RollsOverEdge_OnlyWhileItsUpTurnsFast()
        {
            Assert.IsFalse(SpiderBodyUseCase.RollsOverEdge(SpiderBodyUseCase.EDGE_TILT - 1f), "turning slowly");
            Assert.IsTrue(SpiderBodyUseCase.RollsOverEdge(SpiderBodyUseCase.EDGE_TILT + 30f));
        }

        // ---- The feet's order on a side (left: legs 0, 2, 4, 6 front to back) ----

        // A foot of leg i on the ground at bearing deg from its hip (forward of straight out positive).
        private Vector3 FootAt(SpiderLeg[] legs, int i, float deg)
        {
            Vector3 hip = _rig.Root.TransformPoint(legs[i].HipLocal);
            float side = Mathf.Sign(legs[i].HipLocal.x);
            Vector3 d = new(side * Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
            return new Vector3(hip.x, SpiderTestRig.Origin.y, hip.z) + d * 3f;
        }

        private float RestBearing(SpiderLeg[] legs, int i) =>
            LegGaitUseCase.FootBearing(_rig.State, legs[i], _rig.Root.TransformPoint(legs[i].RestLocal));

        private void Plant(SpiderLeg leg, Vector3 at)
        {
            leg.Foot = at;
            leg.Planted = true;
        }

        [Test]
        public void FootBearing_StraightOutZero_ForwardPositive_BackNegative()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            Assert.That(LegGaitUseCase.FootBearing(s, legs[2], FootAt(legs, 2, 0f)), Is.EqualTo(0f).Within(0.01f));
            Assert.That(LegGaitUseCase.FootBearing(s, legs[3], FootAt(legs, 3, 30f)), Is.EqualTo(30f).Within(0.01f), "the right side alike");
            Assert.That(LegGaitUseCase.FootBearing(s, legs[4], FootAt(legs, 4, -40f)), Is.EqualTo(-40f).Within(0.01f));
        }

        [Test]
        public void OrderGap_TheFootThatDriftedFurther_IsTheOneNearItsNeighbour()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            float rest2 = RestBearing(legs, 2);
            Plant(legs[2], FootAt(legs, 2, rest2));        // at its rest bearing
            Plant(legs[4], FootAt(legs, 4, rest2 - 2f));   // drifted far forward, 2 deg behind it

            Assert.That(LegGaitUseCase.OrderGap(s, legs[4]), Is.EqualTo(2f).Within(0.05f), "the drifted one steps");
            Assert.That(LegGaitUseCase.OrderGap(s, legs[2]), Is.EqualTo(float.MaxValue), "the one at its spot does not");
        }

        [Test]
        public void OrderGap_NotPlanted_MaxValue()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            Assert.That(LegGaitUseCase.OrderGap(_rig.State, legs[2]), Is.EqualTo(float.MaxValue));
        }

        [Test]
        public void BetweenNeighbours_ASpotKeepsOffBothNeighboursOnItsSide()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            float ahead = RestBearing(legs, 0), behind = RestBearing(legs, 4);
            Plant(legs[0], FootAt(legs, 0, ahead));
            Plant(legs[4], FootAt(legs, 4, behind));

            Assert.IsTrue(LegGaitUseCase.BetweenNeighbours(s, legs[2], FootAt(legs, 2, (ahead + behind) * 0.5f)));
            Assert.IsFalse(LegGaitUseCase.BetweenNeighbours(s, legs[2], FootAt(legs, 2, ahead - LegGaitUseCase.ORDER_GAP * 0.5f)),
                "too near the foot ahead");
            Assert.IsFalse(LegGaitUseCase.BetweenNeighbours(s, legs[2], FootAt(legs, 2, behind + LegGaitUseCase.ORDER_GAP * 0.5f)),
                "too near the foot behind");
        }

        // ---- Feet up at once, blocked legs ----

        [Test]
        public void MaxOff_TheTuningsOnTheGround_OneFewerOnAWallOrUpOnAHouse()
        {
            SpiderBodyState s = _rig.State;
            s.groundY = SpiderTestRig.Origin.y;
            Assert.AreEqual(SpiderTuning.MaxOff, LegGaitUseCase.MaxOff(s));

            s.up = Vector3.back;
            Assert.AreEqual(SpiderTuning.MaxOff - 1, LegGaitUseCase.MaxOff(s), "on a wall");

            s.up = Vector3.up;
            s.groundY = _rig.Root.position.y - SpiderSteerUseCase.ON_HOUSE - 1f;
            Assert.AreEqual(SpiderTuning.MaxOff - 1, LegGaitUseCase.MaxOff(s), "up on a roof");
        }

        [Test]
        public void HoldsOn_OnAHouse_AtItsCap_NoMoreFeetGo_OnTheGroundNever()
        {
            int ground = SpiderTuning.MaxOff, house = SpiderTuning.MaxOff - 1;
            Assert.IsTrue(LegGaitUseCase.HoldsOn(house, house), "on a house with its cap of feet up");
            Assert.IsFalse(LegGaitUseCase.HoldsOn(house - 1, house), "one more may go");
            Assert.IsFalse(LegGaitUseCase.HoldsOn(ground, ground), "on the ground the urgent ones still go");
        }

        [Test]
        public void BlockedFor_CrowdingANeighbour_TheLongerWait()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            Assert.IsFalse(legs[0].ThroughHouse);
            Assert.AreEqual(LegGaitUseCase.CROWDED_STEP, LegGaitUseCase.BlockedFor(legs[0]));
            Assert.That(LegGaitUseCase.BLOCKED_STEP, Is.LessThan(LegGaitUseCase.CROWDED_STEP), "through a house it steps sooner");
        }

        // ---- A wall coming ----

        [Test]
        public void WallComing_NoWall_OrNotTurningOntoItYet_OrNotPlanted_False()
        {
            _rig.Ground();
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(0f, 0f, 5f);
            Plant(legs[0], FootAt(legs, 0, RestBearing(legs, 0)));

            Assert.IsFalse(LegGaitUseCase.WallComing(s, legs[0]), "no wall");

            s.wallNormal = Vector3.back;
            s.wallDistance = 20f;
            Assert.IsFalse(LegGaitUseCase.WallComing(s, legs[0]), "far off: the body is not turning onto it within a step");

            s.wallDistance = SpiderTuning.BodyHeight * SpiderBodyUseCase.STAND_OFF;
            legs[0].Planted = false;
            Assert.IsFalse(LegGaitUseCase.WallComing(s, legs[0]), "a foot in the air is not looked at");
        }
    }
}
