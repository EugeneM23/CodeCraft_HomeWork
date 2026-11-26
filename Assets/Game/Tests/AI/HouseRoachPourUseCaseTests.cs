using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;
using Pour = Game.AIKit.Adapters.HouseRoachPourUseCase;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// A hit on a cockroach house (HouseRoachPourUseCase): who pours and when, where each comes out (a window, the roof,
    /// the shell's hole), the roof holes and their bites, the climb out and down the wall to the ground. The house is a
    /// band round the pivot, far from anything a scene open in the editor might hold; the roof cases build its box of
    /// colliders, its body a Rigidbody on its root. UnityEngine.Random is seeded per case.
    /// </summary>
    public sealed class HouseRoachPourUseCaseTests
    {
        private const float EPS = 1e-4f;
        private const float FAR_EPS = 0.01f; // metres, 5 km out
        private static readonly Vector3 Pivot = new(-5600f, 400f, -5600f);

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _wallHits = new RaycastHit[128];
        private Random.State _random;
        private bool _aiKit;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            _aiKit = HordeCrowdRules.Enabled;
            Random.InitState(1234);
        }

        [TearDown]
        public void TearDown()
        {
            Random.state = _random;
            HordeCrowdRules.Enabled = _aiKit;
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // The band of a 6 x 8 m house round the pivot (its walls' faces at x ±3, z ±4), its foot at the pivot.
        private static RoachHouseSurface Band() => new()
        {
            XMin = Pivot.x - 3f, XMax = Pivot.x + 3f, ZMin = Pivot.z - 4f, ZMax = Pivot.z + 4f, Ground = Pivot.y, Top = 2.5f
        };

        // With a window, one on its east wall, 1.5 m up.
        private static RoachHouse House(bool window)
        {
            var house = new RoachHouse { Surface = Band(), Windows = new List<RoachHouseWindow>(), Middle = Pivot + new Vector3(0f, 2f, 0f) };
            if (window)
            {
                Vector3 glass = Pivot + new Vector3(3f, 1.5f, 1f);
                house.Windows.Add(new RoachHouseWindow { Glass = glass, Out = Vector3.right, Spot = RoachHouseUseCase.Coords(house.Surface, glass, Vector3.right) });
            }
            return house;
        }

        // The house as colliders: 4 m walls 0.3 m thick under a 7 x 9 m roof slab (its top 4.2 m up), its body a Rigidbody.
        private Rigidbody PhysicsHouse()
        {
            var root = new GameObject("RoachPourHouse");
            _objects.Add(root);
            root.transform.position = Pivot;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            Box(root.transform, new Vector3(2.85f, 2f, 0f), new Vector3(0.3f, 4f, 8f));
            Box(root.transform, new Vector3(-2.85f, 2f, 0f), new Vector3(0.3f, 4f, 8f));
            Box(root.transform, new Vector3(0f, 2f, 3.85f), new Vector3(6f, 4f, 0.3f));
            Box(root.transform, new Vector3(0f, 2f, -3.85f), new Vector3(6f, 4f, 0.3f));
            Box(root.transform, new Vector3(0f, 4.1f, 0f), new Vector3(7f, 0.2f, 9f));
            Physics.SyncTransforms();
            return body;
        }

        private static void Box(Transform parent, Vector3 localCentre, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localCentre;
            box.transform.localScale = size;
        }

        private static Bounds HouseBounds() => new(Pivot + new Vector3(0f, 2.1f, 0f), new Vector3(8f, 4.2f, 10f));

        private Rigidbody NoBody()
        {
            var go = new GameObject("RoachPourNoBody");
            _objects.Add(go);
            return go.AddComponent<Rigidbody>();
        }

        // A house root with a bare voxel body (no grid: its bounds are a point at the root).
        private RoachHouse BodiedHouse(Vector3 at)
        {
            var go = new GameObject("RoachPourBodied");
            _objects.Add(go);
            go.transform.position = at;
            RoachHouse house = House(window: true);
            house.Root = go.transform;
            house.Body = go.AddComponent<VoxelBody>();
            return house;
        }

        // Out of an opening in the east wall at u 10 (the wall's middle), 1.5 m up.
        private static HouseRoachPourer Opening(RoachHouse house, float startAt = 0f) => new()
        {
            House = house, Inside = Pivot + new Vector3(2.2f, 1.5f, 0f), Normal = Vector3.right, U = 10f, V = 1.5f,
            StartAt = startAt, Size = 1f
        };

        private static void AreNear(Vector3 expected, Vector3 actual, float eps = FAR_EPS, string message = null) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(eps), $"{message} expected {expected}, was {actual}");

        // ------------------------------------------------------------------ StartPour

        [Test]
        public void StartPour_NoStocks_NothingPours()
        {
            var pouredAt = new Dictionary<RoachHouse, float>();
            var roofBreaks = new List<RoachHouseRoofBreak>();
            var broken = new List<RoachHouseWindow>();
            var pouring = new List<HouseRoachPourer>();

            Pour.StartPour(new List<RoachHouse> { BodiedHouse(Pivot) }, null, Pivot, 1f, 1f, pouredAt, roofBreaks, broken, pouring, _wallHits);

            Assert.AreEqual(0, pouring.Count);
            Assert.AreEqual(0, pouredAt.Count);
            Assert.AreEqual(0, roofBreaks.Count);
            Assert.AreEqual(0, broken.Count);
        }

        [Test]
        public void StartPour_AHouseGone_OutOfReach_OrWithNoneLeft_PoursNothing()
        {
            var pouredAt = new Dictionary<RoachHouse, float>();
            var roofBreaks = new List<RoachHouseRoofBreak>();
            var broken = new List<RoachHouseWindow>();
            var pouring = new List<HouseRoachPourer>();
            RoachHouse gone = House(window: true);                                // no root, no body
            RoachHouse far = BodiedHouse(Pivot + new Vector3(100f, 0f, 0f));      // the carve is nowhere near it
            RoachHouse empty = BodiedHouse(Pivot);                                // hit, but none in stock
            var stocks = new HouseZombies(null);                                  // no rooms: no stock anywhere
            try
            {
                Pour.StartPour(new List<RoachHouse> { gone, far, empty }, stocks, Pivot, 1f, 1f, pouredAt, roofBreaks, broken, pouring, _wallHits);
            }
            finally
            {
                stocks.Dispose();
            }

            Assert.AreEqual(0, pouring.Count);
            Assert.AreEqual(0, pouredAt.Count, "nothing poured: it may pour at the next hit");
            Assert.AreEqual(0, roofBreaks.Count);
            Assert.AreEqual(0, broken.Count);
        }

        // ------------------------------------------------------------------ PlanPourer

        [TestCase(true)]
        [TestCase(false)]
        public void PlanPourer_NoWindowsNorRoofHoles_OutOfTheShellsHole(bool aiKit)
        {
            HordeCrowdRules.Enabled = aiKit;
            RoachHouse house = House(window: false);
            Vector3 point = Pivot + new Vector3(0.5f, 1.2f, -4f); // on the south wall
            Vector2 uv = RoachHouseUseCase.Coords(house.Surface, point, Vector3.back);
            var roof = new List<RoachHouseRoofBreak>();
            var broken = new List<RoachHouseWindow>();
            Random.InitState(42);
            for (int i = 0; i < 20; i++)
            {
                HouseRoachPourer p = Pour.PlanPourer(house, i, 20, point, Vector3.back, roof, 10f, broken, _wallHits);

                Assert.AreSame(house, p.House);
                Assert.IsFalse(p.Roof);
                Assert.AreEqual(Vector3.back, p.Normal);
                AreNear(point - Vector3.back * 0.8f, p.Inside);
                Assert.That(p.U, Is.InRange(uv.x - 0.5f, uv.x + 0.5f));
                Assert.That(p.V, Is.InRange(0.3f, uv.y + 0.4f));
                Assert.That(p.StartAt, Is.InRange(10f, 10f + Pour.POUR_TIME * (i / (float)20 + 0.1f)), "the later ones later");
                Assert.That(p.Size, Is.InRange(1f - HouseRoachCrawlUseCase.SIZE_RANGE, 1f + HouseRoachCrawlUseCase.SIZE_RANGE));
            }

            Assert.AreEqual(0, broken.Count);
        }

        [Test]
        public void PlanPourer_RollsInItsOrder_StartSizeWayOutThenSpot()
        {
            HordeCrowdRules.Enabled = false;
            RoachHouse house = House(window: false);
            Vector3 point = Pivot + new Vector3(0.5f, 1.2f, -4f);
            Vector2 uv = RoachHouseUseCase.Coords(house.Surface, point, Vector3.back);
            int i = 3, n = 20;
            Random.InitState(8);
            float startAt = 10f + Random.Range(0f, Pour.POUR_TIME) * (i / (float)n + 0.1f);
            float size = Random.Range(1f - HouseRoachCrawlUseCase.SIZE_RANGE, 1f + HouseRoachCrawlUseCase.SIZE_RANGE);
            _ = Random.value; // the way out: no windows, no roof holes - the hole whatever it rolls
            float u = uv.x + Random.Range(-0.5f, 0.5f);
            float v = Mathf.Max(0.3f, uv.y + Random.Range(-0.4f, 0.4f));

            Random.InitState(8);
            HouseRoachPourer p = Pour.PlanPourer(house, i, n, point, Vector3.back, new List<RoachHouseRoofBreak>(), 10f,
                new List<RoachHouseWindow>(), _wallHits);

            Assert.AreEqual(startAt, p.StartAt);
            Assert.AreEqual(size, p.Size);
            Assert.AreEqual(u, p.U);
            Assert.AreEqual(v, p.V);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PlanPourer_WithAWindow_MostBurstOutOfIt_ItsPaneBurstingOnce(bool aiKit)
        {
            HordeCrowdRules.Enabled = aiKit;
            RoachHouse house = House(window: true);
            RoachHouseWindow w = house.Windows[0];
            Vector3 point = Pivot + new Vector3(0.5f, 1.2f, -4f);
            var roof = new List<RoachHouseRoofBreak>();
            var broken = new List<RoachHouseWindow>();
            int outOfWindow = 0;
            Random.InitState(42);
            for (int i = 0; i < 40; i++)
            {
                HouseRoachPourer p = Pour.PlanPourer(house, i, 40, point, Vector3.back, roof, 10f, broken, _wallHits);

                Assert.IsFalse(p.Roof, "no roof holes this hit");
                if (p.Normal == w.Out)
                {
                    outOfWindow++;
                    AreNear(w.Glass - w.Out * RoachHouseUseCase.INSIDE_DEPTH, p.Inside);
                    Assert.That(p.U, Is.InRange(w.Spot.x - 0.4f, w.Spot.x + 0.4f));
                    Assert.That(p.V, Is.InRange(w.Spot.y - 0.3f, w.Spot.y + 0.3f));
                }
                else
                    Assert.AreEqual(Vector3.back, p.Normal, "else out of the shell's hole");
            }

            Assert.That(outOfWindow, Is.GreaterThanOrEqualTo(30), "95 % of them");
            CollectionAssert.AreEqual(new[] { w }, broken, "the pane burst once");
        }

        // ------------------------------------------------------------------ RoofHoles, PlanRoof

        [Test]
        public void RoofHoles_OneToThree_OnTheRoof_InFromTheWalls_AMomentAfterTheHit()
        {
            Rigidbody body = PhysicsHouse();
            RoachHouseSurface s = Band();
            var counts = new HashSet<int>();
            Random.InitState(42);
            for (int round = 0; round < 30; round++)
            {
                var all = new List<RoachHouseRoofBreak>();

                List<RoachHouseRoofBreak> holes = Pour.RoofHoles(s, body, HouseBounds(), 5f, all, _wallHits);

                Assert.That(holes.Count, Is.InRange(Pour.ROOF_HOLES_MIN, Pour.ROOF_HOLES_MAX));
                counts.Add(holes.Count);
                CollectionAssert.AreEqual(holes, all, "each also listed to bite");
                foreach (RoachHouseRoofBreak hole in holes)
                {
                    Assert.AreEqual(Pivot.y + 4.2f, hole.At.y, FAR_EPS, "on the roof");
                    Assert.That(hole.At.x, Is.InRange(s.XMin + Pour.ROOF_INSET - FAR_EPS, s.XMax - Pour.ROOF_INSET + FAR_EPS));
                    Assert.That(hole.At.z, Is.InRange(s.ZMin + Pour.ROOF_INSET - FAR_EPS, s.ZMax - Pour.ROOF_INSET + FAR_EPS));
                    Assert.That(hole.When, Is.InRange(5f + Pour.ROOF_BREAK_MIN, 5f + Pour.ROOF_BREAK_MAX));
                    Assert.AreEqual(3, hole.Left);
                }
            }

            Assert.AreEqual(3, counts.Count, "1, 2 and 3 holes all come up");
        }

        [Test]
        public void RoofHoles_NoRoofFound_None()
        {
            var all = new List<RoachHouseRoofBreak>();

            List<RoachHouseRoofBreak> holes = Pour.RoofHoles(Band(), NoBody(), HouseBounds(), 5f, all, _wallHits);

            Assert.AreEqual(0, holes.Count);
            Assert.AreEqual(0, all.Count);
        }

        [Test]
        public void PlanRoof_UpOutOfTheHole_OverTheRoof_ToTheEaveOverAWall()
        {
            Rigidbody body = PhysicsHouse();
            RoachHouse house = House(window: false);
            var hole = new RoachHouseRoofBreak { At = Pivot + new Vector3(0f, 4.2f, 0f), When = 3f, Left = 3 };
            var p = new HouseRoachPourer { House = house, StartAt = 1f };
            Random.InitState(42);

            Assert.IsTrue(Pour.PlanRoof(p, hole, body, HouseBounds(), _wallHits));

            Assert.IsTrue(p.Roof);
            Assert.AreEqual(hole.At, p.RoofHole);
            Assert.AreEqual(Pour.ROOF_SAMPLES + 1, p.Ridge.Length);
            foreach (Vector3 q in p.Ridge)
                Assert.AreEqual(Pivot.y + 4.25f, q.y, FAR_EPS, "along the flat roof, just over it");
            Assert.That(new Vector2(p.Ridge[0].x - hole.At.x, p.Ridge[0].z - hole.At.z).magnitude, Is.LessThanOrEqualTo(0.57f + FAR_EPS),
                "out of the hole");
            float length = 0f;
            for (int k = 1; k < p.Ridge.Length; k++)
                length += Vector3.Distance(p.Ridge[k - 1], p.Ridge[k]);
            Assert.AreEqual(Mathf.Max(length, 0.1f), p.RoofLength, 1e-3f);
            AreNear(p.Ridge[0] - Vector3.up * 0.95f, p.Inside, FAR_EPS, "under the hole");
            Assert.AreEqual(4.2f, p.V, FAR_EPS, "down the wall from the eave");
            Assert.AreEqual(RoachHouseUseCase.Normal(house.Surface, p.U), p.Normal);
            Assert.AreEqual(3.1f, p.StartAt, EPS, "not before the roof gives");
        }

        [Test]
        public void PlanRoof_NoRoofOverTheWall_IsFalse()
        {
            var hole = new RoachHouseRoofBreak { At = Pivot + new Vector3(0f, 4.2f, 0f), When = 3f, Left = 3 };
            var p = new HouseRoachPourer { House = House(window: false), StartAt = 1f };

            Assert.IsFalse(Pour.PlanRoof(p, hole, NoBody(), HouseBounds(), _wallHits));
            Assert.IsFalse(p.Roof);
            Assert.IsNull(p.Ridge);
            Assert.AreEqual(1f, p.StartAt);
        }

        // ------------------------------------------------------------------ BreakRoofs

        [Test]
        public void BreakRoofs_NotDueYet_Waits()
        {
            var hole = new RoachHouseRoofBreak { At = Pivot, When = 5f, Left = 3 };
            var all = new List<RoachHouseRoofBreak> { hole };
            bool breaking = false;

            Pour.BreakRoofs(all, 1f, ref breaking);

            Assert.AreEqual(3, hole.Left);
            Assert.AreEqual(5f, hole.When);
            Assert.AreEqual(1, all.Count);
        }

        [Test]
        public void BreakRoofs_Due_Bites_TheNextABitLater_TheLastThenDone()
        {
            var hole = new RoachHouseRoofBreak { At = Pivot, When = 0.5f, Left = 2 };
            var all = new List<RoachHouseRoofBreak> { hole };
            bool breaking = false;

            Pour.BreakRoofs(all, 1f, ref breaking);

            Assert.AreEqual(1, hole.Left);
            Assert.That(hole.When, Is.InRange(1.4f, 1.9f));
            Assert.IsFalse(breaking, "only while the bite is taken");
            Assert.AreEqual(1, all.Count);

            Pour.BreakRoofs(all, 2f, ref breaking);

            Assert.AreEqual(0, hole.Left);
            Assert.AreEqual(0, all.Count, "the last bite: done");
        }

        [Test]
        public void BreakRoofs_RollsInItsOrder_WhereAndHowBigThenWhenNext()
        {
            Random.InitState(4);
            _ = Random.Range(-0.3f, 0.3f);
            _ = Random.Range(-0.3f, 0.3f);
            _ = Random.Range(0.85f, 1.2f);
            float when = 1f + Random.Range(0.4f, 0.9f);
            var hole = new RoachHouseRoofBreak { At = Pivot, When = 0.5f, Left = 3 };
            bool breaking = false;

            Random.InitState(4);
            Pour.BreakRoofs(new List<RoachHouseRoofBreak> { hole }, 1f, ref breaking);

            Assert.AreEqual(when, hole.When);
        }

        // ------------------------------------------------------------------ StepAll

        [Test]
        public void StepAll_SpawnsOff_TheyWait()
        {
            HouseRoachPourer p = Opening(House(window: false));
            var due = new RoachHouseRoofBreak { At = Pivot, When = 0.5f, Left = 3 };
            var pouring = new List<HouseRoachPourer> { p };
            bool breaking = false;

            Pour.StepAll(pouring, new List<RoachHouseRoofBreak> { due }, null, true, 1f, 0.1f, ref breaking);

            Assert.AreEqual(0f, p.T);
            Assert.IsFalse(p.Shown);
            Assert.AreEqual(3, due.Left, "the roof does not give either");
            Assert.AreEqual(1, pouring.Count);
        }

        [Test]
        public void StepAll_StepsTheStarted_WaitsForTheRest_DropsTheLanded()
        {
            RoachHouse house = House(window: false);
            HouseRoachPourer started = Opening(house);
            HouseRoachPourer later = Opening(house, 5f);
            HouseRoachPourer landing = Opening(house);
            landing.Out = true;
            landing.V = 0.1f;
            var pouring = new List<HouseRoachPourer> { started, later, landing };
            bool breaking = false;

            Pour.StepAll(pouring, new List<RoachHouseRoofBreak>(), null, false, 1f, 0.1f, ref breaking);

            CollectionAssert.AreEqual(new[] { started, later }, pouring);
            Assert.IsTrue(started.Shown);
            Assert.That(started.T, Is.GreaterThan(0f));
            Assert.IsFalse(later.Shown);
            Assert.AreEqual(0f, later.T);
        }

        [Test]
        public void StepAll_TheRoofsGive_AsTheyAreDue()
        {
            var due = new RoachHouseRoofBreak { At = Pivot, When = 0.5f, Left = 3 };
            bool breaking = false;

            Pour.StepAll(new List<HouseRoachPourer>(), new List<RoachHouseRoofBreak> { due }, null, false, 1f, 0.1f, ref breaking);

            Assert.AreEqual(2, due.Left);
        }

        [Test]
        public void StepAll_AllocatesNothing()
        {
            RoachHouse house = House(window: false);
            var pouring = new List<HouseRoachPourer> { Opening(house), Opening(house, 50f) };
            var roofBreaks = new List<RoachHouseRoofBreak> { new RoachHouseRoofBreak { At = Pivot, When = 50f, Left = 3 } };
            bool breaking = false;
            float t = 1f;
            Pour.StepAll(pouring, roofBreaks, null, false, t, 0.02f, ref breaking); // warm-up

            Assert.That(() =>
            {
                t += 0.02f;
                Pour.StepAll(pouring, roofBreaks, null, false, t, 0.02f, ref breaking);
            }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ Step

        [Test]
        public void Step_OutOfAnOpening_OntoTheWall_ThenOut()
        {
            RoachHouse house = House(window: false);
            HouseRoachPourer p = Opening(house);
            Vector3 onWall = RoachHouseUseCase.Point(house.Surface, 10f, 1.5f);

            Assert.IsFalse(Pour.Step(p, 0, 1f, Pour.OUT_TIME * 0.5f, null));

            Assert.IsTrue(p.Shown);
            Assert.IsFalse(p.Out);
            AreNear(Vector3.Lerp(p.Inside, onWall, 0.5f), p.Matrix.GetColumn(3), FAR_EPS, "half-way out");

            Assert.IsFalse(Pour.Step(p, 0, 1.2f, Pour.OUT_TIME * 0.6f, null));

            Assert.IsTrue(p.Out);
            AreNear(onWall, p.Matrix.GetColumn(3), FAR_EPS, "on the wall");
            AreNear(Vector3.one * HouseRoachCrawlUseCase.SCALE, p.Matrix.lossyScale, 1e-3f);
        }

        [Test]
        public void Step_DownTheWall_ToTheGround_ThenDone()
        {
            HouseRoachPourer p = Opening(House(window: false));
            p.Out = true;
            p.V = 1f;

            Assert.IsFalse(Pour.Step(p, 0, 1f, 0.1f, null));
            Assert.AreEqual(1f - Pour.DOWN_SPEED * 0.1f, p.V, EPS);
            Assert.AreEqual(Pivot.y + p.V, p.Matrix.GetColumn(3).y, FAR_EPS);

            Assert.IsTrue(Pour.Step(p, 0, 1.1f, 0.2f, null), "on the ground: one of the swarm now");
        }

        [Test]
        public void Step_ThroughTheRoof_UpOutOfTheHole_OverTheRoof_OverTheEdge()
        {
            Vector3 a = Pivot + new Vector3(0f, 4.25f, 0f), b = Pivot + new Vector3(3.05f, 4.25f, 0f);
            var ridge = new Vector3[Pour.ROOF_SAMPLES + 1];
            for (int k = 0; k <= Pour.ROOF_SAMPLES; k++)
                ridge[k] = Vector3.Lerp(a, b, k / (float)Pour.ROOF_SAMPLES);
            var p = new HouseRoachPourer
            {
                House = House(window: false), Roof = true, Ridge = ridge, RoofLength = 3.05f, RoofHole = a,
                Inside = a - Vector3.up * 0.95f, Normal = Vector3.right, U = 10f, V = 4.2f, Size = 1f
            };

            Assert.IsFalse(Pour.Step(p, 0, 1f, Pour.OUT_TIME * 1.2f, null));
            Assert.IsTrue(p.OnRoof);
            Assert.AreEqual(0f, p.T);
            AreNear(a, p.Matrix.GetColumn(3), FAR_EPS, "up out of the hole");

            Assert.IsFalse(Pour.Step(p, 0, 2f, 0.5f * 3.05f / Pour.ROOF_SPEED, null));
            Assert.IsFalse(p.Out);
            AreNear(ridge[2], p.Matrix.GetColumn(3), 0.12f + FAR_EPS, "half-way over, wriggling");

            Assert.IsFalse(Pour.Step(p, 0, 3f, 0.6f * 3.05f / Pour.ROOF_SPEED, null));
            Assert.IsTrue(p.Out, "over the edge");
            Assert.AreEqual(1f, p.T);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            RoachHouse house = House(window: false);
            HouseRoachPourer opening = Opening(house);
            HouseRoachPourer down = Opening(house);
            down.Out = true;
            down.V = 2.4f;
            float t = 1f;
            Pour.Step(opening, 0, t, 0.02f, null); // warm-up
            Pour.Step(down, 1, t, 0.02f, null);

            Assert.That(() =>
            {
                t += 0.02f;
                Pour.Step(opening, 0, t, 0.02f, null);
                Pour.Step(down, 1, t, 0.02f, null);
            }, NoAllocation.Constraint);
        }
    }
}
