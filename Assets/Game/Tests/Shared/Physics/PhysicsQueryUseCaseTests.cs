using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The shared physics queries (PhysicsQueryUseCase).</summary>
    public sealed class PhysicsQueryUseCaseTests
    {
        // Far from anything a scene open in the editor might hold.
        private static readonly Vector3 Origin = new(-4900f, 300f, 4900f);

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _objects.Clear();
        }

        private GameObject Cube(Vector3 position, int layer = 0)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(cube);
            cube.layer = layer;
            cube.transform.position = position;
            return cube;
        }

        private int CastDown(Vector3 from) =>
            Physics.SphereCastNonAlloc(from, 0.2f, Vector3.down, _hits, 10f, ~0, QueryTriggerInteraction.Ignore);

        [Test]
        public void NearestHit_TheClosestOfTheCast()
        {
            GameObject near = Cube(Origin + Vector3.down * 2f);
            Cube(Origin + Vector3.down * 4f);
            Physics.SyncTransforms();

            Assert.IsTrue(PhysicsQueryUseCase.NearestHit(_hits, CastDown(Origin), false, out RaycastHit nearest));
            Assert.That(nearest.collider.gameObject, Is.SameAs(near));
        }

        [Test]
        public void NearestHit_NoneWithoutHits()
        {
            Assert.IsFalse(PhysicsQueryUseCase.NearestHit(_hits, 0, false, out RaycastHit nearest));
            Assert.That(nearest.collider, Is.Null);
        }

        [Test]
        public void NearestHit_LeavesOutWhatTheCastStartedIn()
        {
            Cube(Origin);
            GameObject floor = Cube(Origin + Vector3.down * 3f);
            Physics.SyncTransforms();

            Assert.IsTrue(PhysicsQueryUseCase.NearestHit(_hits, CastDown(Origin), false, out RaycastHit nearest));
            Assert.That(nearest.collider.gameObject, Is.SameAs(floor));
        }

        [Test]
        public void NearestHit_SkipLoose_LooksPastALooseBody()
        {
            GameObject brick = Cube(Origin + Vector3.down * 2f);
            brick.AddComponent<Rigidbody>().useGravity = false;
            GameObject floor = Cube(Origin + Vector3.down * 4f);
            Physics.SyncTransforms();
            int count = CastDown(Origin);

            Assert.IsTrue(PhysicsQueryUseCase.NearestHit(_hits, count, false, out RaycastHit any));
            Assert.That(any.collider.gameObject, Is.SameAs(brick));
            Assert.IsTrue(PhysicsQueryUseCase.NearestHit(_hits, count, true, out RaycastHit ground));
            Assert.That(ground.collider.gameObject, Is.SameAs(floor));
        }

        [Test]
        public void TryGetGroundBelow_OnTheMaskOnly_WithinReach()
        {
            Cube(Origin + Vector3.down * 2f, PhysicsLayers.Ground);
            Physics.SyncTransforms();
            const int GROUND = 1 << PhysicsLayers.Ground;

            Assert.IsTrue(PhysicsQueryUseCase.TryGetGroundBelow(Origin, 0.5f, 3f, GROUND, out RaycastHit hit));
            Assert.That(hit.point.y, Is.EqualTo(Origin.y - 1.5f).Within(1e-3f));
            Assert.IsFalse(PhysicsQueryUseCase.TryGetGroundBelow(Origin, 0.5f, 1f, GROUND, out _), "out of reach");
            Assert.IsFalse(PhysicsQueryUseCase.TryGetGroundBelow(Origin, 0.5f, 3f, 1 << PhysicsLayers.Enemy, out _),
                "another layer");
        }

        [Test]
        public void BiggestBox_TheLargestSolidBox_NotATrigger()
        {
            var tank = new GameObject("Tank");
            _objects.Add(tank);
            var body = tank.AddComponent<Rigidbody>();
            tank.AddComponent<BoxCollider>().size = Vector3.one;
            var big = tank.AddComponent<BoxCollider>();
            big.size = new Vector3(2f, 1f, 4f);
            var trigger = tank.AddComponent<BoxCollider>();
            trigger.size = Vector3.one * 10f;
            trigger.isTrigger = true;

            Assert.That(PhysicsQueryUseCase.BiggestBox(body), Is.SameAs(big));
            Assert.That(PhysicsQueryUseCase.BiggestBox(null), Is.Null);
        }
    }
}
