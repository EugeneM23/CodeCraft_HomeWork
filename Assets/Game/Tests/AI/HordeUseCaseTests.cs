using System;
using Atomic.Elements;
using Atomic.Entities;
using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The horde's rules (<see cref="HordeUseCase"/>) as plain functions on a small flat grid and simulation: the crush
    /// threshold, the simulation made from the options and the art, the bounds and the lowest ground, the flow field's
    /// schedule, the queue and the spawns (far, asked for, the kept population), the player's vehicle and its hull box,
    /// the death reports and the whole-point damage on the tank. No scene, no game context.
    /// </summary>
    public sealed class HordeUseCaseTests
    {
        private sealed class HudContext : Entity, IGameContext
        {
        }

        private HudContext _hud; // the level whose elite bar the horde reports to (EliteStatusUseCase)

        private HordeNavGrid _grid;
        private HordeFlowField _flow;
        private HordeSimulation _sim;
        private HordeArtConfig _art;
        private GameObject _root;
        private bool _spawnsOffWas;

        [SetUp]
        public void SetUp()
        {
            _hud = new HudContext();
            _spawnsOffWas = SpawnSwitch.Off;
            SpawnSwitch.Off = false;
            _grid = new HordeNavGrid(HordeNavGridSettings.Cover(float2.zero, new float2(40f, 40f), 1f));
            using (var heights = new NativeArray<float>(_grid.CellCount, Allocator.Temp))
                _grid.SetHeights(heights);
            _flow = new HordeFlowField(_grid);
            HordeSettings settings = HordeSettings.Default;
            settings.Speed = 0f; // they stand: the tests place them
            settings.CrawlShare = 1f; // every crawler that may crawl does (SpawnPending's walkers must not)
            _sim = new HordeSimulation(64, _grid, _flow, settings);
            HordeKind crawler = HordeKind.Crawler;
            crawler.Speed = 0f;
            _sim.SetKind(HordeKinds.CRAWLER, crawler);
            _art = ScriptableObject.CreateInstance<HordeArtConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            SpawnSwitch.Off = _spawnsOffWas;
            _flow.Complete();
            _sim.Dispose();
            _flow.Dispose();
            _grid.Dispose();
            UnityEngine.Object.DestroyImmediate(_art);
            if (_root != null)
                UnityEngine.Object.DestroyImmediate(_root);
        }

        // ------------------------------------------------------------------ crush

        [Test]
        public void SyncCrushSpeed_TakesTheVehiclesThreshold_AndNoCrushWithoutOne()
        {
            HordeUseCase.SyncCrushSpeed(_sim, null);
            Assert.AreEqual(HordeUseCase.NO_CRUSH, _sim.Settings.CrushSpeed);

            HordeUseCase.SyncCrushSpeed(_sim, VehicleWithCrush(0.75f));
            Assert.AreEqual(0.75f, _sim.Settings.CrushSpeed);
            Assert.AreEqual(HordeSettings.Default.Radius, _sim.Settings.Radius, "the rest of the settings kept");
        }

        [Test]
        public void SyncCrushSpeed_Unchanged_AllocatesNothing()
        {
            Entity vehicle = VehicleWithCrush(1.25f);
            HordeUseCase.SyncCrushSpeed(_sim, vehicle);

            Assert.That(() => { HordeUseCase.SyncCrushSpeed(_sim, vehicle); }, NoAllocation.Constraint);
            Assert.AreEqual(1.25f, _sim.Settings.CrushSpeed);
        }

        // ------------------------------------------------------------------ simulation

        [Test]
        public void BodyAndReachScale_AreTheArts_OrOne()
        {
            _art.bodyScale = 0f;
            _art.reachScale = -1f;
            Assert.AreEqual(1f, HordeUseCase.BodyScaleOf(_art));
            Assert.AreEqual(1f, HordeUseCase.ReachScaleOf(_art));

            _art.bodyScale = 1.6f;
            _art.reachScale = 1.3f;
            Assert.AreEqual(1.6f, HordeUseCase.BodyScaleOf(_art));
            Assert.AreEqual(1.3f, HordeUseCase.ReachScaleOf(_art));
        }

        [Test]
        public void CreateSimulation_ScalesTheTuningAndKindsByTheArt_AndCompilesTheRulesOnce()
        {
            var options = new HordeOptions { capacity = 16, crawlShare = 0.4f };
            _art.bodyScale = 2f;
            _art.reachScale = 1.5f;
            _art.runClipSpeed = 3f;
            _art.crawlClipSpeed = 1f;
            _art.crawl = new HordeClip { start = 0, count = 4, frameRate = 30f, loop = true };
            HordeSettings plain = options.ToSettings();
            global::AIKit.Crowd.CrowdRuleTable rules = null;

            HordeSimulation sim = HordeUseCase.CreateSimulation(options, _art, _grid, _flow, 5, ref rules);
            try
            {
                HordeSettings s = sim.Settings;
                Assert.AreEqual(16, sim.Capacity);
                Assert.IsNotNull(rules, "the crowd rules compiled");
                Assert.AreEqual(2f, s.BodyScale);
                Assert.AreEqual(3f, s.RunClipSpeed);
                Assert.AreEqual(1f, s.CrawlClipSpeed);
                Assert.AreEqual(0.4f, s.CrawlShare);
                Assert.AreEqual(plain.Radius * 1.5f, s.Radius, 1e-6f);
                Assert.AreEqual(plain.AttackReach * 1.5f, s.AttackReach, 1e-6f);
                Assert.AreEqual(math.min(plain.SeparationRadius * 1.5f, HordeSimulation.HASH_CELL), s.SeparationRadius, 1e-6f);
                Assert.AreEqual(HordeUseCase.NO_CRUSH, s.CrushSpeed);

                HordeKind crawler = sim.GetKind(HordeKinds.CRAWLER);
                Assert.AreEqual(3f * options.Kind(HordeKinds.CRAWLER).RenderScale, crawler.Speed, 1e-5f, "the run clip's root speed");
                Assert.AreEqual(options.Kind(HordeKinds.CRAWLER).Radius * 1.5f, crawler.Radius, 1e-6f);
                HordeKind spitter = sim.GetKind(HordeKinds.SPITTER);
                Assert.AreEqual(options.Kind(HordeKinds.SPITTER).Speed, spitter.Speed, "only the crawler runs at the clip's speed");
                Assert.AreEqual(options.Kind(HordeKinds.SPITTER).Radius * 1.5f, spitter.Radius, 1e-6f);
                Assert.AreEqual(5, sim.MaxVersion(), "slots start at the given generation");
            }
            finally
            {
                sim.Dispose();
            }

            global::AIKit.Crowd.CrowdRuleTable first = rules;
            _art.crawl = default; // no crawl row: nobody crawls, the crawl speed is the run's
            sim = HordeUseCase.CreateSimulation(options, _art, _grid, _flow, 0, ref rules);
            try
            {
                Assert.AreSame(first, rules, "compiled once");
                Assert.AreEqual(0f, sim.Settings.CrawlShare);
                Assert.AreEqual(3f, sim.Settings.CrawlClipSpeed);
            }
            finally
            {
                sim.Dispose();
                rules.Dispose();
            }
        }

        [Test]
        public void WorldBounds_CoverTheGrid_WithAMargin()
        {
            HordeNavGridSettings g = HordeNavGridSettings.Cover(new float2(-10f, -20f), new float2(30f, 20f), 0.5f, 30f, 60f);

            Bounds b = HordeUseCase.WorldBoundsOf(g);

            Assert.AreEqual(10f, b.center.x, 1e-4f);
            Assert.AreEqual(0f, b.center.y, 1e-4f);
            Assert.AreEqual(0f, b.center.z, 1e-4f);
            Assert.AreEqual(44f, b.size.x, 1e-4f);
            Assert.AreEqual(64f, b.size.y, 1e-4f);
            Assert.AreEqual(44f, b.size.z, 1e-4f);
        }

        [Test]
        public void LowestGround_IsTheLowestSampledCell_AndZeroWithNoGround()
        {
            FillHeights(2f);
            _grid.SetHeight(new int2(4, 8), -1.5f);
            _grid.SetHeight(new int2(5, 5), -9f); // not sampled: every fourth cell each way
            Assert.AreEqual(-1.5f, HordeUseCase.LowestGround(_grid));

            FillHeights(HordeNavGrid.NO_GROUND);
            Assert.AreEqual(0f, HordeUseCase.LowestGround(_grid));
        }

        private void FillHeights(float height)
        {
            var heights = new NativeArray<float>(_grid.CellCount, Allocator.Temp);
            try
            {
                for (int i = 0; i < heights.Length; i++)
                    heights[i] = height;
                _grid.SetHeights(heights);
            }
            finally
            {
                heights.Dispose();
            }
        }

        [Test]
        public void TryScheduleFlow_WhenDue_OnlyWhenTheTankMovedOrThereIsNoField()
        {
            HordeTank tank = Tank(new float3(20f, 0f, 20f));
            float timer = 0f;
            int2 cell = HordeUseCase.NO_CELL;

            Assert.IsFalse(HordeUseCase.TryScheduleFlow(_flow, _grid, tank, ref timer, ref cell, 0.1f), "not due yet");
            Assert.AreEqual(0.1f, timer, 1e-6f);
            Assert.IsTrue(HordeUseCase.TryScheduleFlow(_flow, _grid, tank, ref timer, ref cell, 0.15f), "due, no field");
            Assert.AreEqual(0f, timer);
            Assert.IsTrue(math.all(cell == _grid.ClampCell(tank.Center)));
            _flow.Complete();

            Assert.IsFalse(HordeUseCase.TryScheduleFlow(_flow, _grid, tank, ref timer, ref cell, 0.25f), "same cell, same grid");
            Assert.AreEqual(0.25f, timer, 1e-6f, "the timer runs on");
            Assert.IsTrue(HordeUseCase.TryScheduleFlow(_flow, _grid, Tank(new float3(5f, 0f, 5f)), ref timer, ref cell, 0f), "the tank moved");
            _flow.Complete();

            timer = 1f;
            Assert.IsFalse(HordeUseCase.TryScheduleFlow(_flow, _grid, default, ref timer, ref cell, 0.1f), "no tank");
        }

        [Test]
        public void TryScheduleFlow_NotDue_AllocatesNothing()
        {
            HordeTank tank = Tank(new float3(20f, 0f, 20f));
            float timer = 0f;
            int2 cell = HordeUseCase.NO_CELL;

            Assert.That(() => { HordeUseCase.TryScheduleFlow(_flow, _grid, tank, ref timer, ref cell, 0.01f); }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ spawn

        [Test]
        public void CanSpawn_NeedsASimulation_AndSpawnsOn()
        {
            Assert.IsTrue(HordeUseCase.CanSpawn(_sim));
            Assert.IsFalse(HordeUseCase.CanSpawn(null));
            SpawnSwitch.Off = true;
            Assert.IsFalse(HordeUseCase.CanSpawn(_sim), "the debug panel switched every spawn off");
        }

        [Test]
        public void TryQueueSpawn_StopsAtAFullQueue_OrAFullHorde()
        {
            var pending = new HordePendingSpawn[2];
            int count = 0;
            var spawn = new HordePendingSpawn { Position = new Vector3(1f, 2f, 3f), Row = HordeKinds.SPITTER, HealthScale = 2f };

            Assert.IsTrue(HordeUseCase.TryQueueSpawn(pending, ref count, spawn, 0, 10));
            Assert.AreEqual(1, count);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), pending[0].Position);
            Assert.AreEqual(HordeKinds.SPITTER, pending[0].Row);
            Assert.AreEqual(2f, pending[0].HealthScale);

            Assert.IsFalse(HordeUseCase.TryQueueSpawn(pending, ref count, spawn, 10, 10), "the horde is full");
            Assert.AreEqual(1, count);
            Assert.IsTrue(HordeUseCase.TryQueueSpawn(pending, ref count, spawn, 1, 10));
            Assert.IsFalse(HordeUseCase.TryQueueSpawn(pending, ref count, spawn, 2, 10), "the queue is full");
            Assert.AreEqual(2, count);
        }

        [Test]
        public void SpawnPending_PutsThemOnTheGroundFacingTheTank_AndEmptiesTheQueue()
        {
            var pending = new[]
            {
                new HordePendingSpawn { Position = new Vector3(10f, 5f, 10f), Row = HordeKinds.CRAWLER, HealthScale = 1f, DamageScale = 1f },
                new HordePendingSpawn { Position = new Vector3(12f, 3f, 10f), Row = HordeKinds.CRAWLER, HealthScale = 1f, DamageScale = 1f, Walking = true },
                new HordePendingSpawn { Position = new Vector3(15f, 4f, 10f), Row = HordeKinds.CRAWLER, HealthScale = 1f, DamageScale = 1f, Drop = true, Jump = new Vector3(1f, 2f, 0f) },
                new HordePendingSpawn { Position = new Vector3(20f, 0f, 10f), Row = HordeKinds.BRUTE, HealthScale = 1f, DamageScale = 1f }
            };
            int count = pending.Length;
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;

            HordeUseCase.SpawnPending(_sim, _grid, pending, ref count, Tank(new float3(10f, 0f, 20f)), ref elite);

            Assert.AreEqual(0, count, "the queue is empty");
            Assert.AreEqual(4, _sim.AliveCount);
            int climber = SlotAt(10f);
            Assert.AreEqual(0f, _sim.GetTargetPosition(climber).y, 1e-5f, "on the ground under it");
            Assert.AreEqual(0f, _sim.GetHeading(climber), 1e-5f, "facing the tank (+Z)");
            Assert.AreEqual(HordeState.Emerging, _sim.GetState(climber), "out of a burrow");
            Assert.IsTrue(_sim.IsCrawling(climber));
            int walker = SlotAt(12f);
            Assert.AreEqual(HordeState.Walk, _sim.GetState(walker), "a house's stream walks at once");
            Assert.IsFalse(_sim.IsCrawling(walker), "and runs");
            int dropper = SlotAt(15f);
            Assert.AreEqual(HordeState.Dropping, _sim.GetState(dropper));
            Assert.AreEqual(4f, _sim.GetTargetPosition(dropper).y, 1e-5f, "its height kept");
            Assert.AreEqual(SlotAt(20f), elite.Slot, "the big one is on the HUD");
            Assert.AreEqual(1, elite.Count);
            Assert.IsTrue(EliteStatusUseCase.IsAlive(_hud));
        }

        [Test]
        public void SpawnFar_ComesOnTheGround_FarFromTheTank()
        {
            var random = new Unity.Mathematics.Random(1u);
            HordeTank tank = Tank(new float3(20f, 0f, 20f));
            Assert.AreEqual(0, HordeUseCase.SpawnFar(_sim, _grid, _flow, ref random, 5, tank, 0f, 10f), "no field to the tank yet");

            _flow.Schedule(tank.Center, 1f);
            _flow.Complete();
            Assert.AreEqual(5, HordeUseCase.SpawnFar(_sim, _grid, _flow, ref random, 5, tank, 0f, 10f));
            for (int i = 0; i < _sim.HighWater; i++)
                if (_sim.IsSlotLive(i))
                    Assert.GreaterOrEqual(math.distance(_sim.GetTargetPosition(i).xz, tank.Center.xz), 10f);

            Assert.AreEqual(0, HordeUseCase.SpawnFar(_sim, _grid, _flow, ref random, 5, tank, -5f, 10f),
                "every cell is a roof over the lowest ground");
            Assert.AreEqual(3, HordeUseCase.SpawnFar(_sim, _grid, _flow, ref random, 3, default, 0f, 10f), "no tank: anywhere");
        }

        [Test]
        public void KeepPopulation_TopsUpByTheFramesShare_OnlyWithATank()
        {
            var random = new Unity.Mathematics.Random(7u);
            var options = new HordeOptions { spawnsPerFrame = 5, spawnDistance = 5f };
            HordeTank tank = Tank(new float3(20f, 0f, 20f));
            _flow.Schedule(tank.Center, 1f);
            _flow.Complete();

            Assert.AreEqual(0, HordeUseCase.KeepPopulation(_sim, _grid, _flow, ref random, default, 8, 0f, options), "no tank");
            Assert.AreEqual(5, HordeUseCase.KeepPopulation(_sim, _grid, _flow, ref random, tank, 8, 0f, options));
            Assert.AreEqual(3, HordeUseCase.KeepPopulation(_sim, _grid, _flow, ref random, tank, 8, 0f, options));
            Assert.AreEqual(0, HordeUseCase.KeepPopulation(_sim, _grid, _flow, ref random, tank, 8, 0f, options));
            Assert.AreEqual(8, _sim.AliveCount);
        }

        [Test]
        public void KillAll_KillsEveryLiveOne_WithItsDeath()
        {
            for (int i = 0; i < 3; i++)
                _sim.Spawn(new float3(5f + i, 0f, 5f), 0f, HordeKinds.CRAWLER);

            HordeUseCase.KillAll(_sim);

            Assert.AreEqual(0, _sim.AliveCount);
            Assert.AreEqual(3, _sim.Deaths.Length);
        }

        // ------------------------------------------------------------------ the player's vehicle

        [Test]
        public void FindPlayerVehicle_WithoutAGameContext_ThrowsAsTheContextDoes()
        {
            Assume.That(GameContext.TryGetInstance(out _), Is.False, "a scene with a game context is open");

            Assert.Throws<Exception>(() => HordeUseCase.FindPlayerVehicle());
        }

        [Test]
        public void TransformOf_IsTheEntitysTransformValue_OrNone()
        {
            _root = new GameObject("HordeUseCaseTank");
            var vehicle = new Entity();
            Assert.IsNull(HordeUseCase.TransformOf(vehicle));

            vehicle.AddTransform(_root.transform);
            Assert.AreSame(_root.transform, HordeUseCase.TransformOf(vehicle));
        }

        [Test]
        public void MeasureHull_TakesTheSolidColliders_LeavesTriggersAndFarParts()
        {
            _root = new GameObject("HordeUseCaseTank");
            _root.transform.SetPositionAndRotation(new Vector3(5f, 0f, 5f), Quaternion.Euler(0f, 90f, 0f));
            var box = _root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(2f, 2f, 4f);
            var trigger = new GameObject("Trigger").AddComponent<BoxCollider>();
            trigger.transform.SetParent(_root.transform, false);
            trigger.isTrigger = true;
            trigger.size = new Vector3(20f, 20f, 20f);
            var far = new GameObject("Far").AddComponent<BoxCollider>();
            far.transform.SetParent(_root.transform, false);
            far.transform.localPosition = new Vector3(0f, 0f, 30f); // beyond the hull's reach

            HordeUseCase.MeasureHull(new Entity(), _root.transform, out Vector3 center, out Vector3 half);

            AssertNear(new Vector3(0f, 1f, 0f), center);
            AssertNear(new Vector3(1f, 1f, 2f), half);
        }

        [Test]
        public void MeasureHull_TakesTheHullsRenderers_WithoutTheTurret_ElseADefaultBox()
        {
            _root = new GameObject("HordeUseCaseTank");
            var vehicle = new Entity();
            HordeUseCase.MeasureHull(vehicle, _root.transform, out Vector3 center, out Vector3 half);
            AssertNear(Vector3.up, center);
            AssertNear(new Vector3(1.75f, 1f, 3.25f), half);

            GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hull.transform.SetParent(_root.transform, false);
            hull.transform.localPosition = new Vector3(0f, 1f, 0f);
            hull.transform.localScale = new Vector3(2f, 1f, 4f);
            GameObject turret = GameObject.CreatePrimitive(PrimitiveType.Cube);
            turret.transform.SetParent(hull.transform, false);
            turret.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            vehicle.AddHullVisual(hull.transform);
            vehicle.AddTurretVisual(turret.transform);

            HordeUseCase.MeasureHull(vehicle, _root.transform, out center, out half);

            AssertNear(new Vector3(0f, 1f, 0f), center);
            AssertNear(new Vector3(1f, 0.5f, 2f), half);
        }

        [Test]
        public void ReadPose_IsTheHullBoxInTheWorld_AndNoneWithoutARoot()
        {
            Assert.IsFalse(HordeUseCase.ReadPose(default, out HordeTank none));
            Assert.IsFalse(none.Present);
            Assert.AreEqual(quaternion.identity, none.Rotation);

            _root = new GameObject("HordeUseCaseTank");
            _root.transform.SetPositionAndRotation(new Vector3(3f, 0f, 4f), Quaternion.Euler(0f, 90f, 0f));
            var body = _root.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.linearVelocity = new Vector3(0f, 0f, 2f);
            var hull = new HordeTankHull(_root.transform, body, new Vector3(0f, 1f, 1f), new Vector3(1f, 1f, 2f));

            Assert.IsTrue(HordeUseCase.ReadPose(hull, out HordeTank tank));

            Assert.IsTrue(tank.Present);
            AssertNear(_root.transform.TransformPoint(new Vector3(0f, 1f, 1f)), tank.Center);
            AssertNear(new Vector3(1f, 1f, 2f), tank.HalfExtents);
            AssertNear(new Vector3(0f, 0f, 2f), tank.Velocity);
            Assert.That(() => { HordeUseCase.ReadPose(hull, out _); }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ the game

        [Test]
        public void TryRegisterTargets_AndFindDeathFeed_WaitForALevel()
        {
            Assume.That(GameContext.TryGetInstance(out _), Is.False, "a scene with a game context is open");

            Assert.IsFalse(HordeUseCase.TryRegisterTargets(new HordeTargets(_sim), out IEnemyTargets registry, out int id));
            Assert.IsNull(registry);
            Assert.AreEqual(-1, id);
            Assert.IsNull(HordeUseCase.FindDeathFeed());
        }

        [Test]
        public void RowOf_ClampsToTheKindRows()
        {
            Assert.AreEqual(HordeKinds.CRAWLER, HordeUseCase.RowOf(-1));
            Assert.AreEqual(HordeKinds.SPITTER, HordeUseCase.RowOf(HordeKinds.SPITTER));
            Assert.AreEqual(HordeKinds.BRUTE, HordeUseCase.RowOf(HordeKinds.BRUTE));
            Assert.AreEqual(HordeKinds.COUNT - 1, HordeUseCase.RowOf(7));
        }

        [Test]
        public void DeathPoint_IsTheBodysMiddle()
        {
            AssertNear(new Vector3(1f, 2.6f, 3f), HordeUseCase.DeathPoint(new float3(1f, 2f, 3f)));
        }

        [Test]
        public void ReportDeath_TellsTheHordesEvent_TheLevelsFeed_AndTheEliteBar()
        {
            var killed = new Event<Vector3>();
            Vector3 heard = Vector3.zero;
            int heardCount = 0;
            killed.OnEvent += at =>
            {
                heard = at;
                heardCount++;
            };
            var feed = new FakeDeaths();
            HordeEliteTrack elite = HordeEliteTrack.None;
            elite.Hud = _hud;
            var crushed = new HordeDeathEvent { Index = 3, Position = new float3(1f, 0f, 2f), Cause = HordeDeathCause.Crushed, Kind = HordeKinds.CRAWLER };

            HordeUseCase.ReportDeath(killed, feed, crushed, HordeKinds.CRAWLER, new Vector3(1f, 0.6f, 2f), ref elite, _sim);

            Assert.AreEqual(1, heardCount);
            AssertNear(new Vector3(1f, 0.6f, 2f), heard);
            Assert.AreEqual(1, feed.Count);
            Assert.AreEqual(EnemyKind.Crawler, feed.Last.Kind);
            Assert.IsTrue(feed.Last.Crushed);
            Assert.IsFalse(feed.Last.Elite);
            AssertNear(new Vector3(1f, 0f, 2f), feed.Last.Point);

            int brute = _sim.Spawn(new float3(30f, 0f, 30f), 0f, HordeKinds.BRUTE);
            HordeEliteUseCase.Appeared(ref elite, brute, _sim.Version(brute));
            var died = new HordeDeathEvent { Index = brute, Position = new float3(30f, 0f, 30f), Cause = HordeDeathCause.Damaged, Kind = HordeKinds.BRUTE };

            HordeUseCase.ReportDeath(killed, null, died, HordeKinds.BRUTE, Vector3.zero, ref elite, _sim);

            Assert.AreEqual(2, heardCount, "no feed: the event still hears it");
            Assert.AreEqual(-1, elite.Slot, "the HUD's bar dropped");
            Assert.IsFalse(EliteStatusUseCase.IsAlive(_hud));
        }

        [Test]
        public void TryTakeWholeDamage_HitsByWholePoints_KeepsTheRest_AndNothingWithoutATank()
        {
            float owed = 0f;

            Assert.IsTrue(HordeUseCase.TryTakeWholeDamage(ref owed, 0.4f, 0.3f, 2f, true, out int whole));
            Assert.AreEqual(1, whole);
            Assert.AreEqual(0.4f, owed, 1e-5f);
            Assert.IsFalse(HordeUseCase.TryTakeWholeDamage(ref owed, 0.1f, 0f, 1f, true, out whole), "under a point");
            Assert.AreEqual(0, whole);
            Assert.AreEqual(0.5f, owed, 1e-5f);
            Assert.IsTrue(HordeUseCase.TryTakeWholeDamage(ref owed, 2f, 0.6f, 1f, true, out whole));
            Assert.AreEqual(3, whole, "one hit of every whole point");
            Assert.AreEqual(0.1f, owed, 1e-5f);
            Assert.IsFalse(HordeUseCase.TryTakeWholeDamage(ref owed, 5f, 0f, 1f, false, out whole), "no tank");
            Assert.AreEqual(0f, owed, "nothing owed to no one");
        }

        [Test]
        public void TryTakeWholeDamage_AllocatesNothing()
        {
            float owed = 0f;
            Assert.That(() => { HordeUseCase.TryTakeWholeDamage(ref owed, 0.4f, 0.7f, 1f, true, out _); }, NoAllocation.Constraint);
        }

        // ------------------------------------------------------------------ helpers

        private static HordeTank Tank(float3 center) => new()
        {
            Present = true,
            Center = center,
            Rotation = quaternion.identity,
            HalfExtents = new float3(1.5f, 1f, 3f)
        };

        private int SlotAt(float x)
        {
            for (int i = 0; i < _sim.HighWater; i++)
                if (_sim.IsSlotLive(i) && math.abs(_sim.GetTargetPosition(i).x - x) < 1e-3f)
                    return i;
            Assert.Fail($"no monster at x {x}");
            return -1;
        }

        private static Entity VehicleWithCrush(float minSpeed)
        {
            var vehicle = new Entity();
            vehicle.AddBehaviour(new TankCrushBehaviour(null, null, new TankCrushConfig { minSpeed = minSpeed }));
            return vehicle;
        }

        private static void AssertNear(Vector3 expected, Vector3 actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-4f, "x");
            Assert.AreEqual(expected.y, actual.y, 1e-4f, "y");
            Assert.AreEqual(expected.z, actual.z, 1e-4f, "z");
        }

        private sealed class FakeDeaths : IEnemyDeaths
        {
            public int Count;
            public EnemyDeath Last;

            public event Action<EnemyDeath> Died;

            public void Report(in EnemyDeath death)
            {
                Count++;
                Last = death;
                Died?.Invoke(death);
            }
        }
    }
}
