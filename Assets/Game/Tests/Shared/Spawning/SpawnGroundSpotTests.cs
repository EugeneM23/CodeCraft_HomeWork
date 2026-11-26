using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// <see cref="SpawnUseCase"/>'s spots on the ground (the sandbox's tanks and bosses): the area's inset, a spot on a
    /// ground box round a transform (far over the scene), the facing, back down onto the ground, a named copy at a pose.
    /// </summary>
    public sealed class SpawnGroundSpotTests
    {
        private const float EPS = 1e-3f;
        private const float DISTANCE = 20f;
        private const float DROP = 60f;
        private const float LIFT = 0.6f;
        private static readonly Vector3 Far = new(500f, 200f, 500f);

        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _created)
                if (created != null)
                    Object.DestroyImmediate(created);
            _created.Clear();
            Physics.SyncTransforms();
        }

        private Transform Around(Vector3 position, Vector3 forward)
        {
            var go = new GameObject("Around");
            _created.Add(go);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            return go.transform;
        }

        // A flat ground box under the centre, its top 10 m below it.
        private void Ground(Vector3 center)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(ground);
            ground.transform.position = center - Vector3.up * 11f;
            ground.transform.localScale = new Vector3(200f, 2f, 200f);
            Physics.SyncTransforms();
        }

        [Test]
        public void InsetArea_MovesTheCornersInside()
        {
            SpawnUseCase.InsetArea(new Vector2(-40f, -30f), new Vector2(40f, 50f), 4f, out Vector2 min, out Vector2 max);
            Assert.That(min, Is.EqualTo(new Vector2(-36f, -26f)));
            Assert.That(max, Is.EqualTo(new Vector2(36f, 46f)));
        }

        [Test]
        public void TryFindGroundSpot_BehindFirst_OverTheGround()
        {
            Transform around = Around(Far, Vector3.forward);
            Ground(Far);
            Vector2 min = new(Far.x - 500f, Far.z - 500f), max = new(Far.x + 500f, Far.z + 500f);

            Assert.That(SpawnUseCase.TryFindGroundSpot(around, DISTANCE, false, min, max, DROP, LIFT, out Vector3 at, out Vector3 center), Is.True);
            Assert.That(center, Is.EqualTo(Far));
            Assert.That(Vector3.Distance(at, Far + new Vector3(0f, -10f + LIFT, -DISTANCE)), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindGroundSpot_TheFarRingOutside_TakesTheNearOne()
        {
            Transform around = Around(Far, Vector3.forward);
            Ground(Far);
            float edge = DISTANCE * 0.7f;
            Vector2 min = new(Far.x - edge, Far.z - edge), max = new(Far.x + edge, Far.z + edge);

            Assert.That(SpawnUseCase.TryFindGroundSpot(around, DISTANCE, false, min, max, DROP, LIFT, out Vector3 at, out _), Is.True);
            Assert.That(Vector3.Distance(at, Far + new Vector3(0f, -10f + LIFT, -DISTANCE * 0.6f)), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindGroundSpot_FromARandomSide()
        {
            Transform around = Around(Far, Vector3.forward);
            Ground(Far);
            Vector2 min = new(Far.x - 500f, Far.z - 500f), max = new(Far.x + 500f, Far.z + 500f);

            Random.State saved = Random.state;
            Random.InitState(11);
            float start = Random.value * Mathf.PI * 2f;
            Random.InitState(11);
            bool found = SpawnUseCase.TryFindGroundSpot(around, DISTANCE, true, min, max, DROP, LIFT, out Vector3 at, out _);
            Random.state = saved;
            Assert.That(found, Is.True);
            Vector3 expected = Far + new Vector3(Mathf.Cos(start) * DISTANCE, -10f + LIFT, Mathf.Sin(start) * DISTANCE);
            Assert.That(Vector3.Distance(at, expected), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindGroundSpot_NoGround_NoSpot()
        {
            Transform around = Around(Far + Vector3.up * 1000f, Vector3.forward);
            Vector2 min = new(-10000f, -10000f), max = new(10000f, 10000f);
            Assert.That(SpawnUseCase.TryFindGroundSpot(around, DISTANCE, false, min, max, DROP, LIFT, out Vector3 at, out _), Is.False);
            Assert.That(at, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void FacingFlat_TowardTheCentre_OrAlongIt_FlatAlways()
        {
            Transform around = Around(Vector3.zero, Vector3.right);
            Quaternion toward = SpawnUseCase.FacingFlat(true, new Vector3(0f, 5f, -10f), Vector3.zero, around);
            Assert.That(Vector3.Distance(toward * Vector3.forward, Vector3.forward), Is.LessThan(EPS));
            Quaternion along = SpawnUseCase.FacingFlat(false, new Vector3(0f, 5f, -10f), Vector3.zero, around);
            Assert.That(Vector3.Distance(along * Vector3.forward, Vector3.right), Is.LessThan(EPS));
            Quaternion none = SpawnUseCase.FacingFlat(false, Vector3.zero, Vector3.zero, null);
            Assert.That(Vector3.Distance(none * Vector3.forward, Vector3.forward), Is.LessThan(EPS));
            Quaternion onTop = SpawnUseCase.FacingFlat(true, Vector3.up * 3f, Vector3.zero, around);
            Assert.That(Vector3.Distance(onTop * Vector3.forward, Vector3.forward), Is.LessThan(EPS), "degenerate: world forward");
        }

        [Test]
        public void OnGround_TakesTheLiftBack()
        {
            Assert.That(Vector3.Distance(SpawnUseCase.OnGround(new Vector3(1f, 5f, 2f), LIFT), new Vector3(1f, 5f - LIFT, 2f)), Is.LessThan(EPS));
        }

        [Test]
        public void SpawnAt_ANamedCopyAtThePose()
        {
            var prefab = new GameObject("Prefab");
            _created.Add(prefab);
            Quaternion rotation = Quaternion.Euler(0f, 30f, 0f);
            GameObject copy = SpawnUseCase.SpawnAt(prefab, new Vector3(3f, 1f, 4f), rotation, "[Copy]");
            _created.Add(copy);
            Assert.That(copy.name, Is.EqualTo("[Copy]"));
            Assert.That(copy.transform.position, Is.EqualTo(new Vector3(3f, 1f, 4f)));
            Assert.That(Quaternion.Angle(copy.transform.rotation, rotation), Is.LessThan(0.01f));
        }
    }
}
