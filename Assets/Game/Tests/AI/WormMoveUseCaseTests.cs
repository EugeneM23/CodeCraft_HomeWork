using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// How the worm's body moves (<see cref="WormMoveUseCase"/>): it leaps out of its hole and lands 2..3.5 m ahead,
    /// squashes and breathes with its feet on the ground, and dives 7 m off to a side, nose down.
    /// </summary>
    public sealed class WormMoveUseCaseTests
    {
        // Far from anything a scene open in the editor might hold: no ground there.
        private static readonly Vector3 Far = new(-5000f, 0f, -5000f);
        private static readonly Vector3 Body = new(1.6f, 4f, 1.6f);

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Random.State _random;

        [SetUp]
        public void SetUp() => _random = Random.state;

        [TearDown]
        public void TearDown() => Random.state = _random;

        private static void AssertNear(Vector3 expected, Vector3 actual, float delta = 1e-4f) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), delta, $"expected {expected}, got {actual}");

        [Test]
        public void Flat_DropsHeight_AndNormalises()
        {
            AssertNear(new Vector3(0.6f, 0f, 0.8f), WormMoveUseCase.Flat(new Vector3(3f, 7f, 4f)));
        }

        [Test]
        public void Flat_StraightUp_IsForward()
        {
            Assert.AreEqual(Vector3.forward, WormMoveUseCase.Flat(Vector3.up));
        }

        [Test]
        public void TryFace_TurnsToTheTarget_OnTheGround()
        {
            Assert.IsTrue(WormMoveUseCase.TryFace(Vector3.zero, new Vector3(5f, 3f, 0f), out Quaternion rotation));

            AssertNear(Vector3.right, rotation * Vector3.forward);
        }

        [Test]
        public void PlanLeap_NoGround_LandsAheadAndStandsOnItsFeet()
        {
            Quaternion facing = Quaternion.Euler(0f, 90f, 0f);
            Random.InitState(1);

            WormLeap leap = WormMoveUseCase.PlanLeap(Far, facing * Vector3.forward, facing, Body, _hits);

            AssertNear(Far + Vector3.down * (Body.y + 0.5f), leap.Below);
            float ahead = leap.LandAt.x - Far.x;
            Assert.That(ahead, Is.InRange(2f - 1e-2f, 3.5f + 1e-2f), "2..3.5 m the way it faces");
            Assert.AreEqual(Far.z, leap.LandAt.z, 1e-2f);
            AssertNear(leap.LandAt + Vector3.up * (Body.y * 0.5f), leap.Stand);
            Assert.AreEqual(facing, leap.Facing);
            Assert.LessOrEqual(Quaternion.Angle(facing, leap.Tumble), 55f, "turned over a little");
            Assert.That(leap.Top.y - Body.y * 0.5f, Is.InRange(7f - 1e-3f, 9f + 1e-3f), "7..9 m up");
        }

        [Test]
        public void PlanLeap_DrawsAsTheBurstAlwaysDid()
        {
            Quaternion facing = Quaternion.Euler(0f, 30f, 0f);
            Vector3 forward = facing * Vector3.forward;
            for (int seed = 0; seed < 10; seed++)
            {
                Random.InitState(seed);
                Vector3 landAt = Far + WormMoveUseCase.Flat(forward) * Random.Range(2f, 3.5f); // no ground there
                Quaternion tumble = facing * Quaternion.Euler(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f));
                float apex = Random.Range(7f, 9f);
                Vector3 top = Vector3.Lerp(Far, landAt, 0.45f) + Vector3.up * (apex + Body.y * 0.5f);

                Random.InitState(seed);
                WormLeap leap = WormMoveUseCase.PlanLeap(Far, forward, facing, Body, _hits);

                Assert.AreEqual(landAt, leap.LandAt);
                Assert.AreEqual(tumble, leap.Tumble);
                Assert.AreEqual(top, leap.Top);
            }
        }

        [Test]
        public void RiseAndFall_RunFromUnderTheHoleOverTheTopToItsFeet()
        {
            WormLeap leap = new() { Below = Vector3.down * 4f, Top = new Vector3(1f, 10f, 0f), Stand = new Vector3(2f, 2f, 0f) };

            Assert.AreEqual(leap.Below, WormMoveUseCase.RisePosition(leap, 0f));
            Assert.AreEqual(leap.Top, WormMoveUseCase.RisePosition(leap, 1f));
            AssertNear(Vector3.Lerp(leap.Below, leap.Top, 0.75f), WormMoveUseCase.RisePosition(leap, 0.5f)); // fast out
            Assert.AreEqual(leap.Top, WormMoveUseCase.FallPosition(leap, 0f));
            Assert.AreEqual(leap.Stand, WormMoveUseCase.FallPosition(leap, 1f));
            AssertNear(Vector3.Lerp(leap.Top, leap.Stand, 0.25f), WormMoveUseCase.FallPosition(leap, 0.5f)); // speeding up
        }

        [Test]
        public void Squash_PeaksHalfwayAndSpringsBack()
        {
            Assert.AreEqual(0f, WormMoveUseCase.Squash(0f, 0.25f));
            Assert.AreEqual(0.25f, WormMoveUseCase.Squash(0.125f, 0.25f), 1e-6f);
            Assert.AreEqual(0f, WormMoveUseCase.Squash(0.25f, 0.25f), 1e-6f);
        }

        [Test]
        public void SquashScale_LowerAndWider()
        {
            Assert.AreEqual(Body, WormMoveUseCase.SquashScale(Body, 0f));
            AssertNear(new Vector3(1.6f * 1.15f, 3f, 1.6f * 1.15f), WormMoveUseCase.SquashScale(Body, 0.25f));
        }

        [Test]
        public void SquashPosition_KeepsItsFeetOnTheGround()
        {
            Vector3 stand = new(0f, 2f, 0f);

            AssertNear(new Vector3(0f, 1.5f, 0f), WormMoveUseCase.SquashPosition(stand, Body, 0.25f));
        }

        [Test]
        public void Breath_InAndOut()
        {
            Assert.AreEqual(0f, WormMoveUseCase.Breath(0f));
            Assert.AreEqual(0.06f, WormMoveUseCase.Breath(Mathf.PI / 10f), 1e-6f);
        }

        [Test]
        public void BreathScale_TallerAndThinner()
        {
            Assert.AreEqual(Body, WormMoveUseCase.BreathScale(Body, 0f));
            AssertNear(new Vector3(1.6f * 0.97f, 4f * 1.06f, 1.6f * 0.97f), WormMoveUseCase.BreathScale(Body, 0.06f));
        }

        [Test]
        public void BreathPosition_KeepsItsFeetOnTheGround()
        {
            AssertNear(new Vector3(0f, 2.12f, 0f), WormMoveUseCase.BreathPosition(new Vector3(0f, 2f, 0f), Body, 0.06f));
        }

        [Test]
        public void PlanDive_NoGround_SevenMetresOffToASide_HalfItsHeightDown()
        {
            Vector3 from = Far + Vector3.up * 2f;
            Random.InitState(3);
            for (int i = 0; i < 20; i++)
            {
                Vector3 land = WormMoveUseCase.PlanDive(from, Vector3.forward, Body, _hits, out Quaternion nose);

                Assert.AreEqual(from.y - Body.y * 0.5f, land.y, 1e-5f);
                Vector3 off = land - from;
                off.y = 0f;
                Assert.AreEqual(7f, off.magnitude, 1e-2f);
                Assert.LessOrEqual(Vector3.Angle(Vector3.forward, off), 70f + 1e-2f);
                AssertNear(Vector3.down, nose * Vector3.forward);
            }
        }

        [Test]
        public void DiveArc_FiveMetresUpAtTheMiddle()
        {
            Vector3 from = new(0f, 2f, 0f), land = new(0f, 0f, 7f);

            Assert.AreEqual(from, WormMoveUseCase.DiveArc(from, land, 0f));
            AssertNear(land, WormMoveUseCase.DiveArc(from, land, 1f));
            AssertNear(new Vector3(0f, 6f, 3.5f), WormMoveUseCase.DiveArc(from, land, 0.5f));
        }

        [Test]
        public void DiveTurn_GoesNoseOver()
        {
            Quaternion start = Quaternion.identity;
            Quaternion nose = Quaternion.LookRotation(Vector3.down, Vector3.forward);

            Assert.AreEqual(0f, Quaternion.Angle(start, WormMoveUseCase.DiveTurn(start, nose, 0f)), 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(nose, WormMoveUseCase.DiveTurn(start, nose, 1f)), 1e-3f);
        }

        [Test]
        public void DiveUnder_AllOfItUnderTheGround()
        {
            AssertNear(new Vector3(1f, -5f, 2f), WormMoveUseCase.DiveUnder(new Vector3(1f, 0f, 2f), Body));
        }
    }
}
