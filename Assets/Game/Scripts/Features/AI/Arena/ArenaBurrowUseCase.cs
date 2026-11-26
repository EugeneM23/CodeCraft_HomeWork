using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The rules of an arena's burrows: which burrow a monster comes out of (far from the tank for the waves, near a
    /// point for the summoned), one emerging from a burrow at a time, a burrow torn open by its first monster.
    /// Stateless: the <see cref="ArenaDirector"/> keeps the opened and busy tables and passes them in.
    /// </summary>
    public static class ArenaBurrowUseCase
    {
        /// <summary>Closes the first <paramref name="count"/> burrows and frees them.</summary>
        public static void CloseAll(bool[] opened, float[] busyUntil, int count)
        {
            for (int i = 0; i < count; i++)
            {
                opened[i] = false;
                busyUntil[i] = float.MinValue;
            }
        }

        /// <summary>
        /// The free burrow farthest from the tank among those at least <see cref="ArenaDirector.MIN_BURROW_DISTANCE"/>
        /// from it (flat distance); without a tank the first free one; -1 if none.
        /// </summary>
        public static int PickFar(IReadOnlyList<Vector3> points, float[] busyUntil, float clock, bool hasTank, Vector3 tank)
        {
            if (points == null)
                return -1;
            int best = -1;
            float bestSq = ArenaDirector.MIN_BURROW_DISTANCE * ArenaDirector.MIN_BURROW_DISTANCE;
            for (int i = 0; i < points.Count && i < busyUntil.Length; i++)
            {
                if (busyUntil[i] > clock)
                    continue;
                if (!hasTank)
                    return i;
                Vector3 d = points[i] - tank;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                    continue;
                bestSq = sq;
                best = i;
            }

            return best;
        }

        /// <summary>The free burrow nearest <paramref name="near"/> (flat distance); -1 if all are busy.</summary>
        public static int PickNear(IReadOnlyList<Vector3> points, float[] busyUntil, float clock, Vector3 near)
        {
            if (points == null)
                return -1;
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < points.Count && i < busyUntil.Length; i++)
            {
                if (busyUntil[i] > clock)
                    continue;
                Vector3 d = points[i] - near;
                d.y = 0f;
                if (d.sqrMagnitude >= bestSq)
                    continue;
                bestSq = d.sqrMagnitude;
                best = i;
            }

            return best;
        }

        /// <summary>
        /// A monster of <paramref name="kind"/> comes out of <paramref name="burrow"/> with health and damage ×
        /// <paramref name="strength"/>; the burrow is busy until it has emerged. False when the horde refused it (full)
        /// or does not have the kind (<paramref name="unsupported"/>: the monster is dropped).
        /// </summary>
        public static bool TryEmerge(IArenaHorde horde, IArenaBurrows burrows, bool[] opened, float[] busyUntil, float clock,
            EnemyKind kind, int burrow, float strength, out bool unsupported)
        {
            unsupported = false;
            if (horde == null)
                return false;
            if (!HordeKinds.TryGetRow(kind, out _))
            {
                unsupported = true; // a kind the horde does not have (yet): dropped
                return false;
            }

            // An open burrow just gives its point again; a closed one is torn open (crater, sound) only once a monster
            // really comes out of it, so a failed spawn leaves it closed and silent.
            Vector3 at = opened[burrow] ? burrows.OpenBurrow(burrow) : burrows.BurrowPoints[burrow];
            if (!horde.Spawn(kind, at, strength, strength))
                return false;
            busyUntil[burrow] = clock + horde.EmergeSeconds;
            if (!opened[burrow])
            {
                opened[burrow] = true;
                horde.BurrowOpened(burrows.OpenBurrow(burrow));
            }

            return true;
        }

        /// <summary>The stand-in arena round the tank when a run fights without an arena service: a square of <paramref name="size"/> m.</summary>
        public static Bounds StandInArea(Vector3 tank, float size) => EdgeBurrowsLayout.Around(tank, size, 1).Bounds;
    }
}
