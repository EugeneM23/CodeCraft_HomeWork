using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The tank lab's steps, away from everything else in the scene (far from the origin).</summary>
    public sealed class TankLabUseCaseTests
    {
        private const float EPSILON = 1e-4f;
        private static readonly Vector3 Far = new(-8000f, 8000f, -8000f);

        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                if (created != null)
                    Object.DestroyImmediate(created);
            _created.Clear();
        }

        private GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            return gameObject;
        }

        private static void AssertVector(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).sqrMagnitude, Is.LessThan(EPSILON * EPSILON), $"{actual} vs {expected}");

        [Test]
        public void ReadGunNumbers_TakesTheGamesBulletAndBlastConsts()
        {
            LabGunNumbers fallback = LabGunNumbers.Default;
            fallback.HoleRadius = -1f;
            fallback.CraterShare = -1f;

            LabGunNumbers n = TankLabUseCase.ReadGunNumbers(fallback);

            // BulletCollisionBehaviour.WALL_HOLE_RADIUS and ExplosionUseCase.VOXEL_CRATER_SHARE, not the fallback.
            Assert.That(n.HoleRadius, Is.EqualTo(0.6f).Within(EPSILON));
            Assert.That(n.CraterShare, Is.EqualTo(0.32f).Within(EPSILON));
            Assert.That(n.Pierces, Is.EqualTo(3));
        }

        [Test]
        public void TurnOrbit_YawsAndPitchesWithinItsStops()
        {
            float yaw = 10f;
            float pitch = 20f;
            TankLabUseCase.TurnOrbit(new Vector2(10f, 20f), ref yaw, ref pitch);
            Assert.That(yaw, Is.EqualTo(13f).Within(EPSILON));
            Assert.That(pitch, Is.EqualTo(17f).Within(EPSILON));

            TankLabUseCase.TurnOrbit(new Vector2(0f, -1000f), ref yaw, ref pitch);
            Assert.That(pitch, Is.EqualTo(70f));
        }

        [Test]
        public void ZoomOrbit_StepsANotchAndStopsAt4And25()
        {
            Assert.That(TankLabUseCase.ZoomOrbit(8f, 1f), Is.EqualTo(7.2f).Within(EPSILON));
            Assert.That(TankLabUseCase.ZoomOrbit(8f, -120f), Is.EqualTo(8.8f).Within(EPSILON));
            Assert.That(TankLabUseCase.ZoomOrbit(8f, 0.005f), Is.EqualTo(8f));
            Assert.That(TankLabUseCase.ZoomOrbit(4.5f, 1f), Is.EqualTo(4f));
        }

        [Test]
        public void PlaceOrbit_PutsTheCameraBehindTheFocusLookingAtIt()
        {
            Transform camera = Create("Camera").transform;

            TankLabUseCase.PlaceOrbit(camera, new Vector3(0f, 1f, 0f), 0f, 0f, 5f);
            AssertVector(camera.position, new Vector3(0f, 1f, -5f));
            AssertVector(camera.forward, Vector3.forward);

            TankLabUseCase.PlaceOrbit(camera, new Vector3(0f, 1f, 0f), 0f, 90f, 5f);
            AssertVector(camera.position, new Vector3(-5f, 1f, 0f));
        }

        [Test]
        public void IsGunOnLeftButton_UnlessTheArmourStandHasItWithoutShift()
        {
            Assert.That(TankLabUseCase.IsGunOnLeftButton(false, false), Is.True);
            Assert.That(TankLabUseCase.IsGunOnLeftButton(true, false), Is.False);
            Assert.That(TankLabUseCase.IsGunOnLeftButton(true, true), Is.True);
        }

        [Test]
        public void PickHint_NamesTheLeftButtonOnlyWithoutTheStand()
        {
            Assert.That(TankLabUseCase.PickHint(true), Does.StartWith("Space"));
            Assert.That(TankLabUseCase.PickHint(false), Does.StartWith("ЛКМ — пулемёт"));
        }

        [Test]
        public void MakeBullet_FliesTowardTheAimForTwoSeconds()
        {
            LabBullet b = TankLabUseCase.MakeBullet(Vector3.zero, new Vector3(0f, 0f, 10f), null);

            AssertVector(b.Direction, Vector3.forward);
            Assert.That(b.Life, Is.EqualTo(2f));
            Assert.That(b.Pierced, Is.EqualTo(0));
        }

        [Test]
        public void FlyBullet_InTheOpen_FliesOnUntilItsLifeIsSpent()
        {
            Transform tracer = Create("Tracer").transform;
            var b = new LabBullet { Position = Far, Direction = Vector3.forward, Life = 2f, Tracer = tracer };
            var hits = new RaycastHit[8];
            LabGunNumbers n = LabGunNumbers.Default;

            Assert.That(TankLabUseCase.FlyBullet(ref b, 10f, 0.5f, hits, n, null), Is.True);
            AssertVector(b.Position, Far + new Vector3(0f, 0f, 5f));
            Assert.That(b.Life, Is.EqualTo(1.5f).Within(EPSILON));
            AssertVector(tracer.position, b.Position);

            b.Life = 0.3f;
            Assert.That(TankLabUseCase.FlyBullet(ref b, 10f, 0.5f, hits, n, null), Is.False);
            AssertVector(b.Position, Far + new Vector3(0f, 0f, 5f));
        }
    }
}
