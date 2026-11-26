using NUnit.Framework;
using UnityEngine;
using UC = Game.TankOrbitCameraUseCase;

namespace Game.Tests
{
    public sealed class TankOrbitCameraUseCaseTests
    {
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private GameObject _wall;
        private GameObject _tank;

        [SetUp]
        public void SetUp()
        {
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.transform.position = new Vector3(0f, 0f, 5f);
            _tank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _tank.transform.position = new Vector3(0f, 0f, 1.5f);
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_wall);
            Object.DestroyImmediate(_tank);
        }

        private int Cast() => Physics.RaycastNonAlloc(Vector3.zero, Vector3.forward, _hits, 100f, ~0, QueryTriggerInteraction.Ignore);

        [Test]
        public void Heading_IsDegreesAboutUp()
        {
            Assert.That(UC.Heading(Vector3.forward), Is.EqualTo(0f));
            Assert.That(UC.Heading(Vector3.right), Is.EqualTo(90f).Within(1e-4f));
        }

        [Test]
        public void ReadPose_CameraBehindAndAboveTheTank()
        {
            Vector3 eye = new(0f, 10f, -10f);
            Quaternion look = Quaternion.LookRotation(-eye);
            UC.StartPose pose = UC.ReadPose(eye, look, Vector3.zero, Vector3.forward);

            Assert.That(pose.Distance, Is.EqualTo(eye.magnitude).Within(1e-4f));
            Assert.That(pose.Pitch, Is.EqualTo(45f).Within(1e-3f));
            Assert.That(pose.Yaw, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(Quaternion.Angle(pose.Framing, Quaternion.identity), Is.LessThan(0.01f));
        }

        [Test]
        public void Zoom_BySignWithinLimits()
        {
            Assert.That(UC.Zoom(10f, 0f, 0.15f, 5f, 28f, 13f), Is.EqualTo(10f));
            Assert.That(UC.Zoom(10f, 120f, 0.15f, 5f, 28f, 13f), Is.EqualTo(8.5f).Within(1e-4f));
            Assert.That(UC.Zoom(27f, -1f, 0.15f, 5f, 28f, 13f), Is.EqualTo(28f));
            Assert.That(UC.Zoom(3f, 1f, 0.5f, 5f, 28f, 4f), Is.EqualTo(2.4f).Within(1e-4f));
        }

        [Test]
        public void Swing_YawFreePitchClamped()
        {
            float yaw = 0f, pitch = 10f;
            UC.Swing(ref yaw, ref pitch, new Vector2(100f, -1000f), 0.1f, -12f, 85f);
            Assert.That(yaw, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(pitch, Is.EqualTo(85f));
        }

        [Test]
        public void OrbitCentre_FollowsHeadingNotRocking()
        {
            Vector3 pitched = Quaternion.Euler(-30f, 90f, 0f) * Vector3.forward;
            Vector3 centre = UC.OrbitCentre(Vector3.zero, pitched, new Vector3(0f, 2f, 1f), Vector3.one);
            Assert.That(centre.x, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(centre.y, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void PullIn_ToTheWall_NotTheTank()
        {
            int count = Cast();
            Assert.That(UC.PullIn(_hits, count, _tank.transform, 20f), Is.EqualTo(4.5f).Within(1e-3f));
            Assert.That(UC.PullIn(_hits, 0, _tank.transform, 20f), Is.EqualTo(20f));
        }

        [Test]
        public void CameraPosition_AMetreAtLeast()
        {
            Assert.That(UC.CameraPosition(Vector3.zero, Vector3.back, 0.2f), Is.EqualTo(Vector3.back));
            Assert.That(UC.CameraPosition(Vector3.zero, Vector3.back, 4f), Is.EqualTo(Vector3.back * 4f));
        }

        [Test]
        public void FirstHit_ThePastTheTankHit_OrTheFarPoint()
        {
            int count = Cast();
            Vector3 point = Vector3.forward * 100f;
            UC.FirstHit(_hits, count, _tank.transform, 100f, true, ref point);
            Assert.That(point.z, Is.EqualTo(4.5f).Within(1e-3f));

            Vector3 far = Vector3.forward * 100f;
            UC.FirstHit(_hits, 0, _tank.transform, 100f, false, ref far);
            Assert.That(far.z, Is.EqualTo(100f));
        }

        [Test]
        public void TryAimAt_NormalisedOrNone()
        {
            Assert.That(UC.TryAimAt(new Vector3(0f, 0f, 5f), Vector3.zero, out Vector3 d), Is.True);
            Assert.That(d, Is.EqualTo(Vector3.forward));
            Assert.That(UC.TryAimAt(new Vector3(0.05f, 0f, 0f), Vector3.zero, out _), Is.False);
        }

        [Test]
        public void WantedElevation_ClampedToTheGunsLimits()
        {
            Assert.That(UC.WantedElevation(new Vector3(0f, 1f, 1f), 8f, 20f), Is.EqualTo(20f));
            Assert.That(UC.WantedElevation(new Vector3(0f, -1f, 1f), 8f, 20f), Is.EqualTo(-8f));
            Assert.That(UC.WantedElevation(new Vector3(0f, 0.1f, 1f), 8f, 20f), Is.EqualTo(Mathf.Atan(0.1f) * Mathf.Rad2Deg).Within(1e-3f));
        }

        [Test]
        public void Lay_AtItsSpeed() => Assert.That(UC.Lay(0f, 10f, 20f, 0.1f), Is.EqualTo(2f).Within(1e-5f));

        [Test]
        public void OnTarget_AcrossAndLaid()
        {
            Assert.That(UC.OnTarget(Vector3.forward, new Vector3(0f, 3f, 10f), 5f, 5.1f, 0.6f), Is.True);
            Assert.That(UC.OnTarget(Vector3.forward, new Vector3(1f, 0f, 10f), 5f, 5f, 0.6f), Is.False);
            Assert.That(UC.OnTarget(Vector3.forward, Vector3.forward, 0f, 5f, 0.6f), Is.False);
        }
    }
}
