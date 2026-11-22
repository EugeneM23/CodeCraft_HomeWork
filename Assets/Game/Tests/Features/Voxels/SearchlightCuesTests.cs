using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Cues the crews hear. EditMode has no GameContext, so no player's tank: only the ears added here hear. Time does not
    /// run in EditMode, so the tests give cues a long life and never wait for one to expire.
    /// </summary>
    public sealed class SearchlightCuesTests
    {
        private const float LONG = 1000f;   // s: a cue that outlives the test

        // Far from the origin, out of reach of anything else in the test scene.
        private static readonly Vector3 Base = new(5000f, 0f, 5000f);

        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            // Expire whatever cue a test left: an ear right at the spot hears a cue that is already over.
            Transform ear = Make("ExpireEar", Base);
            SearchlightCues.AddEar(ear);
            SearchlightCues.Notice(Base, -1f);
            foreach (GameObject go in _objects)
            {
                if (go == null)
                    continue;
                SearchlightCues.RemoveEar(go.transform);
                Object.DestroyImmediate(go);
            }
            _objects.Clear();
        }

        private Transform Make(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            _objects.Add(go);
            return go.transform;
        }

        private Transform Ear(Vector3 at)
        {
            Transform ear = Make("Ear", at);
            SearchlightCues.AddEar(ear);
            return ear;
        }

        [Test]
        public void AddEar_ListsTheTankOnce_AndRemoveEarTakesItOff()
        {
            Transform ear = Make("Ear", Base);
            SearchlightCues.AddEar(ear);
            int before = SearchlightCues.Ears.Count;
            SearchlightCues.AddEar(ear);
            SearchlightCues.AddEar(null);

            Assert.AreEqual(before, SearchlightCues.Ears.Count, "a second add and a null add change nothing");
            int count = 0;
            foreach (Transform t in SearchlightCues.Ears)
                if (t == ear)
                    count++;
            Assert.AreEqual(1, count, "added once, even when added twice");

            SearchlightCues.RemoveEar(ear);
            CollectionAssert.DoesNotContain(SearchlightCues.Ears, ear);
        }

        [Test]
        public void Notice_WithinThirtyMetresOfAnEar_IsHeard_AndBecomesTheCue()
        {
            Ear(Base);
            Vector3 at = Base + new Vector3(20f, 15f, 20f);   // 28.3 m flat: height does not count

            Assert.IsTrue(SearchlightCues.Notice(at, LONG));
            Assert.IsTrue(SearchlightCues.TryCurrent(out Vector3 point));
            Assert.AreEqual(at, point);
        }

        [Test]
        public void Notice_NobodyInEarshot_IsNotHeard_AndKeepsNoCue()
        {
            Ear(Base);
            Vector3 heard = Base + new Vector3(5f, 0f, 0f);
            Assert.IsTrue(SearchlightCues.Notice(heard, LONG));

            Assert.IsFalse(SearchlightCues.Notice(Base + new Vector3(31f, 0f, 0f), LONG), "31 m from the only ear");
            Assert.IsTrue(SearchlightCues.TryCurrent(out Vector3 point));
            Assert.AreEqual(heard, point, "the unheard cue did not replace the heard one");
        }

        [Test]
        public void Notice_AfterTheEarIsRemoved_IsNotHeard()
        {
            Transform ear = Ear(Base);
            SearchlightCues.RemoveEar(ear);

            Assert.IsFalse(SearchlightCues.Notice(Base, LONG));
        }

        [Test]
        public void Notice_AfterTheEarIsDestroyed_IsNotHeard_AndTheDeadEarIsDropped()
        {
            Transform ear = Ear(Base);
            Object.DestroyImmediate(ear.gameObject);

            Assert.IsFalse(SearchlightCues.Notice(Base, LONG));
            foreach (Transform t in SearchlightCues.Ears)
                Assert.IsTrue(t != null, "a destroyed ear is pruned");
        }

        [Test]
        public void TryCurrent_FollowsTheTransformWhileItLives_ThenFallsBackToThePoint()
        {
            Ear(Base);
            Vector3 at = Base + new Vector3(3f, 0f, 3f);
            Transform crow = Make("Crow", at);

            Assert.IsTrue(SearchlightCues.Notice(at, LONG, crow));
            crow.position = Base + new Vector3(10f, 8f, -4f);
            Assert.IsTrue(SearchlightCues.TryCurrent(out Vector3 point));
            Assert.AreEqual(crow.position, point, "the cue follows the crow in flight");

            Object.DestroyImmediate(crow.gameObject);
            Assert.IsTrue(SearchlightCues.TryCurrent(out point));
            Assert.AreEqual(at, point, "the crow is gone: the cue stays where it was noticed");
        }

        [Test]
        public void Notice_TheLatestHeardCueWins()
        {
            Ear(Base);
            Vector3 first = Base + new Vector3(1f, 0f, 0f);
            Vector3 second = Base + new Vector3(0f, 0f, 2f);

            Assert.IsTrue(SearchlightCues.Notice(first, LONG));
            Assert.IsTrue(SearchlightCues.Notice(second, LONG));
            Assert.IsTrue(SearchlightCues.TryCurrent(out Vector3 point));
            Assert.AreEqual(second, point);
        }
    }
}
