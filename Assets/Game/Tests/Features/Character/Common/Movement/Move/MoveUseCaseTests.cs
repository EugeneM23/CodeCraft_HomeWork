using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class MoveUseCaseTests
    {
        private const float TOLERANCE = 1e-4f;

        private readonly List<GameObject> _created = new();
        private bool _canMove;

        [SetUp]
        public void SetUp() => _canMove = true;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _created)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _created.Clear();
        }

        private GameObject Track(GameObject gameObject)
        {
            _created.Add(gameObject);
            return gameObject;
        }

        private IEntity Mover(GameObject body, float speed, Vector3 direction, bool withCondition = true)
        {
            IEntity entity = new Entity();
            entity.AddTransform(body.transform);
            entity.AddMoveSpeed(new ReactiveFloat(speed));
            entity.AddMoveDirection(new ReactiveVariable<Vector3>(direction));
            if (withCondition)
                entity.AddMoveCondition(new AndExpression(new ExpressionMember<bool>(() => _canMove)));
            return entity;
        }

        [Test]
        public void Move_GoesSpeedTimesDeltaTimeAlongTheDirection()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 4f, Vector3.zero);

            entity.Move(Vector3.forward, 0.5f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(0f, 0f, 2f)), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void Move_NotAllowed_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 4f, Vector3.zero);
            _canMove = false;

            entity.Move(Vector3.forward, 0.5f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Move_WithNoConditionInstalled_Moves()
        {
            GameObject body = Track(new GameObject("Bullet"));
            IEntity entity = Mover(body, 10f, Vector3.zero, withCondition: false);

            entity.Move(Vector3.right, 0.1f);

            Assert.That(Vector3.Distance(body.transform.position, Vector3.right), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void MoveSelf_UsesTheEntitysOwnDirection()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 2f, Vector3.left);

            entity.MoveSelf(1f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(-2f, 0f, 0f)), Is.LessThan(TOLERANCE));
        }

        private Rigidbody SweptBody(out GameObject body)
        {
            body = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            var rigidbody = body.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            return rigidbody;
        }

        [Test]
        public void MoveSelfSwept_OpenPath_GoesTheFullStep()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            IEntity entity = Mover(body, 10f, Vector3.forward);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(rigidbody, 1f);

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(TOLERANCE));
        }

        [Test]
        public void MoveSelfSwept_StepLongerThanTheGap_StopsAtTheWall_InsteadOfJumpingIt()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 0f, 3f);
            wall.transform.localScale = new Vector3(4f, 4f, 0.1f);
            IEntity entity = Mover(body, 10f, Vector3.forward);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(rigidbody, 1f);

            // Body's front face starts at 0.5 and the wall's face is at 2.95: a 2.45 gap, plus the skin.
            Assert.That(body.transform.position.z, Is.EqualTo(2.46f).Within(0.03f));
        }

        [Test]
        public void MoveSelfSwept_NotAllowed_StaysPut()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            IEntity entity = Mover(body, 10f, Vector3.forward);
            _canMove = false;

            entity.MoveSelfSwept(rigidbody, 1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        // ---- Move / MoveSelf edges ----

        [Test]
        public void Move_ZeroDeltaTime_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 4f, Vector3.zero);

            entity.Move(Vector3.forward, 0f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Move_ZeroDirection_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 4f, Vector3.zero);

            entity.Move(Vector3.zero, 1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Move_ZeroSpeed_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 0f, Vector3.zero);

            entity.Move(Vector3.forward, 1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Move_NegativeDeltaTime_IsNotClamped_GoesBack()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 4f, Vector3.zero);

            entity.Move(Vector3.forward, -0.5f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(0f, 0f, -2f)), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void Move_AddsToWhereTheBodyAlreadyIs()
        {
            GameObject body = Track(new GameObject("Body"));
            body.transform.position = new Vector3(1f, 2f, 3f);
            IEntity entity = Mover(body, 2f, Vector3.zero);

            entity.Move(new Vector3(0f, 1f, 0f), 0.5f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(1f, 3f, 3f)), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void Move_DirectionIsNotNormalised_LongerDirectionGoesFurther()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 1f, Vector3.zero);

            entity.Move(new Vector3(3f, 0f, 4f), 1f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(3f, 0f, 4f)), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void MoveSelf_NotAllowed_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 2f, Vector3.left);
            _canMove = false;

            entity.MoveSelf(1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSelf_ZeroDirection_StaysPut()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 2f, Vector3.zero);

            entity.MoveSelf(1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSelf_ReadsTheDirectionAtTheCall()
        {
            GameObject body = Track(new GameObject("Body"));
            IEntity entity = Mover(body, 1f, Vector3.left);
            entity.GetMoveDirection().Value = Vector3.up;

            entity.MoveSelf(2f);

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(0f, 2f, 0f)), Is.LessThan(TOLERANCE));
        }

        // ---- MoveSelfSwept edges ----

        [Test]
        public void MoveSelfSwept_NoBody_MovesTheWholeStepThroughAnything()
        {
            GameObject body = Track(new GameObject("Body"));
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 0f, 3f);
            wall.transform.localScale = new Vector3(4f, 4f, 0.1f);
            IEntity entity = Mover(body, 10f, Vector3.forward);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(null, 1f);

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(TOLERANCE));
        }

        [Test]
        public void MoveSelfSwept_ZeroDeltaTime_StaysPut()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            IEntity entity = Mover(body, 10f, Vector3.forward);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(rigidbody, 0f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSelfSwept_ZeroSpeed_StaysPut()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            IEntity entity = Mover(body, 0f, Vector3.forward);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(rigidbody, 1f);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSelfSwept_WithNoConditionInstalled_Moves()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            IEntity entity = Mover(body, 5f, Vector3.right, withCondition: false);
            Physics.SyncTransforms();

            entity.MoveSelfSwept(rigidbody, 1f);

            Assert.That(body.transform.position.x, Is.EqualTo(5f).Within(TOLERANCE));
        }

        // ---- MoveSwept ----

        private GameObject Wall(float z)
        {
            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.transform.position = new Vector3(0f, 0f, z);
            wall.transform.localScale = new Vector3(4f, 4f, 0.1f);
            return wall;
        }

        private Rigidbody SphereBullet(out GameObject body)
        {
            body = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            var rigidbody = body.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            return rigidbody;
        }

        [Test]
        public void MoveSwept_StepUnderTheThreshold_StaysPut()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, body.GetComponent<Collider>(), new Vector3(0f, 0f, 0.00005f));

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSwept_ZeroStep_StaysPut()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, body.GetComponent<Collider>(), Vector3.zero);

            Assert.That(body.transform.position, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void MoveSwept_NoBody_GoesTheWholeStep()
        {
            GameObject body = Track(new GameObject("Body"));
            Wall(3f);
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, null, null, new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(TOLERANCE));
        }

        [Test]
        public void MoveSwept_OpenPath_GoesTheWholeStepInAnyDirection()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, body.GetComponent<Collider>(), new Vector3(-3f, 0f, 4f));

            Assert.That(Vector3.Distance(body.transform.position, new Vector3(-3f, 0f, 4f)), Is.LessThan(TOLERANCE));
        }

        [Test]
        public void MoveSwept_WallInTheWay_StopsAtItWithTheSkin()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Wall(3f);
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, body.GetComponent<Collider>(), new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(2.46f).Within(0.03f));
        }

        [Test]
        public void MoveSwept_IgnoredWall_NoOtherInTheWay_GoesTheWholeStep()
        {
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Collider own = body.GetComponent<Collider>();
            GameObject wall = Wall(3f);
            Physics.IgnoreCollision(own, wall.GetComponent<Collider>());
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, own, new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(TOLERANCE));
        }

        [Test]
        public void MoveSwept_IgnoredWall_NullOwnCollider_PassesItAnyway()
        {
            // The doc says null treats every hit as a real obstacle, but in Unity 6.3 Rigidbody.SweepTest itself
            // already leaves out a pair ignored with Physics.IgnoreCollision, so the ignored wall is never hit.
            Rigidbody rigidbody = SweptBody(out GameObject body);
            GameObject wall = Wall(3f);
            Physics.IgnoreCollision(body.GetComponent<Collider>(), wall.GetComponent<Collider>());
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, null, new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(0.03f));
        }

        [Test]
        public void MoveSwept_BoxBody_IgnoredWallThenARealOne_StopsAtTheRealOne()
        {
            // A box collider is not swept as a sphere: the SweepTestAll path.
            Rigidbody rigidbody = SweptBody(out GameObject body);
            Collider own = body.GetComponent<Collider>();
            GameObject near = Wall(3f);
            Wall(6f);
            Physics.IgnoreCollision(own, near.GetComponent<Collider>());
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, own, new Vector3(0f, 0f, 10f));

            // Front face at 0.5, the far wall's face at 5.95: 5.45 plus the skin.
            Assert.That(body.transform.position.z, Is.EqualTo(5.46f).Within(0.03f));
        }

        [Test]
        public void MoveSwept_SphereBody_IgnoredWallThenARealOne_StopsAtTheRealOne()
        {
            // A sphere on the body's own transform (every bullet): the buffered sphere-cast path.
            Rigidbody rigidbody = SphereBullet(out GameObject body);
            Collider own = body.GetComponent<Collider>();
            GameObject near = Wall(3f);
            Wall(6f);
            Physics.IgnoreCollision(own, near.GetComponent<Collider>());
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, own, new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(5.46f).Within(0.03f));
        }

        [Test]
        public void MoveSwept_SphereBody_OnlyIgnoredWalls_GoesTheWholeStep()
        {
            Rigidbody rigidbody = SphereBullet(out GameObject body);
            Collider own = body.GetComponent<Collider>();
            Physics.IgnoreCollision(own, Wall(3f).GetComponent<Collider>());
            Physics.IgnoreCollision(own, Wall(6f).GetComponent<Collider>());
            Physics.SyncTransforms();

            MoveUseCase.MoveSwept(body.transform, rigidbody, own, new Vector3(0f, 0f, 10f));

            Assert.That(body.transform.position.z, Is.EqualTo(10f).Within(TOLERANCE));
        }
    }
}
