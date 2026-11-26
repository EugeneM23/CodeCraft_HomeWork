using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The test stand rig (LabRigUseCase), away from everything else in the scene (far from the origin).</summary>
    public sealed class LabRigUseCaseTests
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
        public void ReadConst_FindsAPrivateConstOrFallsBack()
        {
            Assert.That(LabRigUseCase.ReadConst(typeof(LabRigUseCase), "AIM_REACH", 0f), Is.EqualTo(200f));
            Assert.That(LabRigUseCase.ReadConst(typeof(LabRigUseCase), "NO_SUCH_CONST", 7), Is.EqualTo(7));
        }

        [Test]
        public void ComputeMuzzle_IsRightAndDownOfTheCamera()
        {
            Transform camera = Create("Camera").transform;
            camera.position = new Vector3(1f, 2f, 3f);

            AssertVector(LabRigUseCase.ComputeMuzzle(camera, 0.3f), new Vector3(1.3f, 1.7f, 3f));
        }

        [Test]
        public void PickAimPoint_IsWhatTheRayHitsElseSixtyMetresOn()
        {
            var ray = new Ray(Far, Vector3.forward);
            AssertVector(LabRigUseCase.PickAimPoint(ray), Far + new Vector3(0f, 0f, 60f));

            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(wall);
            wall.transform.position = Far + new Vector3(0f, 0f, 10f);
            Physics.SyncTransforms();
            AssertVector(LabRigUseCase.PickAimPoint(ray), Far + new Vector3(0f, 0f, 9.5f));
        }

        [Test]
        public void Blast_WithNoVoxelsAbout_DoesNothing()
        {
            Assert.DoesNotThrow(() => LabRigUseCase.Blast(Far, 5f, 0.32f, 9f, 0.7f));
        }

        [Test]
        public void CreateUnlitMaterial_HasTheColour()
        {
            Material material = LabRigUseCase.CreateUnlitMaterial(new Color(1f, 0.8f, 0.3f));
            _created.Add(material);

            Color c = material.color;
            Assert.AreEqual(1f, c.r, 1e-3f);
            Assert.AreEqual(0.8f, c.g, 1e-3f);
            Assert.AreEqual(0.3f, c.b, 1e-3f);
        }

        [Test]
        public void CreateTracer_IsAColliderlessCubeOfTheScale()
        {
            Material material = LabRigUseCase.CreateUnlitMaterial(Color.white);
            _created.Add(material);

            Transform tracer = LabRigUseCase.CreateTracer(material, new Vector3(0.06f, 0.06f, 0.7f), "ArmourShell");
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

            LabRigUseCase.PlaceTracer(tracer, new Vector3(1f, 2f, 3f), Vector3.right);

            AssertVector(tracer.position, new Vector3(1f, 2f, 3f));
            AssertVector(tracer.forward, Vector3.right);
        }

        [Test]
        public void Discard_InTheEditor_DestroysAtOnce()
        {
            var gameObject = new GameObject("Discarded");

            LabRigUseCase.Discard(gameObject);

            Assert.That(gameObject == null, Is.True);
        }
    }
}
