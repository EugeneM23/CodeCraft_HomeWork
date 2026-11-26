using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The centipede through its UseCases: <see cref="SurfaceWalkUseCase"/> (the head), <see cref="CentipedeBodyUseCase"/>,
    /// <see cref="FootholdUseCase.Below"/> and <see cref="LegGaitUseCase"/> (stepping feet), <see cref="CentipedeLookUseCase"/>.
    /// </summary>
    public sealed class CentipedeUseCaseTests
    {
        private const float SIZE = CentipedeBodyUseCase.SIZE;

        private SpiderTestRig _rig;   // boxes far off the scene

        [SetUp]
        public void SetUp() => _rig = new SpiderTestRig();

        [TearDown]
        public void TearDown() => _rig.Dispose();

        private static Vector3 O => SpiderTestRig.Origin;

        // ---- The head ----

        [Test]
        public void Steer_TurnsTowardsTheWant_AtMostItsTurnSpeed_OnThePlane()
        {
            Vector3 forward = Vector3.forward;
            CentipedeBodyUseCase.Steer(ref forward, Vector3.up, Vector3.right, 0f, 0.1f);
            float turned = Vector3.Angle(Vector3.forward, forward);
            Assert.That(turned, Is.GreaterThan(1f).And.LessThanOrEqualTo(CentipedeBodyUseCase.TURN_SPEED * 0.1f + 0.01f));
            Assert.AreEqual(0f, forward.y, 1e-6f);

            Vector3 still = new(0f, 0.5f, 1f);
            CentipedeBodyUseCase.Steer(ref still, Vector3.up, Vector3.zero, 0f, 0.1f);
            Assert.That(Vector3.Distance(still, Vector3.forward), Is.LessThan(1e-5f), "no want: only kept on the plane");
        }

        [Test]
        public void Sense_GroundUnder_AWallAhead()
        {
            _rig.Ground();
            Vector3 p = O + Vector3.up * (CentipedeBodyUseCase.HEIGHT * SIZE);
            Vector3 normals = SurfaceWalkUseCase.Sense(_rig.State.hits, CentipedeBodyUseCase.WALKER, p, Vector3.up, Vector3.forward, out bool has, out Vector3 surface, out float ahead);
            Assert.IsTrue(has);
            Assert.AreEqual(O.y, surface.y, 1e-3f);
            Assert.AreEqual(float.MaxValue, ahead);
            Assert.That(Vector3.Angle(normals, Vector3.up), Is.LessThan(0.1f));

            _rig.Box(new Vector3(0f, 2f, 2f), new Vector3(6f, 4f, 1f));
            normals = SurfaceWalkUseCase.Sense(_rig.State.hits, CentipedeBodyUseCase.WALKER, p, Vector3.up, Vector3.forward, out _, out _, out ahead);
            Assert.AreEqual(1.5f, ahead, 1e-3f);
            Assert.That(normals.z, Is.LessThan(0f));
        }

        [Test]
        public void Move_OnASurface_GoesOn_WithNothing_Falls()
        {
            Vector3 p = O + Vector3.up, up = Vector3.up, forward = Vector3.forward, fall = Vector3.zero;
            SurfaceWalkUseCase.Move(CentipedeBodyUseCase.WALKER, ref p, ref up, ref forward, ref fall, Vector3.up, true, O, float.MaxValue, 0.1f);
            Assert.That(p.z, Is.GreaterThan(O.z));
            Assert.AreEqual(Vector3.zero, fall);

            Vector3 q = O + Vector3.up;
            SurfaceWalkUseCase.Move(CentipedeBodyUseCase.WALKER, ref q, ref up, ref forward, ref fall, Vector3.zero, false, default, float.MaxValue, 0.1f);
            Assert.That(q.y, Is.LessThan(O.y + 1f));
            Assert.That(fall.y, Is.LessThan(0f));
        }

        [Test]
        public void Record_AddsMovedPoints_TrimsToTheBody()
        {
            var track = new List<CentipedeBoss.Sample>();
            CentipedeBodyUseCase.Record(track, Vector3.zero, Vector3.up, Vector3.forward);
            CentipedeBodyUseCase.Record(track, new Vector3(0f, 0f, 0.01f), Vector3.right, Vector3.forward);
            Assert.AreEqual(1, track.Count, "hardly moved: the newest point only turned");
            Assert.AreEqual(Vector3.right, track[0].Up);
            for (int i = 1; i <= 200; i++)
                CentipedeBodyUseCase.Record(track, new Vector3(0f, 0f, i * 0.5f), Vector3.up, Vector3.forward);
            float length = (CentipedeBodyUseCase.SEGMENTS + 2) * CentipedeBodyUseCase.GAP * SIZE;
            Assert.That(track.Count, Is.LessThan(length / 0.5f + 3f));
            Assert.AreEqual(100f, track[0].Position.z, 1e-4f, "newest first");
        }

        // ---- The body ----

        [Test]
        public void TrackPoint_FindsTheSpotDownTheTrack()
        {
            var track = new List<CentipedeBoss.Sample>();
            for (int i = 0; i < 10; i++)
                track.Add(new CentipedeBoss.Sample { Position = new Vector3(0f, 0f, -i), Up = Vector3.up, Forward = Vector3.forward });
            int k = 0;
            float walked = 0f;
            CentipedeBodyUseCase.TrackPoint(track, 2.5f, ref k, ref walked, out Vector3 pos, out Vector3 up, out Vector3 along);
            Assert.That(Vector3.Distance(pos, new Vector3(0f, 0f, -2.5f)), Is.LessThan(1e-4f));
            Assert.AreEqual(2, k);
            Assert.That(Vector3.Distance(up, Vector3.up), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(along, Vector3.forward), Is.LessThan(1e-5f));
        }

        [Test]
        public void Wave_SideToSide_MoreAtTheTail()
        {
            float t = Mathf.PI / 2f / CentipedeBodyUseCase.WAVE_RATE;   // the head's segment at the crest
            Vector3 head = CentipedeBodyUseCase.Wave(Vector3.up, Vector3.forward, 0, t);
            Assert.AreEqual(0f, head.y, 1e-6f);
            Assert.AreEqual(CentipedeBodyUseCase.WAVE * SIZE * 0.55f, head.magnitude, 1e-4f);
            int tail = CentipedeBodyUseCase.SEGMENTS - 1;
            float tailT = (Mathf.PI / 2f + tail * CentipedeBodyUseCase.WAVE_LAG) / CentipedeBodyUseCase.WAVE_RATE;
            Assert.AreEqual(CentipedeBodyUseCase.WAVE * SIZE, CentipedeBodyUseCase.Wave(Vector3.up, Vector3.forward, tail, tailT).magnitude, 1e-4f);
        }

        [Test]
        public void Facing_TheOneAhead_OrAlongTheTrack()
        {
            Assert.AreEqual(new Vector3(0f, 0f, 2f), CentipedeBodyUseCase.Facing(new Vector3(0f, 3f, 2f), Vector3.zero, Vector3.up, Vector3.right));
            Assert.AreEqual(Vector3.right, CentipedeBodyUseCase.Facing(Vector3.up, Vector3.zero, Vector3.up, Vector3.right));
        }

        [Test]
        public void LinkPose_HalfwayToTheOneAhead()
        {
            CentipedeBodyUseCase.LinkPose(Vector3.zero, new Vector3(0f, 0f, 2f), Vector3.right, Vector3.up, out Vector3 at, out Quaternion rotation);
            Assert.AreEqual(new Vector3(0f, 0f, 1f), at);
            Assert.That(Quaternion.Angle(rotation, Quaternion.identity), Is.LessThan(0.01f));
            CentipedeBodyUseCase.LinkPose(Vector3.zero, Vector3.zero, Vector3.right, Vector3.up, out _, out rotation);
            Assert.That(Vector3.Angle(rotation * Vector3.forward, Vector3.right), Is.LessThan(0.01f), "on top of it: along its facing");
        }

        [Test]
        public void Tapers_NarrowerTowardsTheTail()
        {
            Assert.AreEqual(1f, CentipedeBodyUseCase.Taper(0));
            Assert.AreEqual(0.6f, CentipedeBodyUseCase.Taper(CentipedeBodyUseCase.SEGMENTS - 1), 1e-5f);
            Assert.AreEqual(1f, CentipedeBodyUseCase.LegTaper(0));
            Assert.AreEqual(0.65f, CentipedeBodyUseCase.LegTaper(CentipedeBodyUseCase.SEGMENTS - 1), 1e-5f);
        }

        // ---- The legs ----

        private CentipedeBoss.Segment[] Segments(int count)
        {
            var segments = new CentipedeBoss.Segment[count];
            for (int i = 0; i < count; i++)
            {
                Transform root = _rig.Box(new Vector3(0f, CentipedeBodyUseCase.HEIGHT * SIZE, -i), Vector3.one * 0.01f);
                Object.DestroyImmediate(root.GetComponent<Collider>());
                root.localScale = Vector3.one;
                segments[i] = new CentipedeBoss.Segment { Root = root };
            }
            Physics.SyncTransforms();
            return segments;
        }

        [Test]
        public void Ideal_DownOntoTheSurface_ElseInTheAir()
        {
            CentipedeBoss.Segment seg = Segments(1)[0];
            Vector3 air = FootholdUseCase.Below(_rig.State.hits, CentipedeBodyUseCase.STRIDE, seg.Root, 1f, 1f, Vector3.zero, out bool found);
            Assert.IsFalse(found);
            Assert.AreEqual(O.y, air.y, 1e-3f);
            _rig.Ground();
            Vector3 at = FootholdUseCase.Below(_rig.State.hits, CentipedeBodyUseCase.STRIDE, seg.Root, 1f, 1f, Vector3.zero, out found);
            Assert.IsTrue(found);
            Assert.AreEqual(O.y, at.y, 1e-3f);
            Assert.AreEqual(O.x + CentipedeBodyUseCase.STRIDE.spread, at.x, 1e-3f);
        }

        // One foot stepped as CentipedeBoss steps it.
        private void StepLeg(CentipedeBoss.Segment[] segs, int index, int side)
        {
            SteppingFoot[] feet = segs[index].Legs;
            LegGaitUseCase.Step(_rig.State.hits, CentipedeBodyUseCase.STRIDE, feet[side], feet[1 - side],
                index == 0 ? null : segs[index - 1].Legs[side], index == segs.Length - 1 ? null : segs[index + 1].Legs[side],
                segs[index].Root, segs[index].Velocity, side == 0 ? -1f : 1f, 1f, 0.02f);
        }

        [Test]
        public void Step_SetsDownFirst_StepsWhenLagging_LandsAfterStepTime()
        {
            _rig.Ground();
            CentipedeBoss.Segment[] segs = Segments(3);
            StepLeg(segs, 1, 0);
            SteppingFoot leg = segs[1].Legs[0];
            Assert.IsTrue(leg.Started && leg.Planted && !leg.Stepping);

            segs[1].Root.position += Vector3.forward * 2f;
            Physics.SyncTransforms();
            StepLeg(segs, 1, 0);
            Assert.IsTrue(leg.Stepping, "its spot drifted: it steps");
            for (int i = 0; i < 20; i++)
                StepLeg(segs, 1, 0);
            Assert.IsFalse(leg.Stepping);
            Assert.AreEqual(leg.To, leg.Foot);
        }

        [Test]
        public void Joints_KneeAboveTheMiddle()
        {
            CentipedeBoss.Segment seg = Segments(1)[0];
            Vector3 foot = seg.Root.TransformPoint(new Vector3(1f, -1f, 0f));
            LegGaitUseCase.Joints(CentipedeBodyUseCase.STRIDE, seg.Root, 1f, 1f, foot, out Vector3 hip, out Vector3 knee);
            Assert.That(Vector3.Distance(hip, seg.Root.TransformPoint(new Vector3(0.45f, 0f, 0f))), Is.LessThan(1e-4f));
            Assert.That(knee.y, Is.GreaterThan((hip.y + foot.y) * 0.5f));
        }

        [Test]
        public void PartPose_LengthOverTheParentsScale_TooShortSkipped()
        {
            Assert.IsTrue(LegGaitUseCase.PartPose(Vector3.zero, Vector3.forward * 3f, Vector3.up, 1.5f, out Quaternion r, out float z));
            Assert.AreEqual(2f, z, 1e-5f);
            Assert.That(Quaternion.Angle(r, Quaternion.identity), Is.LessThan(0.01f));
            Assert.IsFalse(LegGaitUseCase.PartPose(Vector3.zero, Vector3.zero, Vector3.up, 1f, out _, out _));
        }

        // ---- The look ----

        [Test]
        public void DomeLayer_StacksNarrowingLayers()
        {
            float y = 0f;
            float lastWidth = float.MaxValue;
            for (int l = 0; l < CentipedeLookUseCase.DomeLayers; l++)
            {
                float bottom = y;
                CentipedeLookUseCase.DomeLayer(l, 0.5f, 1f, 1f, 1f, ref y, out Vector3 at, out Vector3 size);
                Assert.AreEqual(bottom + size.y * 0.5f, at.y, 1e-6f);
                Assert.AreEqual(0.5f, at.z);
                Assert.That(size.x, Is.LessThan(lastWidth));
                lastWidth = size.x;
            }
            Assert.AreEqual(1f, y, 1e-5f, "the layers make up its height");
        }

        [Test]
        public void GreaseAlpha_BetweenDullAndWet()
        {
            float min = 1f, max = 0f;
            for (int y = 0; y < CentipedeLookUseCase.GREASE_SIZE; y++)
            for (int x = 0; x < CentipedeLookUseCase.GREASE_SIZE; x++)
            {
                float a = CentipedeLookUseCase.GreaseAlpha(x, y);
                min = Mathf.Min(min, a);
                max = Mathf.Max(max, a);
            }
            Assert.That(min, Is.GreaterThanOrEqualTo(0.45f));
            Assert.That(max, Is.LessThanOrEqualTo(1f));
            Assert.That(max - min, Is.GreaterThan(0.2f), "blotches, not an even gloss");
        }

        [Test]
        public void FeelerTurns_SweptOutToItsSide()
        {
            for (float t = 0f; t < 3f; t += 0.31f)
            {
                CentipedeLookUseCase.FeelerTurns(t, 1f, out Quaternion right, out _);
                CentipedeLookUseCase.FeelerTurns(t, -1f, out Quaternion left, out _);
                Assert.That((right * Vector3.forward).x, Is.GreaterThan(0f));
                Assert.That((left * Vector3.forward).x, Is.LessThan(0f));
            }
        }
    }
}
