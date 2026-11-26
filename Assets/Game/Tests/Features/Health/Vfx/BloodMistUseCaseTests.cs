using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The blood mist cloud's cubes (BloodMistUseCase): puffed in, moved, aged out, and how they look.</summary>
    public sealed class BloodMistUseCaseTests
    {
        private DeathFxConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<DeathFxConfig>();
            _config.mistCubes = 10;
            _config.mistLife = 2f;
            _config.mistSize = 0.5f;
            _config.mistOpacity = 0.2f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [Test]
        public void Puff_PutsCubesTimesTheAmount_NearThePoint()
        {
            var cubes = new BloodMistCubes(64);

            int put = BloodMistUseCase.Puff(cubes, new Vector3(5f, 1f, 0f), Vector3.forward, 2f, _config);

            Assert.That(put, Is.EqualTo(20));
            Assert.That(cubes.Count, Is.EqualTo(20));
            for (int i = 0; i < cubes.Count; i++)
            {
                Assert.That(Vector3.Distance(cubes.Position[i], new Vector3(5f, 1f, 0f)), Is.LessThanOrEqualTo(_config.mistRadius + 1e-4f));
                Assert.That(cubes.Age[i], Is.EqualTo(0f));
                Assert.That(cubes.Life[i], Is.InRange(_config.mistLife * 0.6f, _config.mistLife * 1.15f));
            }
        }

        [Test]
        public void Puff_MistOff_PutsNothing()
        {
            _config.mistOn = false;
            var cubes = new BloodMistCubes(64);

            Assert.That(BloodMistUseCase.Puff(cubes, Vector3.zero, Vector3.up, 1f, _config), Is.EqualTo(0));
            Assert.That(cubes.Count, Is.EqualTo(0));
        }

        [Test]
        public void Puff_IntoAFullBuffer_KeepsItsCount()
        {
            var cubes = new BloodMistCubes(8);

            BloodMistUseCase.Puff(cubes, Vector3.zero, Vector3.up, 3f, _config);

            Assert.That(cubes.Count, Is.EqualTo(8));
        }

        [Test]
        public void Step_TakesOutCubesPastTheirLife_AndMovesTheRest()
        {
            var cubes = new BloodMistCubes(4) { Count = 2 };
            cubes.Life[0] = 0.05f;
            cubes.Life[1] = 5f;
            cubes.Velocity[1] = new Vector3(1f, 0f, 0f);
            cubes.Position[1] = Vector3.zero;

            BloodMistUseCase.Step(cubes, 0.1f, _config);

            Assert.That(cubes.Count, Is.EqualTo(1));
            Assert.That(cubes.Life[0], Is.EqualTo(5f));
            Assert.That(cubes.Position[0].x, Is.GreaterThan(0f));
            Assert.That(cubes.Velocity[0].x, Is.LessThan(1f), "the air brakes it");
        }

        [Test]
        public void Edge_SwellsFromFortyPercent_ThenShrinksByHalf()
        {
            Assert.That(BloodMistUseCase.Edge(0f, 1f), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(BloodMistUseCase.Edge(0.4f, 1f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(BloodMistUseCase.Edge(1f, 1f), Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void Alpha_FullAtFirst_NoneAtTheEnd()
        {
            Assert.That(BloodMistUseCase.Alpha(0f, 0.2f), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(BloodMistUseCase.Alpha(1f, 0.2f), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void Snap_ToTheGrid_OrAsItIsWithNone()
        {
            Assert.That(BloodMistUseCase.Snap(new Vector3(0.13f, 0.02f, -0.11f), 0.1f).x, Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(BloodMistUseCase.Snap(new Vector3(0.13f, 0f, 0f), 0f), Is.EqualTo(new Vector3(0.13f, 0f, 0f)));
        }

        [Test]
        public void Look_PlacesTheCubeAndGivesItsOpacity()
        {
            _config.mistGrid = 0f;
            var cubes = new BloodMistCubes(1) { Count = 1 };
            cubes.Position[0] = new Vector3(1f, 2f, 3f);
            cubes.Life[0] = 1f;
            cubes.Size[0] = 1f;

            BloodMistUseCase.Look(cubes, 0, _config, out Matrix4x4 matrix, out Vector4 colour);

            Assert.That((Vector3)matrix.GetColumn(3), Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(matrix.m00, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(colour.w, Is.EqualTo(0.2f).Within(1e-5f));
        }
    }
}
