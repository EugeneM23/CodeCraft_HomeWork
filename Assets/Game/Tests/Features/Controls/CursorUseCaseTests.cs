using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class CursorUseCaseTests
    {
        private const float EPS = 1e-3f;
        private const int WIDTH = 200;
        private const int HEIGHT = 100;

        private GameObject _cameraObject;
        private Camera _camera;
        private RenderTexture _target;
        private CursorLockMode _lockBefore;

        private static readonly Vector2 Centre = new(WIDTH * 0.5f, HEIGHT * 0.5f);

        [SetUp]
        public void SetUp()
        {
            _lockBefore = Cursor.lockState;

            _cameraObject = new GameObject("CursorTestCamera");
            _camera = _cameraObject.AddComponent<Camera>();
            _camera.enabled = false;
            // A target of a known size: the screen size of the editor is whatever it is.
            _target = new RenderTexture(WIDTH, HEIGHT, 0);
            _camera.targetTexture = _target;
        }

        [TearDown]
        public void TearDown()
        {
            Cursor.lockState = _lockBefore;
            _camera.targetTexture = null;
            Object.DestroyImmediate(_cameraObject);
            Object.DestroyImmediate(_target);
        }

        private void Place(Vector3 position, Vector3 euler)
        {
            _cameraObject.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
        }

        // ---- ScreenPoint ----

        [Test]
        public void ScreenPoint_CursorNotLocked_IsThePointer()
        {
            Cursor.lockState = CursorLockMode.None;
            Assume.That(Cursor.lockState, Is.Not.EqualTo(CursorLockMode.Locked));

            Assert.That(CursorUseCase.ScreenPoint(new Vector2(12f, 34f)), Is.EqualTo(new Vector2(12f, 34f)));
        }

        [Test]
        public void ScreenPoint_CursorNotLocked_PointerOffScreenOrZero_PassesThrough()
        {
            Cursor.lockState = CursorLockMode.None;
            Assume.That(Cursor.lockState, Is.Not.EqualTo(CursorLockMode.Locked));

            Assert.That(CursorUseCase.ScreenPoint(Vector2.zero), Is.EqualTo(Vector2.zero));
            Assert.That(CursorUseCase.ScreenPoint(new Vector2(-50f, 99999f)), Is.EqualTo(new Vector2(-50f, 99999f)));
        }

        [Test]
        public void ScreenPoint_CursorConfined_IsStillThePointer()
        {
            Cursor.lockState = CursorLockMode.Confined;
            Assume.That(Cursor.lockState, Is.Not.EqualTo(CursorLockMode.Locked));

            Assert.That(CursorUseCase.ScreenPoint(new Vector2(12f, 34f)), Is.EqualTo(new Vector2(12f, 34f)));
        }

        [Test]
        public void ScreenPoint_CursorLocked_IsTheMiddleOfTheScreen()
        {
            Cursor.lockState = CursorLockMode.Locked;
            // The editor may refuse to lock the cursor outside Play mode: then this branch cannot be reached here.
            Assume.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked), "the editor did not lock the cursor");

            Vector2 point = CursorUseCase.ScreenPoint(new Vector2(12f, 34f));

            Assert.That(point, Is.EqualTo(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)));
        }

        // ---- TryProjectOnPlane ----

        [Test]
        public void Project_CameraLookingDown_CentreMeetsTheGroundUnderIt()
        {
            Place(new Vector3(3f, 10f, -2f), new Vector3(90f, 0f, 0f));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, 0f, out Vector3 point), Is.True);
            Assert.That(Vector3.Distance(point, new Vector3(3f, 0f, -2f)), Is.LessThan(EPS));
        }

        [TestCase(2f)]
        [TestCase(-4f)]
        public void Project_PointLiesOnThePlaneOfTheHeight(float height)
        {
            Place(new Vector3(0f, 10f, 0f), new Vector3(60f, 30f, 0f));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, height, out Vector3 point), Is.True);
            Assert.That(point.y, Is.EqualTo(height).Within(EPS));
            // And on the camera's line of sight.
            Vector3 toPoint = (point - _cameraObject.transform.position).normalized;
            Assert.That(Vector3.Dot(toPoint, _cameraObject.transform.forward), Is.GreaterThan(0.9999f));
        }

        [Test]
        public void Project_OffCentre_Orthographic_ShiftsByTheViewExtent()
        {
            _camera.orthographic = true;
            _camera.orthographicSize = 5f;
            Place(new Vector3(0f, 10f, 0f), new Vector3(90f, 0f, 0f));

            // The right edge of a 2:1 view of half-height 5 is 10 m to the side; the top edge 5 m ahead.
            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, new Vector2(WIDTH, HEIGHT * 0.5f), 0f,
                out Vector3 right), Is.True);
            Assert.That(Vector3.Distance(right, new Vector3(10f, 0f, 0f)), Is.LessThan(EPS));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, new Vector2(WIDTH * 0.5f, HEIGHT), 0f,
                out Vector3 top), Is.True);
            Assert.That(Vector3.Distance(top, new Vector3(0f, 0f, 5f)), Is.LessThan(EPS));
        }

        [Test]
        public void Project_CameraBelowThePlaneLookingUp_MeetsItAbove()
        {
            Place(new Vector3(1f, 0f, 1f), new Vector3(-90f, 0f, 0f));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, 5f, out Vector3 point), Is.True);
            Assert.That(Vector3.Distance(point, new Vector3(1f, 5f, 1f)), Is.LessThan(EPS));
        }

        [Test]
        public void Project_LookingAwayFromThePlane_False_PointDefault()
        {
            Place(new Vector3(0f, 10f, 0f), new Vector3(-90f, 0f, 0f));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, 0f, out Vector3 point), Is.False);
            Assert.That(point, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Project_PlaneAboveACameraLookingDown_False()
        {
            Place(new Vector3(0f, 10f, 0f), new Vector3(90f, 0f, 0f));

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, 20f, out Vector3 point), Is.False);
            Assert.That(point, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Project_RayParallelToThePlane_False()
        {
            // An orthographic camera looking level: every ray runs along the plane at the camera's height.
            _camera.orthographic = true;
            Place(new Vector3(0f, 0f, 0f), Vector3.zero);

            Assert.That(CursorUseCase.TryProjectOnPlane(_camera, Centre, 3f, out Vector3 point), Is.False);
            Assert.That(point, Is.EqualTo(Vector3.zero));
        }
    }
}
