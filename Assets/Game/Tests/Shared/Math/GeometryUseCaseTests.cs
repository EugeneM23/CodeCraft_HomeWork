using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>Plain geometry: circles, rings and footprints on the ground, ground axes, paths, a linear falloff.</summary>
    public sealed class GeometryUseCaseTests
    {
        private const float EPS = 1e-4f;
        private static readonly List<Vector3> Path = new() { Vector3.zero, new Vector3(3f, 4f, 0f), new Vector3(3f, 4f, 2f) };

        private static void AssertNear(Vector3 expected, Vector3 actual) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(EPS), $"expected {expected}, got {actual}");

        [Test]
        public void PointOnCircle_AQuarterRound()
        {
            AssertNear(new Vector3(1f, 0.5f, 3f), GeometryUseCase.PointOnCircle(new Vector3(1f, 0f, 1f), 2f, 0.5f, 16, 64));
            AssertNear(new Vector3(3f, 0f, 1f), GeometryUseCase.PointOnCircle(new Vector3(1f, 0f, 1f), 2f, 0f, 0, 64));
        }

        [Test]
        public void ScatterOnRing_FlatBetweenTheDistances()
        {
            Random.InitState(5);
            for (int i = 0; i < 20; i++)
            {
                Vector3 point = GeometryUseCase.ScatterOnRing(Vector3.one, 2f, 3f);
                Assert.That(point.y, Is.EqualTo(1f));
                Assert.That(new Vector2(point.x - 1f, point.z - 1f).magnitude, Is.InRange(2f - EPS, 3f + EPS));
            }
        }

        [Test]
        public void RandomPointInFootprint_IsInsideTheInsetFootprint_AtTheGivenHeight()
        {
            Random.InitState(16);
            var bounds = new Bounds(Vector3.zero, new Vector3(10f, 4f, 6f));
            for (int i = 0; i < 50; i++)
            {
                Vector3 p = GeometryUseCase.RandomPointInFootprint(bounds, 1f, 7f);
                Assert.That(p.x, Is.InRange(-4f, 4f));
                Assert.That(p.z, Is.InRange(-2f, 2f));
                Assert.That(p.y, Is.EqualTo(7f));
            }
        }

        [Test]
        public void FlatSqrMagnitude_IgnoresHeight()
        {
            Assert.That(GeometryUseCase.FlatSqrMagnitude(new Vector3(3f, 100f, 4f)), Is.EqualTo(25f));
        }

        [Test]
        public void Flat_TheWayOnTheGround()
        {
            Assert.That(GeometryUseCase.Flat(new Vector3(1f, 2f, 4f), new Vector3(4f, 7f, 0f)),
                Is.EqualTo(new Vector3(3f, 0f, -4f)));
        }

        [Test]
        public void FlattenAxes_DropsTheClimb_AndRightIsCrossUp()
        {
            GeometryUseCase.FlattenAxes(new Vector3(1f, 1f, 0f), out Vector3 forward, out Vector3 right);

            Assert.That(Vector3.Distance(forward, new Vector3(1f, 0f, 0f)), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(right, new Vector3(0f, 0f, -1f)), Is.LessThan(1e-5f));
        }

        [Test]
        public void LinearFalloff_OneToNearThenLinearToFar()
        {
            Assert.That(GeometryUseCase.LinearFalloff(5f, 0f, 10f), Is.EqualTo(0.5f).Within(EPS));
            Assert.That(GeometryUseCase.LinearFalloff(12f, 2f, 22f), Is.EqualTo(0.5f).Within(EPS));
            Assert.That(GeometryUseCase.LinearFalloff(1f, 2f, 22f), Is.EqualTo(1f));
            Assert.That(GeometryUseCase.LinearFalloff(30f, 2f, 22f), Is.EqualTo(0f));
        }

        [Test]
        public void PathLength_AddsItsLegs()
        {
            Assert.That(GeometryUseCase.PathLength(Path), Is.EqualTo(7f).Within(EPS));
            Assert.That(GeometryUseCase.PathLength(new List<Vector3>()), Is.EqualTo(0f));
        }

        [Test]
        public void SampleAlongPath_FindsThePointAndTheWayOn()
        {
            Assert.That(GeometryUseCase.SampleAlongPath(Path, 2f, out Vector3 position, out Vector3 direction), Is.True);
            AssertNear(new Vector3(1.2f, 1.6f, 0f), position);
            AssertNear(new Vector3(0.6f, 0.8f, 0f), direction);

            GeometryUseCase.SampleAlongPath(Path, 6f, out position, out direction);
            AssertNear(new Vector3(3f, 4f, 1f), position);
            AssertNear(Vector3.forward, direction);

            GeometryUseCase.SampleAlongPath(Path, 10f, out position, out _);
            AssertNear(new Vector3(3f, 4f, 2f), position);

            Assert.That(GeometryUseCase.SampleAlongPath(new List<Vector3> { Vector3.zero }, 1f, out _, out _), Is.False);
        }
    }
}
