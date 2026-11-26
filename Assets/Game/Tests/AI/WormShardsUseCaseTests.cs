using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The ground the worm breaks (<see cref="WormShardsUseCase"/>): the rift's slabs heave up hinged on their far edge,
    /// the higher side the step; the crater's lip ring and its boulders keep their sizes and counts; nothing heaves up
    /// or lands where a house stands; the pieces sink away.
    /// </summary>
    public sealed class WormShardsUseCaseTests
    {
        // Far from anything a scene open in the editor might hold: no ground there.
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

        private static void AssertNear(Vector3 expected, Vector3 actual, float delta = 1e-4f) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), delta, $"expected {expected}, got {actual}");

        // ---- Along the rift ----

        [Test]
        public void PlanSlab_DrawsAsTheRiftAlwaysDid()
        {
            Vector3 at = new(3f, 1f, -2f), along = new(1f, 0.2f, 2f);
            for (int seed = 0; seed < 10; seed++)
            {
                float side = seed % 2 == 0 ? 1f : -1f;
                Random.InitState(seed);
                // As WormShards.Slab rolled it before the use case.
                Vector3 dir = along.normalized;
                Vector3 across = Vector3.Cross(Vector3.up, dir) * side;
                bool high = side * WormShardsUseCase.HIGH_SIDE > 0f;
                float length = Random.Range(1f, 2.2f) * 1.2f;
                float width = Random.Range(0.7f, 1.4f) * 1.2f;
                float skew = Random.Range(-25f, 25f);
                float tilt = Random.Range(high ? 18f : 8f, high ? 38f : 20f);
                Quaternion flat = Quaternion.LookRotation(Quaternion.AngleAxis(skew, Vector3.up) * dir, Vector3.up);
                Vector3 hinge = at + across * (width * 0.5f + 0.15f) + Vector3.down * (WormShardsUseCase.THICK * 0.5f);
                Vector3 flatCentre = hinge + flat * (Vector3.right * (-side * width * 0.5f));
                Vector3 axis = flat * Vector3.forward;
                Quaternion lifted = Quaternion.AngleAxis(tilt * -side, axis) * flat;

                Random.InitState(seed);
                WormSlab slab = WormShardsUseCase.PlanSlab(at, along, side, 1.2f);

                Assert.AreEqual(across, slab.Across);
                Assert.AreEqual(length, slab.Length);
                Assert.AreEqual(width, slab.Width);
                Assert.AreEqual(flat, slab.Flat);
                Assert.AreEqual(hinge, slab.Hinge);
                Assert.AreEqual(flatCentre, slab.FlatCentre);
                Assert.AreEqual(axis, slab.Axis);
                Assert.AreEqual(lifted, slab.Lifted);
            }
        }

        [Test]
        public void PlanSlab_NoCourse_RunsForward_SizedByScale()
        {
            Random.InitState(2);

            WormSlab slab = WormShardsUseCase.PlanSlab(Vector3.zero, Vector3.zero, -1f, 0.5f);

            Assert.AreEqual(Vector3.left, slab.Across);
            Assert.That(slab.Length, Is.InRange(0.5f, 1.1f));
            Assert.That(slab.Width, Is.InRange(0.35f, 0.7f));
        }

        [Test]
        public void SlabSize_And_ChipSize_AreThinAndTheChipSmaller()
        {
            WormSlab slab = new() { Width = 1f, Length = 2f };

            Assert.AreEqual(new Vector3(1f, WormShardsUseCase.THICK, 2f), WormShardsUseCase.SlabSize(slab));
            AssertNear(new Vector3(0.4f, WormShardsUseCase.THICK, 0.7f), WormShardsUseCase.ChipSize(slab));
        }

        [Test]
        public void HingedCentre_FarEdgeOnTheHinge()
        {
            AssertNear(new Vector3(-1f, 0f, 0f), WormShardsUseCase.HingedCentre(Vector3.zero, Quaternion.identity, 2f, 1f));
            AssertNear(new Vector3(1f, 0f, 0f), WormShardsUseCase.HingedCentre(Vector3.zero, Quaternion.identity, 2f, -1f));
        }

        [Test]
        public void PopRotation_FromFlatToLifted()
        {
            WormSlab slab = new() { Flat = Quaternion.identity, Lifted = Quaternion.Euler(0f, 0f, 30f) };

            Assert.AreEqual(0f, Quaternion.Angle(slab.Flat, WormShardsUseCase.PopRotation(slab, 0f)), 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(slab.Lifted, WormShardsUseCase.PopRotation(slab, 1f)), 1e-3f);
        }

        [Test]
        public void RollChip_NowAndThen()
        {
            Random.InitState(5);
            int chips = 0;
            for (int i = 0; i < 1000; i++)
                if (WormShardsUseCase.RollChip())
                    chips++;

            Assert.That(chips, Is.InRange(200, 400));
        }

        [Test]
        public void ChipPose_DrawsAsTheRiftAlwaysDid()
        {
            WormSlab slab = new()
            {
                Across = Vector3.right, Width = 1.2f, Flat = Quaternion.Euler(0f, 20f, 0f), Axis = Quaternion.Euler(0f, 20f, 0f) * Vector3.forward
            };
            Vector3 at = new(1f, 0f, 1f);
            Random.InitState(4);
            Quaternion expected = Quaternion.AngleAxis(Random.Range(30f, 60f) * -1f, slab.Axis) * slab.Flat *
                                  Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f);

            Random.InitState(4);
            WormShardsUseCase.ChipPose(slab, at, 1f, out Vector3 position, out Quaternion rotation);

            Assert.AreEqual(at + slab.Across * (slab.Width * 0.3f) + Vector3.up * 0.1f, position);
            Assert.AreEqual(expected, rotation);
        }

        [Test]
        public void SinkPosition_SinksEightyCentimetres()
        {
            Vector3 p = new(1f, 2f, 3f);

            Assert.AreEqual(p, WormShardsUseCase.SinkPosition(p, 0f));
            AssertNear(p + Vector3.down * 0.8f, WormShardsUseCase.SinkPosition(p, 1f));
        }

        [Test]
        public void SinkAfterPosition_SinksMetreAndAHalfOverItsTime()
        {
            Vector3 p = new(1f, 2f, 3f);

            Assert.AreEqual(p, WormShardsUseCase.SinkAfterPosition(p, 0f, 3f));
            AssertNear(p + Vector3.down * 0.75f, WormShardsUseCase.SinkAfterPosition(p, 1.5f, 3f));
            AssertNear(p + Vector3.down * 1.5f, WormShardsUseCase.SinkAfterPosition(p, 3f, 3f));
        }

        // ---- The crater ----

        [Test]
        public void LipSlabCount_EightToTwelve_FewerWhenSmaller()
        {
            Random.InitState(7);
            for (int i = 0; i < 50; i++)
            {
                Assert.That(WormShardsUseCase.LipSlabCount(1f), Is.InRange(8, 12));
                Assert.That(WormShardsUseCase.LipSlabCount(0f), Is.InRange(5, 7));
            }
        }

        [Test]
        public void RollRingStart_IsAnAngle()
        {
            Random.InitState(7);
            for (int i = 0; i < 50; i++)
                Assert.That(WormShardsUseCase.RollRingStart(), Is.InRange(0f, 360f));
        }

        [Test]
        public void LipOutward_RoundTheRing_ALittleUneven()
        {
            Random.InitState(3);
            for (int i = 0; i < 10; i++)
            {
                Vector3 outward = WormShardsUseCase.LipOutward(0f, i, 10);
                float expected = i * 36f;
                float angle = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);

                Assert.AreEqual(1f, outward.magnitude, 1e-4f);
                Assert.AreEqual(0f, outward.y, 1e-5f);
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(expected, angle)), 12f + 1e-2f);
            }
        }

        [Test]
        public void TryPlanLip_OpenGround_HingesBeyondTheHole()
        {
            Random.InitState(9);

            Assert.IsTrue(WormShardsUseCase.TryPlanLip(Far, Vector3.forward, 2f, 1f, _hits, out float length, out float width,
                out float tilt, out Vector3 hinge));

            Assert.That(length, Is.InRange(1.4f, 2.8f));
            Assert.That(width, Is.InRange(1f, 1.8f));
            Assert.That(tilt, Is.InRange(35f, 75f));
            Assert.AreEqual(Far.y - 0.15f, hinge.y, 1e-5f);
            Assert.That(hinge.z - Far.z, Is.InRange(2f + length * 0.6f - 1e-2f, 2f + length * 0.9f + 1e-2f));
        }

        [Test]
        public void TryPlanLip_UnderAHouse_Fails()
        {
            Roof(Far);

            Assert.IsFalse(WormShardsUseCase.TryPlanLip(Far, Vector3.forward, 2f, 1f, _hits, out _, out _, out _, out _));
        }

        [Test]
        public void LipFlat_FacesIntoTheHole()
        {
            Random.InitState(1);
            for (int i = 0; i < 20; i++)
                Assert.LessOrEqual(Vector3.Angle(Vector3.back, WormShardsUseCase.LipFlat(Vector3.forward) * Vector3.forward), 15f + 1e-2f);
        }

        [Test]
        public void LipSize_ThickerThanTheRiftsSlabs()
        {
            AssertNear(new Vector3(1f, WormShardsUseCase.THICK * 1.6f * 2f, 3f), WormShardsUseCase.LipSize(1f, 3f, 2f));
        }

        [Test]
        public void LipCentre_HalfItsLengthOffTheHinge()
        {
            AssertNear(new Vector3(0f, 0f, 1.5f), WormShardsUseCase.LipCentre(Vector3.zero, Quaternion.identity, 3f));
        }

        [Test]
        public void LipRaised_ThrownUpByItsTilt_OrCavingIn()
        {
            Quaternion flat = Quaternion.identity;
            Random.InitState(2);

            Quaternion up = WormShardsUseCase.LipRaised(flat, 50f, false);
            Quaternion down = WormShardsUseCase.LipRaised(flat, 50f, true);

            Assert.Greater((up * Vector3.forward).y, 0f, "the inner edge thrown up");
            Assert.Less((down * Vector3.forward).y, 0f, "the inner edge dropped into the hole");
        }

        [Test]
        public void LipSwing_OvershootsAndSettles()
        {
            Quaternion flat = Quaternion.identity, up = Quaternion.Euler(-40f, 0f, 0f);

            Assert.AreEqual(0f, Quaternion.Angle(flat, WormShardsUseCase.LipSwing(flat, up, 0f)), 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(up, WormShardsUseCase.LipSwing(flat, up, 1f)), 1e-2f);
            Assert.Greater(Quaternion.Angle(flat, WormShardsUseCase.LipSwing(flat, up, 0.7f)), 40f, "past it");
        }

        [Test]
        public void Boulders_CountsAndSizes()
        {
            Random.InitState(4);
            for (int i = 0; i < 50; i++)
            {
                Assert.That(WormShardsUseCase.BoulderCount(1f), Is.InRange(6, 9));
                Assert.That(WormShardsUseCase.ThrownCount(1f), Is.InRange(5, 8));
                Assert.That(WormShardsUseCase.BoulderSize(2f), Is.InRange(0.7f, 1.8f));
                Assert.That(WormShardsUseCase.ThrownSize(2f), Is.InRange(0.6f, 1.4f));
                Assert.That(Vector3.Distance(Vector3.zero, WormShardsUseCase.BoulderSpot(Vector3.zero, 2f)), Is.InRange(0f, 2.2f + 1e-4f));
            }
        }

        [Test]
        public void TryLandBoulder_LyingInTheHole_RestsWhereItIs()
        {
            Assert.IsTrue(WormShardsUseCase.TryLandBoulder(Far, 1f, false, _hits, out Vector3 land));

            AssertNear(Far + Vector3.up * 0.3f, land);
        }

        [Test]
        public void TryLandBoulder_Thrown_ComesDownThreeToEightMetresOff()
        {
            Random.InitState(6);

            Assert.IsTrue(WormShardsUseCase.TryLandBoulder(Far, 1f, true, _hits, out Vector3 land));

            Vector3 off = land - Far;
            off.y = 0f;
            Assert.That(off.magnitude, Is.InRange(3f - 1e-2f, 8f + 1e-2f));
        }

        [Test]
        public void TryLandBoulder_IntoAHouse_Fails()
        {
            Roof(Far);

            Assert.IsFalse(WormShardsUseCase.TryLandBoulder(Far, 1f, false, _hits, out _));
        }

        [Test]
        public void RollThrow_WithinItsRanges()
        {
            Random.InitState(8);
            Random.Range(0.7f, 1.2f);
            Random.Range(4f, 9f);
            Quaternion expected = Quaternion.Euler(Random.Range(-400f, 400f), Random.Range(-400f, 400f), 0f);
            Random.InitState(8);

            WormShardsUseCase.RollThrow(out float flight, out float height, out Quaternion spin);

            Assert.That(flight, Is.InRange(0.7f, 1.2f));
            Assert.That(height, Is.InRange(4f, 9f));
            Assert.AreEqual(expected, spin);
        }

        [Test]
        public void ThrowArc_HeightUpAtTheMiddle()
        {
            Vector3 at = Vector3.zero, land = new(0f, 0f, 6f);

            Assert.AreEqual(at, WormShardsUseCase.ThrowArc(at, land, 5f, 0f));
            AssertNear(land, WormShardsUseCase.ThrowArc(at, land, 5f, 1f));
            AssertNear(new Vector3(0f, 5f, 3f), WormShardsUseCase.ThrowArc(at, land, 5f, 0.5f));
        }

        [Test]
        public void Spin_TurnsOnBySpinPerSecond()
        {
            Quaternion rotation = Quaternion.Euler(10f, 0f, 0f), spin = Quaternion.Euler(0f, 30f, 0f);

            Assert.AreEqual(0f, Quaternion.Angle(rotation, WormShardsUseCase.Spin(rotation, spin, 0f)), 1e-3f);
            Assert.AreEqual(0f, Quaternion.Angle(spin * rotation, WormShardsUseCase.Spin(rotation, spin, 1f)), 1e-2f);
        }
    }
}
