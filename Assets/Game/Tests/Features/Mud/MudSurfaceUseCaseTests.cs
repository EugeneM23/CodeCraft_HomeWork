using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The mud's stamp geometry, clumps and relief as pure functions: a 10 x 10 m map from the origin.</summary>
    public sealed class MudSurfaceUseCaseTests
    {
        private const float EPSILON = 1e-5f;
        private static readonly Vector2 Min = Vector2.zero;
        private static readonly Vector2 Size = new(10f, 10f);

        private static MudStampBuffers NewBuffers() =>
            new(new List<Vector3>(), new List<Vector2>(), new List<Vector4>(), new List<Vector4>(), new List<int>());

        private static void AssertVector(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).sqrMagnitude, Is.LessThan(1e-8f), $"{actual} vs {expected}");

        [Test]
        public void ComputeSink_OnFirmGround_IsZero()
        {
            Assert.That(MudSurfaceUseCase.ComputeSink(Vector3.zero, new MudRelief()), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeSink_OnFlatRelief_GoesFromNoneToTheWholeThicknessByPuddleLevel()
        {
            // No relief: the sink is (puddle level / 6 mm) of the thickness, clamped to 0..1.
            var relief = new MudRelief { Thickness = 0.1f, PuddleLevel = 0.003f };
            Assert.That(MudSurfaceUseCase.ComputeSink(new Vector3(3f, 0f, 4f), relief), Is.EqualTo(0.05f).Within(EPSILON));

            relief.PuddleLevel = 0.01f;
            Assert.That(MudSurfaceUseCase.ComputeSink(new Vector3(3f, 0f, 4f), relief), Is.EqualTo(0.1f).Within(EPSILON));

            relief.PuddleLevel = -0.01f;
            Assert.That(MudSurfaceUseCase.ComputeSink(new Vector3(3f, 0f, 4f), relief), Is.EqualTo(0f));
        }

        [Test]
        public void ComputeRelief_IsClampedToTheReliefDepth()
        {
            var flat = new MudRelief { Depth = 0.2f, Scale = 1f, Contrast = 0f };
            Assert.That(MudSurfaceUseCase.ComputeRelief(new Vector2(1.3f, 2.7f), flat), Is.EqualTo(0f));

            // A huge contrast saturates the noise to ±1 of the depth.
            var sharp = new MudRelief { Depth = 0.2f, Scale = 1f, Contrast = 100000f };
            Assert.That(Mathf.Abs(MudSurfaceUseCase.ComputeRelief(new Vector2(1.3f, 2.7f), sharp)),
                Is.EqualTo(0.2f).Within(EPSILON));
        }

        [Test]
        public void PickClumpColours_LieEitherSideOfTheGround()
        {
            MudSurfaceUseCase.PickClumpColours(Color.white, Color.black, 0.5f, out Color dark, out Color light);

            // The ground is mid grey (0.5); dark is 35 % of the way to wet, light 35 % to dry.
            Assert.That(dark.r, Is.EqualTo(0.325f).Within(EPSILON));
            Assert.That(light.r, Is.EqualTo(0.675f).Within(EPSILON));
            Assert.That(dark.a, Is.EqualTo(1f).Within(EPSILON));
        }

        [Test]
        public void ComputeClumpFloor_IsSunkIntoTheMud()
        {
            Assert.That(MudSurfaceUseCase.ComputeClumpFloor(1f, 0.2f, 0.25f), Is.EqualTo(1.15f).Within(EPSILON));
        }

        [Test]
        public void ComputeMapSize_RoundsTexelsUp()
        {
            Assert.That(MudSurfaceUseCase.ComputeMapSize(new Vector2(10f, 5.1f), 0.5f), Is.EqualTo(new Vector2Int(20, 11)));
        }

        [Test]
        public void ToMap_CoversTheRectFromItsCorner()
        {
            AssertVector(MudSurfaceUseCase.ToMap(new Vector2(5f, 7.5f), new Vector2(0f, 5f), new Vector2(10f, 10f)),
                new Vector3(0.5f, 0.25f, 0f));
        }

        [Test]
        public void AddStrip_WithBerms_ReachesPastTheStripAndCarriesItsPlaceAlongTheRut()
        {
            MudStampBuffers buffers = NewBuffers();

            // A metre-wide rut 6 m long: the berms take it out to 0.8 m either side of its middle.
            MudSurfaceUseCase.AddStrip(buffers, Min, Size, new Vector3(2f, 0f, 5f), new Vector3(8f, 0f, 5f), 1f, 0.2f,
                MudSurfaceUseCase.BERM_SHARE);

            Assert.That(buffers.Vertices.Count, Is.EqualTo(4));
            AssertVector(buffers.Vertices[2], new Vector3(0.8f, 0.58f, 0f));
            Assert.That(buffers.Indices, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3 }));
            Assert.That(buffers.Params[0].x, Is.EqualTo(0.5f).Within(EPSILON));
            Assert.That(buffers.Params[0].y, Is.EqualTo(0.8f).Within(EPSILON));
            Assert.That(buffers.Params[0].z, Is.EqualTo(0.2f).Within(EPSILON));
            Assert.That(buffers.Params[0].w, Is.EqualTo(2f).Within(EPSILON));
            Assert.That(buffers.Params[1].w, Is.EqualTo(8f).Within(EPSILON));
            Assert.That(buffers.Shape, Is.Empty);
        }

        [Test]
        public void AddStrip_WithoutBerms_IsJustTheStrip()
        {
            MudStampBuffers buffers = NewBuffers();

            MudSurfaceUseCase.AddStrip(buffers, Min, Size, new Vector3(2f, 0f, 5f), new Vector3(8f, 0f, 5f), 1f, 0.2f, 0f);

            AssertVector(buffers.Vertices[2], new Vector3(0.8f, 0.55f, 0f));
        }

        [Test]
        public void AddStrip_OnTheSpotOrOfNoDepth_LeavesNoMark()
        {
            MudStampBuffers buffers = NewBuffers();

            MudSurfaceUseCase.AddStrip(buffers, Min, Size, new Vector3(5f, 0f, 5f), new Vector3(5f, 1f, 5f), 1f, 0.2f, 0.3f);
            MudSurfaceUseCase.AddStrip(buffers, Min, Size, new Vector3(2f, 0f, 5f), new Vector3(8f, 0f, 5f), 1f, 0f, 0.3f);

            Assert.That(buffers.Vertices, Is.Empty);
            Assert.That(buffers.Indices, Is.Empty);
        }

        [Test]
        public void AddDent_IsAQuadOverTheOvalWithItsShape()
        {
            MudStampBuffers buffers = NewBuffers();
            Random.InitState(7);

            MudSurfaceUseCase.AddDent(buffers, Min, Size, new Vector3(5f, 2f, 5f), Vector3.right, 1f, 0.5f, 0.3f, 2f, 0f, 0f);

            AssertVector(buffers.Vertices[0], new Vector3(0.4f, 0.45f, 0f));
            AssertVector(buffers.Vertices[2], new Vector3(0.6f, 0.55f, 0f));
            Assert.That(buffers.Local[2], Is.EqualTo(new Vector2(1f, 0.5f)));
            Assert.That(buffers.Params[0], Is.EqualTo(new Vector4(1f, 0.5f, 0.3f, 0f)));
            Assert.That(buffers.Shape[0].x, Is.EqualTo(2f));
            Assert.That(buffers.Shape[0].w, Is.InRange(0f, 100f));
            Assert.That(buffers.Shape[3].w, Is.EqualTo(buffers.Shape[0].w), "one seed for the whole dent");
            Assert.That(buffers.Indices, Is.EqualTo(new[] { 0, 1, 2, 0, 2, 3 }));
        }

        [Test]
        public void AddDent_WithARimAndARoughEdge_CoversMoreGround()
        {
            MudStampBuffers buffers = NewBuffers();

            // Reach (1 + 2 * 0.5) * (1 + 0.35) = 2.7: 2.7 m along X, 1.35 m along Z from the centre.
            MudSurfaceUseCase.AddDent(buffers, Min, Size, new Vector3(5f, 0f, 5f), Vector3.right, 1f, 0.5f, 0.3f, 2f, 0.5f, 1f);

            AssertVector(buffers.Vertices[2], new Vector3(0.77f, 0.635f, 0f));
        }

        [Test]
        public void AddDent_OfNoDepthOrSize_LeavesNoMark()
        {
            MudStampBuffers buffers = NewBuffers();

            MudSurfaceUseCase.AddDent(buffers, Min, Size, new Vector3(5f, 0f, 5f), Vector3.right, 1f, 0.5f, 0f, 2f, 0f, 0f);
            MudSurfaceUseCase.AddDent(buffers, Min, Size, new Vector3(5f, 0f, 5f), Vector3.right, 0f, 0.5f, 0.3f, 2f, 0f, 0f);

            Assert.That(buffers.Vertices, Is.Empty);
        }

        [Test]
        public void LiftAboveSurface_RaisesOnlyWhatIsBelowIt()
        {
            AssertVector(MudSurfaceUseCase.LiftAboveSurface(new Vector3(1f, 0f, 2f), 0.5f), new Vector3(1f, 0.58f, 2f));
            AssertVector(MudSurfaceUseCase.LiftAboveSurface(new Vector3(1f, 1f, 2f), 0.5f), new Vector3(1f, 1f, 2f));
        }

        [Test]
        public void RollClump_IsAFlattenedLumpFlyingAtTheVelocity()
        {
            Random.InitState(11);
            ParticleSystem.EmitParams emit = new();

            float s = MudSurfaceUseCase.RollClump(new Vector3(1f, 2f, 3f), new Vector3(0f, 3f, 0f), 0f, 1f, Color.black,
                Color.white, ref emit);

            Assert.That(s, Is.InRange(0.18f, 0.48f));
            AssertVector(emit.position, new Vector3(1f, 2f, 3f));
            AssertVector(emit.velocity, new Vector3(0f, 3f, 0f));
            Assert.That(emit.startSize3D.x, Is.InRange(s * 0.85f - EPSILON, s * 1.25f + EPSILON));
            Assert.That(emit.startSize3D.y, Is.InRange(s * 0.5f - EPSILON, s * 0.8f + EPSILON));
            Assert.That(emit.startLifetime, Is.InRange(7f, 11f));
        }

        [Test]
        public void TryPredictLanding_FindsWhereAndWhenTheArcComesDown()
        {
            // Up at 5 m/s under 10 m/s²: back on the floor after 1 s, 2 m along X; stamped 0.08 s later.
            bool landed = MudSurfaceUseCase.TryPredictLanding(new Vector3(5f, 0f, 5f), new Vector3(2f, 5f, 0f), 10f, 0f,
                Min, Size, 3f, out float stampTime, out Vector3 point);

            Assert.That(landed, Is.True);
            Assert.That(stampTime, Is.EqualTo(4.08f).Within(EPSILON));
            AssertVector(point, new Vector3(7f, 0f, 5f));
        }

        [Test]
        public void TryPredictLanding_OffTheMapOrNeverDown_IsNothing()
        {
            Assert.That(MudSurfaceUseCase.TryPredictLanding(new Vector3(5f, 0f, 5f), new Vector3(20f, 5f, 0f), 10f, 0f,
                Min, Size, 0f, out _, out _), Is.False, "lands 20 m away, off the map");
            Assert.That(MudSurfaceUseCase.TryPredictLanding(new Vector3(5f, 0f, 5f), new Vector3(0f, 5f, 0f), 0f, 0f,
                Min, Size, 0f, out _, out _), Is.False, "no gravity");
            Assert.That(MudSurfaceUseCase.TryPredictLanding(new Vector3(5f, 0f, 5f), Vector3.zero, 10f, 10f,
                Min, Size, 0f, out _, out _), Is.False, "the floor is above it");
        }

        [Test]
        public void TryComputeFallTime_SolvesTheArc()
        {
            // Up at 5 m/s under 10 m/s², back to the start height after 1 s; 10 m below it after 2 s.
            Assert.That(MudSurfaceUseCase.TryComputeFallTime(5f, 0f, 10f, out float time), Is.True);
            Assert.That(time, Is.EqualTo(1f).Within(EPSILON));
            Assert.That(MudSurfaceUseCase.TryComputeFallTime(5f, 10f, 10f, out time), Is.True);
            Assert.That(time, Is.EqualTo(2f).Within(EPSILON));
            Assert.That(MudSurfaceUseCase.TryComputeFallTime(0f, -1f, 10f, out _), Is.False, "never that high");
            Assert.That(MudSurfaceUseCase.TryComputeFallTime(5f, 1f, 0f, out _), Is.False, "no gravity");
        }

        [Test]
        public void ComputeFbm_IsInZeroToOneAndRepeatable()
        {
            for (int i = 0; i < 50; i++)
            {
                var p = new Vector2(i * 0.37f - 5f, i * 1.13f + 2f);
                float n = MudSurfaceUseCase.ComputeFbm(p);
                Assert.That(n, Is.InRange(0f, 1f));
                Assert.That(MudSurfaceUseCase.ComputeFbm(p), Is.EqualTo(n));
            }
        }

        [Test]
        public void RollSplat_IsLongerAlongAFastFlight()
        {
            Random.InitState(3);

            MudSurfaceUseCase.RollSplat(0.2f, new Vector3(4f, 0f, 0f), out float halfLength, out float halfWidth,
                out float amount, out float rim);

            Assert.That(halfLength, Is.EqualTo(0.0832f).Within(EPSILON));
            Assert.That(halfWidth, Is.EqualTo(0.056f).Within(EPSILON));
            Assert.That(amount, Is.EqualTo(0.07f).Within(EPSILON));
            Assert.That(rim, Is.InRange(0.25f, 0.45f));

            MudSurfaceUseCase.RollSplat(1f, Vector3.zero, out halfLength, out _, out amount, out _);
            Assert.That(halfLength, Is.EqualTo(0.32f).Within(EPSILON));
            Assert.That(amount, Is.EqualTo(0.12f).Within(EPSILON), "clamped");
        }
    }
}
