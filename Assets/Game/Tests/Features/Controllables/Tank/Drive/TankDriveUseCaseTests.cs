using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The drive's rules (TankDriveUseCase). The hull faces +Z on level ground unless a test says otherwise.</summary>
    public sealed class TankDriveUseCaseTests
    {
        private const float STEP = 0.02f;

        [Test]
        public void Stick_ClampedToOne_CentredWhenNobodyCanDrive()
        {
            Assert.That(TankDriveUseCase.Stick(true, new Vector2(2f, -3f)), Is.EqualTo(new Vector2(1f, -1f)));
            Assert.That(TankDriveUseCase.Stick(true, new Vector2(0.5f, 0.25f)), Is.EqualTo(new Vector2(0.5f, 0.25f)));
            Assert.That(TankDriveUseCase.Stick(false, new Vector2(1f, 1f)), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Forward_FollowsTheSlope_TheHullsOwnStandingOnEnd()
        {
            Vector3 slope = Quaternion.Euler(-20f, 0f, 0f) * Vector3.up;
            Vector3 forward = TankDriveUseCase.Forward(Quaternion.identity, slope);
            Assert.That(Vector3.Dot(forward, slope), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(forward.magnitude, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(forward.z, Is.GreaterThan(0.9f));

            Assert.That(TankDriveUseCase.Forward(Quaternion.identity, Vector3.forward), Is.EqualTo(Vector3.forward));
        }

        [Test]
        public void HoldStall_AnUnmadeSpeedIsDroppedToWhatItMakesPlusTheMargin()
        {
            Assert.That(TankDriveUseCase.HoldStall(10f, 1f, Quaternion.identity),
                Is.EqualTo(1f + TankDriveUseCase.STALL_MARGIN).Within(1e-5f));
            Assert.That(TankDriveUseCase.HoldStall(-10f, -1f, Quaternion.identity),
                Is.EqualTo(-1f - TankDriveUseCase.STALL_MARGIN).Within(1e-5f));
            Assert.That(TankDriveUseCase.HoldStall(5f, 6f, Quaternion.identity), Is.EqualTo(5f), "made: kept");
        }

        [Test]
        public void HoldStall_RearedUpAWall_NoMargin()
        {
            Assert.That(TankDriveUseCase.HoldStall(10f, 1f, Quaternion.Euler(-60f, 0f, 0f)), Is.EqualTo(1f).Within(1e-5f));
            float half = TankDriveUseCase.HoldStall(10f, 1f, Quaternion.Euler(-42.5f, 0f, 0f));
            Assert.That(half, Is.EqualTo(1f + TankDriveUseCase.STALL_MARGIN * 0.5f).Within(1e-3f));
        }

        [Test]
        public void Boost_OnlyWithTheStickOffCentre()
        {
            Assert.That(TankDriveUseCase.Boost(true, new Vector2(0f, 1f), 1.5f), Is.EqualTo(1.5f));
            Assert.That(TankDriveUseCase.Boost(true, Vector2.zero, 1.5f), Is.EqualTo(1f));
            Assert.That(TankDriveUseCase.Boost(false, new Vector2(0f, 1f), 1.5f), Is.EqualTo(1f));
        }

        [Test]
        public void Speed_RampsTowardsTheThrottlesShare_BoostedFaster()
        {
            Assert.That(TankDriveUseCase.Speed(0f, 1f, 10f, 1f, 6f, 12f, 0.1f),
                Is.EqualTo(TankDriveMath.Approach(0f, 10f, 6f, 12f, 0.1f)).Within(1e-6f));
            Assert.That(TankDriveUseCase.Speed(0f, 1f, 10f, 2f, 6f, 12f, 0.1f),
                Is.EqualTo(TankDriveMath.Approach(0f, 20f, 12f, 12f, 0.1f)).Within(1e-6f));
        }

        [Test]
        public void TurnRate_MovesTowardsTheSticksShare()
        {
            Assert.That(TankDriveUseCase.TurnRate(0f, 1f, 60f, 1f, 100f, 0.1f), Is.EqualTo(10f).Within(1e-5f));
            Assert.That(TankDriveUseCase.TurnRate(55f, 1f, 60f, 1f, 100f, 0.1f), Is.EqualTo(60f).Within(1e-5f));
            Assert.That(TankDriveUseCase.TurnRate(0f, -1f, 60f, 2f, 100f, 0.1f), Is.EqualTo(-20f).Within(1e-5f));
        }

        [Test]
        public void TrackChange_TakesTheSlideOutAtOnce_WithoutADriftGrip()
        {
            Vector3 change = TankDriveUseCase.TrackChange(Vector3.forward, Vector3.up, 5f, new Vector3(0.3f, 0f, 5f), 5f, 1f,
                float.PositiveInfinity, float.PositiveInfinity, STEP, out bool drifting);

            Assert.That(change.x, Is.EqualTo(-0.3f).Within(1e-5f));
            Assert.That(change.z, Is.EqualTo(0f).Within(1e-5f));
            Assert.IsFalse(drifting);
        }

        [Test]
        public void TrackChange_AtSpeed_HoldsSidewaysOnlyUpToTheGrip()
        {
            Vector3 change = TankDriveUseCase.TrackChange(Vector3.forward, Vector3.up, 12f, new Vector3(3f, 0f, 12f), 12f, 1f,
                8f, 10f, STEP, out bool drifting);

            Assert.IsTrue(drifting);
            Assert.That(Mathf.Abs(change.x), Is.EqualTo(10f * STEP).Within(1e-5f));
        }

        [Test]
        public void TrackChange_ThePullAlongTheHullIsCappedAtTraction()
        {
            Vector3 change = TankDriveUseCase.TrackChange(Vector3.forward, Vector3.up, 10f, Vector3.zero, 0f, 0.5f,
                float.PositiveInfinity, float.PositiveInfinity, STEP, out _);

            Assert.That(change.z, Is.EqualTo(TankDriveUseCase.TRACTION * 0.5f * STEP).Within(1e-5f));
        }

        [Test]
        public void PitchLean_AnExtraLeverBelowTheCentreOfMass()
        {
            Assert.IsTrue(TankDriveUseCase.TryGetPitchLean(new Vector3(0f, 0f, 100f), Vector3.forward, Vector3.up, 0.5f, 3f,
                out Vector3 torque));
            // A push forward below the centre of mass pitches the nose up (about -X).
            Assert.That(torque, Is.EqualTo(new Vector3(-100f, 0f, 0f)));

            Assert.IsFalse(TankDriveUseCase.TryGetPitchLean(new Vector3(0f, 0f, 100f), Vector3.forward, Vector3.up, 0.5f, 1f,
                out torque), "a lean of 1 adds nothing");
            Assert.That(torque, Is.EqualTo(Vector3.zero));
            Assert.IsFalse(TankDriveUseCase.TryGetPitchLean(new Vector3(0f, 0f, 100f), Vector3.forward, Vector3.up, -0.1f, 3f,
                out _), "the centre of mass below the contact");
            Assert.IsFalse(TankDriveUseCase.TryGetPitchLean(new Vector3(0f, 0f, 100f), Vector3.forward, Vector3.up, float.NaN, 3f,
                out _), "no height to go by");
        }

        [Test]
        public void Spin_YawTowardsTheTurnRate_PitchAndRollKept()
        {
            Vector3 spin = TankDriveUseCase.Spin(new Vector3(0.4f, 0f, 0.2f), Vector3.up, 90f, 1f);

            Assert.That(spin.y, Is.EqualTo(90f * Mathf.Deg2Rad).Within(1e-5f));
            Assert.That(spin.x, Is.EqualTo(0.4f));
            Assert.That(spin.z, Is.EqualTo(0.2f));
            Assert.That(TankDriveUseCase.Spin(Vector3.zero, Vector3.up, 90f, 0.5f).y,
                Is.EqualTo(45f * Mathf.Deg2Rad).Within(1e-5f), "by the grip");
        }
    }
}
