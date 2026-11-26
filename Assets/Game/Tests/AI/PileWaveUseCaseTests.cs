using AIKit.Crowd;
using Game.Horde;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>A wave of the pile-up scene (<see cref="PileWaveUseCase"/>): its look, body, heap, simulation, pouring and counts.</summary>
    public sealed class PileWaveUseCaseTests
    {
        private HordeArtConfig _art;
        private HordeArtConfig _far;
        private GameObject _target;

        [SetUp]
        public void SetUp()
        {
            _art = ScriptableObject.CreateInstance<HordeArtConfig>();
            _far = ScriptableObject.CreateInstance<HordeArtConfig>();
            _target = new GameObject("target");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_art);
            Object.DestroyImmediate(_far);
            Object.DestroyImmediate(_target);
        }

        [Test]
        public void LookOf_TheWavesOwnArt_ElseTheScenes()
        {
            var wave = new ZombiePileWall.Wave();
            Assert.AreSame(_art, PileWaveUseCase.LookOf(wave, _art));
            wave.art = _far;
            Assert.AreSame(_far, PileWaveUseCase.LookOf(wave, _art));
        }

        [Test]
        public void FarLook_OnlyWithItsMeshAndMaterial()
        {
            var wave = new ZombiePileWall.Wave { farArt = _far };
            Assert.IsFalse(PileWaveUseCase.HasFarLook(wave), "no mesh, no material");
            Assert.AreSame(_art, PileWaveUseCase.FarLookOf(wave, _art), "the near look, only shadowless");

            var mesh = new Mesh();
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _far.mesh = mesh;
            _far.material = material;
            Assert.IsTrue(PileWaveUseCase.HasFarLook(wave));
            Assert.AreSame(_far, PileWaveUseCase.FarLookOf(wave, _art));
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
        }

        [Test]
        public void NearDistance_TheWavesFarDistance_WithAFarLook_ElseTheShadowReach()
        {
            var wave = new ZombiePileWall.Wave { farDistance = 20f };
            Assert.AreEqual(25f, PileWaveUseCase.NearDistance(wave, 25f));

            var mesh = new Mesh();
            var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
            _far.mesh = mesh;
            _far.material = material;
            wave.farArt = _far;
            Assert.AreEqual(20f, PileWaveUseCase.NearDistance(wave, 25f));
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
        }

        [Test]
        public void TargetOf_TheTargetsPosition_ElseThirtyMetresAhead()
        {
            var wave = new ZombiePileWall.Wave();
            Assert.AreEqual(new float3(0f, 0f, 30f), PileWaveUseCase.TargetOf(wave));
            _target.transform.position = new Vector3(-20f, 0f, 110f);
            wave.target = _target.transform;
            Assert.AreEqual(new float3(-20f, 0f, 110f), PileWaveUseCase.TargetOf(wave));
        }

        [Test]
        public void KindOf_TheWavesBody_ItsRadiusScaledByTheArtsReach()
        {
            _art.reachScale = 2f;
            var wave = new ZombiePileWall.Wave { renderScale = 0.7f, speed = 6f, radius = 0.28f, health = 12f, weave = 0.4f };

            HordeKind kind = PileWaveUseCase.KindOf(wave, _art, 1.15f);

            Assert.AreEqual(0.7f, kind.RenderScale);
            Assert.AreEqual(6f, kind.Speed);
            Assert.AreEqual(0.56f, kind.Radius, 1e-6f);
            Assert.AreEqual(12f, kind.Health);
            Assert.AreEqual(0.4f, kind.Weave);
            Assert.AreEqual(0f, kind.ClimbSpeed, "the heap is theirs to climb, no wall climbing of their own");
        }

        [Test]
        public void KindOf_WithNoSpeed_RunsAtTheClipsPaceTimesTheSurge()
        {
            _art.runClipSpeed = 3f;
            var wave = new ZombiePileWall.Wave();

            HordeKind kind = PileWaveUseCase.KindOf(wave, _art, 1.15f);

            HordeKind crawler = HordeKind.Crawler;
            Assert.AreEqual(3f * crawler.RenderScale * 1.15f, kind.Speed, 1e-5f);
            Assert.AreEqual(crawler.Radius, kind.Radius, 1e-6f);
            Assert.AreEqual(crawler.Health, kind.Health);
        }

        [Test]
        public void SettingsOf_TheCrowdOfTheBody()
        {
            _art.reachScale = 2f;
            _art.bodyScale = 1.5f;
            _art.runClipSpeed = 4f;
            var wave = new ZombiePileWall.Wave();
            HordeKind kind = PileWaveUseCase.KindOf(wave, _art, 1f);

            HordeSettings s = PileWaveUseCase.SettingsOf(wave, _art, kind);

            Assert.AreEqual(kind.Speed, s.Speed);
            Assert.AreEqual(kind.Radius, s.Radius);
            Assert.IsFalse(s.HullSlots);
            Assert.AreEqual(math.min(kind.Radius * 2.6f, HordeSimulation.HASH_CELL), s.SeparationRadius, 1e-6f);
            Assert.AreEqual(1.5f, s.BodyScale);
            Assert.AreEqual(4f, s.RunClipSpeed);
            Assert.AreEqual(4f, s.CrawlClipSpeed, "no crawl clip pace: the run's");
            Assert.AreEqual(HordeSettings.Default.AttackReach * 2f, s.AttackReach, 1e-6f);
            Assert.AreEqual(12, s.MaxNeighbours);
            Assert.IsTrue(s.StraightWhenClear);

            wave.separation = 0.9f;
            Assert.AreEqual(0.9f, PileWaveUseCase.SettingsOf(wave, _art, kind).SeparationRadius, 1e-6f);
        }

        [Test]
        public void PileOf_TheDefaultHeap_WhereTheWaveSetsNothing()
        {
            HordePileSettings pile = PileWaveUseCase.PileOf(new ZombiePileWall.Wave());
            HordePileSettings d = HordePileSettings.Default;

            Assert.AreEqual(d.LayerHeight, pile.LayerHeight);
            Assert.AreEqual(d.RampRun, pile.RampRun);
            Assert.AreEqual(d.ScaleSpeed, pile.ScaleSpeed);
            Assert.IsFalse(pile.Swarm);
            Assert.IsFalse(pile.GoalHeap);
        }

        [Test]
        public void PileOf_TheWavesHeap()
        {
            var wave = new ZombiePileWall.Wave
            {
                layerHeight = 0.7f, bodiesPerSquareMetre = 2.4f, swarm = true, heapAtTarget = true, rampRun = 1f, scaleReach = 1.5f,
                tryTime = 0.2f, heapCell = 1f, scaleSpeed = 4.5f
            };

            HordePileSettings pile = PileWaveUseCase.PileOf(wave);

            Assert.AreEqual(0.7f, pile.LayerHeight);
            Assert.AreEqual(2.4f, pile.BodiesPerSquareMetre);
            Assert.IsTrue(pile.Swarm);
            Assert.IsTrue(pile.GoalHeap);
            Assert.AreEqual(1f, pile.RampRun);
            Assert.AreEqual(1.5f, pile.ScaleReach);
            Assert.AreEqual(0.2f, pile.TryTime);
            Assert.AreEqual(1f, pile.CellSize);
            Assert.AreEqual(4.5f, pile.ScaleSpeed);
            Assert.AreEqual(4.5f, pile.CrestSpeed);
        }

        [Test]
        public void BoundsOf_TheMap_FiveUnderToThirtyOver()
        {
            Bounds b = PileWaveUseCase.BoundsOf(new Vector2(-70f, -75f), new Vector2(70f, 150f));

            Assert.AreEqual(new Vector3(-70f, -5f, -75f), b.min);
            Assert.AreEqual(new Vector3(70f, 30f, 150f), b.max);
        }

        [Test]
        public void TankOf_AMetreOverTheTarget_ItsSize_ElseATanks()
        {
            _target.transform.position = new Vector3(-20f, 0f, 30f);
            var wave = new ZombiePileWall.Wave { target = _target.transform };

            HordeTank tank = PileWaveUseCase.TankOf(wave);

            Assert.IsTrue(tank.Present);
            Assert.AreEqual(new float3(-20f, 1f, 30f), tank.Center);
            Assert.AreEqual(new float3(1.5f, 1f, 1.5f), tank.HalfExtents);

            wave.targetSize = new Vector3(0.3f, 1f, 0.3f);
            Assert.AreEqual(new float3(0.3f, 1f, 0.3f), PileWaveUseCase.TankOf(wave).HalfExtents);
        }

        [Test]
        public void SmoothFps_EasesTowardThisFrame_AndHoldsOnAZeroFrame()
        {
            Assert.AreEqual(math.lerp(60f, 100f, 0.05f), PileWaveUseCase.SmoothFps(60f, 0.01f), 1e-4f);
            Assert.AreEqual(60f, PileWaveUseCase.SmoothFps(60f, 0f));
        }

        [Test]
        public void Build_ASimulationWithRoomForTheWave_AndItsHeapOn()
        {
            using HordeNavGrid grid = FlatGrid();
            using CrowdRuleTable rules = HordePileRules.Compile();
            var wave = new ZombiePileWall.Wave { count = 100, target = _target.transform };

            PileWaveUseCase.Build(wave, 0, _art, 1.15f, grid, rules);
            try
            {
                Assert.AreEqual(100 + 64, wave.Sim.Capacity);
                Assert.IsTrue(wave.Sim.PileEnabled);
                Assert.IsTrue(wave.Sim.Settings.StraightWhenClear);
                Assert.IsNotNull(wave.Flow);
            }
            finally
            {
                Dispose(wave);
            }
        }

        [Test]
        public void Pour_AtItsRate_UpToItsCount_AndRestart_PoursAgain()
        {
            using HordeNavGrid grid = FlatGrid();
            using CrowdRuleTable rules = HordePileRules.Compile();
            _target.transform.position = new Vector3(20f, 0f, 35f);
            var wave = new ZombiePileWall.Wave
            {
                count = 8, spawnRate = 55f, spawnCenter = new Vector3(20f, 0f, 10f), spawnSize = new Vector2(6f, 6f), target = _target.transform
            };
            PileWaveUseCase.Build(wave, 0, _art, 1f, grid, rules);
            var random = new Unity.Mathematics.Random(7);
            try
            {
                PileWaveUseCase.Pour(wave, grid, ref random, 0.1f); // 5.5 due
                Assert.AreEqual(5, wave.Spawned);
                Assert.AreEqual(0.5f, wave.SpawnDebt, 1e-4f);
                Assert.AreEqual(5, wave.Sim.AliveCount);

                PileWaveUseCase.Pour(wave, grid, ref random, 0.1f);
                Assert.AreEqual(8, wave.Spawned, "never more than its count");

                PileWaveUseCase.Restart(wave);
                Assert.AreEqual(0, wave.Spawned);
                Assert.AreEqual(0f, wave.SpawnDebt);
                Assert.AreEqual(0, wave.Sim.AliveCount);
            }
            finally
            {
                Dispose(wave);
            }
        }

        [Test]
        public void Step_PoursAndRunsTheNextStep_WithoutAllocating()
        {
            using HordeNavGrid grid = FlatGrid();
            using CrowdRuleTable rules = HordePileRules.Compile();
            _target.transform.position = new Vector3(20f, 0f, 35f);
            var wave = new ZombiePileWall.Wave
            {
                count = 10, spawnRate = 100f, spawnCenter = new Vector3(20f, 0f, 10f), spawnSize = new Vector2(6f, 6f), target = _target.transform
            };
            PileWaveUseCase.Build(wave, 0, _art, 1f, grid, rules);
            var random = new Unity.Mathematics.Random(7);
            try
            {
                PileWaveUseCase.Step(wave, grid, ref random, 0.05f, null);
                wave.Sim.Complete();
                Assert.AreEqual(5, wave.Spawned);
                Assert.AreEqual(5, wave.Sim.AliveCount);

                PileWaveUseCase.Step(wave, grid, ref random, 0.05f, null); // the last five: the wave is in
                wave.Sim.Complete();
                Assert.AreEqual(10, wave.Spawned);
                Assert.That(() =>
                {
                    PileWaveUseCase.Step(wave, grid, ref random, 0.05f, null);
                    wave.Sim.Complete();
                }, NoAllocation.Constraint);
            }
            finally
            {
                Dispose(wave);
            }
        }

        [Test]
        public void CountPhases_OnTheGround_AndDonePastTheWall_AndDescribed()
        {
            using HordeNavGrid grid = FlatGrid();
            using CrowdRuleTable rules = HordePileRules.Compile();
            _target.transform.position = new Vector3(20f, 0f, 35f);
            var wave = new ZombiePileWall.Wave { name = "Test wave", count = 4, target = _target.transform };
            PileWaveUseCase.Build(wave, 0, _art, 1f, grid, rules);
            try
            {
                wave.Sim.Spawn(new float3(20f, 0f, 10f), 0f);
                wave.Sim.Spawn(new float3(21f, 0f, 10f), 0f);
                wave.Sim.Spawn(new float3(20f, 0f, 30f), 0f);

                PileWaveUseCase.CountPhases(wave.Sim, PileWaveUseCase.TargetOf(wave), 20f, out int ground, out int climb, out int pinned,
                    out int scale, out int over, out int done);

                Assert.AreEqual(2, ground);
                Assert.AreEqual(1, done, "past the wall (and its metre)");
                Assert.AreEqual(0, climb + pinned + scale + over);

                string text = PileWaveUseCase.DescribeCounters(new[] { wave }, 60f, 20f);
                StringAssert.StartsWith("60 fps\n", text);
                StringAssert.Contains("Test wave: 3/4   ground 2   on heap 0   in heap 0   up wall 0   over 0   done 1", text);
                StringAssert.EndsWith("R waves again   1-6 views   H hide", text);
            }
            finally
            {
                Dispose(wave);
            }
        }

        /// <summary>A flat 40 × 40 m grid, 1 m cells, ground at 0.</summary>
        private static HordeNavGrid FlatGrid()
        {
            var grid = new HordeNavGrid(HordeNavGridSettings.Cover(float2.zero, new float2(40f, 40f), 1f));
            using var heights = new NativeArray<float>(40 * 40, Allocator.Temp);
            grid.SetHeights(heights);
            return grid;
        }

        private static void Dispose(ZombiePileWall.Wave wave)
        {
            wave.Sim?.Dispose();
            wave.Flow?.Dispose();
        }
    }
}
