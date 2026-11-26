using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The suspension's rules (TankSuspensionUseCase): a hull with four mounts over a floor a metre below.</summary>
    public sealed class TankSuspensionUseCaseTests
    {
        // Far from anything a scene open in the editor might hold.
        private static readonly Vector3 Origin = new(-4400f, 300f, 4400f);

        private const float MASS = 400f;
        private const float WHEEL_RADIUS = 0.3f;
        private const float MAX_LENGTH = 1.5f;
        private const float MIN_LENGTH = 0.3f;
        private const float STEP = 0.02f;
        private const float FLOOR_DROP = 1f;

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _hits = new RaycastHit[16];

        private Rigidbody _body;
        private TankSuspension _suspension;

        [SetUp]
        public void SetUp()
        {
            GameObject hull = Track(new GameObject("Tank"));
            hull.transform.position = Origin;
            _body = hull.AddComponent<Rigidbody>();
            _body.useGravity = false;
            _body.mass = MASS;

            var mounts = new Transform[4];
            int i = 0;
            foreach (float x in new[] { -1f, 1f })
            foreach (float z in new[] { -1f, 1f })
            {
                Transform mount = Track(new GameObject($"Mount{i}")).transform;
                mount.SetParent(hull.transform, false);
                mount.localPosition = new Vector3(x, 0f, z);
                mounts[i++] = mount;
            }

            _suspension = new TankSuspension(mounts, mounts, WHEEL_RADIUS, MAX_LENGTH, MIN_LENGTH, 0.5f, 0.5f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _objects.Clear();
        }

        private GameObject Track(GameObject gameObject)
        {
            _objects.Add(gameObject);
            return gameObject;
        }

        private Collider AddFloor()
        {
            GameObject floor = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            floor.transform.position = Origin + Vector3.down * (FLOOR_DROP + 0.5f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            Physics.SyncTransforms();
            return floor.GetComponent<Collider>();
        }

        [Test]
        public void Tune_SpringsCarryTheWeight_NoLaunchingOverlaps()
        {
            TankSuspensionUseCase.Tune(_body, _suspension);

            float gravity = Mathf.Abs(Physics.gravity.y);
            Assert.That(_suspension.Stiffness, Is.EqualTo(SuspensionMath.Stiffness(MASS, gravity, 4, _suspension.SagDistance)));
            Assert.That(_suspension.Damping,
                Is.EqualTo(SuspensionMath.Damping(_suspension.Stiffness, MASS, 4, _suspension.DampingRatio)));
            Assert.That(_body.maxDepenetrationVelocity, Is.EqualTo(TankSuspensionUseCase.MAX_DEPENETRATION));
        }

        [Test]
        public void FindGround_TheFloorUnderTheMount_NothingOverAHole()
        {
            Collider floor = AddFloor();

            Assert.IsTrue(TankSuspensionUseCase.FindGround(Origin, Vector3.down, WHEEL_RADIUS, MAX_LENGTH, _hits,
                out RaycastHit ground));
            Assert.That(ground.collider, Is.SameAs(floor));
            Assert.That(ground.distance, Is.EqualTo(FLOOR_DROP - WHEEL_RADIUS).Within(1e-3f));
            Assert.IsFalse(TankSuspensionUseCase.FindGround(Origin + Vector3.right * 100f, Vector3.down, WHEEL_RADIUS, MAX_LENGTH,
                _hits, out _));
        }

        [Test]
        public void FindGround_ALooseBodyIsNoGround()
        {
            GameObject brick = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            brick.transform.position = Origin + Vector3.down * 0.8f;
            brick.AddComponent<Rigidbody>().useGravity = false;
            Physics.SyncTransforms();

            Assert.IsFalse(TankSuspensionUseCase.FindGround(Origin, Vector3.down, WHEEL_RADIUS, MAX_LENGTH, _hits, out _));
        }

        [Test]
        public void SinkUnder_NoMud_NoSink_AndTheColliderIsRemembered()
        {
            Collider floor = AddFloor();
            TankSuspensionUseCase.FindGround(Origin, Vector3.down, WHEEL_RADIUS, MAX_LENGTH, _hits, out RaycastHit ground);
            var mud = new TankSuspensionUseCase.MudCache();

            Assert.That(TankSuspensionUseCase.SinkUnder(ground, ref mud), Is.EqualTo(0f));
            Assert.That(mud.Collider, Is.SameAs(floor));
            Assert.That(mud.Mud == null, Is.True);
        }

        [Test]
        public void Spring_OverAFloor_EveryWheelStandsOnItAndPushes()
        {
            AddFloor();
            TankSuspensionUseCase.Tune(_body, _suspension);
            var mud = new TankSuspensionUseCase.MudCache();

            TankSuspensionUseCase.Spring(_body, _suspension, Vector3.up, STEP, _hits, ref mud);

            Assert.That(_suspension.GroundedCount, Is.EqualTo(4));
            Assert.That(Vector3.Distance(_suspension.ContactCentre, Origin + Vector3.down * FLOOR_DROP), Is.LessThan(1e-3f));
            Assert.That(Vector3.Angle(_suspension.GroundNormal, Vector3.up), Is.LessThan(0.01f));
            foreach (TankWheel wheel in _suspension.Wheels)
            {
                Assert.IsTrue(wheel.Grounded);
                Assert.That(wheel.Length, Is.EqualTo(FLOOR_DROP - WHEEL_RADIUS).Within(1e-3f));
            }
        }

        [Test]
        public void Spring_InTheAir_NoWheelGrounded()
        {
            var mud = new TankSuspensionUseCase.MudCache();

            TankSuspensionUseCase.Spring(_body, _suspension, Vector3.up, STEP, _hits, ref mud);

            Assert.That(_suspension.GroundedCount, Is.EqualTo(0));
            Assert.That(_suspension.GroundNormal, Is.EqualTo(Vector3.up));
            Assert.That(_suspension.Wheels[0].Length, Is.EqualTo(MAX_LENGTH));
        }

        [Test]
        public void StoodStillLongEnough_AfterTheDelay_OnlyParkedUprightAndStill()
        {
            float still = 0f;
            int steps = 0;
            while (!TankSuspensionUseCase.StoodStillLongEnough(true, false, false, Vector3.zero, Vector3.zero, Vector3.up, 0.1f,
                       ref still))
                steps++;
            Assert.That(steps, Is.EqualTo(4), "half a second at 0.1 s a step");

            still = 1f;
            Assert.IsFalse(TankSuspensionUseCase.StoodStillLongEnough(true, true, false, Vector3.zero, Vector3.zero, Vector3.up,
                0.1f, ref still), "somebody inside");
            Assert.That(still, Is.EqualTo(0f));
            Assert.IsFalse(TankSuspensionUseCase.StoodStillLongEnough(false, false, false, Vector3.zero, Vector3.zero,
                Vector3.up, 1f, ref still), "no driver slot");
            Assert.IsFalse(TankSuspensionUseCase.StoodStillLongEnough(true, false, false, Vector3.forward, Vector3.zero,
                Vector3.up, 1f, ref still), "moving");
            Assert.IsFalse(TankSuspensionUseCase.StoodStillLongEnough(true, false, false, Vector3.zero, Vector3.zero,
                Quaternion.Euler(40f, 0f, 0f) * Vector3.up, 1f, ref still), "tipped");
        }

        [Test]
        public void RestAndWake_GravityOffWhileAsleep_BackAsItWas()
        {
            _body.useGravity = true;

            bool gravity = TankSuspensionUseCase.Rest(_body, _suspension);
            Assert.IsTrue(gravity);
            Assert.IsFalse(_body.useGravity);
            Assert.IsTrue(_suspension.Resting);

            TankSuspensionUseCase.Wake(_body, _suspension, gravity);
            Assert.IsTrue(_body.useGravity);
            Assert.IsFalse(_suspension.Resting);
        }

        [Test]
        public void IsProbeDue_EveryInterval()
        {
            float since = 0f;
            Assert.IsFalse(TankSuspensionUseCase.IsProbeDue(0.1f, ref since));
            Assert.IsTrue(TankSuspensionUseCase.IsProbeDue(0.1f, ref since));
            Assert.That(since, Is.EqualTo(0f));
        }

        [Test]
        public void GroundChanged_OnlyWhenAWheelWouldStandElsewhere()
        {
            Collider floor = AddFloor();
            var mud = new TankSuspensionUseCase.MudCache();
            TankSuspensionUseCase.Spring(_body, _suspension, Vector3.up, STEP, _hits, ref mud);

            Assert.IsFalse(TankSuspensionUseCase.GroundChanged(_suspension, Vector3.down, _hits, ref mud));

            floor.transform.position += Vector3.down * 0.1f;
            Physics.SyncTransforms();
            Assert.IsTrue(TankSuspensionUseCase.GroundChanged(_suspension, Vector3.down, _hits, ref mud));
        }

        [Test]
        public void Righting_OnlyPastTheSoftTilt_GrowingWithTheExcess()
        {
            Assert.IsFalse(TankSuspensionUseCase.TryGetRighting(Quaternion.Euler(0f, 0f, 20f) * Vector3.up, Quaternion.identity,
                Vector3.zero, out Vector3 torque));
            Assert.That(torque, Is.EqualTo(Vector3.zero));

            Assert.IsTrue(TankSuspensionUseCase.TryGetRighting(Quaternion.Euler(0f, 0f, 40f) * Vector3.up, Quaternion.identity,
                Vector3.zero, out torque));
            Assert.That(torque.magnitude, Is.EqualTo(TankSuspensionUseCase.UPRIGHT_STIFFNESS * 10f * Mathf.Deg2Rad).Within(1e-3f));
            // Rolled left (about +Z), it is pulled back about -Z.
            Assert.That(torque.z, Is.LessThan(0f));

            Assert.IsTrue(TankSuspensionUseCase.TryGetRighting(Vector3.down, Quaternion.Euler(180f, 0f, 0f), Vector3.zero,
                out torque), "upside down");
            Assert.That(torque.magnitude, Is.GreaterThan(0f));
        }
    }
}
