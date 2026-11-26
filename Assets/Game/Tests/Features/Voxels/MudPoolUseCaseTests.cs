using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The mud pool's rules as pure functions: a 48 x 48 grid of 0.16 m cells, radius 3.68 m.</summary>
    public sealed class MudPoolUseCaseTests
    {
        private const float EPSILON = 1e-5f;
        private const int N = MudPoolUseCase.N;
        private static readonly Vector3 Far = new(7000f, 7000f, 7000f);

        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _created)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _created.Clear();
        }

        private GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _created.Add(gameObject);
            return gameObject;
        }

        private static void AssertVector(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).sqrMagnitude, Is.LessThan(1e-8f), $"{actual} vs {expected}");

        private static int Cell(int x, int z) => x + N * z;

        [Test]
        public void PickSpot_IsAheadAndToTheLeftOfThePlayer()
        {
            AssertVector(MudPoolUseCase.PickSpot(Vector3.zero, Vector3.forward), new Vector3(-9f, 0f, 12f));
            // A tilted forward is flattened first.
            AssertVector(MudPoolUseCase.PickSpot(new Vector3(1f, 2f, 3f), new Vector3(0f, 1f, 1f)), new Vector3(-8f, 2f, 15f));
        }

        [Test]
        public void ComputeCandidate_StartsOnTheSpotAndSpiralsOut()
        {
            Vector3 asked = new(1f, 2f, 3f);
            AssertVector(MudPoolUseCase.ComputeCandidate(asked, 0), asked);
            // The first step out: 5.5 m at 0.9 rad.
            AssertVector(MudPoolUseCase.ComputeCandidate(asked, 1),
                asked + new Vector3(Mathf.Cos(0.9f) * 5.5f, 0f, Mathf.Sin(0.9f) * 5.5f));
        }

        [Test]
        public void IsUnderTank_WithinTheRadiusAndSixMetres()
        {
            // 3.68 + 6 = 9.68 m, measured flat.
            Assert.That(MudPoolUseCase.IsUnderTank(new Vector3(9f, 50f, 0f), Vector3.zero), Is.True);
            Assert.That(MudPoolUseCase.IsUnderTank(new Vector3(10f, 0f, 0f), Vector3.zero), Is.False);
        }

        [Test]
        public void TryFindOpenGround_OnAPlainFloor_IsNothing()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(floor);
            floor.transform.position = Far;
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            Physics.SyncTransforms();

            Assert.That(MudPoolUseCase.TryFindOpenGround(Far, new RaycastHit[16], new Collider[32], out _), Is.False,
                "not voxel terrain");
        }

        [Test]
        public void ComputeLevel_IsAlittleUnderTheGround()
        {
            Assert.That(MudPoolUseCase.ComputeLevel(2f), Is.EqualTo(1.88f).Within(EPSILON));
        }

        [Test]
        public void MarkMudCells_WithoutVoxelTerrain_MarksNone()
        {
            var inside = new bool[N * N];
            for (int i = 0; i < inside.Length; i++)
                inside[i] = true;

            MudPoolUseCase.MarkMudCells(inside, Far, Far.y, new RaycastHit[16]);

            Assert.That(System.Array.IndexOf(inside, true), Is.EqualTo(-1));
        }

        [Test]
        public void TryFindTerrainBelow_OverAPlainFloor_IsNothing()
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(floor);
            floor.transform.position = Far;
            Physics.SyncTransforms();

            Assert.That(MudPoolUseCase.TryFindTerrainBelow(Far + Vector3.up * 3f, new RaycastHit[16], out float y), Is.False);
            Assert.That(y, Is.EqualTo(float.MinValue));
        }

        [Test]
        public void ComputeCellOffset_IsCentredOnThePool()
        {
            Assert.That(MudPoolUseCase.ComputeCellOffset(0, 0), Is.EqualTo(new Vector2(-3.76f, -3.76f)).Using(Vector2EqualityComparer));
            Assert.That(MudPoolUseCase.ComputeCellOffset(47, 47), Is.EqualTo(new Vector2(3.76f, 3.76f)).Using(Vector2EqualityComparer));
            Assert.That(MudPoolUseCase.ComputeCellOffset(24, 23), Is.EqualTo(new Vector2(0.08f, -0.08f)).Using(Vector2EqualityComparer));
        }

        private static readonly IEqualityComparer<Vector2> Vector2EqualityComparer = new Vector2Comparer();

        private sealed class Vector2Comparer : IEqualityComparer<Vector2>
        {
            public bool Equals(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-8f;
            public int GetHashCode(Vector2 v) => 0;
        }

        [Test]
        public void MeasureHull_IsTheBoxCollidersOrADefaultTank()
        {
            GameObject tank = Create("Tank");
            Rigidbody body = tank.AddComponent<Rigidbody>();

            Bounds fallback = MudPoolUseCase.MeasureHull(body);
            AssertVector(fallback.center, Vector3.up);
            AssertVector(fallback.size, new Vector3(2.2f, 1.6f, 3.6f));

            BoxCollider box = tank.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.5f, 0f);
            box.size = new Vector3(2f, 1f, 4f);
            Bounds hull = MudPoolUseCase.MeasureHull(body);
            AssertVector(hull.center, new Vector3(0f, 0.5f, 0f));
            AssertVector(hull.size, new Vector3(2f, 1f, 4f));
        }

        [Test]
        public void MeasureBoxColliders_TakesSolidBoxesInTheRootsSpace()
        {
            GameObject root = Create("Root");
            root.transform.position = new Vector3(10f, 0f, 0f);
            var child = new GameObject("Child");
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = new Vector3(1f, 0f, 0f);
            child.AddComponent<BoxCollider>();
            var trigger = new GameObject("Trigger");
            trigger.transform.SetParent(root.transform, false);
            trigger.transform.localPosition = new Vector3(-5f, 0f, 0f);
            trigger.AddComponent<BoxCollider>().isTrigger = true;

            Bounds bounds = MudPoolUseCase.MeasureBoxColliders(root.transform, new Bounds());

            AssertVector(bounds.center, new Vector3(1f, 0f, 0f));
            AssertVector(bounds.size, Vector3.one);
        }

        [Test]
        public void StepWaves_ABumpSpreadsToItsNeighbours()
        {
            var h = new float[N * N];
            var v = new float[N * N];
            var inside = new bool[N * N];
            for (int i = 0; i < inside.Length; i++)
                inside[i] = true;
            h[Cell(24, 24)] = 1f;

            MudPoolUseCase.StepWaves(h, v, inside);

            // Centre: (0 - 1) * 0.55 * 0.985; a neighbour: (0.25 - 0) * 0.55 * 0.985.
            Assert.That(v[Cell(24, 24)], Is.EqualTo(-0.54175f).Within(EPSILON));
            Assert.That(h[Cell(24, 24)], Is.EqualTo(0.45825f).Within(EPSILON));
            Assert.That(h[Cell(25, 24)], Is.EqualTo(0.1354375f).Within(EPSILON));
            Assert.That(h[Cell(26, 24)], Is.EqualTo(0f));
        }

        [Test]
        public void StepHeightField_MovesInnerLiveCellsAndClamps()
        {
            var h = new float[9];
            var v = new float[9];
            var live = new bool[9];
            for (int i = 1; i < 9; i++)
                live[i] = true;
            h[0] = 3f;
            v[0] = 1f;
            h[4] = 1f;

            MudPoolUseCase.StepHeightField(h, v, live, 3, 0.5f, 1f, -10f, 0.2f);

            // The only inner cell, 4: v = (0 - 1) * 0.5; h = 1 - 0.5, clamped to 0.2.
            Assert.That(v[4], Is.EqualTo(-0.5f).Within(EPSILON));
            Assert.That(h[4], Is.EqualTo(0.2f).Within(EPSILON));
            Assert.That(h[0], Is.EqualTo(3f), "a dead cell is left alone");
            Assert.That(h[1], Is.EqualTo(0f));
        }

        [Test]
        public void Displace_PushesTheMudOutFromUnderTheHull()
        {
            var h = new float[N * N];
            var v = new float[N * N];
            var inside = new bool[N * N];
            for (int i = 0; i < inside.Length; i++)
                inside[i] = true;
            Transform tank = Create("Tank").transform;
            var hull = new Bounds(Vector3.zero, Vector3.one);

            bool done = MudPoolUseCase.Displace(h, v, inside, tank, hull, Vector3.zero, 0f);

            Assert.That(done, Is.True);
            // Down to the hull's bottom under it; the cell just past its edge (x -0.56 m) gets a quarter of what one
            // neighbour (x -0.4 m) lost.
            Assert.That(h[Cell(24, 24)], Is.EqualTo(-0.5f).Within(EPSILON));
            Assert.That(v[Cell(20, 24)], Is.EqualTo(0.125f).Within(EPSILON));
            Assert.That(h[Cell(30, 24)], Is.EqualTo(0f));
        }

        [Test]
        public void Displace_WithTheTankFarOff_DoesNothing()
        {
            var h = new float[N * N];
            var v = new float[N * N];
            var inside = new bool[N * N];
            for (int i = 0; i < inside.Length; i++)
                inside[i] = true;
            Transform tank = Create("Tank").transform;
            tank.position = new Vector3(100f, 0f, 0f);

            Assert.That(MudPoolUseCase.Displace(h, v, inside, tank, new Bounds(Vector3.zero, Vector3.one), Vector3.zero, 0f),
                Is.False);
            Assert.That(h[Cell(24, 24)], Is.EqualTo(0f));
        }

        [Test]
        public void IsInMud_WithinTheRadiusAndNotFarAboveIt()
        {
            Assert.That(MudPoolUseCase.IsInMud(new Vector3(1f, 0.5f, 1f), Vector3.zero, 0f), Is.True);
            Assert.That(MudPoolUseCase.IsInMud(new Vector3(0f, 0.7f, 0f), Vector3.zero, 0f), Is.False, "over it");
            Assert.That(MudPoolUseCase.IsInMud(new Vector3(4f, 0f, 0f), Vector3.zero, 0f), Is.False, "past its rim");
        }

        [Test]
        public void ApplyDrag_SlowsTheGroundSpeedOnly()
        {
            float keep = Mathf.Exp(-1.6f * 0.5f);
            AssertVector(MudPoolUseCase.ApplyDrag(new Vector3(2f, 3f, -4f), 0.5f), new Vector3(2f * keep, 3f, -4f * keep));
        }

        [Test]
        public void Splash_BelowHalfAMetreASecond_ThrowsNothing()
        {
            Transform tank = Create("Tank").transform;
            float debt = 0.5f;

            MudPoolUseCase.Splash(null, tank, new Bounds(Vector3.zero, Vector3.one), new Vector3(0.3f, 0f, 0.3f), 0f, 0.1f,
                ref debt);

            Assert.That(debt, Is.EqualTo(0.5f));
        }

        [Test]
        public void BuildMatrices_SortsCellsIntoSwollenAndFlat()
        {
            var h = new float[N * N];
            var inside = new bool[N * N];
            inside[0] = true;
            inside[1] = true;
            h[1] = 0.08f;
            var dark = new Matrix4x4[N * N];
            var light = new Matrix4x4[N * N];

            MudPoolUseCase.BuildMatrices(h, inside, new Vector3(10f, 0f, 20f), 1f, dark, light, out int darkCount,
                out int lightCount);

            Assert.That(darkCount, Is.EqualTo(1));
            Assert.That(lightCount, Is.EqualTo(1));
            // Snapped to 4 cm, half a slab (0.15 m) down.
            AssertVector(dark[0].GetColumn(3), new Vector3(10f - 3.76f, 0.85f, 20f - 3.76f));
            AssertVector(light[0].GetColumn(3), new Vector3(10f - 3.6f, 0.93f, 20f - 3.76f));
            AssertVector(dark[0].lossyScale, new Vector3(0.16f, 0.3f, 0.16f));
        }

        [Test]
        public void JitterColour_ScalesAndClampsAtWhite()
        {
            Color32 colour = MudPoolUseCase.JitterColour(new Color32(100, 50, 200, 10), 1.5f);

            Assert.That(colour.r, Is.EqualTo(150));
            Assert.That(colour.g, Is.EqualTo(75));
            Assert.That(colour.b, Is.EqualTo(255));
            Assert.That(colour.a, Is.EqualTo(255));
        }
    }
}
