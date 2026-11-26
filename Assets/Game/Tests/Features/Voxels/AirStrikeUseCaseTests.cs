using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class AirStrikeUseCaseTests
    {
        private const float EPS = 1e-4f;
        private GameObject _ground;

        [TearDown]
        public void TearDown()
        {
            if (_ground != null)
                Object.DestroyImmediate(_ground);
        }

        private void MakeGround(Vector3 at, float size)
        {
            _ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ground.transform.position = at;
            _ground.transform.localScale = new Vector3(size, 1f, size);
            Physics.SyncTransforms();
        }

        private static void AssertNear(Vector3 expected, Vector3 actual) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(EPS), $"expected {expected}, got {actual}");

        [Test]
        public void ToggleStrikes_BackOn_NextBombAfterTheResumeDelay()
        {
            bool on = false;
            float next = 0f;

            Assert.That(AirStrikeUseCase.ToggleStrikes(ref on, ref next, 10f, 1f), Is.True);
            Assert.That(on, Is.True);
            Assert.That(next, Is.EqualTo(11f));

            Assert.That(AirStrikeUseCase.ToggleStrikes(ref on, ref next, 12f, 1f), Is.False);
            Assert.That(on, Is.False);
            Assert.That(next, Is.EqualTo(11f));
        }

        [Test]
        public void TryFireTimer_OnlyWhenOnUnheldWithATarget_AndDue()
        {
            float next = 5f;
            Assert.That(AirStrikeUseCase.TryFireTimer(ref next, 5f, 3f, true, false, true), Is.True);
            Assert.That(next, Is.EqualTo(8f));
            Assert.That(AirStrikeUseCase.TryFireTimer(ref next, 6f, 3f, true, false, true), Is.False);
            Assert.That(AirStrikeUseCase.TryFireTimer(ref next, 10f, 3f, false, false, true), Is.False);
            Assert.That(AirStrikeUseCase.TryFireTimer(ref next, 10f, 3f, true, true, true), Is.False);
            Assert.That(AirStrikeUseCase.TryFireTimer(ref next, 10f, 3f, true, false, false), Is.False);
            Assert.That(next, Is.EqualTo(8f));
        }

        [Test]
        public void PickDropPoint_OnTheGroundRing_RoundTheTarget()
        {
            Random.InitState(7);
            var target = new Vector3(3f, 2f, -4f);
            for (int i = 0; i < 20; i++)
            {
                Vector3 point = AirStrikeUseCase.PickDropPoint(target, 10f, 24f);
                Assert.That(point.y, Is.EqualTo(2f));
                Assert.That(new Vector2(point.x - target.x, point.z - target.z).magnitude, Is.InRange(10f - EPS, 24f + EPS));
            }
        }

        [Test]
        public void AimBomb_HighUpToTheSide_FlyingAtTheAim()
        {
            Random.InitState(11);
            var aim = new Vector3(1f, 0f, 1f);

            AirStrikeUseCase.AimBomb(aim, 14f, 70f, 35f, out Vector3 start, out Vector3 velocity);

            Assert.That(start.y, Is.EqualTo(70f).Within(EPS));
            Assert.That(new Vector2(start.x - aim.x, start.z - aim.z).magnitude, Is.EqualTo(14f).Within(1e-3f));
            Assert.That(velocity.magnitude, Is.EqualTo(35f).Within(1e-3f));
            Assert.That(Vector3.Angle(velocity, aim - start), Is.LessThan(0.01f));
        }

        [Test]
        public void StepBomb_FallsInTheAir_AndLandsOnGroundOrBelowTheFloor()
        {
            var from = new Vector3(8000f, 100f, 8000f);
            var velocity = new Vector3(0f, -10f, 0f);
            Assert.That(AirStrikeUseCase.StepBomb(from, ref velocity, 0.1f, out Vector3 next, out _), Is.False);
            AssertNear(new Vector3(0f, -10f, 0f) + Physics.gravity * 0.1f, velocity);
            AssertNear(from + velocity * 0.1f, next);

            var low = new Vector3(8000f, -60f, 8000f);
            velocity = Vector3.zero;
            Assert.That(AirStrikeUseCase.StepBomb(low, ref velocity, 0.1f, out _, out Vector3 landing), Is.True);
            AssertNear(low, landing);

            MakeGround(new Vector3(8000f, 0f, 8000f), 10f);
            velocity = new Vector3(0f, -20f, 0f);
            Assert.That(AirStrikeUseCase.StepBomb(new Vector3(8000f, 1f, 8000f), ref velocity, 0.1f, out _, out landing), Is.True);
            Assert.That(landing.y, Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void OrientBomb_NoseAlongTheFlight()
        {
            var velocity = new Vector3(1f, -1f, 0f);
            AssertNear(velocity.normalized, AirStrikeUseCase.OrientBomb(velocity) * Vector3.down);
        }

        [Test]
        public void PickFireballOffset_FirstInTheMiddle_RestRoundAndUp()
        {
            Assert.That(AirStrikeUseCase.PickFireballOffset(0, 3.4f), Is.EqualTo(Vector3.zero));

            Random.InitState(3);
            for (int i = 1; i < 20; i++)
            {
                Vector3 offset = AirStrikeUseCase.PickFireballOffset(i, 3.4f);
                Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(3.4f * 0.6f + EPS));
                Assert.That(Mathf.Abs(offset.z), Is.LessThanOrEqualTo(3.4f * 0.6f + EPS));
                Assert.That(offset.y, Is.InRange(0.5f, 3.5f));
            }
        }

        [Test]
        public void FadeFlash_SquareOfTheLinearFade()
        {
            float time = 0f;
            // 0.035 s of 0.35: 0.1 gone, 9 × 0.9² = 7.29.
            Assert.That(AirStrikeUseCase.FadeFlash(ref time, 0.035f, 9f), Is.EqualTo(7.29f).Within(EPS));
            Assert.That(time, Is.EqualTo(0.1f).Within(EPS));
            Assert.That(AirStrikeUseCase.FadeFlash(ref time, 1f, 9f), Is.EqualTo(0f));
        }

        [Test]
        public void TryShakeShare_FadesWithDistance_TooWeakIsNone()
        {
            Assert.That(AirStrikeUseCase.TryShakeShare(30f, 60f, out float share), Is.True);
            Assert.That(share, Is.EqualTo(0.5f).Within(EPS));
            Assert.That(AirStrikeUseCase.TryShakeShare(0f, 60f, out share), Is.True);
            Assert.That(share, Is.EqualTo(1f));
            // 1 − 58/60 = 0.033: under 0.05.
            Assert.That(AirStrikeUseCase.TryShakeShare(58f, 60f, out _), Is.False);
        }

        [Test]
        public void TryComputeShove_AwayAndUp_FadingToTheReach()
        {
            // 10 m off: 1 − 6.6/16.6 = 0.60241 of 1.2 m/s, along (10, 5, 0).
            Assert.That(AirStrikeUseCase.TryComputeShove(new Vector3(10f, 0f, 0f), Vector3.zero, 3.4f, 20f, 1.2f,
                out Vector3 push), Is.True);
            AssertNear(new Vector3(0.64657f, 0.32329f, 0f), push);

            // In the crater: the full shove, along (2, 1, 0).
            Assert.That(AirStrikeUseCase.TryComputeShove(new Vector3(2f, 0f, 0f), Vector3.zero, 3.4f, 20f, 1.2f, out push), Is.True);
            AssertNear(new Vector3(1.07331f, 0.53666f, 0f), push);

            Assert.That(AirStrikeUseCase.TryComputeShove(new Vector3(25f, 0f, 0f), Vector3.zero, 3.4f, 20f, 1.2f, out push), Is.False);
            Assert.That(push, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void DamageTargets_WithoutAGame_DoesNothing()
        {
            Assert.DoesNotThrow(() => AirStrikeUseCase.DamageTargets(new Vector3(9000f, 0f, 9000f), 50f, 5f, 0.3f));
        }

        [Test]
        public void NeedsHudRefresh_NoLine_Switched_OrTimeUp()
        {
            Assert.That(AirStrikeUseCase.NeedsHudRefresh(null, true, true, 0f, 1f), Is.True);
            Assert.That(AirStrikeUseCase.NeedsHudRefresh("line", false, true, 0f, 1f), Is.True);
            Assert.That(AirStrikeUseCase.NeedsHudRefresh("line", true, true, 1f, 1f), Is.True);
            Assert.That(AirStrikeUseCase.NeedsHudRefresh("line", true, true, 0.5f, 1f), Is.False);
        }

        [Test]
        public void FormatHudLine_KeyAndState()
        {
            Assert.That(AirStrikeUseCase.FormatHudLine("X", true), Is.EqualTo("X — air strikes on / off (now on)"));
            Assert.That(AirStrikeUseCase.FormatHudLine("X", false), Is.EqualTo("X — air strikes on / off (now off)"));
        }

        [Test]
        public void ScatterOnRing_FlatBetweenTheDistances()
        {
            Random.InitState(5);
            for (int i = 0; i < 20; i++)
            {
                Vector3 point = AirStrikeUseCase.ScatterOnRing(Vector3.one, 2f, 3f);
                Assert.That(point.y, Is.EqualTo(1f));
                Assert.That(new Vector2(point.x - 1f, point.z - 1f).magnitude, Is.InRange(2f - EPS, 3f + EPS));
            }
        }

        [Test]
        public void PickRandomYaw_TurnsOnlyRoundTheVertical()
        {
            Random.InitState(9);
            AssertNear(Vector3.up, AirStrikeUseCase.PickRandomYaw() * Vector3.up);
        }

        [Test]
        public void TryStepFall_IgnoresGroundOffTheMask()
        {
            MakeGround(new Vector3(8000f, 0f, 8000f), 10f);
            var velocity = new Vector3(0f, -20f, 0f);

            bool landed = AirStrikeUseCase.TryStepFall(new Vector3(8000f, 1f, 8000f), ref velocity, 0.1f, 1 << 5, -50f,
                out Vector3 next, out _);

            Assert.That(landed, Is.False);
            Assert.That(next.y, Is.EqualTo(1f + velocity.y * 0.1f).Within(EPS));
        }

        [Test]
        public void StepFade_LinearOverTheDuration()
        {
            float time = 0f;
            Assert.That(AirStrikeUseCase.StepFade(ref time, 0.1f, 0.5f), Is.EqualTo(0.8f).Within(EPS));
            Assert.That(time, Is.EqualTo(0.2f).Within(EPS));
        }

        [Test]
        public void ComputeFalloff_OneToNearThenLinearToFar()
        {
            Assert.That(AirStrikeUseCase.ComputeFalloff(5f, 0f, 10f), Is.EqualTo(0.5f).Within(EPS));
            Assert.That(AirStrikeUseCase.ComputeFalloff(12f, 2f, 22f), Is.EqualTo(0.5f).Within(EPS));
            Assert.That(AirStrikeUseCase.ComputeFalloff(1f, 2f, 22f), Is.EqualTo(1f));
            Assert.That(AirStrikeUseCase.ComputeFalloff(30f, 2f, 22f), Is.EqualTo(0f));
        }
    }
}
