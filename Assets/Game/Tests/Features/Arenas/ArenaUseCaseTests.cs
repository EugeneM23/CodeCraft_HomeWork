using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>The arena service's rules as pure functions: build on Start, seeds, burrow picks, loose pieces, the entry.</summary>
    public sealed class ArenaUseCaseTests
    {
        private readonly List<Object> _objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = _objects.Count - 1; i >= 0; i--)
                if (_objects[i] != null)
                    Object.DestroyImmediate(_objects[i]);
            _objects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _objects.Add(obj);
            return obj;
        }

        [Test]
        public void CanBuildOnStart_OnlyAloneAskedUnbuiltWithAnArenaOne()
        {
            ArenaDefinition definition = Track(ScriptableObject.CreateInstance<ArenaDefinition>());
            ArenaChapter chapter = Track(ScriptableObject.CreateInstance<ArenaChapter>());
            chapter.Configure(default, new[] { definition });
            ArenaChapter empty = Track(ScriptableObject.CreateInstance<ArenaChapter>());

            Assert.IsTrue(ArenaUseCase.CanBuildOnStart(false, true, false, chapter));
            Assert.IsFalse(ArenaUseCase.CanBuildOnStart(true, true, false, chapter), "a run builds itself");
            Assert.IsFalse(ArenaUseCase.CanBuildOnStart(false, false, false, chapter), "not asked");
            Assert.IsFalse(ArenaUseCase.CanBuildOnStart(false, true, true, chapter), "built already");
            Assert.IsFalse(ArenaUseCase.CanBuildOnStart(false, true, false, null), "no chapter");
            Assert.IsFalse(ArenaUseCase.CanBuildOnStart(false, true, false, empty), "no arena 1");
        }

        [Test]
        public void StartSeed_TheGivenOne_OrANewNonNegativeOne()
        {
            Assert.AreEqual(77, ArenaUseCase.StartSeed(77));
            Assert.AreEqual(-5, ArenaUseCase.StartSeed(-5));
            Assert.GreaterOrEqual(ArenaUseCase.StartSeed(0), 0);
        }

        [Test]
        public void BurrowRandom_SameSeedSameSequence()
        {
            System.Random a = ArenaUseCase.BurrowRandom(42);
            System.Random b = ArenaUseCase.BurrowRandom(42);
            var reference = new System.Random(42 ^ 0x5bd1e995);
            for (int i = 0; i < 10; i++)
            {
                int expected = reference.Next(1000);
                Assert.AreEqual(expected, a.Next(1000));
                Assert.AreEqual(expected, b.Next(1000));
            }
        }

        [Test]
        public void LooseArea_ThePlanWithItsMargin()
        {
            var plan = new Bounds(new Vector3(10f, 8f, -20f), new Vector3(60f, 20f, 60f));
            Bounds area = ArenaUseCase.LooseArea(plan);
            float grow = ArenaPlan.MARGIN * 2f + 10f;
            Assert.AreEqual(plan.center, area.center);
            Assert.AreEqual(60f + grow, area.size.x, 1e-4f);
            Assert.AreEqual(40f, area.size.y, 1e-4f);
            Assert.AreEqual(60f + grow, area.size.z, 1e-4f);
        }

        [Test]
        public void IsLooseInArea_RootBodiesInTheArea_NotTheTanksNorChildren()
        {
            var area = new Bounds(Vector3.zero, new Vector3(20f, 20f, 20f));
            Assert.IsFalse(ArenaUseCase.IsLooseInArea(null, null, area), "no body");

            VoxelBody inside = Track(new GameObject("Inside")).AddComponent<VoxelBody>();
            Assert.IsTrue(ArenaUseCase.IsLooseInArea(inside, null, area));

            GameObject far = Track(new GameObject("Far"));
            far.transform.position = new Vector3(100f, 0f, 0f);
            Assert.IsFalse(ArenaUseCase.IsLooseInArea(far.AddComponent<VoxelBody>(), null, area), "out of the area");

            GameObject parent = Track(new GameObject("Parent"));
            var child = new GameObject("Child");
            child.transform.SetParent(parent.transform, false);
            Assert.IsFalse(ArenaUseCase.IsLooseInArea(child.AddComponent<VoxelBody>(), null, area), "a part of something");

            GameObject tank = Track(new GameObject("Tank"));
            var tankBody = tank.AddComponent<Rigidbody>();
            tankBody.isKinematic = true;
            Assert.IsFalse(ArenaUseCase.IsLooseInArea(tank.AddComponent<VoxelBody>(), tankBody, area), "the tank's own");
        }

        [Test]
        public void PickBurrow_AtRandomAmongThoseFarFromTheTank()
        {
            var points = new List<Vector3>
            {
                new(5f, 0f, 0f), new(20f, 0f, 0f), new(0f, 80f, 10f), new(-30f, 0f, 0f), new(0f, 0f, 16f),
            };
            int[] far = { 1, 3, 4 };
            for (int seed = 1; seed <= 20; seed++)
            {
                var random = new System.Random(seed);
                var reference = new System.Random(seed);
                Assert.IsTrue(ArenaUseCase.PickBurrow(points, Vector3.zero, random, out int burrow));
                Assert.AreEqual(far[reference.Next(far.Length)], burrow, $"seed {seed}");
                Assert.AreEqual(reference.Next(), random.Next(), "one draw per pick");
            }
        }

        [Test]
        public void PickBurrow_NoneFarEnough_NoDraw()
        {
            var points = new List<Vector3> { new(5f, 0f, 0f), new(0f, 50f, 10f) };
            var random = new System.Random(3);
            var reference = new System.Random(3);
            Assert.IsFalse(ArenaUseCase.PickBurrow(points, Vector3.zero, random, out int burrow));
            Assert.AreEqual(-1, burrow);
            Assert.AreEqual(reference.Next(), random.Next(), "the random is left as it was");
        }

        [Test]
        public void EntryPose_OverTheEntryFacingNorth()
        {
            ArenaUseCase.EntryPose(new Vector3(3f, 1f, -7f), out Vector3 at, out Quaternion facing);
            Assert.Less(Vector3.Distance(new Vector3(3f, 1.6f, -7f), at), 1e-5f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, facing), 1e-3f);
        }

        [Test]
        public void FlatDistanceSq_IgnoresHeight()
        {
            Assert.AreEqual(25f, ArenaUseCase.FlatDistanceSq(new Vector3(3f, 100f, 4f), Vector3.zero), 1e-6f);
            Assert.AreEqual(0f, ArenaUseCase.FlatDistanceSq(new Vector3(1f, 2f, 3f), new Vector3(1f, -9f, 3f)));
        }
    }
}
