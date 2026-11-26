using System.Collections.Generic;
using System.Reflection;
using Game.Voxels;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The debug block's numbers in edit mode. Edit mode calls no OnEnable/OnDestroy of the voxel components, and
    /// VoxelWorld.Instance makes no world outside Play: bodies join the world through Init as in the game, smoke clouds
    /// and the clean-up go through their own (private) Unity methods by reflection. The world's own numbers (debris,
    /// remesh, async) need a VoxelWorld, which only Play makes: here they are checked to stay zero.
    /// </summary>
    public sealed class VoxelDebugStatsUseCaseTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;

        private readonly List<VoxelBody> _bodies = new();
        private readonly List<VoxelSmoke> _smokes = new();
        private Material _material;

        [SetUp]
        public void SetUp()
        {
            Assume.That(VoxelWorld.Bodies.Count, Is.EqualTo(0), "voxel bodies left in the world from elsewhere");
            Assume.That(VoxelSmoke.Active.Count, Is.EqualTo(0), "smoke clouds left from elsewhere");
            _material = new Material(Shader.Find("Hidden/Internal-Colored"));
        }

        [TearDown]
        public void TearDown()
        {
            // Init's Register is undone by OnDestroy, which also frees the body's grid and palette.
            MethodInfo bodyOnDestroy = typeof(VoxelBody).GetMethod("OnDestroy", PrivateInstance);
            foreach (VoxelBody body in _bodies)
            {
                bodyOnDestroy.Invoke(body, null);
                Object.DestroyImmediate(body.gameObject);
            }
            _bodies.Clear();

            MethodInfo smokeOnDisable = typeof(VoxelSmoke).GetMethod("OnDisable", PrivateInstance);
            foreach (VoxelSmoke smoke in _smokes)
            {
                smokeOnDisable.Invoke(smoke, null);
                Object.DestroyImmediate(smoke.gameObject);
            }
            _smokes.Clear();

            if (_material != null)
                Object.DestroyImmediate(_material);
        }

        /// <summary>A body of size whose first `solid` voxels are full, in the world as Init puts it there.</summary>
        private VoxelBody Body(int3 size, int solid, bool loose = false)
        {
            int length = size.x * size.y * size.z;
            var voxels = new NativeArray<byte>(length, Allocator.Persistent);
            for (int i = 0; i < solid && i < length; i++)
                voxels[i] = 1;
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            palette[1] = new Color32(120, 120, 120, 255);
            VoxelBodySettings settings = VoxelBodySettings.Default(0.1f);
            settings.Colliders = false;
            settings.Material = _material;

            var go = new GameObject("DebugStatsBody");
            VoxelBody body = go.AddComponent<VoxelBody>();
            _bodies.Add(body);
            body.Init(size, voxels, palette, settings);
            if (loose)
                go.AddComponent<Rigidbody>().isKinematic = true;
            return body;
        }

        /// <summary>A smoke cloud in VoxelSmoke.Active that drew `cubes` cubes last frame; its grid is never made.</summary>
        private VoxelSmoke Smoke(int cubes)
        {
            var go = new GameObject("DebugStatsSmoke");
            VoxelSmoke smoke = go.AddComponent<VoxelSmoke>();
            _smokes.Add(smoke);
            typeof(VoxelSmoke).GetMethod("OnEnable", PrivateInstance).Invoke(smoke, null);
            typeof(VoxelSmoke).GetProperty(nameof(VoxelSmoke.DrawnCubes)).SetValue(smoke, cubes);
            return smoke;
        }

        private static int WorldObjects() =>
            Object.FindObjectsByType<VoxelWorld>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        [Test]
        public void Read_NothingInTheWorld_AllZero()
        {
            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(default(VoxelDebugStats), stats);
        }

        [Test]
        public void Read_OneBody_CountsItAndItsSolidVoxels()
        {
            VoxelBody body = Body(new int3(4, 3, 2), 24);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.Bodies);
            Assert.AreEqual(24, body.SolidCount);
            Assert.AreEqual(24, stats.Voxels);
            Assert.AreEqual(0, stats.LoosePieces, "no Rigidbody: it stands");
        }

        [Test]
        public void Read_EmptyCellsAreNotVoxels()
        {
            Body(new int3(4, 4, 4), 10);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.Bodies);
            Assert.AreEqual(10, stats.Voxels);
        }

        [Test]
        public void Read_EmptyBody_IsABodyOfNoVoxels()
        {
            Body(new int3(2, 2, 2), 0);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.Bodies);
            Assert.AreEqual(0, stats.Voxels);
        }

        [Test]
        public void Read_ABodyWithARigidbody_IsALoosePiece()
        {
            Body(new int3(2, 2, 2), 8, loose: true);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.LoosePieces);
        }

        [Test]
        public void Read_SeveralBodies_SumTheirVoxels_CountTheLooseOnes()
        {
            Body(new int3(4, 4, 4), 64);
            Body(new int3(2, 2, 2), 5, loose: true);
            Body(new int3(3, 1, 1), 3, loose: true);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(3, stats.Bodies);
            Assert.AreEqual(72, stats.Voxels);
            Assert.AreEqual(2, stats.LoosePieces);
        }

        [Test]
        public void Read_NullBodyInTheList_IsCountedButSkipped()
        {
            Body(new int3(2, 2, 2), 8);
            MethodInfo register = typeof(VoxelWorld).GetMethod("Register", PrivateStatic);
            MethodInfo unregister = typeof(VoxelWorld).GetMethod("Unregister", PrivateStatic);
            register.Invoke(null, new object[] { null });
            try
            {
                VoxelDebugStats stats = default;
                Assert.DoesNotThrow(() => VoxelDebugStatsUseCase.Read(out stats));

                Assert.AreEqual(2, stats.Bodies);
                Assert.AreEqual(8, stats.Voxels);
                Assert.AreEqual(0, stats.LoosePieces);
            }
            finally
            {
                unregister.Invoke(null, new object[] { null });
            }
        }

        [Test]
        public void Read_BodiesButNoWorldOutsidePlay_WorldNumbersStayZero_AndNoWorldIsMade()
        {
            Body(new int3(2, 2, 2), 8);
            int worldsBefore = WorldObjects();

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(worldsBefore, WorldObjects(), "reading makes no VoxelWorld");
            Assert.AreEqual(0, stats.Debris);
            Assert.AreEqual(0, stats.RemeshChunks);
            Assert.AreEqual(0f, stats.RemeshMs);
            Assert.AreEqual(0, stats.AsyncInFlight);
        }

        [Test]
        public void Read_NoBodies_DoesNotMakeAWorld()
        {
            int worldsBefore = WorldObjects();

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats _);

            Assert.AreEqual(worldsBefore, WorldObjects());
        }

        [Test]
        public void Read_SmokeClouds_CountedWithTheirDrawnCubes()
        {
            Smoke(100);
            Smoke(50);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(2, stats.SmokeClouds);
            Assert.AreEqual(150, stats.SmokeCubes);
        }

        [Test]
        public void Read_SmokeThatDrewNothing_IsACloudOfNoCubes()
        {
            Smoke(0);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.SmokeClouds);
            Assert.AreEqual(0, stats.SmokeCubes);
        }

        [Test]
        public void Read_NullSmokeInTheList_IsCountedButSkipped()
        {
            Smoke(40);
            var active = (List<VoxelSmoke>)typeof(VoxelSmoke).GetField("s_active", PrivateStatic).GetValue(null);
            active.Add(null);
            try
            {
                VoxelDebugStats stats = default;
                Assert.DoesNotThrow(() => VoxelDebugStatsUseCase.Read(out stats));

                Assert.AreEqual(2, stats.SmokeClouds);
                Assert.AreEqual(40, stats.SmokeCubes);
            }
            finally
            {
                active.Remove(null);
            }
        }

        [Test]
        public void Read_BodiesAndSmoke_DoNotMix()
        {
            Body(new int3(2, 2, 2), 8);
            Smoke(30);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats stats);

            Assert.AreEqual(1, stats.Bodies);
            Assert.AreEqual(8, stats.Voxels);
            Assert.AreEqual(1, stats.SmokeClouds);
            Assert.AreEqual(30, stats.SmokeCubes);
        }

        [Test]
        public void Read_Twice_GivesTheSameNumbers_NotARunningSum()
        {
            Body(new int3(2, 2, 2), 8, loose: true);
            Smoke(20);

            VoxelDebugStatsUseCase.Read(out VoxelDebugStats first);
            VoxelDebugStatsUseCase.Read(out VoxelDebugStats second);

            Assert.AreEqual(first, second);
        }
    }
}
