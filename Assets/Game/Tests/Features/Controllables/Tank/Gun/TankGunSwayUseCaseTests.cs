using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class TankGunSwayUseCaseTests
    {
        private const float DT = 1f / 60f;
        private const float INERTIA = 0.35f;
        private static readonly float Limit = 12f * Mathf.Deg2Rad;
        private static readonly float W = 2f * Mathf.PI * 1.4f;
        private static readonly float Stiffness = W * W;
        private static readonly float Damping = 2f * 0.14f * W;
        private static readonly float Heave = 0.004f * W * W;
        private static readonly float Surge = 0.015f * W * W;

        private static void Step(ref float angle, ref float rate, float hullAcceleration, float lift, float push) =>
            TankGunSwayUseCase.Step(ref angle, ref rate, hullAcceleration, lift, push, Stiffness, Damping, INERTIA,
                Heave, Surge, Limit, DT);

        private static void Run(ref float angle, ref float rate, float seconds)
        {
            for (float t = 0f; t < seconds; t += DT)
                Step(ref angle, ref rate, 0f, 0f, 0f);
        }

        [Test]
        public void HullStartingToPitchUp_GunLagsDownThenSettles()
        {
            float angle = 0f, rate = 0f;
            for (int i = 0; i < 6; i++)
                Step(ref angle, ref rate, 5f, 0f, 0f);
            Assert.Less(angle, 0f, "the gun lags while the hull's nose comes up");

            Run(ref angle, ref rate, 6f);
            Assert.AreEqual(0f, angle, 1e-3f, "the spring brings it back to rest");
        }

        [Test]
        public void SpeedingUp_GunLifts_Braking_GunNods()
        {
            float up = 0f, upRate = 0f, down = 0f, downRate = 0f;
            for (int i = 0; i < 12; i++)
            {
                Step(ref up, ref upRate, 0f, 0f, 6f);
                Step(ref down, ref downRate, 0f, 0f, -6f);
            }
            Assert.Greater(up, 0f);
            Assert.Less(down, 0f);
        }

        [Test]
        public void HardJolt_NeverPassesTheLimit()
        {
            float angle = 0f, rate = 0f, lowest = 0f;
            for (int i = 0; i < 60; i++)
            {
                Step(ref angle, ref rate, 0f, 200f, 0f);
                Assert.LessOrEqual(Mathf.Abs(angle), Limit + 1e-6f);
                lowest = Mathf.Min(lowest, angle);
            }
            Assert.AreEqual(-Limit, lowest, 1e-5f, "a jolt that hard reaches the stop");
        }

        [Test]
        public void Nudge_SwingsAFewTimesDyingOut()
        {
            float angle = 0f, rate = 0.5f, previous = 0f;
            int crossings = 0;
            float firstPeak = 0f, lastPeak = 0f, peak = 0f;
            for (float t = 0f; t < 3f; t += DT)
            {
                Run(ref angle, ref rate, DT);
                peak = Mathf.Max(peak, Mathf.Abs(angle));
                if (previous != 0f && Mathf.Sign(angle) != Mathf.Sign(previous))
                {
                    crossings++;
                    if (firstPeak == 0f) firstPeak = peak;
                    lastPeak = peak;
                    peak = 0f;
                }
                previous = angle;
            }
            Assert.GreaterOrEqual(crossings, 4, "it swings back and forth a few times");
            Assert.Less(lastPeak, firstPeak * 0.5f, "each swing smaller than the one before");
        }

        [Test]
        public void HullAtRest_GunStaysAtRest()
        {
            float angle = 0f, rate = 0f;
            Run(ref angle, ref rate, 1f);
            Assert.AreEqual(0f, angle);
            Assert.AreEqual(0f, rate);
        }

        [Test]
        public void Spring_StiffnessAndDampingFromFrequencyAndRatio()
        {
            TankGunSwayUseCase.Spring(1.4f, 0.14f, out float stiffness, out float damping);
            Assert.AreEqual(Stiffness, stiffness, 1e-5f);
            Assert.AreEqual(Damping, damping, 1e-5f);
        }

        [Test]
        public void IsResting_OnlyWhenHullSleepsAndGunIsStill()
        {
            Assert.IsTrue(TankGunSwayUseCase.IsResting(true, 0f, 0f));
            Assert.IsFalse(TankGunSwayUseCase.IsResting(false, 0f, 0f), "the hull moves");
            Assert.IsFalse(TankGunSwayUseCase.IsResting(true, 0.01f, 0f), "the gun is off its rest");
            Assert.IsFalse(TankGunSwayUseCase.IsResting(true, 0f, -0.01f), "the gun still swings");
        }

        [Test]
        public void ReadAcceleration_OverThePhysicsStep_Capped()
        {
            Vector3 last = Vector3.zero;
            float lastTime = 1f, jolt = 0f, shove = 0f;
            // 0.1 m/s up and 0.05 m/s forward over 0.02 s: 5 m/s² up, 2.5 m/s² forward.
            TankGunSwayUseCase.ReadAcceleration(new Vector3(0f, 0.1f, 0.05f), ref last, 1.02f, ref lastTime,
                Vector3.up, Vector3.forward, ref jolt, ref shove);
            Assert.AreEqual(5f, jolt, 1e-3f);
            Assert.AreEqual(2.5f, shove, 1e-3f);
            Assert.AreEqual(1.02f, lastTime);

            // A crash: capped.
            TankGunSwayUseCase.ReadAcceleration(new Vector3(0f, 10f, 0f), ref last, 1.04f, ref lastTime,
                Vector3.up, Vector3.forward, ref jolt, ref shove);
            Assert.AreEqual(TankGunSwayUseCase.MAX_ACCELERATION, jolt);
        }

        [Test]
        public void ReadAcceleration_NoNewPhysicsStep_KeepsTheLastValues()
        {
            Vector3 last = Vector3.zero;
            float lastTime = 1f, jolt = 3f, shove = -2f;
            TankGunSwayUseCase.ReadAcceleration(Vector3.one, ref last, 1f, ref lastTime, Vector3.up, Vector3.forward,
                ref jolt, ref shove);
            Assert.AreEqual(3f, jolt);
            Assert.AreEqual(-2f, shove);
            Assert.AreEqual(Vector3.zero, last);
        }

        [Test]
        public void Smoothing_GrowsWithTheFrameAndStaysBelowOne()
        {
            float small = TankGunSwayUseCase.Smoothing(DT);
            float big = TankGunSwayUseCase.Smoothing(0.5f);
            Assert.AreEqual(1f - Mathf.Exp(-DT / TankGunSwayUseCase.SMOOTHING), small, 1e-6f);
            Assert.Less(small, big);
            Assert.Less(big, 1f);
        }

        [Test]
        public void Follow_LiftAndPushMoveTowardsTheJoltAndShove()
        {
            float lift = 0f, push = 4f;
            TankGunSwayUseCase.Follow(ref lift, ref push, 2f, 0f, 0.25f);
            Assert.AreEqual(0.5f, lift, 1e-6f);
            Assert.AreEqual(3f, push, 1e-6f);
        }

        [Test]
        public void HullPitchAcceleration_NoseUpPositive_Capped()
        {
            float hullRate = 0f;
            // About +right the nose dips: −1 rad/s about right is the nose coming up.
            float acceleration = TankGunSwayUseCase.HullPitchAcceleration(ref hullRate, new Vector3(-1f, 0f, 0f),
                Vector3.right, 0.1f, 0.1f);
            Assert.AreEqual(0.1f, hullRate, 1e-6f);
            Assert.AreEqual(1f, acceleration, 1e-4f);

            hullRate = 0f;
            acceleration = TankGunSwayUseCase.HullPitchAcceleration(ref hullRate, new Vector3(100f, 0f, 0f),
                Vector3.right, 1f, DT);
            Assert.AreEqual(-TankGunSwayUseCase.MAX_PITCH_ACCELERATION, acceleration);
        }

        [Test]
        public void Pose_NodUpTurnsTheGunUpAboutItsX()
        {
            Quaternion pose = TankGunSwayUseCase.Pose(Quaternion.identity, 10f * Mathf.Deg2Rad, 5f);
            Vector3 barrel = pose * Vector3.forward;
            Assert.Greater(barrel.y, 0f, "up is up");
            Assert.AreEqual(15f, Vector3.Angle(Vector3.forward, barrel), 1e-3f);
        }
    }
}
