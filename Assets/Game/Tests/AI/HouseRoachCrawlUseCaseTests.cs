using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;
using Crawl = Game.AIKit.Adapters.HouseRoachCrawlUseCase;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The cockroaches crawling about their houses (HouseRoachCrawlUseCase): put on the band, they stand and look about,
    /// dash and stop dead, go in at a window and come out again, bolt from a beam; on the bricks and eased. The house is
    /// a bare band (no body: no ray finds a wall) unless a case builds a wall; UnityEngine.Random is seeded per case.
    /// </summary>
    public sealed class HouseRoachCrawlUseCaseTests
    {
        private const float EPS = 1e-4f;
        private static readonly Vector3 Pivot = new(-5400f, 400f, -5400f);
        private static readonly List<Light> NoBeams = new();

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private Random.State _random;

        [SetUp]
        public void SetUp()
        {
            _random = Random.state;
            Random.InitState(1234);
        }

        [TearDown]
        public void TearDown()
        {
            Random.state = _random;
            foreach (GameObject go in _objects)
                if (go != null)
                    Object.DestroyImmediate(go);
            _objects.Clear();
        }

        // A 6 x 8 m house's band at the world's origin (u 0..28, the south wall u 0..6), 3 m of it to crawl; one window
        // on the south wall at u 3, 1.5 m up.
        private static RoachHouse House(bool window = true)
        {
            var windows = new List<RoachHouseWindow>();
            if (window)
                windows.Add(new RoachHouseWindow { Glass = new Vector3(3f, 1.5f, 0.1f), Out = Vector3.back, Spot = new Vector2(3f, 1.5f) });
            return new RoachHouse
            {
                Surface = new RoachHouseSurface { XMin = 0f, XMax = 6f, ZMin = 0f, ZMax = 8f, Ground = 0f, Top = 3f },
                Windows = windows,
                Middle = new Vector3(3f, 2f, 4f)
            };
        }

        private static HouseRoachRunner Runner(RoachHouse house, HouseRoachDoing doing, float u = 3f, float v = 1.5f) => new()
        {
            House = house, Doing = doing, U = u, V = v, TU = u, TV = v, Phase = 1.7f, WaitUntil = 100f, LookAt = 100f
        };

        private Transform Root()
        {
            var go = new GameObject("RoachHouseRoot");
            _objects.Add(go);
            return go.transform;
        }

        private Light Beam(Vector3 at, Vector3 forward, float range = 20f, float intensity = 10f, LightType type = LightType.Spot)
        {
            var go = new GameObject("RoachBeam");
            _objects.Add(go);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward));
            Light l = go.AddComponent<Light>();
            l.type = type;
            l.range = range;
            l.spotAngle = 30f;
            l.intensity = intensity;
            return l;
        }

        private static void AreNear(Vector3 expected, Vector3 actual, float eps = EPS, string message = null) =>
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(eps), $"{message} expected {expected}, was {actual}");

        // ------------------------------------------------------------------ Spawn

        [Test]
        public void Spawn_PutsTwoToFourAboutTheBand_EachNumbered_StandingAMomentFirst()
        {
            RoachHouse house = House();
            var counts = new HashSet<int>();
            Random.InitState(42);
            for (int round = 0; round < 60; round++)
            {
                var runners = new List<HouseRoachRunner>();
                int ids = 10;
                Crawl.Spawn(house, 5f, ref ids, runners);

                Assert.That(runners.Count, Is.InRange(Crawl.PER_HOUSE_MIN, Crawl.PER_HOUSE_MAX));
                counts.Add(runners.Count);
                Assert.AreEqual(10 + runners.Count, ids, "the ids go on");
                for (int i = 0; i < runners.Count; i++)
                {
                    HouseRoachRunner r = runners[i];
                    Assert.AreEqual(11 + i, r.Id);
                    Assert.AreSame(house, r.House);
                    Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
                    Assert.That(r.U, Is.InRange(0f, house.Surface.Length));
                    Assert.That(r.V, Is.InRange(0.5f, house.Surface.Top));
                    Assert.That(r.Size, Is.InRange(1f - Crawl.SIZE_RANGE, 1f + Crawl.SIZE_RANGE));
                    Assert.That(r.Phase, Is.InRange(0f, 50f));
                    Assert.That(r.WaitUntil, Is.InRange(5f, 5f + Crawl.STOP_MAX));
                }
            }

            Assert.AreEqual(3, counts.Count, "2, 3 and 4 all come up");
        }

        [Test]
        public void Spawn_RollsInItsOrder_CountThenPlaceSizeAndWait()
        {
            RoachHouse house = House();
            Random.InitState(7);
            int count = Random.Range(Crawl.PER_HOUSE_MIN, Crawl.PER_HOUSE_MAX + 1);
            float u = Random.Range(0f, house.Surface.Length);
            float v = Random.Range(0.5f, house.Surface.Top);
            float phase = Random.value * 50f;
            float size = Random.Range(1f - Crawl.SIZE_RANGE, 1f + Crawl.SIZE_RANGE);
            float wait = 5f + Random.Range(0f, Crawl.STOP_MAX);

            Random.InitState(7);
            var runners = new List<HouseRoachRunner>();
            int ids = 0;
            Crawl.Spawn(house, 5f, ref ids, runners);

            Assert.AreEqual(count, runners.Count);
            Assert.AreEqual(u, runners[0].U);
            Assert.AreEqual(v, runners[0].V);
            Assert.AreEqual(phase, runners[0].Phase);
            Assert.AreEqual(size, runners[0].Size);
            Assert.AreEqual(wait, runners[0].WaitUntil);
        }

        // ------------------------------------------------------------------ StepAll

        [Test]
        public void StepAll_DropsTheOnesWhoseHouseIsGone_AndListsTheOnesInSight()
        {
            RoachHouse live = House();
            live.Root = Root();
            RoachHouse gone = House();
            Transform broken = Root();
            gone.Root = broken;
            Object.DestroyImmediate(broken.gameObject);
            HouseRoachRunner waiting = Runner(live, HouseRoachDoing.Wait);
            waiting.Id = 1;
            HouseRoachRunner lost = Runner(gone, HouseRoachDoing.Wait);
            lost.Id = 2;
            HouseRoachRunner inside = Runner(live, HouseRoachDoing.Inside);
            inside.Id = 3;
            var runners = new List<HouseRoachRunner> { waiting, lost, inside };
            var visible = new List<HouseCrawlers.Crawler> { new HouseCrawlers.Crawler { Id = 99 } };

            Crawl.StepAll(runners, null, NoBeams, _hits, 1f, 0.02f, visible);

            CollectionAssert.AreEqual(new[] { waiting, inside }, runners);
            Assert.AreEqual(1, visible.Count, "the last frame's list cleared; the one inside is out of sight");
            Assert.AreEqual(1, visible[0].Id);
            AreNear(waiting.Matrix.GetColumn(3), visible[0].Position);
            Assert.AreEqual(live.Middle, visible[0].House);
        }

        [Test]
        public void StepAll_AHouseWithNoneLeft_LosesItsRunners()
        {
            RoachHouse house = House();
            house.Root = Root();
            var runners = new List<HouseRoachRunner> { Runner(house, HouseRoachDoing.Wait) };
            var visible = new List<HouseCrawlers.Crawler>();
            var stocks = new HouseZombies(null); // no rooms: no house has any left
            try
            {
                Crawl.StepAll(runners, stocks, NoBeams, _hits, 1f, 0.02f, visible);
            }
            finally
            {
                stocks.Dispose();
            }

            Assert.AreEqual(0, runners.Count);
            Assert.AreEqual(0, visible.Count);
        }

        [Test]
        public void StepAll_AllocatesNothing()
        {
            RoachHouse house = House();
            house.Root = Root();
            HouseRoachRunner running = Runner(house, HouseRoachDoing.Run);
            running.TU = 20f;
            running.Speed = 2f;
            var runners = new List<HouseRoachRunner> { Runner(house, HouseRoachDoing.Wait), running, Runner(house, HouseRoachDoing.Inside) };
            var visible = new List<HouseCrawlers.Crawler>(8);
            float t = 1f;
            Crawl.StepAll(runners, null, NoBeams, _hits, t, 0.02f, visible); // warm-up

            Assert.That(() =>
            {
                t += 0.02f;
                Crawl.StepAll(runners, null, NoBeams, _hits, t, 0.02f, visible);
            }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ Lit

        [Test]
        public void Lit_NoBeams_OrDeadOnes_IsDark()
        {
            Assert.IsFalse(Crawl.Lit(Pivot, NoBeams));
            Assert.IsFalse(Crawl.Lit(Pivot, new List<Light> { null }));
        }

        [Test]
        public void Lit_InABrightSpotsConeAndReach_IsLit()
        {
            Light beam = Beam(Pivot + new Vector3(0f, 0f, -5f), Vector3.forward);
            Assume.That(beam.isActiveAndEnabled, "a light made by an edit mode test counts as live");

            Assert.IsTrue(Crawl.Lit(Pivot, new List<Light> { null, beam }));
        }

        [Test]
        public void Lit_TooDim_TooFar_OffTheCone_OrNotASpot_IsDark()
        {
            Vector3 lamp = Pivot + new Vector3(0f, 0f, -5f);

            Assert.IsFalse(Crawl.Lit(Pivot, new List<Light> { Beam(lamp, Vector3.forward, intensity: Crawl.LIGHT_MIN - 1f) }), "a brake light");
            Assert.IsFalse(Crawl.Lit(Pivot, new List<Light> { Beam(lamp, Vector3.forward, range: 3f) }), "out of reach");
            Assert.IsFalse(Crawl.Lit(Pivot, new List<Light> { Beam(lamp, Vector3.forward, type: LightType.Point) }), "not a beam");
            Light beam = Beam(lamp, Vector3.forward);
            Assert.IsFalse(Crawl.Lit(Pivot + new Vector3(5f, 0f, 0f), new List<Light> { beam }), "45° off a 30° cone");
            Assert.IsFalse(Crawl.Lit(lamp, new List<Light> { beam }), "at the lamp itself");
        }

        [Test]
        public void Lit_AllocatesNothing()
        {
            var beams = new List<Light> { null, Beam(Pivot + new Vector3(0f, 0f, -5f), Vector3.forward) };
            bool lit = Crawl.Lit(Pivot, beams); // warm-up

            Assert.That(() => { lit = Crawl.Lit(Pivot, beams); }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ Choose

        [Test]
        public void Choose_Calm_DashesAFewMetresOff_AfterAQuickTurn()
        {
            RoachHouse house = House(window: false);
            Random.InitState(42);
            for (int round = 0; round < 50; round++)
            {
                HouseRoachRunner r = Runner(house, HouseRoachDoing.Wait, 10f, 1.5f);
                r.Resume = true;

                Crawl.Choose(r, 2f);

                Assert.AreEqual(HouseRoachDoing.Run, r.Doing);
                Assert.IsFalse(r.Resume);
                Assert.AreEqual(-1, r.Window);
                Assert.That(r.Speed, Is.InRange(Crawl.SPEED_MIN, Crawl.SPEED_MAX));
                Assert.AreEqual(2f + Crawl.AIM, r.AimUntil, EPS, "a quick turn first");
                Assert.That(r.TU, Is.InRange(0f, house.Surface.Length));
                Assert.That(r.TV, Is.InRange(0.3f, house.Surface.Top));
                Assert.That(Mathf.Abs(RoachHouseUseCase.Delta(house.Surface, r.U, r.TU)), Is.LessThanOrEqualTo(Crawl.WANDER + EPS));
                Assert.That(Mathf.Abs(r.TV - r.V), Is.LessThanOrEqualTo(Crawl.WANDER + EPS));
            }
        }

        [Test]
        public void Choose_RollsInItsOrder_ReachThenWayThenSpeed()
        {
            RoachHouse house = House(window: false);
            HouseRoachRunner r = Runner(house, HouseRoachDoing.Wait, 10f, 1.5f);
            Random.InitState(9);
            float reach = Random.Range(Crawl.WANDER_MIN, Crawl.WANDER);
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float speed = Random.Range(Crawl.SPEED_MIN, Crawl.SPEED_MAX);

            Random.InitState(9);
            Crawl.Choose(r, 0f);

            Assert.AreEqual(Mathf.Repeat(10f + Mathf.Cos(angle) * reach, house.Surface.Length), r.TU);
            Assert.AreEqual(Mathf.Clamp(1.5f + Mathf.Sin(angle) * reach, 0.3f, house.Surface.Top), r.TV);
            Assert.AreEqual(speed, r.Speed);
        }

        [Test]
        public void Choose_Frightened_BoltsFurtherAndFaster_AtOnce_NeverToAWindow()
        {
            RoachHouse house = House();
            Random.InitState(42);
            for (int round = 0; round < 50; round++)
            {
                HouseRoachRunner r = Runner(house, HouseRoachDoing.Run, 10f, 1.5f);
                r.Scared = true;

                Crawl.Choose(r, 2f);

                Assert.AreEqual(-1, r.Window);
                Assert.That(r.Speed, Is.InRange(Crawl.SPEED_MIN * Crawl.PANIC, Crawl.SPEED_MAX * Crawl.PANIC));
                Assert.AreEqual(2f, r.AimUntil, "no turn first");
                Assert.That(Mathf.Abs(RoachHouseUseCase.Delta(house.Surface, r.U, r.TU)), Is.LessThanOrEqualTo(Crawl.WANDER * 1.8f + EPS));
            }
        }

        [Test]
        public void Choose_OnTheMove_SwervesWithoutATurn()
        {
            HouseRoachRunner r = Runner(House(window: false), HouseRoachDoing.Run);
            r.Velocity = 1f;

            Crawl.Choose(r, 2f);

            Assert.AreEqual(2f, r.AimUntil);
        }

        [Test]
        public void Choose_OftenHeadsForAWindow()
        {
            RoachHouse house = House();
            int toWindow = 0;
            Random.InitState(42);
            for (int round = 0; round < 300; round++)
            {
                HouseRoachRunner r = Runner(house, HouseRoachDoing.Wait, 10f, 1.5f);
                Crawl.Choose(r, 0f);
                if (r.Window < 0)
                    continue;
                toWindow++;
                Assert.AreEqual(0, r.Window);
                Assert.AreEqual(3f, r.TU, "the window's spot");
                Assert.AreEqual(1.5f, r.TV);
            }

            Assert.That(toWindow, Is.InRange(45, 135), "about 30 % of the walks");
        }

        // ------------------------------------------------------------------ Way

        [Test]
        public void Way_AtTheSpot_IsNone()
        {
            RoachHouse house = House();
            HouseRoachRunner r = Runner(house, HouseRoachDoing.Run);

            Vector2 way = Crawl.Way(r, house.Surface, 1f, out float left);

            Assert.AreEqual(Vector2.zero, way);
            Assert.That(left, Is.LessThan(1e-4f));
        }

        [Test]
        public void Way_PointsAtTheSpot_BentNoMoreThanTheWander()
        {
            RoachHouse house = House();
            HouseRoachRunner r = Runner(house, HouseRoachDoing.Run, 2f, 1f);
            r.TU = 5f;
            r.TV = 1f;
            for (float t = 0f; t < 10f; t += 0.37f)
            {
                Vector2 way = Crawl.Way(r, house.Surface, t, out float left);

                Assert.AreEqual(3f, left, EPS);
                Assert.AreEqual(1f, way.magnitude, 1e-3f);
                Assert.That(Vector2.Angle(Vector2.right, way), Is.LessThanOrEqualTo(Crawl.BEND * 1.1f));
            }
        }

        [Test]
        public void Way_GoesTheShortWayRound_AndStraightensNearTheSpot()
        {
            RoachHouse house = House();
            HouseRoachRunner r = Runner(house, HouseRoachDoing.Run, 1f, 1f);
            r.TU = 27f;
            Vector2 back = Crawl.Way(r, house.Surface, 1f, out float left);
            Assert.AreEqual(2f, left, EPS, "back over u = 0, not 26 m round");
            Assert.That(back.x, Is.LessThan(0f));

            r.U = 3f;
            r.TU = 3.01f;
            Vector2 near = Crawl.Way(r, house.Surface, 1f, out _);
            Assert.That(Vector2.Angle(Vector2.right, near), Is.LessThan(Crawl.BEND * 1.1f * (0.01f / 1.2f) + 0.1f));
        }

        // ------------------------------------------------------------------ Step

        [Test]
        public void Step_Waiting_StandsBellyToTheWall_OutFromIt()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Wait);

            Crawl.Step(r, NoBeams, _hits, 1f, 0.02f);

            Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
            Assert.IsFalse(r.Hidden);
            Assert.IsTrue(r.Posed);
            // The band's point (0.05 out from the south wall) and, no wall found, the 0.05 it keeps off the band.
            AreNear(new Vector3(3f, 1.5f, -0.1f), r.Matrix.GetColumn(3));
            AreNear(Vector3.back, r.Rot * Vector3.up, 1e-3f, "belly to the wall");
            AreNear(Vector3.up, r.Rot * Vector3.forward, 1e-3f, "head up");
            AreNear(Vector3.one * Crawl.SCALE, r.Matrix.lossyScale, 1e-3f);
        }

        [Test]
        public void Step_Waiting_ItsTimeUp_SetsOff()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Wait);
            r.WaitUntil = 0.5f;

            Crawl.Step(r, NoBeams, _hits, 1f, 0.02f);

            Assert.AreEqual(HouseRoachDoing.Run, r.Doing);
        }

        [Test]
        public void Step_AFreezeOver_RunsOnToTheSameSpot_AtOnce()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Wait);
            r.Resume = true;
            r.TU = 5f;
            r.TV = 2f;
            r.WaitUntil = 0.5f;

            Crawl.Step(r, NoBeams, _hits, 1f, 0.02f);

            Assert.AreEqual(HouseRoachDoing.Run, r.Doing);
            Assert.IsFalse(r.Resume);
            Assert.AreEqual(1f, r.AimUntil);
            Assert.AreEqual(5f, r.TU);
            Assert.AreEqual(2f, r.TV);
        }

        [Test]
        public void Step_Running_GainsSpeed_AndHeadsForItsSpot()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
            r.TU = 5f;
            r.Speed = 2f;
            r.Window = 0; // heading for a window: no swerve or freeze on the way

            Crawl.Step(r, NoBeams, _hits, 1f, 0.1f);

            Assert.AreEqual(HouseRoachDoing.Run, r.Doing);
            Assert.AreEqual(Crawl.ACCEL * 0.1f, r.Velocity, EPS);
            Assert.That(r.U, Is.GreaterThan(3f));
            Assert.That(r.U, Is.LessThanOrEqualTo(3f + Crawl.ACCEL * 0.1f * 0.1f + EPS));
            Assert.That(r.Face.x, Is.GreaterThan(0f), "facing the way it goes");
        }

        [Test]
        public void Step_Aiming_TurnsOnTheSpot()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
            r.TU = 5f;
            r.Speed = 2f;
            r.AimUntil = 5f;

            Crawl.Step(r, NoBeams, _hits, 1f, 0.1f);

            Assert.AreEqual(3f, r.U);
            Assert.AreEqual(0f, r.Velocity);
            Assert.That(r.Face.x, Is.GreaterThan(0.4f), "turned to the way (bent 55° at most)");
            Assert.AreEqual(0f, r.Face.z, EPS, "in the wall's plane");
        }

        [Test]
        public void Step_Running_ReachesItsSpot_StopsDead_AndRests()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
            r.TU = 3.05f;
            r.Speed = 2f;
            r.Velocity = 2f;

            Crawl.Step(r, NoBeams, _hits, 1f, 0.1f);

            Assert.AreEqual(3.05f, r.U);
            Assert.AreEqual(1.5f, r.V);
            Assert.AreEqual(0f, r.Velocity);
            Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
            Assert.That(r.WaitUntil, Is.InRange(1f + Crawl.STOP_MIN, 1f + Crawl.STOP_LONG));
        }

        [Test]
        public void Step_Entering_ClimbsInThroughTheWindow_ThenIsInside()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Enter);
            r.Window = 0;

            Crawl.Step(r, NoBeams, _hits, 1f, Crawl.THROUGH * 0.5f);

            Assert.AreEqual(HouseRoachDoing.Enter, r.Doing);
            Assert.IsFalse(r.Hidden);
            // Half-way from its spot on the wall (0.1 out of the glass's wall) to 1.1 m in behind the glass.
            AreNear(new Vector3(3f, 1.5f, 0.55f), r.Matrix.GetColumn(3), 1e-3f);

            Crawl.Step(r, NoBeams, _hits, 2f, Crawl.THROUGH * 0.6f);

            Assert.AreEqual(HouseRoachDoing.Inside, r.Doing);
            Assert.That(r.WaitUntil, Is.InRange(2f + Crawl.HIDE_MIN, 2f + Crawl.HIDE_MAX));
        }

        [Test]
        public void Step_Inside_OutOfSight_TillItsTime_ThenOutAtAWindow()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Inside);
            r.Window = 0;
            r.WaitUntil = 5f;
            r.Depth = 0.07f;
            r.Posed = true;

            Crawl.Step(r, NoBeams, _hits, 1f, 0.02f);
            Assert.AreEqual(HouseRoachDoing.Inside, r.Doing);
            Assert.IsTrue(r.Hidden);
            Assert.IsFalse(r.Posed, "out of sight it starts afresh");

            Crawl.Step(r, NoBeams, _hits, 6f, 0.02f);
            Assert.AreEqual(HouseRoachDoing.Exit, r.Doing);
            Assert.AreEqual(0, r.Window);
            Assert.AreEqual(0f, r.T);
            Assert.AreEqual(0.07f, r.Depth, "no wall found there: the depth it had");
        }

        [Test]
        public void Step_Exiting_ComesOutOntoTheWindowsSpot_AndRests()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Exit, 10f, 2f);
            r.Window = 0;
            r.T = 0.95f;
            r.Scared = true;
            r.Face = Vector3.right;

            Crawl.Step(r, NoBeams, _hits, 1f, Crawl.THROUGH * 0.1f);

            Assert.AreEqual(3f, r.U);
            Assert.AreEqual(1.5f, r.V);
            Assert.AreEqual(Vector3.up, r.Face);
            Assert.IsFalse(r.Scared);
            Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
        }

        [Test]
        public void Step_AllocatesNothing()
        {
            RoachHouse house = House();
            HouseRoachRunner waiting = Runner(house, HouseRoachDoing.Wait);
            HouseRoachRunner running = Runner(house, HouseRoachDoing.Run);
            running.TU = 20f;
            running.Speed = 2f;
            float t = 1f;
            Crawl.Step(waiting, NoBeams, _hits, t, 0.02f); // warm-up
            Crawl.Step(running, NoBeams, _hits, t, 0.02f);

            Assert.That(() =>
            {
                t += 0.02f;
                Crawl.Step(waiting, NoBeams, _hits, t, 0.02f);
                Crawl.Step(running, NoBeams, _hits, t, 0.02f);
            }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ Snap, EaseDepth

        [Test]
        public void Snap_NoWallFound_KeepsTheDepthItHad()
        {
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Wait);
            r.Depth = 0.3f;
            r.Posed = true;
            var pos = new Vector3(3f, 1.5f, -0.05f);

            Vector3 at = Crawl.Snap(r, pos, Vector3.back, 0.02f, _hits);

            Assert.AreEqual(0.3f, r.Depth);
            AreNear(pos - Vector3.back * (0.3f - RoachHouseUseCase.OFF_WALL), at);
        }

        [Test]
        public void Snap_OntoTheRealWall_AtOnce_ThenEased()
        {
            // A bare voxel body (no grid: only its transform and layer are read) with a wall under it, its south face at
            // the pivot's z.
            var root = new GameObject("RoachWallBody");
            _objects.Add(root);
            root.transform.position = Pivot;
            VoxelBody body = root.AddComponent<VoxelBody>();
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(root.transform, false);
            wall.transform.localPosition = new Vector3(0f, 2f, 0.5f);
            wall.transform.localScale = new Vector3(4f, 4f, 1f);
            Physics.SyncTransforms();
            RoachHouse house = House();
            house.Body = body;
            HouseRoachRunner r = Runner(house, HouseRoachDoing.Wait);
            Vector3 pos = Pivot + new Vector3(0f, 1f, -0.25f); // the band 0.25 m out from the wall

            Vector3 at = Crawl.Snap(r, pos, Vector3.back, 0.02f, _hits);

            Assert.AreEqual(0.25f, r.Depth, 0.01f, "not posed: the wall's depth at once");
            Assert.AreEqual(Pivot.z - RoachHouseUseCase.OFF_WALL, at.z, 0.01f, "just off the wall's face");

            r.Posed = true;
            r.Depth = 0f;
            Crawl.Snap(r, pos, Vector3.back, 0.02f, _hits);

            Assert.AreEqual(0.25f * SpringUseCase.SmoothRate(0.02f, Crawl.SNAP_EASE), r.Depth, 0.005f, "posed: eased toward it");
        }

        private static float EaseOnce(float was, float depth, bool posed, float dt)
        {
            float deepFor = 0f;
            return Crawl.EaseDepth(was, depth, posed, dt, true, ref deepFor);
        }

        [Test]
        public void EaseDepth_NothingFound_KeepsWhatItHad()
        {
            Assert.AreEqual(0.3f, EaseOnce(0.3f, float.NaN, true, 0.02f));
            Assert.AreEqual(0.3f, EaseOnce(0.3f, float.NaN, false, 0.02f));
        }

        [Test]
        public void EaseDepth_NotPosed_TakesItAtOnce()
        {
            Assert.AreEqual(0.8f, EaseOnce(0.1f, 0.8f, false, 0.02f));
        }

        [Test]
        public void EaseDepth_Posed_EasesByTime()
        {
            float eased = EaseOnce(0f, 0.2f, true, 0.1f);

            Assert.AreEqual(0.2f * (1f - Mathf.Exp(-Crawl.SNAP_EASE * 0.1f)), eased, 1e-5f);
            Assert.That(EaseOnce(0.8f, 0.1f, true, 0.1f), Is.InRange(0.1f, 0.8f), "out again: eased too");
        }

        [Test]
        public void EaseDepth_ASuddenMuchDeeperHit_IsAGapItWalksOver()
        {
            Assert.AreEqual(0.1f, EaseOnce(0.1f, 0.1f + Crawl.SNAP_JUMP + 0.1f, true, 0.1f), EPS);
            Assert.That(EaseOnce(0.1f, 0.1f + Crawl.SNAP_JUMP - 0.1f, true, 0.1f), Is.GreaterThan(0.1f), "a step in: eased");
        }

        [Test]
        public void EaseDepth_TheWallSteppingBack_IsFollowedAtOnce()
        {
            float deepFor = 0f;
            float eased = Crawl.EaseDepth(0.1f, 0.1f + Crawl.SNAP_JUMP + 0.3f, true, 0.1f, false, ref deepFor);
            Assert.That(eased, Is.GreaterThan(0.1f), "not a hole: no hold");
            Assert.AreEqual(0f, deepFor);
        }

        [Test]
        public void IsHole_AWindowWithWallAboveAndBelow_ButNotAWallSetBack()
        {
            var root = new GameObject("RoachHoleBody");
            _objects.Add(root);
            root.transform.position = Pivot;
            VoxelBody body = root.AddComponent<VoxelBody>();
            // A wall face at the pivot's z with a 1 m window from 1 to 2 m up; 3 m along, the wall set 1 m back.
            Block(root, new Vector3(0f, 0.5f, 0.5f), new Vector3(2f, 1f, 1f));
            Block(root, new Vector3(0f, 2.5f, 0.5f), new Vector3(2f, 1f, 1f));
            Block(root, new Vector3(0f, 1.5f, 1.5f), new Vector3(2f, 1f, 1f));
            Block(root, new Vector3(3f, 1.5f, 1.5f), new Vector3(2f, 3f, 1f));
            Physics.SyncTransforms();

            Assert.IsTrue(Crawl.IsHole(body, Pivot + new Vector3(0f, 1.5f, -0.25f), Vector3.back, 0.25f, _hits),
                "the window: wall round it at the old depth");
            Assert.IsFalse(Crawl.IsHole(body, Pivot + new Vector3(3f, 1.5f, -0.25f), Vector3.back, 0.25f, _hits),
                "the wall set back: no wall at the old depth above or below");
        }

        private static void Block(GameObject root, Vector3 local, Vector3 size)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.SetParent(root.transform, false);
            cube.transform.localPosition = local;
            cube.transform.localScale = size;
        }

        [Test]
        public void EaseDepth_AHoleStillUnderItAfterTheHold_IsGoneInto()
        {
            float deepFor = 0f, depth = 0.1f, wall = 0.1f + Crawl.SNAP_JUMP + 0.3f;
            for (float t = 0f; t < Crawl.SNAP_HOLD - 0.15f; t += 0.1f)
                depth = Crawl.EaseDepth(depth, wall, true, 0.1f, true, ref deepFor);
            Assert.AreEqual(0.1f, depth, EPS, "walked over while it may be a gap");

            for (float t = 0f; t < 1f; t += 0.1f)
                depth = Crawl.EaseDepth(depth, wall, true, 0.1f, true, ref deepFor);
            Assert.AreEqual(wall, depth, 0.01f, "past the hold: on to it");

            Crawl.EaseDepth(depth, depth, true, 0.1f, true, ref deepFor);
            Assert.AreEqual(0f, deepFor, "near the wall again: the count starts over");
        }

        // ------------------------------------------------------------------ Arrive, Rest

        [Test]
        public void Arrive_Calm_NotAtAWindow_Rests()
        {
            HouseRoachRunner r = Runner(House(window: false), HouseRoachDoing.Run);

            Crawl.Arrive(r, NoBeams, 1f);

            Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
            Assert.IsFalse(r.Scared);
        }

        [Test]
        public void Arrive_FrightenedButOutOfTheLight_CalmsDown()
        {
            HouseRoachRunner r = Runner(House(window: false), HouseRoachDoing.Run);
            r.Scared = true;

            Crawl.Arrive(r, NoBeams, 1f);

            Assert.IsFalse(r.Scared);
            Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
        }

        [Test]
        public void Arrive_StillInTheLight_DashesOnAtOnce()
        {
            Light beam = Beam(new Vector3(3f, 1.5f, -5f), Vector3.forward); // on the south wall's spot at u 3, 1.5 m up
            Assume.That(beam.isActiveAndEnabled, "a light made by an edit mode test counts as live");
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
            r.Scared = true;

            Crawl.Arrive(r, new List<Light> { beam }, 1f);

            Assert.IsTrue(r.Scared);
            Assert.AreEqual(HouseRoachDoing.Run, r.Doing);
            Assert.AreEqual(1f, r.AimUntil, "no turn first");
        }

        [Test]
        public void Arrive_AtItsWindow_GoesInAboutHalfTheTime()
        {
            RoachHouse house = House();
            int inside = 0;
            Random.InitState(42);
            for (int round = 0; round < 200; round++)
            {
                HouseRoachRunner r = Runner(house, HouseRoachDoing.Run);
                r.Window = 0;
                r.T = 0.5f;
                Crawl.Arrive(r, NoBeams, 1f);
                if (r.Doing == HouseRoachDoing.Enter)
                {
                    inside++;
                    Assert.AreEqual(0f, r.T);
                }
                else
                    Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
            }

            Assert.That(inside, Is.InRange(60, 140));
        }

        [Test]
        public void Rest_StandsStill_AWhile_ItsHeadSoonJerking()
        {
            Random.InitState(42);
            int longStops = 0;
            for (int round = 0; round < 300; round++)
            {
                HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
                r.Resume = true;
                r.Velocity = 2f;

                Crawl.Rest(r, 1f);

                Assert.AreEqual(HouseRoachDoing.Wait, r.Doing);
                Assert.IsFalse(r.Resume);
                Assert.AreEqual(0f, r.Velocity);
                Assert.That(r.WaitUntil, Is.InRange(1f + Crawl.STOP_MIN, 1f + Crawl.STOP_LONG));
                Assert.That(r.LookAt, Is.InRange(1f + 0.05f, 1f + Crawl.LOOK_MAX));
                Assert.That(r.Phase, Is.InRange(0f, 50f));
                if (r.WaitUntil > 1f + Crawl.STOP_MAX)
                    longStops++;
            }

            Assert.That(longStops, Is.InRange(25, 100), "about one stop in five is a long one");
        }

        [Test]
        public void Rest_RollsInItsOrder_LongOrNotThenHowLongThenLookThenPhase()
        {
            Random.InitState(5);
            bool longStop = Random.value < Crawl.LONG_STOP;
            float wait = 1f + (longStop ? Random.Range(Crawl.STOP_MAX, Crawl.STOP_LONG) : Random.Range(Crawl.STOP_MIN, Crawl.STOP_MAX));
            float look = 1f + Random.Range(0.05f, Crawl.LOOK_MAX);
            float phase = Random.value * 50f;

            Random.InitState(5);
            HouseRoachRunner r = Runner(House(), HouseRoachDoing.Run);
            Crawl.Rest(r, 1f);

            Assert.AreEqual(wait, r.WaitUntil);
            Assert.AreEqual(look, r.LookAt);
            Assert.AreEqual(phase, r.Phase);
        }

        // ------------------------------------------------------------------ OnWall

        [Test]
        public void OnWall_BellyToTheWall_HeadAlongTheWay()
        {
            Quaternion up = Crawl.OnWall(Vector3.back, Vector3.up);
            AreNear(Vector3.back, up * Vector3.up, 1e-4f);
            AreNear(Vector3.up, up * Vector3.forward, 1e-4f);

            Quaternion along = Crawl.OnWall(Vector3.right, Vector3.forward);
            AreNear(Vector3.right, along * Vector3.up, 1e-4f);
            AreNear(Vector3.forward, along * Vector3.forward, 1e-4f);
        }

        [Test]
        public void OnWall_AWayIntoTheWall_IsLaidOnIt_OrUpWhenThereIsNone()
        {
            AreNear(Vector3.up, Crawl.OnWall(Vector3.back, new Vector3(0f, 1f, -1f)) * Vector3.forward, 1e-4f);
            AreNear(Vector3.up, Crawl.OnWall(Vector3.back, Vector3.back) * Vector3.forward, 1e-4f);
        }
    }
}
