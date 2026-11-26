using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Turning towards a facing with frame-rate independent smoothing: the share of the turn left
    /// after a step is exp(-speed * deltaTime), however that time is cut into frames.
    /// </summary>
    public sealed class RotateUseCaseTests
    {
        private const float ROTATION_SPEED = 5f;

        private GameObject _body;
        private IEntity _character;

        [SetUp]
        public void SetUp()
        {
            _body = new GameObject("Character");
            _character = new Entity();
            _character.AddTransform(_body.transform);
            _character.AddRotationSpeed(new Variable<float>(ROTATION_SPEED));
            _character.AddRotateDirection(new ReactiveVariable<Vector3>());
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_body);

        private float AngleLeftTo(Vector3 direction) =>
            Quaternion.Angle(_body.transform.rotation, Quaternion.LookRotation(direction));

        [Test]
        public void OneStep_LeavesExpOfMinusSpeedTimesDeltaTimeOfTheTurn()
        {
            _character.Rotate(Vector3.right, 0.1f);

            Assert.That(AngleLeftTo(Vector3.right), Is.EqualTo(90f * Mathf.Exp(-ROTATION_SPEED * 0.1f)).Within(0.05f));
        }

        [Test]
        public void TwoHalfSteps_TurnAsFarAsOneWholeStep()
        {
            _character.Rotate(Vector3.right, 0.05f);
            _character.Rotate(Vector3.right, 0.05f);
            float halves = AngleLeftTo(Vector3.right);

            _body.transform.rotation = Quaternion.identity;
            _character.Rotate(Vector3.right, 0.1f);
            float whole = AngleLeftTo(Vector3.right);

            Assert.That(halves, Is.EqualTo(whole).Within(0.05f));
        }

        [Test]
        public void LongFrame_NeverOvershootsTheFacing()
        {
            _character.Rotate(Vector3.right, 10f);

            Assert.That(AngleLeftTo(Vector3.right), Is.LessThan(0.05f));
            Assert.That(Vector3.Dot(_body.transform.forward, Vector3.right), Is.GreaterThan(0.999f));
        }

        [Test]
        public void NoDirection_KeepsTheCurrentFacing()
        {
            _body.transform.rotation = Quaternion.Euler(0f, 30f, 0f);

            _character.Rotate(Vector3.zero, 0.1f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, Quaternion.Euler(0f, 30f, 0f)), Is.LessThan(1e-3f));
        }

        [Test]
        public void ZeroDeltaTime_DoesNotTurn()
        {
            _character.Rotate(Vector3.right, 0f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, Quaternion.identity), Is.LessThan(1e-3f));
        }

        [Test]
        public void NegativeDeltaTime_DoesNotTurn_NorTurnAway()
        {
            // 1 - exp(+x) is negative; Slerp clamps it to 0.
            _character.Rotate(Vector3.right, -0.5f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, Quaternion.identity), Is.LessThan(1e-3f));
        }

        [Test]
        public void ZeroRotationSpeed_DoesNotTurn()
        {
            _character.SetRotationSpeed(new Variable<float>(0f));

            _character.Rotate(Vector3.right, 1f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, Quaternion.identity), Is.LessThan(1e-3f));
        }

        [Test]
        public void AlreadyFacing_StaysFacing()
        {
            _body.transform.rotation = Quaternion.LookRotation(Vector3.left);

            _character.Rotate(Vector3.left, 0.1f);

            Assert.That(AngleLeftTo(Vector3.left), Is.LessThan(1e-3f));
        }

        [Test]
        public void TiltedDirection_FacesItWithTheWorldUp()
        {
            Vector3 direction = new Vector3(1f, 1f, 0f).normalized;

            _character.Rotate(direction, 100f);

            Assert.That(Vector3.Dot(_body.transform.forward, direction), Is.GreaterThan(0.999f));
        }

        [Test]
        public void UnnormalisedDirection_TurnsAsTheNormalisedOne()
        {
            _character.Rotate(new Vector3(10f, 0f, 0f), 0.1f);

            Assert.That(AngleLeftTo(Vector3.right), Is.EqualTo(90f * Mathf.Exp(-ROTATION_SPEED * 0.1f)).Within(0.05f));
        }

        [Test]
        public void TransformRotate_WithSpeed_LeavesExpOfMinusSpeedTimesDeltaTime()
        {
            Quaternion target = Quaternion.Euler(0f, 90f, 0f);

            RotateUseCase.Rotate(_body.transform, target, 2f, 0.25f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, target),
                Is.EqualTo(90f * Mathf.Exp(-2f * 0.25f)).Within(0.05f));
        }

        [Test]
        public void TransformRotate_WithSpeed_ZeroOrNegative_DoesNotTurn()
        {
            Quaternion target = Quaternion.Euler(0f, 90f, 0f);

            RotateUseCase.Rotate(_body.transform, target, 0f, 1f);
            RotateUseCase.Rotate(_body.transform, target, 5f, 0f);
            RotateUseCase.Rotate(_body.transform, target, 5f, -1f);
            RotateUseCase.Rotate(_body.transform, target, -5f, 1f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, Quaternion.identity), Is.LessThan(1e-3f));
        }

        [Test]
        public void TransformRotate_WithInfiniteSpeed_Snaps()
        {
            Quaternion target = Quaternion.Euler(0f, 90f, 0f);

            RotateUseCase.Rotate(_body.transform, target, float.PositiveInfinity, 0.016f);

            Assert.That(Quaternion.Angle(_body.transform.rotation, target), Is.LessThan(1e-3f));
        }

        [Test]
        public void TransformRotate_WithoutSpeed_Snaps()
        {
            Quaternion target = Quaternion.Euler(10f, 200f, -30f);

            RotateUseCase.Rotate(_body.transform, target);

            Assert.That(Quaternion.Angle(_body.transform.rotation, target), Is.LessThan(1e-3f));
        }

        [Test]
        public void TransformRotateBehaviour_TurnsTowardsTheRotateDirection()
        {
            var behaviour = new TransformRotateBehaviour();
            behaviour.Init(_character);
            _character.GetRotateDirection().Value = Vector3.back;

            behaviour.Tick(_character, 0.1f);

            Assert.That(AngleLeftTo(Vector3.back), Is.EqualTo(180f * Mathf.Exp(-ROTATION_SPEED * 0.1f)).Within(0.05f));
        }
    }
}
