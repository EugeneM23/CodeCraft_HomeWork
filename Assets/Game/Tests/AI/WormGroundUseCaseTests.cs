using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The worm's ground (<see cref="WormGroundUseCase"/>): only the voxel ground counts as ground, anything standing
    /// over a point covers it but loose debris does not, and a crumb is thrown up out of the ground the way the spray
    /// always threw it.
    /// </summary>
    public sealed class WormGroundUseCaseTests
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

        // A 10 × 1 × 10 m box with its middle at the point.
        private GameObject Box(Vector3 at)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = at;
            box.transform.localScale = new Vector3(10f, 1f, 10f);
            _objects.Add(box);
            Physics.SyncTransforms();
            return box;
        }

        [Test]
        public void TryGetGround_NothingThere_FindsNothing()
        {
            Assert.IsFalse(WormGroundUseCase.TryGetGround(Far, _hits, out Vector3 point));
            Assert.AreEqual(Far, point);
        }

        [Test]
        public void TryGetGround_NotTheVoxelGround_IsPassedThrough()
        {
            Box(Far); // a roof, a tank, debris: not the voxel ground

            Assert.IsFalse(WormGroundUseCase.TryGetGround(Far + Vector3.up * 3f, _hits, out Vector3 point));
            Assert.AreEqual(Far + Vector3.up * 3f, point);
        }

        [Test]
        public void IsCovered_OpenSky_IsNot()
        {
            Assert.IsFalse(WormGroundUseCase.IsCovered(Far, _hits));
        }

        [Test]
        public void IsCovered_HouseOverhead_Is()
        {
            Box(Far + Vector3.up * 3f);

            Assert.IsTrue(WormGroundUseCase.IsCovered(Far, _hits));
        }

        [Test]
        public void IsCovered_TooHighOverhead_IsNot()
        {
            Box(Far + Vector3.up * 8f); // over the 6 m it looks up

            Assert.IsFalse(WormGroundUseCase.IsCovered(Far, _hits));
        }

        [Test]
        public void IsCovered_LooseDebrisOverhead_IsNot()
        {
            Box(Far + Vector3.up * 3f).AddComponent<Rigidbody>();
            Physics.SyncTransforms();

            Assert.IsFalse(WormGroundUseCase.IsCovered(Far, _hits));
        }

        [Test]
        public void IsCovered_KinematicBodyOverhead_Is()
        {
            Box(Far + Vector3.up * 3f).AddComponent<Rigidbody>().isKinematic = true;
            Physics.SyncTransforms();

            Assert.IsTrue(WormGroundUseCase.IsCovered(Far, _hits));
        }

        [Test]
        public void Bite_NoVoxelGround_DoesNothing()
        {
            Assert.DoesNotThrow(() => WormGroundUseCase.Bite(Far, 2f, 10f, 50));
        }

        [Test]
        public void Crumbs_NoVoxelWorld_ThrowsNothing()
        {
            Random.InitState(5);
            float before = Random.value;
            Random.InitState(5);

            WormGroundUseCase.Crumbs(Far, 100, 4f, 9f, 1f);

            Assert.AreEqual(before, Random.value, "no world to throw them into: no crumb is rolled");
        }

        [Test]
        public void RollCrumb_DrawsAsTheSprayAlwaysDid()
        {
            Color32 top = new(60, 90, 30, 255), soil = new(80, 58, 36, 255);
            for (int seed = 0; seed < 20; seed++)
            {
                Random.InitState(seed);
                OriginalCrumb(Far, 2f, 4.2f, 9.1f, top, soil, out Vector3 from0, out Vector3 velocity0, out Color32 c0, out float size0);
                Random.InitState(seed);
                WormGroundUseCase.RollCrumb(Far, 2f, 4.2f, 9.1f, top, soil, out Vector3 from, out Vector3 velocity, out Color32 c,
                    out float size);

                Assert.AreEqual(from0, from);
                Assert.AreEqual(velocity0, velocity);
                Assert.AreEqual(c0, c);
                Assert.AreEqual(size0, size);
            }
        }

        [Test]
        public void RollCrumb_IsThrownUpAndOut_InTheGroundsColours()
        {
            Color32 top = new(60, 90, 30, 255), soil = new(80, 58, 36, 255);
            Random.InitState(11);
            for (int i = 0; i < 200; i++)
            {
                WormGroundUseCase.RollCrumb(Far, 2f, 4f, 9f, top, soil, out Vector3 from, out Vector3 velocity, out Color32 c,
                    out float size);

                Assert.LessOrEqual(new Vector2(from.x - Far.x, from.z - Far.z).magnitude, 2f + 1e-2f, "within the spot");
                Assert.AreEqual(Far.y + 0.05f, from.y, 1e-5f);
                Assert.Greater(velocity.y, 0f, "up");
                Assert.That(velocity.magnitude, Is.InRange(4f - 1e-3f, 9f + 1e-3f));
                Assert.That(size, Is.InRange(0.07f, 0.3f));
                Assert.AreEqual(255, c.a);
                bool topShade = c.g > c.r, soilShade = c.r > c.g;
                Assert.IsTrue(topShade || soilShade, "a shade of the top or of the soil");
            }
        }

        // The spray's crumb as WormPrototype.Crumbs rolled it before the use case.
        private static void OriginalCrumb(Vector3 at, float spread, float minSpeed, float maxSpeed, Color32 top, Color32 soil,
            out Vector3 from, out Vector3 velocity, out Color32 colour, out float size)
        {
            Vector2 disc = Random.insideUnitCircle * spread;
            from = at + new Vector3(disc.x, 0.05f, disc.y);
            Vector3 outward = new Vector3(disc.x, 0f, disc.y) + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 0.6f;
            Vector3 dir = (Vector3.up * Random.Range(1.2f, 2.2f) + outward.normalized * Random.Range(0.3f, 1f)).normalized;
            float speed = Random.Range(minSpeed, maxSpeed);
            bool clod = Random.value < 0.125f;
            Color32 c = Random.value < 0.4f ? top : soil;
            float k = Random.Range(0.8f, 1.15f);
            colour = new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
            velocity = dir * speed;
            size = clod ? Random.Range(0.18f, 0.3f) : Random.Range(0.07f, 0.13f);
        }
    }
}
