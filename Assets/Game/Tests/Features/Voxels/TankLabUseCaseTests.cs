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
        public void ReadConst_FindsAPrivateConstOrFallsBack()
        {
            Assert.That(TankLabUseCase.ReadConst(typeof(TankLabUseCase), "AIM_REACH", 0f), Is.EqualTo(200f));
            Assert.That(TankLabUseCase.ReadConst(typeof(TankLabUseCase), "NO_SUCH_CONST", 7), Is.EqualTo(7));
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

            Assert.That(TankLabUseCase.FlyBullet(ref b, 10f, 0.5f, hits, n), Is.True);
            AssertVector(b.Position, Far + new Vector3(0f, 0f, 5f));
            Assert.That(b.Life, Is.EqualTo(1.5f).Within(EPSILON));
            AssertVector(tracer.position, b.Position);

            b.Life = 0.3f;
            Assert.That(TankLabUseCase.FlyBullet(ref b, 10f, 0.5f, hits, n), Is.False);
            AssertVector(b.Position, Far + new Vector3(0f, 0f, 5f));
        }

        [Test]
        public void ComputeMuzzle_IsRightAndDownOfTheCamera()
        {
            Transform camera = Create("Camera").transform;
            camera.position = new Vector3(1f, 2f, 3f);

            AssertVector(TankLabUseCase.ComputeMuzzle(camera, 0.3f), new Vector3(1.3f, 1.7f, 3f));
        }

        [Test]
        public void PickAimPoint_IsWhatTheRayHitsElseSixtyMetresOn()
        {
            var ray = new Ray(Far, Vector3.forward);
            AssertVector(TankLabUseCase.PickAimPoint(ray), Far + new Vector3(0f, 0f, 60f));

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(wall);
            wall.transform.position = Far + new Vector3(0f, 0f, 10f);
            Physics.SyncTransforms();
            AssertVector(TankLabUseCase.PickAimPoint(ray), Far + new Vector3(0f, 0f, 9.5f));
        }

        [Test]
        public void Blast_WithNoVoxelsAbout_DoesNothing()
        {
            Assert.DoesNotThrow(() => TankLabUseCase.Blast(Far, 5f, 0.32f, 9f, 0.7f));
        }

        [Test]
        public void CreateUnlitMaterial_HasTheColour()
        {
            Material material = TankLabUseCase.CreateUnlitMaterial(new Color(1f, 0.8f, 0.3f));
            _created.Add(material);

            Color c = material.color;
            Assert.AreEqual(1f, c.r, 1e-3f);
            Assert.AreEqual(0.8f, c.g, 1e-3f);
            Assert.AreEqual(0.3f, c.b, 1e-3f);
        }

        [Test]
        public void CreateTracer_IsAColliderlessCubeOfTheScale()
        {
            Material material = TankLabUseCase.CreateUnlitMaterial(Color.white);
            _created.Add(material);

            Transform tracer = TankLabUseCase.CreateTracer(material, new Vector3(0.06f, 0.06f, 0.7f), "ArmourShell");
            _created.Add(tracer.gameObject);

            Assert.That(tracer.name, Is.EqualTo("ArmourShell"));
            Assert.That(tracer.GetComponent<Collider>() == null, Is.True);
            AssertVector(tracer.localScale, new Vector3(0.06f, 0.06f, 0.7f));
            Assert.That(tracer.GetComponent<Renderer>().sharedMaterial, Is.SameAs(material));
        }

        [Test]
        public void PlaceTracer_PointsItAlongTheFlight()
        {
            Transform tracer = Create("Tracer").transform;

            TankLabUseCase.PlaceTracer(tracer, new Vector3(1f, 2f, 3f), Vector3.right);

            AssertVector(tracer.position, new Vector3(1f, 2f, 3f));
            AssertVector(tracer.forward, Vector3.right);
        }

        [Test]
        public void Discard_InTheEditor_DestroysAtOnce()
        {
            var gameObject = new GameObject("Discarded");

            TankLabUseCase.Discard(gameObject);

            Assert.That(gameObject == null, Is.True);
        }
    }
}
