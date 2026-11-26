using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The worm's rift (<see cref="WormCrackUseCase"/>): it opens 30 m off the player inside the map, runs at the player
    /// at its speed winding a little and stops 8 m short, jumps jaggedly, branches off at an angle, and heaves nothing up
    /// where a house stands. The holes it bursts out of and dives into spawn voxel bodies and are not run here.
    /// </summary>
    public sealed class WormCrackUseCaseTests
    {
        // Far from anything a scene open in the editor might hold.
        private static readonly Vector3 Far = new(-5000f, 0f, -5000f);

        private readonly List<GameObject> _objects = new();
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private Random.State _random;

        [SetUp]
        public void SetUp() => _random = Random.state;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                Object.DestroyImmediate(gameObject);
            _objects.Clear();
            Random.state = _random;
        }

        // A wide roof 3 m over the point: everything round it is covered.
        private void Roof(Vector3 at)
        {
            GameObject roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.position = at + Vector3.up * 3f;
            roof.transform.localScale = new Vector3(40f, 1f, 40f);
            _objects.Add(roof);
            Physics.SyncTransforms();
        }

        private static int Shards() => Object.FindObjectsByType<WormShards>(FindObjectsSortMode.None).Length;

        // ---- Where it opens ----

        [Test]
        public void StartCandidate_IsStartDistanceOff_OnTheGround()
        {
            Vector3 p = WormCrackUseCase.StartCandidate(Far, 0.3f, 5);

            Assert.AreEqual(WormCrackUseCase.START_DISTANCE, Vector3.Distance(Far, p), 1e-2f);
            Assert.AreEqual(Far.y, p.y);
        }

        [Test]
        public void StartCandidate_SixteenSpotsRound()
        {
            Vector3 first = WormCrackUseCase.StartCandidate(Vector3.zero, 0f, 0);
            Vector3 fourth = WormCrackUseCase.StartCandidate(Vector3.zero, 0f, 4);

            Assert.AreEqual(90f, Vector3.Angle(first, fourth), 1e-3f);
        }

        [Test]
        public void IsInsideMap_EdgesIn_BeyondOut()
        {
            Vector2 min = new(-10f, -20f), max = new(10f, 20f);

            Assert.IsTrue(WormCrackUseCase.IsInsideMap(new Vector3(0f, 5f, 0f), min, max));
            Assert.IsTrue(WormCrackUseCase.IsInsideMap(new Vector3(10f, 0f, -20f), min, max));
            Assert.IsFalse(WormCrackUseCase.IsInsideMap(new Vector3(10.1f, 0f, 0f), min, max));
            Assert.IsFalse(WormCrackUseCase.IsInsideMap(new Vector3(-10.1f, 0f, 0f), min, max));
            Assert.IsFalse(WormCrackUseCase.IsInsideMap(new Vector3(0f, 0f, 20.1f), min, max));
            Assert.IsFalse(WormCrackUseCase.IsInsideMap(new Vector3(0f, 0f, -20.1f), min, max));
        }

        [Test]
        public void TryPickStart_NoGround_Fails()
        {
            Assert.IsFalse(WormCrackUseCase.TryPickStart(Far, new Vector2(-10000f, -10000f), new Vector2(10000f, 10000f), _hits,
                out Vector3 start));
            Assert.AreEqual(Vector3.zero, start);
        }

        [Test]
        public void TryPickStart_AllOffTheMap_Fails()
        {
            Assert.IsFalse(WormCrackUseCase.TryPickStart(Far, new Vector2(-1f, -1f), new Vector2(1f, 1f), _hits, out _));
        }

        // ---- How it runs ----

        [Test]
        public void RollPhase_IsWithinItsWinding()
        {
            Random.InitState(3);
            for (int i = 0; i < 50; i++)
                Assert.That(WormCrackUseCase.RollPhase(), Is.InRange(0f, 10f));
        }

        [Test]
        public void TryAdvance_FarTarget_RunsAtItsSpeed_WindingWithinItsWiggle()
        {
            Vector3 line = Vector3.zero;
            float travelled = 1f;
            Vector3 target = new(0f, 3f, 100f);

            Assert.IsTrue(WormCrackUseCase.TryAdvance(ref line, ref travelled, target, 2f, 0.1f, out Vector3 along,
                out Vector3 side, out Vector3 wound));

            float step = WormCrackUseCase.CRACK_SPEED * 0.1f;
            Assert.AreEqual(new Vector3(0f, 0f, step), line);
            Assert.AreEqual(1f + step, travelled, 1e-6f);
            Assert.AreEqual(Vector3.forward, along);
            Assert.AreEqual(Vector3.right, side);
            Assert.AreEqual(line.z, wound.z, 1e-6f);
            Assert.AreEqual(Mathf.Sin(travelled * 0.55f + 2f) * WormCrackUseCase.CRACK_WIGGLE, wound.x, 1e-5f);
        }

        [Test]
        public void TryAdvance_WithinEruptDistance_Stops()
        {
            Vector3 line = Vector3.zero;
            float travelled = 4f;
            Vector3 target = new(0f, 20f, WormCrackUseCase.ERUPT_DISTANCE); // its height does not count

            Assert.IsFalse(WormCrackUseCase.TryAdvance(ref line, ref travelled, target, 0f, 0.1f, out _, out _, out _));
            Assert.AreEqual(Vector3.zero, line);
            Assert.AreEqual(4f, travelled);
        }

        [Test]
        public void Jag_JumpsToASideWithinJag()
        {
            Random.InitState(9);
            for (int i = 0; i < 50; i++)
            {
                Vector3 jag = WormCrackUseCase.Jag(Far, Vector3.right);

                Assert.AreEqual(Far.z, jag.z);
                Assert.LessOrEqual(Mathf.Abs(jag.x - Far.x), WormCrackUseCase.JAG + 1e-3f);
            }
        }

        [Test]
        public void CourseDirection_IsFlat_OrTheFallbackWhenTooShort()
        {
            Assert.AreEqual(Vector3.forward, WormCrackUseCase.CourseDirection(Vector3.zero, new Vector3(0f, 5f, 2f), Vector3.left));
            Assert.AreEqual(Vector3.left, WormCrackUseCase.CourseDirection(Vector3.zero, new Vector3(0.001f, 5f, 0f), Vector3.left));
        }

        [Test]
        public void GlowIntensity_FlickersBetweenItsBounds()
        {
            for (float t = 0f; t < 5f; t += 0.13f)
                Assert.That(WormCrackUseCase.GlowIntensity(t), Is.InRange(9f * 0.6f - 1e-4f, 9f * 1.2f + 1e-4f));
        }

        [Test]
        public void GlowOutIntensity_FlaresThenDies()
        {
            Assert.AreEqual(40f, WormCrackUseCase.GlowOutIntensity(0f));
            Assert.AreEqual(20f, WormCrackUseCase.GlowOutIntensity(0.5f), 1e-5f);
            Assert.AreEqual(0f, WormCrackUseCase.GlowOutIntensity(1f));
        }

        // ---- Its bites ----

        [Test]
        public void SlitBites_OneEverySlitStep_OneAtLeast()
        {
            Assert.AreEqual(1, WormCrackUseCase.SlitBites(Far, Far));
            Assert.AreEqual(5, WormCrackUseCase.SlitBites(Far, Far + Vector3.forward * 2.2f));
        }

        [Test]
        public void Slit_NoVoxelGround_DoesNothing()
        {
            Assert.DoesNotThrow(() => WormCrackUseCase.Slit(Far, Far + Vector3.forward * 2f));
        }

        [Test]
        public void BranchHeading_TurnsOff30To65Degrees_OnTheGround()
        {
            Random.InitState(4);
            for (int i = 0; i < 50; i++)
            {
                Vector3 heading = WormCrackUseCase.BranchHeading(Vector3.forward);

                Assert.AreEqual(0f, heading.y, 1e-6f);
                Assert.That(Vector3.Angle(Vector3.forward, heading), Is.InRange(30f - 1e-3f, 65f + 1e-3f));
            }
        }

        [Test]
        public void BiteStep_UnderAHouse_HeavesNothing_SidesStillTakeTurns()
        {
            Roof(Far);
            int before = Shards();
            float slabSide = 1f;
            Random.InitState(2);

            for (int i = 0; i < 30; i++)
                WormCrackUseCase.BiteStep(Far, Far + Vector3.forward * 0.45f, Vector3.forward, ref slabSide, _hits);

            Assert.AreEqual(before, Shards());
            Assert.AreEqual(1f, Mathf.Abs(slabSide));
        }

        [Test]
        public void Branch_UnderAHouse_HeavesNothing()
        {
            Roof(Far);
            int before = Shards();
            Random.InitState(6);

            for (int i = 0; i < 10; i++)
                WormCrackUseCase.Branch(Far, Vector3.forward, _hits);

            Assert.AreEqual(before, Shards());
        }

        // ---- The burst ----

        [Test]
        public void BurstSplit_IsRoundTheHoleWithinTheBurst()
        {
            Random.InitState(8);
            for (int i = 0; i < 50; i++)
            {
                Vector3 split = WormCrackUseCase.BurstSplit(Far);

                Assert.AreEqual(Far.y, split.y, 1e-4f);
                Assert.That(Vector3.Distance(Far, split), Is.InRange(0.8f - 1e-3f, WormCrackUseCase.BURST_RADIUS + 1e-3f));
            }
        }

        [Test]
        public void SplitAround_UnderAHouse_HeavesNothing()
        {
            Roof(Far);
            int before = Shards();
            Random.InitState(1);

            for (int i = 0; i < 10; i++)
                WormCrackUseCase.SplitAround(Far);

            Assert.AreEqual(before, Shards());
        }

        [Test]
        public void BurstOpen_And_Land_NoVoxelGround_DoNothing()
        {
            int before = Shards();

            WormCrackUseCase.BurstOpen(Far);
            WormCrackUseCase.Land(Far);

            Assert.AreEqual(before, Shards());
        }
    }
}
