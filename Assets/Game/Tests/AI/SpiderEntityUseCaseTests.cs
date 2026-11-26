using Atomic.Elements;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The spider as an Atomic entity's UseCases: its look put together (<see cref="SpiderLookUseCase.Build"/>) and taken
    /// apart, its intent read each frame (<see cref="SpiderSteerUseCase.ReadIntent"/>, <see cref="SpiderSteerUseCase.Pilot"/>),
    /// one frame of the body (<see cref="SpiderBodyUseCase.Walk"/>) and the pilot's readout from its state.
    /// </summary>
    public sealed class SpiderEntityUseCaseTests
    {
        private static readonly Vector2 MapMin = new(-10000f, -10000f);
        private static readonly Vector2 MapMax = new(10000f, 10000f);

        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        [Test]
        public void Build_EightLegsABodyAndTwoFangs_ItsMaterialsGoWithIt()
        {
            LogAssert.ignoreFailingMessages = true; // SpiderLeg's bones use Object.Destroy, an edit-mode error
            var parts = new SpiderLookParts();

            SpiderLeg[] legs = SpiderLookUseCase.Build(_rig.Root, parts, SpiderTuning.BodyHeight);

            Assert.AreEqual(8, legs.Length);
            Assert.AreSame(legs[0], legs[2].Ahead, "each leg knows the one ahead of it on its side");
            Assert.AreSame(legs[7], legs[5].Behind);
            Assert.IsNull(legs[0].Ahead);
            Assert.IsNotNull(parts.body);
            Assert.AreSame(_rig.Root.Find("Body"), parts.body, "the body under the root");
            Assert.AreSame(parts.body, parts.fangL.parent);
            Assert.AreSame(parts.body, parts.fangR.parent);
            Assert.AreEqual(3, parts.materials.Count, "skin, claws, eyes");

            SpiderLookUseCase.Release(parts);
            Assert.AreEqual(0, parts.materials.Count);
        }

        [Test]
        public void ReadIntent_TakesTheAgentsGoalAndHalt_AndHandsItsUpToTheAgent()
        {
            SpiderBodyState s = _rig.State;
            s.up = Vector3.right;
            var goal = new ReactiveVariable<Vector3>(new Vector3(5f, 0f, 7f));
            var halted = new ReactiveVariable<bool>(true);

            SpiderSteerUseCase.ReadIntent(s, goal, halted);

            Assert.AreEqual(new Vector3(5f, 0f, 7f), s.goal);
            Assert.IsTrue(s.halted);
            Assert.AreEqual(Vector3.right, s.agentUp.Value);

            s.goal = Vector3.one;
            SpiderSteerUseCase.ReadIntent(s, null, null);
            Assert.AreEqual(Vector3.one, s.goal, "no agent: it keeps its goal");
            Assert.IsFalse(s.halted, "and walks");
        }

        [Test]
        public void ReadIntent_Piloted_TheGoalIsNotRead_ItStandsWithoutAPush()
        {
            SpiderBodyState s = _rig.State;
            SpiderSteerUseCase.SetPiloted(s, true);
            s.goal = Vector3.one;

            SpiderSteerUseCase.ReadIntent(s, new ReactiveVariable<Vector3>(Vector3.zero), new ReactiveVariable<bool>(false));
            Assert.AreEqual(Vector3.one, s.goal);
            Assert.IsTrue(s.halted, "no push on the keys");

            SpiderSteerUseCase.Pilot(s, Vector3.forward, true, false, false);
            SpiderSteerUseCase.ReadIntent(s, null, null);
            Assert.IsFalse(s.halted, "pushed: it walks");
        }

        [Test]
        public void Pilot_TheKeysGoIntoTheState()
        {
            SpiderBodyState s = _rig.State;
            SpiderSteerUseCase.Pilot(s, Vector3.left, true, true, true);
            Assert.AreEqual(Vector3.left, s.pilotMove);
            Assert.IsTrue(s.pilotRun && s.pilotCrouch && s.pilotReverse);
        }

        [Test]
        public void Walk_NoTime_NothingMoves()
        {
            Vector3 at = _rig.Root.position;
            SpiderBodyUseCase.Walk(_rig.State, _rig.MakeLegs(), null, null, MapMin, MapMax, 0f);
            Assert.AreEqual(at, _rig.Root.position);
            Assert.AreEqual(Vector3.zero, _rig.State.velocity);
        }

        [Test]
        public void Walk_OnTheGround_ItGoesTowardsItsGoal()
        {
            _rig.Ground();
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            s.forward = Vector3.forward;
            s.groundY = SpiderTestRig.Origin.y;
            LegGaitUseCase.PlantAll(s, _rig.Search, legs);
            Vector3 goal = SpiderTestRig.Origin + Vector3.forward * 20f;
            var goalValue = new ReactiveVariable<Vector3>(goal);
            float before = Vector3.Distance(_rig.Root.position, goal);

            for (int i = 0; i < 60; i++)
            {
                SpiderBodyUseCase.Walk(s, legs, goalValue, null, MapMin, MapMax, 1f / 60f);
                LegGaitUseCase.Walk(s, _rig.Search, legs, 1f / 60f, i, i / 60f);
            }

            Assert.AreEqual(goal, s.goal);
            Assert.That(Vector3.Distance(_rig.Root.position, goal), Is.LessThan(before - 0.5f), "it walked towards the goal");
            Assert.That(s.velocity.sqrMagnitude, Is.GreaterThan(0f));
        }

        [Test]
        public void Readout_FromTheState_TheSpeedLegsAndWhereItIs()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            SpiderBodyState s = _rig.State;
            s.groundY = SpiderTestRig.Origin.y;
            s.gap = 1.25f;
            s.pilotRun = true;

            string text = SpiderPilotUseCase.Readout(s, legs);

            StringAssert.Contains("бег", text);
            StringAssert.Contains("1.25 м", text.Replace(',', '.'));
            StringAssert.Contains("на земле", text);
            StringAssert.Contains("Лапы:", text);
        }
    }
}
