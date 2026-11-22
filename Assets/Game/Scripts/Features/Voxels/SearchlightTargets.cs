using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The big monsters the tank's searchlight (SandboxAtmosphere) picks out first and from far off, at the edge of
    /// what can be seen (the user): bosses — the spider, the worm while it is out of the ground — put themselves here
    /// while they are about and take themselves off when they go.
    /// </summary>
    public static class SearchlightTargets
    {
        private static readonly List<Transform> s_bosses = new();

        public static IReadOnlyList<Transform> Bosses => s_bosses;

        public static void Add(Transform boss)
        {
            if (boss != null && !s_bosses.Contains(boss))
                s_bosses.Add(boss);
        }

        public static void Remove(Transform boss) => s_bosses.Remove(boss);

        /// <summary>The nearest boss within <paramref name="range"/> m of <paramref name="from"/>, flat.</summary>
        public static bool TryNearest(Vector3 from, float range, out Transform boss)
        {
            boss = null;
            float best = range * range;
            for (int i = s_bosses.Count - 1; i >= 0; i--)
            {
                Transform b = s_bosses[i];
                if (b == null)
                {
                    s_bosses.RemoveAt(i);
                    continue;
                }
                if (!b.gameObject.activeInHierarchy)
                    continue;
                Vector3 d = b.position - from;
                d.y = 0f;
                float d2 = d.sqrMagnitude;
                if (d2 < best)
                {
                    best = d2;
                    boss = b;
                }
            }
            return boss != null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_bosses.Clear();
    }
}
