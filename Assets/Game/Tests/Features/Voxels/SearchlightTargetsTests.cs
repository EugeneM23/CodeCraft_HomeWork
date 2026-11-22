using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The bosses the searchlight picks out first: the nearest one in range, flat, live and active.</summary>
    public sealed class SearchlightTargetsTests
    {
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _objects)
            {
                if (go == null)
                    continue;
                SearchlightTargets.Remove(go.transform);
                Object.DestroyImmediate(go);
            }
            _objects.Clear();
        }

        private Transform Boss(Vector3 at)
        {
            var go = new GameObject("Boss");
            go.transform.position = at;
            _objects.Add(go);
            SearchlightTargets.Add(go.transform);
            return go.transform;
        }

        [Test]
        public void TryNearest_PicksTheNearestByFlatDistance_HeightDoesNotCount()
        {
            Transform low = Boss(new Vector3(10f, 0f, 0f));
            Transform high = Boss(new Vector3(0f, 50f, 6f));   // 6 m flat, 50 m up
            Boss(new Vector3(-20f, 0f, 0f));

            Assert.IsTrue(SearchlightTargets.TryNearest(Vector3.zero, 100f, out Transform boss));
            Assert.AreSame(high, boss);
            Assert.AreNotSame(low, boss);
        }

        [Test]
        public void TryNearest_NoBossWithinRange_IsFalse()
        {
            Boss(new Vector3(40f, 0f, 0f));

            Assert.IsFalse(SearchlightTargets.TryNearest(Vector3.zero, 30f, out Transform boss));
            Assert.IsNull(boss);
        }

        [Test]
        public void TryNearest_SkipsAnInactiveBoss()
        {
            Transform hidden = Boss(new Vector3(2f, 0f, 0f));
            Transform shown = Boss(new Vector3(8f, 0f, 0f));
            hidden.gameObject.SetActive(false);

            Assert.IsTrue(SearchlightTargets.TryNearest(Vector3.zero, 30f, out Transform boss));
            Assert.AreSame(shown, boss);
        }

        [Test]
        public void TryNearest_SkipsADestroyedBoss_AndPrunesIt()
        {
            Transform dead = Boss(new Vector3(2f, 0f, 0f));
            Transform live = Boss(new Vector3(8f, 0f, 0f));
            Object.DestroyImmediate(dead.gameObject);

            Assert.IsTrue(SearchlightTargets.TryNearest(Vector3.zero, 30f, out Transform boss));
            Assert.AreSame(live, boss);
            foreach (Transform t in SearchlightTargets.Bosses)
                Assert.IsTrue(t != null, "the destroyed boss is dropped from the list");
        }

        [Test]
        public void Add_ListsABossOnce_AndRemoveTakesItOff()
        {
            Transform boss = Boss(new Vector3(1f, 0f, 1f));
            SearchlightTargets.Add(boss);
            SearchlightTargets.Add(null);

            int count = 0;
            foreach (Transform t in SearchlightTargets.Bosses)
                if (t == boss)
                    count++;
            Assert.AreEqual(1, count);

            SearchlightTargets.Remove(boss);
            Assert.IsFalse(SearchlightTargets.TryNearest(boss.position, 5f, out _));
        }
    }
}
