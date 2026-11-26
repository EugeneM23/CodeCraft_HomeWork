using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class SandboxOrbitUseCaseTests
    {
        private const float EPS = 1e-4f;

        private static SandboxOrbitTuning Tuning() => new()
        {
            TurnSpeed = 0.45f, TiltAhead = 3.4f, BackShift = 9f, BackRise = 3f, TurnView = false, TiltWithMouse = false,
            LookLead = 2f, PeekRadius = 1.8f, PeekPerDegree = 0.08f, NodDown = 4f, NodUp = 1f, LookAhead = 1f,
            PullBack = 0.2f, LookTilt = 2.55f,
        };

        private static void AssertNear(Vector3 expected, Vector3 actual) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(EPS), $"expected {expected}, got {actual}");

        [Test]
        public void PickBaseFacing_FlatView_OrFromTheOffset_OrTheFallback()
        {
            AssertNear(Vector3.right, SandboxOrbitUseCase.PickBaseFacing(Quaternion.Euler(30f, 90f, 0f), Vector3.zero, Vector3.forward));
            // Looking straight down: from the camera towards the tank.
            AssertNear(Vector3.forward, SandboxOrbitUseCase.PickBaseFacing(Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 5f, -3f), Vector3.left));
            AssertNear(Vector3.left, SandboxOrbitUseCase.PickBaseFacing(Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 5f, 0f), Vector3.left));
        }

        [Test]
        public void LimitPitch_KeepsTheTiltBackShortOfOverhead()
        {
            // 45° up: the full 25.5°.
            Assert.That(SandboxOrbitUseCase.LimitPitch(new Vector3(0f, 10f, 10f), 25.5f), Is.EqualTo(25.5f).Within(EPS));
            // atan(10) = 84.289°: only 88 − 84.289 = 3.711° left.
            Assert.That(SandboxOrbitUseCase.LimitPitch(new Vector3(0f, 10f, 1f), 25.5f), Is.EqualTo(3.7106f).Within(1e-3f));
        }

        [Test]
        public void FrameChild_PutsTheCircleAndTheLeadInTheRigsFrame()
        {
            SandboxOrbitUseCase.FrameChild(Quaternion.identity, new Vector3(0f, 3f, -5f), new Vector3(0f, 0f, 1f),
                new Vector3(0f, 0f, 0.5f), Vector3.forward, out Vector3 orbit, out Vector3 lead, out Vector3 right);

            AssertNear(new Vector3(0f, 3f, -5.5f), orbit);
            AssertNear(Vector3.forward, lead);
            AssertNear(Vector3.right, right);
        }

        [Test]
        public void Steer_WithoutPeek_TurnsByTheMouse_AndNotHeld_OnlyLevels()
        {
            SandboxOrbitTuning tuning = Tuning();
            tuning.PeekRadius = 0f;
            float yaw = 0f, pitch = 5f;
            Vector2 peek = Vector2.zero;

            // 2 px × 0.45 × 10 = 9°.
            SandboxOrbitUseCase.Steer(tuning, true, new Vector2(2f, 0f), 20f, ref yaw, ref pitch, ref peek);
            Assert.That(yaw, Is.EqualTo(9f).Within(EPS));
            Assert.That(pitch, Is.EqualTo(0f));

            SandboxOrbitUseCase.Steer(tuning, false, Vector2.zero, 20f, ref yaw, ref pitch, ref peek);
            Assert.That(yaw, Is.EqualTo(9f).Within(EPS));
        }

        [Test]
        public void Steer_Peek_MovesInTheDisc_AndPastItsEdgeTurns()
        {
            SandboxOrbitTuning tuning = Tuning();
            float yaw = 0f, pitch = 0f;
            Vector2 peek = Vector2.zero;

            // 1 px × 4.5° × 0.08 m = 0.36 m.
            SandboxOrbitUseCase.Steer(tuning, true, new Vector2(1f, 0f), 20f, ref yaw, ref pitch, ref peek);
            Assert.That(peek.x, Is.EqualTo(0.36f).Within(EPS));
            Assert.That(yaw, Is.EqualTo(0f));

            // From 1.7 m: 2.06 m is 0.26 m past the 1.8 m edge, 0.26 / 0.08 = 3.25°.
            peek = new Vector2(1.7f, 0f);
            SandboxOrbitUseCase.Steer(tuning, true, new Vector2(1f, 0f), 20f, ref yaw, ref pitch, ref peek);
            Assert.That(peek.x, Is.EqualTo(1.8f).Within(EPS));
            Assert.That(yaw, Is.EqualTo(3.25f).Within(EPS));
        }

        [Test]
        public void Steer_Tilting_MouseDownTiltsBack_UpStopsAtTheStart()
        {
            SandboxOrbitTuning tuning = Tuning();
            tuning.TiltWithMouse = true;
            float yaw = 0f, pitch = 0f;
            Vector2 peek = Vector2.zero;

            SandboxOrbitUseCase.Steer(tuning, true, new Vector2(0f, -1f), 20f, ref yaw, ref pitch, ref peek);
            Assert.That(pitch, Is.EqualTo(4.5f).Within(EPS));

            pitch = 0f;
            SandboxOrbitUseCase.Steer(tuning, true, new Vector2(0f, 1f), 20f, ref yaw, ref pitch, ref peek);
            Assert.That(pitch, Is.EqualTo(0f));
        }

        [Test]
        public void ComputePose_SwingsTheOffset_LooksAhead_AndStepsBackWhenTilted()
        {
            SandboxOrbitTuning tuning = Tuning();
            var offset = new Vector3(0f, 3f, -5f);

            SandboxOrbitPose swung = SandboxOrbitUseCase.ComputePose(tuning, 90f, 0f, 20f, 0f, Vector3.forward,
                Quaternion.identity, offset);
            AssertNear(new Vector3(-5f, 3f, 0f), swung.Offset);
            AssertNear(new Vector3(0f, 0f, -1f), swung.Right);
            Assert.That(Quaternion.Angle(swung.Rig, Quaternion.Euler(0f, 90f, 0f)), Is.LessThan(1e-2f));

            // Looking ahead fully: 20 % further out and 1 m forward.
            SandboxOrbitPose ahead = SandboxOrbitUseCase.ComputePose(tuning, 90f, 0f, 20f, 1f, Vector3.forward,
                Quaternion.identity, offset);
            AssertNear(new Vector3(-5f, 3.6f, 0f), ahead.Offset);

            // Half tilted back: 4.5 m back and 1.5 m up.
            SandboxOrbitPose back = SandboxOrbitUseCase.ComputePose(tuning, 0f, 10f, 20f, 0f, Vector3.forward,
                Quaternion.identity, offset);
            AssertNear(new Vector3(0f, 4.5f, -9.5f), back.Offset);
        }

        [Test]
        public void PlaceChild_ZoomsTheCircle_AndLeadsWithThePeek()
        {
            Vector3 child = SandboxOrbitUseCase.PlaceChild(Tuning(), new Vector3(0f, 3f, -5f), Vector3.forward, Vector3.right,
                2f, new Vector2(0.3f, 0.5f));

            AssertNear(new Vector3(0.3f, 6f, -7.5f), child);
        }

        [Test]
        public void TiltRig_TurnsTheViewUpOnlyWhenTheViewTurns()
        {
            SandboxOrbitTuning tuning = Tuning();
            var pose = new SandboxOrbitPose { Right = Vector3.right, Rig = Quaternion.identity };

            Assert.That(Quaternion.Angle(SandboxOrbitUseCase.TiltRig(tuning, pose, 1f), Quaternion.identity), Is.LessThan(1e-2f));

            tuning.TurnView = true;
            Quaternion up = SandboxOrbitUseCase.TiltRig(tuning, pose, 1f);
            Assert.That(Quaternion.Angle(up, Quaternion.AngleAxis(-2.55f, Vector3.right)), Is.LessThan(1e-2f));
        }

        [Test]
        public void ComputeNod_DownToTheBottom_UpToTheTop()
        {
            SandboxOrbitTuning tuning = Tuning();
            tuning.PeekRadius = 2f;

            Assert.That(SandboxOrbitUseCase.ComputeNod(tuning, new Vector2(0f, -1f)), Is.EqualTo(2f).Within(EPS));
            Assert.That(SandboxOrbitUseCase.ComputeNod(tuning, new Vector2(0f, 1f)), Is.EqualTo(-0.5f).Within(EPS));
            Assert.That(SandboxOrbitUseCase.ComputeNod(tuning, new Vector2(0f, -5f)), Is.EqualTo(4f).Within(EPS));
        }

        [Test]
        public void MeasureToMiddle_FlatAndBackAlongTheHull()
        {
            AssertNear(new Vector3(0f, 0f, -3f),
                SandboxOrbitUseCase.MeasureToMiddle(new Vector3(0f, 1f, 2f), Vector3.zero, Vector3.forward, 1f));
            // A hull pointing straight up has no flat back: no shift.
            AssertNear(new Vector3(0f, 0f, -2f),
                SandboxOrbitUseCase.MeasureToMiddle(new Vector3(0f, 1f, 2f), Vector3.zero, Vector3.up, 1f));
        }

        [Test]
        public void PickCameraDistance_TheVehiclesOr1()
        {
            Assert.That(SandboxOrbitUseCase.PickCameraDistance(true, 3f), Is.EqualTo(3f));
            Assert.That(SandboxOrbitUseCase.PickCameraDistance(true, 0.005f), Is.EqualTo(1f));
            Assert.That(SandboxOrbitUseCase.PickCameraDistance(false, 5f), Is.EqualTo(1f));
        }

        [Test]
        public void ComputeEase_IsOneMinusExp()
        {
            // 1 − e^(−1.2) = 0.698806.
            Assert.That(SandboxOrbitUseCase.ComputeEase(12f, 0.1f), Is.EqualTo(0.698806f).Within(1e-5f));
        }

        [Test]
        public void IsDoubleClick_WithinTheWindow()
        {
            Assert.That(SandboxOrbitUseCase.IsDoubleClick(1.2f, 1f, 0.3f), Is.True);
            Assert.That(SandboxOrbitUseCase.IsDoubleClick(1.4f, 1f, 0.3f), Is.False);
        }

        [Test]
        public void StepZoom_ByTheSignOnly_Clamped()
        {
            Assert.That(SandboxOrbitUseCase.StepZoom(1f, 1f, 0.15f, 0.4f, 2f), Is.EqualTo(0.85f).Within(EPS));
            Assert.That(SandboxOrbitUseCase.StepZoom(1f, -120f, 0.15f, 0.4f, 2f), Is.EqualTo(1.17647f).Within(EPS));
            Assert.That(SandboxOrbitUseCase.StepZoom(0.45f, 1f, 0.15f, 0.4f, 2f), Is.EqualTo(0.4f).Within(EPS));
            Assert.That(SandboxOrbitUseCase.StepZoom(1f, 0.005f, 0.15f, 0.4f, 2f), Is.EqualTo(1f));
        }

        [Test]
        public void PointOnCircle_AQuarterRound()
        {
            AssertNear(new Vector3(1f, 0.5f, 3f), SandboxOrbitUseCase.PointOnCircle(new Vector3(1f, 0f, 1f), 2f, 0.5f, 16, 64));
        }
    }
}
