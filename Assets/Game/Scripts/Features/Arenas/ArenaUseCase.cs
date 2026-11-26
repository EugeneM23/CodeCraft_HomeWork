using System;
using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the chapter scene's arena: when it builds on its own, its seeds, which burrow opens for the AI
    /// director, which loose pieces go with the old arena, where the tank stands at the entry. Stateless: the
    /// <see cref="ArenaService"/> keeps the plan, the random and the tank and passes them in.
    /// </summary>
    public static class ArenaUseCase
    {
        /// <summary>Height (m) over the entry the tank is put at.</summary>
        public const float ENTRY_LIFT = 0.6f;

        /// <summary>
        /// Without a run (the scene played on its own), arena 1 is built on Start: when asked to, nothing is built yet
        /// and the chapter has an arena 1.
        /// </summary>
        public static bool CanBuildOnStart(bool hasRun, bool buildOnStart, bool isBuilt, ArenaChapter chapter) =>
            !(hasRun || !buildOnStart || isBuilt || chapter == null || chapter.At(1) == null);

        /// <summary>The seed of a build on Start: <paramref name="seed"/>, or a new one each time when it is 0.</summary>
        public static int StartSeed(int seed) => seed != 0 ? seed : Environment.TickCount & 0x7FFFFFFF;

        /// <summary>The random the arena picks burrows with, from the arena's seed.</summary>
        public static System.Random BurrowRandom(int seed) => new(seed ^ 0x5bd1e995);

        /// <summary>The area whose loose pieces are taken down with the arena: its bounds and the margin round it.</summary>
        public static Bounds LooseArea(Bounds plan)
        {
            Bounds area = plan;
            area.Expand(new Vector3(ArenaPlan.MARGIN * 2f + 10f, 20f, ArenaPlan.MARGIN * 2f + 10f));
            return area;
        }

        /// <summary>
        /// A loose piece of the old arena: a body at the scene's root, not static, not on the tank, lying in
        /// <paramref name="area"/>.
        /// </summary>
        public static bool IsLooseInArea(VoxelBody body, Rigidbody tank, Bounds area)
        {
            if (body == null || body.transform.parent != null || body.IsStatic)
                return false;
            if (tank != null && body.transform.IsChildOf(tank.transform))
                return false;
            return area.Intersects(body.WorldBounds);
        }

        /// <summary>
        /// A burrow at random among those at least <see cref="ArenaPlan.BURROW_MIN_DISTANCE"/> (flat) from the tank;
        /// false when none is. One <c>random.Next</c> per pick.
        /// </summary>
        public static bool PickBurrow(List<Vector3> points, Vector3 tank, System.Random random, out int burrow)
        {
            burrow = -1;
            const float far = ArenaPlan.BURROW_MIN_DISTANCE * ArenaPlan.BURROW_MIN_DISTANCE;
            int count = 0;
            for (int i = 0; i < points.Count; i++)
                if (FlatDistanceSq(points[i], tank) >= far)
                    count++;
            if (count == 0)
                return false;

            int pick = random.Next(count);
            for (int i = 0; i < points.Count; i++)
            {
                if (FlatDistanceSq(points[i], tank) < far)
                    continue;
                if (pick-- == 0)
                {
                    burrow = i;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Where the tank stands in a new arena: over the entry, facing +Z.</summary>
        public static void EntryPose(Vector3 entry, out Vector3 at, out Quaternion facing)
        {
            at = entry + Vector3.up * ENTRY_LIFT;
            facing = Quaternion.LookRotation(Vector3.forward, Vector3.up);
        }

        /// <summary>Squared distance between two points on the ground plane (Y ignored).</summary>
        public static float FlatDistanceSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
