using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class PondUseCaseTests
    {
        private static readonly Vector3 FarAway = new(5000f, 0f, 5000f);
        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private readonly Collider[] _near = new Collider[256];
        private readonly List<GameObject> _spawned = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null)
                    Object.DestroyImmediate(go);
            _spawned.Clear();
        }

        private void Floor(Vector3 at)
        {
            // A plain box: ground, but not voxel terrain.
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = at + Vector3.down * 0.5f;
            floor.transform.localScale = new Vector3(60f, 1f, 60f);
            _spawned.Add(floor);
            Physics.SyncTransforms();
        }

        [Test]
        public void CollectSpots_TankInTheMiddle_HundredSpotsAlongTheEdges_NearestFirst()
        {
            var spots = new List<PondUseCase.Spot> { new() };
            PondUseCase.CollectSpots(spots, Vector3.zero);
            // 40 - 4 - 8 = 28 m in from the middle; 25 steps of 2 m from -24 to 24 along each of the four edges.
            Assert.That(spots.Count, Is.EqualTo(100));
            Assert.That(PondUseCase.FlatSqrMagnitude(spots[0].Centre), Is.EqualTo(784f).Within(1e-3f));
            foreach (PondUseCase.Spot s in spots)
            {
                bool alongZ = Mathf.Abs(Mathf.Abs(s.Centre.x) - 28f) < 1e-3f;
                bool alongX = Mathf.Abs(Mathf.Abs(s.Centre.z) - 28f) < 1e-3f;
                Assert.That(alongZ || alongX, Is.True);
                Assert.That(s.Size, Is.EqualTo(alongZ ? new Vector2(16f, 24f) : new Vector2(24f, 16f)));
            }
            for (int i = 1; i < spots.Count; i++)
                Assert.That(PondUseCase.FlatSqrMagnitude(spots[i].Centre),
                    Is.GreaterThanOrEqualTo(PondUseCase.FlatSqrMagnitude(spots[i - 1].Centre)));
        }

        [Test]
        public void CollectSpots_TankOnTheWestEdge_DropsTheFifteenSpotsUnderIt()
        {
            var spots = new List<PondUseCase.Spot>();
            Vector3 tank = new(-28f, 0f, 0f);
            PondUseCase.CollectSpots(spots, tank);
            // West edge spots at z = -14..14 are within half their size + 4 m of the tank.
            Assert.That(spots.Count, Is.EqualTo(85));
            foreach (PondUseCase.Spot s in spots)
                Assert.That(Mathf.Abs(s.Centre.x - tank.x) < s.Size.x * 0.5f + 4f && Mathf.Abs(s.Centre.z - tank.z) < s.Size.y * 0.5f + 4f,
                    Is.False);
        }

        [Test]
        public void TryFindOpenSpot_NoSpotsOrNoVoxelGround_FindsNone()
        {
            Assert.That(PondUseCase.TryFindOpenSpot(new List<PondUseCase.Spot>(), _hits, _near, out _, out float groundY), Is.False);
            Assert.That(groundY, Is.EqualTo(0f));

            Floor(FarAway);
            var spots = new List<PondUseCase.Spot> { new() { Centre = FarAway, Size = new Vector2(24f, 16f) } };
            Assert.That(PondUseCase.TryFindOpenSpot(spots, _hits, _near, out _, out _), Is.False);
        }

        [Test]
        public void IsOpenGround_APlainFloorIsNotVoxelGround()
        {
            Floor(FarAway);
            Assert.That(PondUseCase.IsOpenGround(FarAway, new Vector2(24f, 16f), _hits, _near, out _), Is.False);
        }

        [Test]
        public void TryGroundAt_NothingOrAPlainFloor_HasNoGround()
        {
            Assert.That(PondUseCase.TryGroundAt(FarAway, _hits, out float none), Is.False);
            Assert.That(none, Is.EqualTo(float.MinValue));
            Floor(FarAway);
            Assert.That(PondUseCase.TryGroundAt(FarAway, _hits, out _), Is.False);
        }

        [Test]
        public void Dig_WithNoVoxelGround_DoesNothing()
        {
            Floor(FarAway);
            Assert.DoesNotThrow(() => PondUseCase.Dig(FarAway, new Vector2(24f, 16f), _near));
        }

        [Test]
        public void CountBowls_OneEveryFourMetresAlongTheStraightPart()
        {
            // 24 x 16: radius 8, a straight 8 m between the end bowls' middles -> 3 bowls.
            Assert.That(PondUseCase.CountBowls(new Vector2(24f, 16f)), Is.EqualTo(3));
            Assert.That(PondUseCase.CountBowls(new Vector2(16f, 24f)), Is.EqualTo(3));
            Assert.That(PondUseCase.CountBowls(new Vector2(16f, 16f)), Is.EqualTo(1));
            // 40 x 16: 24 m straight -> 7 bowls.
            Assert.That(PondUseCase.CountBowls(new Vector2(40f, 16f)), Is.EqualTo(7));
        }

        [Test]
        public void WaterSize_IsThePondAndTwoMetresOfBankAllRound()
        {
            Assert.That(PondUseCase.WaterSize(new Vector2(24f, 16f)), Is.EqualTo(new Vector2(28f, 20f)));
        }

        [Test]
        public void PickDrizzle_AFewRingsOnlyWhileItRains()
        {
            Assert.That(PondUseCase.PickDrizzle(true), Is.EqualTo(0.4f));
            Assert.That(PondUseCase.PickDrizzle(false), Is.EqualTo(0f));
        }

        [Test]
        public void TryAimAtLevel_WhereTheRayCrossesTheLevelAhead()
        {
            var down = new Ray(new Vector3(1f, 10f, 2f), new Vector3(0f, -1f, 1f));
            Assert.That(PondUseCase.TryAimAtLevel(down, 0f, out Vector3 p), Is.True);
            Assert.That(Vector3.Distance(p, new Vector3(1f, 0f, 12f)), Is.LessThan(1e-3f));
            // The level behind it, or a ray along it: no.
            Assert.That(PondUseCase.TryAimAtLevel(down, 20f, out _), Is.False);
            Assert.That(PondUseCase.TryAimAtLevel(new Ray(Vector3.zero, Vector3.forward), 0f, out _), Is.False);
        }

        [Test]
        public void FlatSqrMagnitude_IgnoresHeight()
        {
            Assert.That(PondUseCase.FlatSqrMagnitude(new Vector3(3f, 100f, 4f)), Is.EqualTo(25f));
        }
    }
}
