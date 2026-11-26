using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderBodyUseCase"/>: the spider's body turning, moving, keeping out of houses and swaying.</summary>
    public sealed class SpiderBodyUseCaseTests
    {
        private SpiderTestRig _rig;

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        [Test]
        public void Height_CrouchingEasesLower()
        {
            SpiderBodyState s = _rig.State;
            Assert.AreEqual(SpiderTuning.BodyHeight, SpiderBodyUseCase.Height(s, 0.1f), 1e-6f);
            s.piloted = s.pilotCrouch = true;
            float h = 0f;
            for (int i = 0; i < 10; i++)
                h = SpiderBodyUseCase.Height(s, 0.1f);
            Assert.AreEqual(SpiderTuning.BodyHeight * SpiderBodyUseCase.CROUCH, h, 1e-5f);
        }

        [Test]
        public void Speed_IsAlongTheSurface_AndProbeGrowsWithIt()
        {
            SpiderBodyState s = _rig.State;
            s.velocity = new Vector3(3f, 4f, 0f);
            Assert.AreEqual(3f, SpiderBodyUseCase.Speed(s), 1e-5f);
            Assert.AreEqual(SpiderSurfaceUseCase.PROBE_AHEAD + 3f * 0.45f, SpiderBodyUseCase.Probe(s), 1e-5f);
            s.velocity = Vector3.right * 100f;
            Assert.AreEqual(SpiderSurfaceUseCase.PROBE_AHEAD + 3.5f, SpiderBodyUseCase.Probe(s), 1e-5f);
        }

        [Test]
        public void Steer_TurnsTowardsTheWant_AndSlowsTurningHard()
        {
            SpiderBodyState s = _rig.State;
            float off = SpiderBodyUseCase.Steer(s, Vector3.right, 0.1f);
            Assert.AreEqual(90f, off, 1e-3f);
            Assert.That(s.turnRate, Is.GreaterThan(0f));
            Assert.That(s.forward.x, Is.GreaterThan(0f), "turned a little right");
            Assert.That(s.pace, Is.LessThan(1f));
        }

        [Test]
        public void Turn_UpOntoAWall_TakesTheForwardUpIt()
        {
            SpiderBodyState s = _rig.State;
            SpiderBodyUseCase.Turn(s, Vector3.back, 1f); // a wall ahead, its face towards the spider
            Assert.That(Vector3.Distance(s.up, Vector3.back), Is.LessThan(1e-4f));
            Assert.That(s.forward.y, Is.GreaterThan(0.99f));

            Vector3 up = Vector3.up, forward = Vector3.forward;
            SurfaceWalkUseCase.Turn(ref up, ref forward, Vector3.back, 1f);
            Assert.That(forward.y, Is.GreaterThan(0.99f), "the ref form does the same");
        }

        [Test]
        public void LeanOnFeet_FeetOnFlatGround_LevelAndAtHeight()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            foreach (SpiderLeg leg in legs)
            {
                leg.Planted = true;
                leg.Foot = _rig.Root.TransformPoint(leg.RestLocal);
                leg.Normal = Vector3.up;
            }
            Vector3 normals = Vector3.zero;
            SpiderBodyUseCase.LeanOnFeet(_rig.State, legs, new[] { 0, 2, 4, 6, 7, 5, 3, 1 }, float.MaxValue, 0.02f, ref normals,
                out int planted, out Vector3 onFeet);
            Assert.AreEqual(8, planted);
            Assert.That(Vector3.Angle(normals, Vector3.up), Is.LessThan(0.5f));
            Assert.AreEqual(SpiderTestRig.Origin.y + SpiderTuning.BodyHeight, onFeet.y, 0.05f);
        }

        [Test]
        public void Move_OnASurface_WalksAndKeepsHeight_WithNothing_Falls()
        {
            SpiderBodyState s = _rig.State;
            Vector3 p = _rig.Root.position + Vector3.up;
            Vector3 surface = SpiderTestRig.Origin;
            SpiderBodyUseCase.Move(s, ref p, Vector3.up, true, surface, float.MaxValue, 0, Vector3.zero, false, 0.1f);
            Assert.That(p.z, Is.GreaterThan(_rig.Root.position.z), "walked on");
            Assert.That(p.y, Is.LessThan(_rig.Root.position.y + 1f), "eased down to its height");
            Assert.AreEqual(Vector3.Dot(p - surface, Vector3.up), s.gap, 1e-4f);

            Vector3 q = _rig.Root.position;
            SpiderBodyUseCase.Move(s, ref q, Vector3.zero, false, default, float.MaxValue, 0, Vector3.zero, false, 0.1f);
            Assert.That(q.y, Is.LessThan(_rig.Root.position.y), "fell");
            Assert.AreEqual(-1f, s.gap);
        }

        [Test]
        public void Rotate_SetsTiltingAndSpin()
        {
            SpiderBodyState s = _rig.State;
            s.forward = Vector3.right;
            Quaternion r = SpiderBodyUseCase.Rotate(s, Vector3.up, Quaternion.identity, 0.5f);
            Assert.That(Quaternion.Angle(r, Quaternion.LookRotation(Vector3.right, Vector3.up)), Is.LessThan(0.01f));
            Assert.AreEqual(0f, s.tilting, 1e-4f);
            Assert.AreEqual(Mathf.PI, s.spin.y, 1e-3f, "90 deg in half a second about its up");
        }

        [Test]
        public void Swept_AWallStopsTheBody()
        {
            _rig.Box(new Vector3(0f, 1.5f, 4f), new Vector3(10f, 4f, 1f));
            Vector3 start = _rig.Root.position;
            Vector3 end = SpiderBodyUseCase.Swept(_rig.State.sweep, start, start + Vector3.forward * 6f, Quaternion.identity);
            Assert.That(end.z - SpiderTestRig.Origin.z, Is.LessThan(4f - 0.5f - SpiderLookUseCase.THORAX_AT.z));
            Vector3 free = SpiderBodyUseCase.Swept(_rig.State.sweep, start, start + Vector3.back * 2f, Quaternion.identity);
            Assert.That(Vector3.Distance(free, start + Vector3.back * 2f), Is.LessThan(1e-4f), "nothing behind: the whole move");
        }

        [Test]
        public void Bob_StandingStill_SinksALittle()
        {
            SpiderLeg[] legs = _rig.MakeLegs();
            Vector3 at = default;
            for (int i = 0; i < 100; i++)
                SpiderBodyUseCase.Bob(_rig.State, legs, 0.05f, 0f, out at, out _);
            Assert.AreEqual(-SpiderBodyUseCase.BOB * 0.35f, at.y, 1e-3f);
        }
    }
}
