using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class CrowFlightUseCaseTests
    {
        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null)
                    Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private Crow MakeCrow(Vector3 position)
        {
            var body = new GameObject("Crow").transform;
            body.position = position;
            _spawned.Add(body.gameObject);
            Transform Child(string name)
            {
                var child = new GameObject(name).transform;
                child.SetParent(body, false);
                return child;
            }
            return new Crow { Body = body, Head = Child("Head"), WingL = Child("WingL"), WingR = Child("WingR") };
        }

        [Test]
        public void SmoothFactor_IsZeroForNoTime_AndHalfAfterLn2OverRate()
        {
            Assert.That(CrowFlightUseCase.SmoothFactor(3f, 0f), Is.EqualTo(0f));
            Assert.That(CrowFlightUseCase.SmoothFactor(2f, Mathf.Log(2f) / 2f), Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void SteerToward_AFarTarget_WantsFullSpeed_ANearOneThreeTimesItsDistance()
        {
            // A huge turn rate: the velocity becomes the wanted one at once.
            Vector3 far = CrowFlightUseCase.SteerToward(Vector3.zero, Vector3.zero, new Vector3(10f, 0f, 0f), 7f, 1000f, 1f);
            Assert.That(Vector3.Distance(far, new Vector3(7f, 0f, 0f)), Is.LessThan(1e-4f));
            Vector3 near = CrowFlightUseCase.SteerToward(Vector3.zero, Vector3.zero, new Vector3(1f, 0f, 0f), 7f, 1000f, 1f);
            Assert.That(Vector3.Distance(near, new Vector3(3f, 0f, 0f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void SteerToward_OnTheTarget_SlowsToAStop_HalfWayInLn2OverTurn()
        {
            Vector3 v = CrowFlightUseCase.SteerToward(new Vector3(2f, 0f, 0f), Vector3.one, Vector3.one, 7f, 1f, Mathf.Log(2f));
            Assert.That(Vector3.Distance(v, new Vector3(1f, 0f, 0f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void WheelSlot_IsOnTheCircleRoundTheMiddle()
        {
            var crow = new Crow { Phase = 0f, Radius = 7f, Lift = 1f };
            // Angle 0: radius along X, lift up.
            Vector3 a = CrowFlightUseCase.WheelSlot(crow, new Vector3(10f, 5f, 0f), 0f, 0f);
            Assert.That(Vector3.Distance(a, new Vector3(17f, 6f, 0f)), Is.LessThan(1e-4f));
            // Radius 7 turns at SPEED / 7 = 1 rad/s: a quarter turn after pi/2 s.
            Vector3 b = CrowFlightUseCase.WheelSlot(crow, new Vector3(10f, 5f, 0f), 1f, Mathf.PI * 0.5f);
            Assert.That(Vector3.Distance(b, new Vector3(10f, 6f, 7f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void SoloSpot_IsThreeMetresOutFromItsPoint()
        {
            var crow = new Crow { Phase = 0f, SoloMiddle = new Vector3(1f, 2f, 3f) };
            Vector3 spot = CrowFlightUseCase.SoloSpot(crow, 0f, 0f);
            Assert.That(Vector3.Distance(spot, new Vector3(4f, 2f, 3f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void Lift_PutsItInTheAir_GoingUpAtAboutTheSpeed()
        {
            Random.InitState(7);
            var crow = new Crow { Away = true, State = CrowState.Perched };
            CrowFlightUseCase.Lift(crow, 5f);
            Assert.That(crow.State, Is.EqualTo(CrowState.Flying));
            Assert.That(crow.Away, Is.False);
            Assert.That(crow.Velocity.y, Is.InRange(3.5f, 6.5f));
            Assert.That(Mathf.Abs(crow.Velocity.x), Is.LessThanOrEqualTo(1.5f));
            Assert.That(Mathf.Abs(crow.Velocity.z), Is.LessThanOrEqualTo(1.5f));
        }

        [Test]
        public void FoldWings_SetsTheFoldedPose()
        {
            Crow crow = MakeCrow(Vector3.zero);
            CrowFlightUseCase.FoldWings(crow);
            Assert.That(Quaternion.Angle(crow.WingL.localRotation, Quaternion.Euler(0f, 30f, -70f)), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(crow.WingR.localRotation, Quaternion.Euler(0f, -30f, 70f)), Is.LessThan(0.01f));
        }

        [Test]
        public void LookAround_TurnsTheHeadInSteps_OfTwentyFiveDegrees()
        {
            Random.InitState(3);
            Crow crow = MakeCrow(Vector3.zero);
            for (int i = 0; i < 20; i++)
            {
                crow.Look = i * 2.3f;
                CrowFlightUseCase.LookAround(crow, i * 0.9f);
                float yaw = Mathf.DeltaAngle(0f, crow.Head.localEulerAngles.y);
                Assert.That(yaw, Is.InRange(-75.01f, 75.01f));
                Assert.That(Mathf.Abs(yaw / 25f - Mathf.Round(yaw / 25f)), Is.LessThan(1e-3f));
            }
        }

        [Test]
        public void StepLanding_Close_SitsOnThePerch()
        {
            Random.InitState(1);
            Crow crow = MakeCrow(new Vector3(100.1f, 0f, 0f));
            crow.Perch = new Vector3(100f, 0f, 0f);
            crow.State = CrowState.Landing;
            crow.Velocity = Vector3.one;
            Assert.That(CrowFlightUseCase.StepLanding(crow, 10f, 0.1f), Is.True);
            Assert.That(crow.Body.position, Is.EqualTo(crow.Perch));
            Assert.That(crow.Velocity, Is.EqualTo(Vector3.zero));
            Assert.That(crow.State, Is.EqualTo(CrowState.Perched));
            Assert.That(crow.NextAct, Is.InRange(14f, 25f));
        }

        [Test]
        public void StepLanding_Far_FliesTowardThePerch()
        {
            Crow crow = MakeCrow(Vector3.zero);
            crow.Perch = new Vector3(10f, 0f, 0f);
            crow.State = CrowState.Landing;
            Assert.That(CrowFlightUseCase.StepLanding(crow, 0f, 0.1f), Is.False);
            Assert.That(crow.Body.position.x, Is.GreaterThan(0f));
            Assert.That(crow.State, Is.EqualTo(CrowState.Landing));
        }

        [Test]
        public void Fly_FromRest_GainsSpeedTowardTheTarget_AndFlaps()
        {
            Crow crow = MakeCrow(Vector3.zero);
            CrowFlightUseCase.Fly(crow, new Vector3(100f, 0f, 0f), 7f, 0.1f, false);
            // 7 m/s * (1 - e^-0.3) = 1.8143 m/s after 0.1 s; moved 0.18143 m.
            Assert.That(crow.Velocity.x, Is.EqualTo(1.81427f).Within(1e-4f));
            Assert.That(crow.Body.position.x, Is.EqualTo(0.181427f).Within(1e-5f));
            // Level flight flaps: 14 rad/s.
            Assert.That(crow.Flap, Is.EqualTo(1.4f).Within(1e-5f));
        }
    }
}
