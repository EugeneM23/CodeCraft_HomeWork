using System.Collections.Generic;
using Atomic.Elements;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The centipede as an Atomic entity's UseCases: its cubes put together (<see cref="CentipedeLookUseCase.Build"/>,
    /// <see cref="CentipedeLookUseCase.GreaseMap"/>) and taken apart, the feelers' twitch, the body laid out
    /// (<see cref="CentipedeBodyUseCase.LayOut"/>), the head's frame (<see cref="CentipedeBodyUseCase.Walk"/>) and the
    /// body following it (<see cref="CentipedeBodyUseCase.Follow"/>).
    /// </summary>
    public sealed class CentipedeEntityUseCaseTests
    {
        private static readonly Vector3 Origin = new(-4000f, 0f, 4000f);
        private static readonly Vector2 MapMin = new(-10000f, -10000f);
        private static readonly Vector2 MapMax = new(10000f, 10000f);
        private const float SIZE = CentipedeBodyUseCase.SIZE;

        private readonly List<Object> _made = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _made)
                if (o != null)
                    Object.DestroyImmediate(o);
            _made.Clear();
            Physics.SyncTransforms();
        }

        // A centipede's state on a root standing on flat ground at the origin, its cubes built.
        private CentipedeBodyState Centipede()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.transform.position = Origin + Vector3.down * 0.5f;
            ground.transform.localScale = new Vector3(80f, 1f, 80f);
            _made.Add(ground);
            var root = new GameObject("Centipede").transform;
            root.position = Origin + Vector3.up * (CentipedeBodyUseCase.HEIGHT * SIZE);
            root.localScale = Vector3.one * SIZE;
            _made.Add(root.gameObject);
            Physics.SyncTransforms();

            Texture2D grease = CentipedeLookUseCase.GreaseMap();
            _made.Add(grease);
            var c = new CentipedeBodyState { hits = new RaycastHit[24], root = root, forward = Vector3.forward };
            CentipedeLookUseCase.Build(c, grease);
            CentipedeBodyUseCase.LayOut(c.track, root.position, c.forward);
            c.goal = c.head.position;
            return c;
        }

        [Test]
        public void GreaseMap_ASquareOfBlotchyShine()
        {
            Texture2D map = CentipedeLookUseCase.GreaseMap();
            _made.Add(map);
            Assert.AreEqual(CentipedeLookUseCase.GREASE_SIZE, map.width);
            Assert.AreEqual(CentipedeLookUseCase.GREASE_SIZE, map.height);
            Assert.AreEqual(TextureWrapMode.Repeat, map.wrapMode);
            Assert.AreEqual(CentipedeLookUseCase.GreaseAlpha(3, 5), map.GetPixel(3, 5).a, 1f / 255f);
        }

        [Test]
        public void Build_AHeadWithFeelers_EverySegmentWithItsLegsAndLink_ItsMaterialsGoWithIt()
        {
            CentipedeBodyState c = Centipede();

            Assert.AreSame(c.root, c.head.parent);
            Assert.AreEqual(CentipedeBodyUseCase.SEGMENTS, c.segments.Length);
            foreach (CentipedeBoss.Segment s in c.segments)
            {
                Assert.IsNotNull(s.Root);
                Assert.IsNotNull(s.Link);
                Assert.IsNotNull(s.Upper[0]);
                Assert.IsNotNull(s.Lower[1]);
            }
            Assert.AreEqual(2, c.feelers.Count);
            Assert.That(c.materials.Count, Is.EqualTo(7 + CentipedeBodyUseCase.SEGMENTS), "joint, flesh, link, head, legs, fangs, eyes and a plate each");

            CentipedeLookUseCase.Release(c);
            Assert.AreEqual(0, c.materials.Count);
        }

        [Test]
        public void Twitch_TheFeelersTurnAsFeelerTurnsSays()
        {
            CentipedeBodyState c = Centipede();
            CentipedeLookUseCase.Twitch(c, 2.5f);
            CentipedeBoss.Feeler f = c.feelers[1];
            CentipedeLookUseCase.FeelerTurns(2.5f, f.Side, out Quaternion root, out Quaternion tip);
            Assert.That(Quaternion.Angle(root, f.Root.localRotation), Is.LessThan(0.01f));
            Assert.That(Quaternion.Angle(tip, f.Tip.localRotation), Is.LessThan(0.01f));
        }

        [Test]
        public void LayOut_TheTrackStraightBehindTheHead()
        {
            var track = new List<CentipedeBoss.Sample>();
            CentipedeBodyUseCase.LayOut(track, Vector3.zero, Vector3.forward);
            Assert.AreEqual(CentipedeBodyUseCase.SEGMENTS + 3, track.Count);
            Assert.AreEqual(Vector3.zero, track[0].Position);
            Assert.That(Vector3.Distance(track[2].Position, Vector3.back * (2f * CentipedeBodyUseCase.GAP * SIZE)), Is.LessThan(1e-4f));
            Assert.AreEqual(Vector3.up, track[5].Up);
        }

        [Test]
        public void Walk_NoTime_Nothing()
        {
            CentipedeBodyState c = Centipede();
            Vector3 at = c.head.position;
            int samples = c.track.Count;
            CentipedeBodyUseCase.Walk(c, new ReactiveVariable<Vector3>(Vector3.zero), MapMin, MapMax, 1f, 0f);
            Assert.AreEqual(at, c.head.position);
            Assert.AreEqual(samples, c.track.Count);
            Assert.AreNotEqual(Vector3.zero, c.goal, "the goal is not even read");
        }

        [Test]
        public void Walk_TakesTheAgentsGoal_HandsItsUp_AndGoesOnAlongItsTrack()
        {
            CentipedeBodyState c = Centipede();
            Vector3 goal = Origin + Vector3.forward * 30f;
            Vector3 start = c.head.position;

            for (int i = 0; i < 30; i++)
                CentipedeBodyUseCase.Walk(c, new ReactiveVariable<Vector3>(goal), MapMin, MapMax, i / 30f, 1f / 30f);

            Assert.AreEqual(goal, c.goal);
            Assert.AreEqual(c.up, c.agentUp.Value);
            Assert.That(Vector3.Distance(c.head.position, goal), Is.LessThan(Vector3.Distance(start, goal)), "it went towards the goal");
            Assert.That(Vector3.Distance(c.track[0].Position, c.head.position), Is.LessThan(1e-4f), "the newest point is where the head is");
        }

        [Test]
        public void Follow_EachSegmentDownTheTrack_TheFirstAGapBehindTheHead()
        {
            CentipedeBodyState c = Centipede();
            CentipedeBodyUseCase.Follow(c, 0f, 1f / 30f);

            float gap = CentipedeBodyUseCase.GAP * SIZE;
            float first = Vector3.Distance(c.segments[0].Root.position, c.head.position);
            Assert.That(first, Is.EqualTo(gap).Within(CentipedeBodyUseCase.WAVE * SIZE + 0.05f), "one gap behind, give or take the wave");
            Assert.That(c.segments[1].Root.position.z, Is.LessThan(c.segments[0].Root.position.z), "the next one further back");
        }
    }
}
