using NUnit.Framework;
using UnityEngine;
using Stain = Game.TankBloodUseCase.LocalStain;

namespace Game.Tests
{
    public sealed class TankBloodUseCaseTests
    {
        private static Stain Splat(float x, float radius = 0.1f, bool clots = false) =>
            new() { Local = new Vector3(x, 0f, 0f), Radius = radius, Clots = clots };

        private static Stain Squash(float x, float z, float amount = 0.5f) =>
            new() { Local = new Vector3(x, 0f, z), Radius = 0.5f, Track = true, Amount = amount };

        [Test]
        public void ToLocal_KeepsTheStainAndTakesThePoint()
        {
            var shared = new TankBloodStains.Stain { Point = Vector3.one, Radius = 0.3f, Clots = true, Track = true, Amount = 0.7f, Slime = true };
            Stain local = TankBloodUseCase.ToLocal(shared, new Vector3(1f, 2f, 3f));

            Assert.That(local.Local, Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(local.Radius, Is.EqualTo(0.3f));
            Assert.That(local.Clots && local.Track && local.Slime, Is.True);
            Assert.That(local.Amount, Is.EqualTo(0.7f));
        }

        [TestCase(0, 3)]
        [TestCase(11, 3)]
        [TestCase(12, 4)]
        [TestCase(60, 8)]
        [TestCase(1000, 8)]
        public void StepBudget_GrowsWithTheBacklogUpToTheCap(int waiting, int expected) =>
            Assert.That(TankBloodUseCase.StepBudget(waiting), Is.EqualTo(expected));

        [Test]
        public void Enqueue_NearSplatJoinsTheWaitingOne()
        {
            var queue = new Stain[8];
            int head = 0, count = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0f, 0.1f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0.1f, 0.12f, clots: true));

            Assert.That(count, Is.EqualTo(1));
            Assert.That(queue[0].Radius, Is.EqualTo(0.12f * 1.08f).Within(1e-6f));
            Assert.That(queue[0].Clots, Is.True);
        }

        [Test]
        public void Enqueue_MergedRadiusIsCapped()
        {
            var queue = new Stain[8];
            int head = 0, count = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0f, 0.19f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0f, 0.19f));

            Assert.That(queue[0].Radius, Is.EqualTo(TankBloodUseCase.MAX_MERGED_RADIUS));
        }

        [Test]
        public void Enqueue_FarSplatQueues()
        {
            var queue = new Stain[8];
            int head = 0, count = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(1f));

            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void Enqueue_SquashesUnderOneTrackJoin_OtherSideQueues()
        {
            var queue = new Stain[8];
            int head = 0, count = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(1f, 0f, 0.5f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(1f, 0.5f, 0.3f));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(queue[0].Amount, Is.EqualTo(0.6f).Within(1e-6f));

            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(-1f, 0f));
            Assert.That(count, Is.EqualTo(2));
        }

        [Test]
        public void Enqueue_FullQueueDropsTheOldest()
        {
            var queue = new Stain[2];
            int head = 0, count = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(0f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(1f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Splat(2f));

            Assert.That(count, Is.EqualTo(2));
            Assert.That(queue[head].Local.x, Is.EqualTo(1f));
        }

        [Test]
        public void TryDequeue_TakesOldestAndStopsAtTheTrackLimit()
        {
            var queue = new Stain[8];
            int head = 0, count = 0, tracks = 0;
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(1f, 0f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(-1f, 0f));
            TankBloodUseCase.Enqueue(queue, ref head, ref count, Squash(1f, 5f));

            Assert.That(TankBloodUseCase.TryDequeue(queue, ref head, ref count, ref tracks, out Stain a), Is.True);
            Assert.That(a.Local.x, Is.EqualTo(1f));
            Assert.That(TankBloodUseCase.TryDequeue(queue, ref head, ref count, ref tracks, out _), Is.True);
            Assert.That(TankBloodUseCase.TryDequeue(queue, ref head, ref count, ref tracks, out _), Is.False);
            Assert.That(count, Is.EqualTo(1));
            Assert.That(tracks, Is.EqualTo(TankBloodUseCase.TRACK_STAINS_PER_STEP));
        }

        [Test]
        public void TryDequeue_EmptyQueueGivesNothing()
        {
            var queue = new Stain[4];
            int head = 0, count = 0, tracks = 0;
            Assert.That(TankBloodUseCase.TryDequeue(queue, ref head, ref count, ref tracks, out _), Is.False);
        }

        [TestCase("TrackLeft", true)]
        [TestCase("Track", true)]
        [TestCase("Turret", false)]
        [TestCase(null, false)]
        public void IsTrackPart_ByParentName(string name, bool expected) =>
            Assert.That(TankBloodUseCase.IsTrackPart(name), Is.EqualTo(expected));

        [Test]
        public void PickBlood_IsOneOfTheReds()
        {
            for (int i = 0; i < 20; i++)
                Assert.That(TankBloodUseCase.Blood, Contains.Item(TankBloodUseCase.PickBlood()));
        }

        [Test]
        public void Reaches_InsideTheSphereOnly()
        {
            Assert.That(TankBloodUseCase.Reaches(0.25f, 0.5f), Is.True);
            Assert.That(TankBloodUseCase.Reaches(0.26f, 0.5f), Is.False);
        }

        [Test]
        public void MarchStep_IsEightTenthsOfTheRadiusTowardTheMiddle()
        {
            Vector3 step = TankBloodUseCase.MarchStep(new Vector3(2f, 0f, 0f), Vector3.zero, 0.5f);
            Assert.That(step.x, Is.EqualTo(-0.4f).Within(1e-6f));
            Assert.That(TankBloodUseCase.MarchStep(Vector3.zero, Vector3.zero, 0.5f), Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Corner_WalksTheEightCorners()
        {
            var box = new Bounds(Vector3.zero, new Vector3(2f, 4f, 6f));
            Assert.That(TankBloodUseCase.Corner(box, 0), Is.EqualTo(new Vector3(-1f, -2f, -3f)));
            Assert.That(TankBloodUseCase.Corner(box, 7), Is.EqualTo(new Vector3(1f, 2f, 3f)));
            Assert.That(TankBloodUseCase.Corner(box, 1), Is.EqualTo(new Vector3(1f, -2f, -3f)));
        }

        [Test]
        public void Grow_FirstPointStartsTheBox_NextGrowIt()
        {
            var box = new Bounds(new Vector3(9f, 9f, 9f), Vector3.one);
            bool any = false;
            TankBloodUseCase.Grow(ref box, ref any, Vector3.zero);
            Assert.That(any, Is.True);
            Assert.That(box.size, Is.EqualTo(Vector3.zero));
            TankBloodUseCase.Grow(ref box, ref any, new Vector3(2f, 0f, 0f));
            Assert.That(box.size.x, Is.EqualTo(2f));
        }

        [Test]
        public void Pad_AddsTheCatchPadOnEverySide()
        {
            Bounds padded = TankBloodUseCase.Pad(new Bounds(Vector3.zero, Vector3.one));
            Assert.That(padded.size.x, Is.EqualTo(1f + TankBloodUseCase.CATCH_PAD * 2f).Within(1e-6f));
        }
    }
}
