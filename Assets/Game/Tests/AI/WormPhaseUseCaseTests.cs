using System.Collections;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The worm's phases as its tick runs them (<see cref="WormPhaseUseCase"/>): an unknown phase is refused, a phase
    /// takes one step a tick and is done when it ends, the rift's dying light steps beside it, and nothing runs once
    /// both are over.
    /// </summary>
    public sealed class WormPhaseUseCaseTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => _root = new GameObject("Worm");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_root);

        private WormState Worm() => new() { hits = new RaycastHit[16], root = _root.transform };

        // A phase of n steps that counts them.
        private static IEnumerator Steps(int n, int[] taken)
        {
            for (int i = 0; i < n; i++)
            {
                taken[0]++;
                yield return null;
            }
        }

        [Test]
        public void Begin_NoSuchPhase_False_NothingRuns()
        {
            WormState w = Worm();
            Assert.IsFalse(WormPhaseUseCase.Begin(w, "Sing"));
            Assert.IsNull(w.phase);
        }

        [Test]
        public void Step_APhaseTakesAStepATick_AndIsDoneWhenItEnds()
        {
            WormState w = Worm();
            var taken = new int[1];
            w.phase = Steps(3, taken);
            w.phaseState = global::AIKit.PhaseState.Running;

            WormPhaseUseCase.Step(w, 0.02f);
            Assert.AreEqual(1, taken[0]);
            Assert.AreEqual(0.02f, w.dt, "the tick's time is the steps' frame time");
            WormPhaseUseCase.Step(w, 0.02f);
            WormPhaseUseCase.Step(w, 0.02f);
            Assert.AreEqual(3, taken[0]);
            Assert.AreEqual(global::AIKit.PhaseState.Running, w.phaseState, "its last step still ran");

            WormPhaseUseCase.Step(w, 0.02f);
            Assert.AreEqual(global::AIKit.PhaseState.Done, w.phaseState);
            Assert.IsNull(w.phase);
        }

        [Test]
        public void Step_NotTwiceInTheFrameItWasBegunIn()
        {
            WormState w = Worm();
            var taken = new int[1];
            w.phase = Steps(3, taken);
            w.phaseFrame = Time.frameCount;

            WormPhaseUseCase.Step(w, 0.02f);
            Assert.AreEqual(0, taken[0], "its first step ran when it was begun");
        }

        [Test]
        public void Step_TheDyingLightStepsBesideThePhase_AndIsDroppedWhenOver()
        {
            WormState w = Worm();
            var taken = new int[1];
            w.glowOut = Steps(1, taken);

            WormPhaseUseCase.Step(w, 0.02f);
            Assert.AreEqual(1, taken[0]);
            WormPhaseUseCase.Step(w, 0.02f);
            Assert.IsNull(w.glowOut);
            Assert.IsNull(w.phase);
        }

        [Test]
        public void Release_TakesItsBodyAndLightOffTheSearchlight()
        {
            WormState w = Worm();
            w.body = new GameObject("Body").transform;
            w.body.SetParent(_root.transform);
            SearchlightTargets.Add(w.body);

            WormPhaseUseCase.Release(w);

            foreach (Transform t in SearchlightTargets.Bosses)
                Assert.AreNotSame(w.body, t);
        }
    }
}
