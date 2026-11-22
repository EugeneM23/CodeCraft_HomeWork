using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Something the crews heard (the user): a house's whisper and its red window, crows cawing or going up. If the player's
    /// tank or an ally with a searchlight (TankLamps) is in earshot, every searchlight swings to it for a few seconds -
    /// one tank hears it, all of them look. Monsters and the player's shots come first; the latest cue wins.
    /// </summary>
    public static class SearchlightCues
    {
        private const float HEAR = 30f;     // m a tank hears a cue from

        private static readonly List<Transform> s_ears = new();
        private static Vector3 s_point;
        private static Transform s_follow;
        private static float s_until = -1f;

        /// <summary>A tank with a searchlight that hears cues too (the player's always does).</summary>
        public static void AddEar(Transform tank)
        {
            if (tank != null && !s_ears.Contains(tank))
                s_ears.Add(tank);
        }

        public static void RemoveEar(Transform tank) => s_ears.Remove(tank);

        /// <summary>The allies with searchlights (SandboxAlarm listens round them too).</summary>
        public static IReadOnlyList<Transform> Ears => s_ears;

        /// <summary>
        /// A cue at <paramref name="at"/> (following <paramref name="follow"/> while it lives - a crow in flight) for
        /// <paramref name="seconds"/>. False: no tank heard it.
        /// </summary>
        public static bool Notice(Vector3 at, float seconds, Transform follow = null)
        {
            if (!Heard(at))
                return false;
            s_point = at;
            s_follow = follow;
            s_until = Time.time + seconds;
            return true;
        }

        public static bool TryCurrent(out Vector3 point)
        {
            point = s_follow != null ? s_follow.position : s_point;
            return Time.time < s_until;
        }

        private static bool Heard(Vector3 at)
        {
            Transform player = SandboxAtmosphere.PlayerBody();
            if (player != null && Near(player.position, at))
                return true;
            for (int i = s_ears.Count - 1; i >= 0; i--)
            {
                if (s_ears[i] == null)
                {
                    s_ears.RemoveAt(i);
                    continue;
                }
                if (Near(s_ears[i].position, at))
                    return true;
            }
            return false;
        }

        private static bool Near(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return (a - b).sqrMagnitude < HEAR * HEAR;
        }
    }
}
