using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The band round a cockroach house (RoachHouseUseCase): where on it a point is, the walls' normals rounded over the
    /// corners, the way round it; the walls, roof and windows read off the house. The physics cases build a box house of
    /// colliders far from anything a scene open in the editor might hold; its body is a Rigidbody on its root (a bare
    /// VoxelBody has no grid to measure).
    /// </summary>
    public sealed class RoachHouseUseCaseTests
    {
        private const float EPS = 1e-4f;
        private const float FAR_EPS = 0.01f; // metres, 5 km out
        private static readonly Vector3 Pivot = new(-5200f, 400f, -5200f);

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _wallHits = new RaycastHit[128];
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // A 6 x 8 m band, its foot at 0: the south wall (z = 0) is u 0..6, the east (x = 6) 6..14, the north (z = 8)
        // 14..20, the west (x = 0) 20..28.
        private static RoachHouseSurface Band() => new() { XMin = 0f, XMax = 6f, ZMin = 0f, ZMax = 8f, Ground = 0f, Top = 3f };

        private static void AreNear(Vector3 expected, Vector3 actual, float eps = EPS, string message = null) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(eps), $"{message} expected {expected}, was {actual}");

        // ------------------------------------------------------------------ the band

        [Test]
        public void Point_LiesOnEachWall_JustOutFromItsFace()
        {
            RoachHouseSurface s = Band();
            float off = RoachHouseUseCase.OFF_WALL;

            AreNear(new Vector3(3f, 1.5f, -off), RoachHouseUseCase.Point(s, 3f, 1.5f), EPS, "south");
            AreNear(new Vector3(6f + off, 2f, 4f), RoachHouseUseCase.Point(s, 10f, 2f), EPS, "east");
            AreNear(new Vector3(3f, 1f, 8f + off), RoachHouseUseCase.Point(s, 17f, 1f), EPS, "north");
            AreNear(new Vector3(-off, 1f, 4f), RoachHouseUseCase.Point(s, 24f, 1f), EPS, "west");
        }

        [Test]
        public void Point_WrapsRoundTheBand_AndStandsOnItsGround()
        {
            RoachHouseSurface s = Band();
            s.Ground = 2f;

            AreNear(RoachHouseUseCase.Point(s, 3f, 1f), RoachHouseUseCase.Point(s, 3f + s.Length, 1f));
            AreNear(RoachHouseUseCase.Point(s, 3f, 1f), RoachHouseUseCase.Point(s, 3f - s.Length, 1f));
            Assert.AreEqual(3f, RoachHouseUseCase.Point(s, 3f, 1f).y, EPS, "v up from the ground");
        }

        [Test]
        public void Normal_AndAlong_AreEachWallsOwn()
        {
            RoachHouseSurface s = Band();

            Assert.AreEqual(Vector3.back, RoachHouseUseCase.Normal(s, 3f));
            Assert.AreEqual(Vector3.right, RoachHouseUseCase.Normal(s, 10f));
            Assert.AreEqual(Vector3.forward, RoachHouseUseCase.Normal(s, 17f));
            Assert.AreEqual(Vector3.left, RoachHouseUseCase.Normal(s, 24f));
            Assert.AreEqual(Vector3.right, RoachHouseUseCase.Along(s, 3f));
            Assert.AreEqual(Vector3.forward, RoachHouseUseCase.Along(s, 10f));
            Assert.AreEqual(Vector3.left, RoachHouseUseCase.Along(s, 17f));
            Assert.AreEqual(Vector3.back, RoachHouseUseCase.Along(s, 24f));
        }

        [Test]
        public void SmoothNormal_MidWall_IsTheWallsNormal()
        {
            Assert.AreEqual(Vector3.back, RoachHouseUseCase.SmoothNormal(Band(), 3f));
            Assert.AreEqual(Vector3.right, RoachHouseUseCase.SmoothNormal(Band(), 10f));
        }

        [Test]
        public void SmoothNormal_AtACorner_IsHalfWay_AndTurnsWithoutAJump()
        {
            RoachHouseSurface s = Band();

            AreNear(new Vector3(1f, 0f, -1f).normalized, RoachHouseUseCase.SmoothNormal(s, 6f), 1e-3f, "the corner itself");
            Vector3 before = RoachHouseUseCase.SmoothNormal(s, 6f - 1e-3f);
            Vector3 after = RoachHouseUseCase.SmoothNormal(s, 6f + 1e-3f);
            Assert.That(Vector3.Angle(before, after), Is.LessThan(1f), "no flip over the corner");
            // Half-way into the rounding (0.11 m of 0.22 before the corner): a quarter of the way to the next wall's.
            float into = RoachHouseUseCase.CORNER * 0.5f;
            Assert.AreEqual(22.5f, Vector3.Angle(Vector3.back, RoachHouseUseCase.SmoothNormal(s, 6f - into)), 0.1f);
        }

        [Test]
        public void Coords_OfABandPoint_GiveItsUV_Back()
        {
            RoachHouseSurface s = Band();
            foreach (float u in new[] { 3f, 10f, 17f, 24f })
            {
                Vector2 uv = RoachHouseUseCase.Coords(s, RoachHouseUseCase.Point(s, u, 1.25f), RoachHouseUseCase.Normal(s, u));
                Assert.AreEqual(u, uv.x, EPS, $"u {u}");
                Assert.AreEqual(1.25f, uv.y, EPS, $"v at u {u}");
            }
        }

        [Test]
        public void Coords_PastAWallsEnd_ClampToIt()
        {
            Vector2 uv = RoachHouseUseCase.Coords(Band(), new Vector3(9f, 0.5f, -0.1f), Vector3.back);

            Assert.AreEqual(6f, uv.x, EPS);
            Assert.AreEqual(0.5f, uv.y, EPS);
        }

        [Test]
        public void Delta_GoesTheShortWayRound()
        {
            RoachHouseSurface s = Band();

            Assert.AreEqual(2f, RoachHouseUseCase.Delta(s, 1f, 3f), EPS);
            Assert.AreEqual(-2f, RoachHouseUseCase.Delta(s, 3f, 1f), EPS);
            Assert.AreEqual(-2f, RoachHouseUseCase.Delta(s, 1f, 27f), EPS, "back over u = 0");
            Assert.AreEqual(2f, RoachHouseUseCase.Delta(s, 27f, 1f), EPS, "on over u = 0");
        }

        [Test]
        public void OnBand_TurnsTheUVWay_IntoTheWallsAlongAndUp()
        {
            RoachHouseSurface s = Band();

            AreNear(Vector3.right, RoachHouseUseCase.OnBand(s, 3f, new Vector2(1f, 0f)));
            AreNear(Vector3.up, RoachHouseUseCase.OnBand(s, 3f, new Vector2(0f, 1f)));
            AreNear(new Vector3(0f, 0.8f, 0.6f), RoachHouseUseCase.OnBand(s, 10f, new Vector2(0.6f, 0.8f)));
        }

        [Test]
        public void NearestFace_IsTheClosestWallsNormal()
        {
            RoachHouseSurface s = Band();

            Assert.AreEqual(Vector3.left, RoachHouseUseCase.NearestFace(s, new Vector3(0.2f, 1f, 4f)));
            Assert.AreEqual(Vector3.right, RoachHouseUseCase.NearestFace(s, new Vector3(5.9f, 1f, 4f)));
            Assert.AreEqual(Vector3.back, RoachHouseUseCase.NearestFace(s, new Vector3(3f, 1f, 0.1f)));
            Assert.AreEqual(Vector3.forward, RoachHouseUseCase.NearestFace(s, new Vector3(3f, 1f, 7.8f)));
        }

        [Test]
        public void FitTop_KeepsTheBandALittleOverTheHighestWindow_ButNotUnderOneAndAHalfMetres()
        {
            RoachHouseSurface s = Band();
            s.Top = 6f;
            RoachHouseUseCase.FitTop(s, new List<RoachHouseWindow>
            {
                new RoachHouseWindow { Spot = new Vector2(3f, 1f) },
                new RoachHouseWindow { Spot = new Vector2(10f, 2f) }
            });
            Assert.AreEqual(3.2f, s.Top, EPS, "the highest window and 1.2 m");

            s.Top = 2f;
            RoachHouseUseCase.FitTop(s, new List<RoachHouseWindow> { new RoachHouseWindow { Spot = new Vector2(3f, 2f) } });
            Assert.AreEqual(2f, s.Top, EPS, "never over the band it had");

            s.Top = 6f;
            RoachHouseUseCase.FitTop(s, new List<RoachHouseWindow>());
            Assert.AreEqual(1.5f, s.Top, EPS, "no windows: 1.5 m");
        }

        // ------------------------------------------------------------------ the house (physics)

        private GameObject Box(Transform parent, Vector3 localCentre, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (parent != null)
                box.transform.SetParent(parent, false);
            else
                _objects.Add(box);
            box.transform.localPosition = parent != null ? localCentre : Pivot + localCentre;
            box.transform.localScale = size;
            return box;
        }

        // A 6 x 8 m house, 4 m high, 0.3 m walls (their outer faces at x ±3, z ±4 from the pivot), its body a Rigidbody on
        // its root; with a roof, a 7 x 9 m slab on top (its top 4.2 m up).
        private Rigidbody House(bool roof = false)
        {
            var root = new GameObject("RoachHouseTest");
            _objects.Add(root);
            root.transform.position = Pivot;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Box(root.transform, new Vector3(2.85f, 2f, 0f), new Vector3(0.3f, 4f, 8f));
            Box(root.transform, new Vector3(-2.85f, 2f, 0f), new Vector3(0.3f, 4f, 8f));
            Box(root.transform, new Vector3(0f, 2f, 3.85f), new Vector3(6f, 4f, 0.3f));
            Box(root.transform, new Vector3(0f, 2f, -3.85f), new Vector3(6f, 4f, 0.3f));
            if (roof)
                Box(root.transform, new Vector3(0f, 4.1f, 0f), new Vector3(7f, 0.2f, 9f));
            Physics.SyncTransforms();
            return body;
        }

        // The house's bounds with the roof's overhang: 8 x 10 m.
        private static Bounds HouseBounds() => new(Pivot + new Vector3(0f, 2.1f, 0f), new Vector3(8f, 4.2f, 10f));

        [Test]
        public void Measure_FindsTheWallsFaces_NotTheBounds()
        {
            Rigidbody body = House();

            RoachHouseSurface s = RoachHouseUseCase.Measure(body, HouseBounds(), _wallHits);

            Assert.IsNotNull(s);
            Assert.AreEqual(Pivot.x - 3f, s.XMin, FAR_EPS);
            Assert.AreEqual(Pivot.x + 3f, s.XMax, FAR_EPS);
            Assert.AreEqual(Pivot.z - 4f, s.ZMin, FAR_EPS);
            Assert.AreEqual(Pivot.z + 4f, s.ZMax, FAR_EPS);
            Assert.AreEqual(Pivot.y, s.Ground, FAR_EPS, "its foot: the bounds' bottom");
            Assert.AreEqual(4.2f * 0.6f, s.Top, FAR_EPS, "the band up to 0.6 of its height");
        }

        [Test]
        public void Measure_IgnoresWhatIsNotTheHouses()
        {
            Rigidbody body = House();
            Box(null, new Vector3(4.5f, 1f, 0f), new Vector3(0.2f, 2f, 6f)); // a fence before the east wall
            Physics.SyncTransforms();

            RoachHouseSurface s = RoachHouseUseCase.Measure(body, HouseBounds(), _wallHits);

            Assert.AreEqual(Pivot.x + 3f, s.XMax, FAR_EPS);
        }

        [Test]
        public void Measure_NoWallsHit_TakesTheBoundsLessHalfAMetre()
        {
            Rigidbody body = House();
            Rigidbody other = new GameObject("NotTheHouse").AddComponent<Rigidbody>();
            _objects.Add(other.gameObject);

            RoachHouseSurface s = RoachHouseUseCase.Measure(other, HouseBounds(), _wallHits);

            Assert.IsNotNull(s);
            Assert.AreEqual(Pivot.x + 3.5f, s.XMax, FAR_EPS);
            Assert.AreEqual(Pivot.x - 3.5f, s.XMin, FAR_EPS);
            Assert.AreEqual(Pivot.z + 4.5f, s.ZMax, FAR_EPS);
            Assert.AreEqual(Pivot.z - 4.5f, s.ZMin, FAR_EPS);
            Assert.IsNotNull(body);
        }

        [Test]
        public void Measure_TooNarrowToCrawlAbout_IsNull()
        {
            Rigidbody shed = new GameObject("Shed").AddComponent<Rigidbody>();
            _objects.Add(shed.gameObject);

            Assert.IsNull(RoachHouseUseCase.Measure(shed, new Bounds(Pivot + new Vector3(30f, 1f, 30f), new Vector3(1.6f, 2f, 1.6f)), _wallHits));
        }

        [Test]
        public void RoofAt_IsTheHighestOfTheHousesOwnTops()
        {
            Rigidbody body = House(roof: true);
            Box(body.transform, new Vector3(1f, 4.7f, 1f), new Vector3(0.6f, 1f, 0.6f)); // a chimney, 5.2 m up
            Box(null, new Vector3(-2f, 5.5f, -2f), new Vector3(1f, 1f, 1f));            // something over the roof, not the house's
            Physics.SyncTransforms();

            Assert.IsTrue(RoachHouseUseCase.RoofAt(body, HouseBounds(), Pivot.x, Pivot.z, _wallHits, out float roof));
            Assert.AreEqual(Pivot.y + 4.2f, roof, FAR_EPS, "the roof");
            Assert.IsTrue(RoachHouseUseCase.RoofAt(body, HouseBounds(), Pivot.x + 1f, Pivot.z + 1f, _wallHits, out float chimney));
            Assert.AreEqual(Pivot.y + 5.2f, chimney, FAR_EPS, "the chimney over the roof");
            Assert.IsTrue(RoachHouseUseCase.RoofAt(body, HouseBounds(), Pivot.x - 2f, Pivot.z - 2f, _wallHits, out float under));
            Assert.AreEqual(Pivot.y + 4.2f, under, FAR_EPS, "not what is over it");
        }

        [Test]
        public void RoofAt_NothingOfTheHouseUnder_IsFalse()
        {
            Rigidbody body = House(roof: true);

            Assert.IsFalse(RoachHouseUseCase.RoofAt(body, HouseBounds(), Pivot.x + 20f, Pivot.z, _wallHits, out float y));
            Assert.AreEqual(0f, y);
        }

        [Test]
        public void WallDepth_IsHowFarInTheHousesFaceIs()
        {
            Rigidbody body = House();
            Box(null, new Vector3(4f, 1f, 0f), new Vector3(0.2f, 2f, 2f)); // not the house's: skipped
            Physics.SyncTransforms();

            float depth = RoachHouseUseCase.WallDepth(body.transform, Pivot + new Vector3(3.2f, 1f, 0f), Vector3.right, -9f, _hits);

            Assert.AreEqual(0.2f, depth, FAR_EPS);
        }

        [Test]
        public void WallDepth_NothingThere_OrNoBody_IsTheFallback()
        {
            Rigidbody body = House();

            Assert.AreEqual(-9f, RoachHouseUseCase.WallDepth(body.transform, Pivot + new Vector3(40f, 1f, 0f), Vector3.right, -9f, _hits));
            Assert.AreEqual(-9f, RoachHouseUseCase.WallDepth(null, Pivot + new Vector3(3.2f, 1f, 0f), Vector3.right, -9f, _hits));
            Assert.IsNaN(RoachHouseUseCase.WallDepth(null, Vector3.zero, Vector3.right, float.NaN, _hits));
        }

        [Test]
        public void MeasureHouse_NoStructure_OrNoBodyInIt_IsNull()
        {
            var go = new GameObject("RoachHouseNoBody");
            _objects.Add(go);
            VoxelStructure structure = go.AddComponent<VoxelStructure>();

            Assert.IsNull(RoachHouseUseCase.MeasureHouse(null, _wallHits));
            Assert.IsNull(RoachHouseUseCase.MeasureHouse(structure, _wallHits));
        }

        // ------------------------------------------------------------------ the windows

        [Test]
        public void FindWindows_ABodyWithNoGlass_HasNone()
        {
            var go = new GameObject("RoachHouseNoGlass");
            _objects.Add(go);
            VoxelBody body = go.AddComponent<VoxelBody>(); // not built: no glass listed

            List<RoachHouseWindow> windows = RoachHouseUseCase.FindWindows(body, Band());

            Assert.IsNotNull(windows);
            Assert.AreEqual(0, windows.Count);
        }

        [Test]
        public void JoinGlass_CloseVoxelsMakeOneWindow_FarOnesAnother()
        {
            var clusters = new List<(Vector3 sum, int n)>();

            RoachHouseUseCase.JoinGlass(clusters, new Vector3(6f, 1.5f, 4f));
            RoachHouseUseCase.JoinGlass(clusters, new Vector3(6f, 1.9f, 4.5f));  // the same pane
            RoachHouseUseCase.JoinGlass(clusters, new Vector3(6f, 1.5f, 6f));    // 2 m along: another

            Assert.AreEqual(2, clusters.Count);
            Assert.AreEqual(2, clusters[0].n);
            AreNear(new Vector3(12f, 3.4f, 8.5f), clusters[0].sum);
            Assert.AreEqual(1, clusters[1].n);
        }

        [Test]
        public void JoinGlass_JoinsTheFirstWindowItIsCloseTo()
        {
            var clusters = new List<(Vector3 sum, int n)> { (new Vector3(0f, 1f, 0f), 1), (new Vector3(0.5f, 1f, 0f), 1) };

            RoachHouseUseCase.JoinGlass(clusters, new Vector3(0.3f, 1f, 0f));

            Assert.AreEqual(2, clusters[0].n);
            Assert.AreEqual(1, clusters[1].n);
        }

        [Test]
        public void PlaceWindows_FacesEachOutOfTheHouse_AndPutsItOnTheBand()
        {
            RoachHouseSurface s = Band();
            var clusters = new List<(Vector3 sum, int n)> { (new Vector3(6f, 1.5f, 4f), 1), (new Vector3(6.4f, 3.2f, 16f), 2) };
            var windows = new List<RoachHouseWindow>();

            RoachHouseUseCase.PlaceWindows(clusters, new Vector3(3f, 2f, 4f), s, windows);

            Assert.AreEqual(2, windows.Count);
            AreNear(new Vector3(6f, 1.5f, 4f), windows[0].Glass);
            Assert.AreEqual(Vector3.right, windows[0].Out, "the east side");
            Assert.AreEqual(new Vector2(10f, 1.5f), windows[0].Spot);
            AreNear(new Vector3(3.2f, 1.6f, 8f), windows[1].Glass, EPS, "the middle of its glass");
            Assert.AreEqual(Vector3.forward, windows[1].Out, "the north side");
            Assert.AreEqual(16.8f, windows[1].Spot.x, EPS);
            Assert.AreEqual(1.6f, windows[1].Spot.y, EPS);
        }
    }
}
