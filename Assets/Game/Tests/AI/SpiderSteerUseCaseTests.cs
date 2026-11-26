using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderSteerUseCase"/>: where the spider goes and whether it stands.</summary>
    public sealed class SpiderSteerUseCaseTests
    {
        private static readonly Vector2 MIN = new(-36f, -36f), MAX = new(36f, 36f);

        [SetUp]
        public void SetUp() => SpiderTuning.Reset();

        [TearDown]
        public void TearDown() => SpiderTuning.Reset();

        [Test]
        public void Halt_JustStopped_FidgetsSoon_AndStaysHalted()
        {
            var s = new SpiderBodyState { fidget = 5f };
            SpiderSteerUseCase.Halt(s, true);
            Assert.IsTrue(s.halted);
            Assert.AreEqual(0.8f, s.fidget);
            s.fidget = 3f;
            SpiderSteerUseCase.Halt(s, true);
            Assert.AreEqual(3f, s.fidget, "already standing: the timer runs on");
            SpiderSteerUseCase.Halt(s, false);
            Assert.IsFalse(s.halted);
        }

        [Test]
        public void SetPiloted_ClearsTheKeys()
        {
            var s = new SpiderBodyState { pilotMove = Vector3.forward, pilotRun = true, pilotCrouch = true, pilotReverse = true };
            SpiderSteerUseCase.SetPiloted(s, true);
            Assert.IsTrue(s.piloted);
            Assert.AreEqual(Vector3.zero, s.pilotMove);
            Assert.IsFalse(s.pilotRun || s.pilotCrouch || s.pilotReverse);
        }

        [Test]
        public void Desired_Halted_Stops()
        {
            var s = new SpiderBodyState { halted = true };
            Vector3 want = SpiderSteerUseCase.Desired(s, new Vector3(10f, 0f, 0f), Vector3.zero, MIN, MAX, out bool stop);
            Assert.IsTrue(stop);
            Assert.AreEqual(Vector3.zero, want);
        }

        [Test]
        public void Desired_Piloted_GoesByTheKeys_AndFacesAwayBacking()
        {
            var s = new SpiderBodyState { piloted = true, pilotMove = Vector3.right };
            Vector3 want = SpiderSteerUseCase.Desired(s, new Vector3(0f, 0f, 10f), Vector3.zero, MIN, MAX, out bool stop);
            Assert.IsFalse(stop);
            Assert.That(Vector3.Distance(want, Vector3.right), Is.LessThan(1e-4f));
            s.pilotReverse = true;
            want = SpiderSteerUseCase.Desired(s, new Vector3(0f, 0f, 10f), Vector3.zero, MIN, MAX, out _);
            Assert.That(Vector3.Distance(want, Vector3.left), Is.LessThan(1e-4f));
        }

        [Test]
        public void Toward_OnTheGround_GoesFlatToTheGoal()
        {
            Vector3 want = SpiderSteerUseCase.Toward(new Vector3(10f, 5f, 0f), Vector3.zero, Vector3.up, MIN, MAX);
            Assert.That(Vector3.Distance(want, Vector3.right), Is.LessThan(1e-4f));
        }

        [Test]
        public void Toward_OnAWall_GoalBeyondIt_GoesUp()
        {
            // On a wall facing +x (its normal), the goal behind the wall (-x): up and over.
            Vector3 want = SpiderSteerUseCase.Toward(new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.right, MIN, MAX);
            Assert.That(want.y, Is.GreaterThan(0.9f));
        }

        [Test]
        public void Toward_OffTheMap_TurnsBackIn()
        {
            Vector3 want = SpiderSteerUseCase.Toward(new Vector3(60f, 0f, 0f), new Vector3(40f, 0f, 0f), Vector3.up, MIN, MAX);
            Assert.That(want.x, Is.LessThan(0f));
        }

        [Test]
        public void PilotWay_OnTheGround_IsThePushFlat_OnAWall_UpTheWall()
        {
            Assert.That(Vector3.Distance(SpiderSteerUseCase.PilotWay(Vector3.forward, Vector3.up), Vector3.forward), Is.LessThan(1e-4f));
            // On a wall facing -z (in front of the player), pushing forward (towards it) goes up.
            Assert.That(SpiderSteerUseCase.PilotWay(Vector3.forward, Vector3.back).y, Is.GreaterThan(0.9f));
            Assert.AreEqual(Vector3.zero, SpiderSteerUseCase.PilotWay(Vector3.zero, Vector3.up));
        }

        [Test]
        public void PilotPace_WalksUnlessRunning_ScaledByTheStickAndReverse()
        {
            var s = new SpiderBodyState();
            Assert.AreEqual(1f, SpiderSteerUseCase.PilotPace(s), "not piloted: full pace");
            s.piloted = true;
            s.pilotMove = Vector3.forward * 0.5f;
            Assert.AreEqual(SpiderTuning.WalkPace * 0.5f, SpiderSteerUseCase.PilotPace(s), 1e-6f);
            s.pilotRun = true;
            s.pilotReverse = true;
            Assert.AreEqual(0.5f * SpiderTuning.ReversePace, SpiderSteerUseCase.PilotPace(s), 1e-6f);
        }

        [Test]
        public void Heading_IsBackwardsOnlyPilotedInReverse()
        {
            var s = new SpiderBodyState { pilotReverse = true };
            Assert.AreEqual(1f, SpiderSteerUseCase.Heading(s));
            s.piloted = true;
            Assert.AreEqual(-1f, SpiderSteerUseCase.Heading(s));
        }

        [Test]
        public void ClampToMap_KeepsHeight()
        {
            Vector3 p = SpiderSteerUseCase.ClampToMap(new Vector3(50f, 7f, -50f), MIN, MAX);
            Assert.AreEqual(new Vector3(36f, 7f, -36f), p);
        }

        [Test]
        public void OnHouse_HighAndUpright()
        {
            Assert.IsTrue(SpiderSteerUseCase.OnHouse(3f, 0f, Vector3.up));
            Assert.IsFalse(SpiderSteerUseCase.OnHouse(2f, 0f, Vector3.up), "too low");
            Assert.IsFalse(SpiderSteerUseCase.OnHouse(3f, 0f, Vector3.right), "on a wall");
        }
    }
}
