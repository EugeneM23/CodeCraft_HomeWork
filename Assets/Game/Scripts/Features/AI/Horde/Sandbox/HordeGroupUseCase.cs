using System.Collections.Generic;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Groups of the horde let out round a spot (the sandbox's crawlers on H, its cockroach swarm on Y, the next group after the
    /// last is wiped out): where they come out, the ground level there, a spot on open ground for each, letting them out, and
    /// the next group's timer. The spot and the ground are <see cref="SpawnUseCase"/>'s; no state (the random source and the
    /// heights buffer are the caller's).
    /// </summary>
    public static class HordeGroupUseCase
    {
        /// <summary>Spots tried for each monster of a group before it is skipped.</summary>
        public const int SPAWN_TRIES = 12;
        /// <summary>A spawn cell higher than the centre's ground by this is a roof or a ramp, not the grass, m.</summary>
        public const float MAX_RISE = 0.6f;
        /// <summary>A spawn cell lower than the centre's ground by this is a pit, m.</summary>
        public const float MAX_DROP = 2f;

        /// <summary>Where groups and swarms come out: the map's HordeSpawnSite (the village), else <paramref name="fallback"/> (the config's spawnCenter).</summary>
        public static float3 SpawnCentre(Vector3 fallback)
        {
            HordeSpawnSite site = Object.FindFirstObjectByType<HordeSpawnSite>(); // perf-ok: prototype, on H / Y only
            return site != null ? (float3)site.transform.position : (float3)fallback;
        }

        /// <summary>
        /// The ground level round a spawn point: the median of the grid's heights on a few rings round it, so a house
        /// standing on the point (its roof is the grid's height there) does not lift the base and reject every street
        /// spot (the SimplePoly town put House03 on the sandbox's spawn centre). <paramref name="centre"/>.y when the grid has none.
        /// <paramref name="heights"/> is the caller's buffer.
        /// </summary>
        public static float GroundHeight(HordeNavGrid grid, float3 centre, float radius, List<float> heights)
        {
            heights.Clear();
            float h0 = grid.HeightAt(centre);
            if (!float.IsNaN(h0))
                heights.Add(h0);
            for (int ring = 1; ring <= 3; ring++)
            {
                float r = radius * ring / 6f;
                for (int k = 0; k < 8; k++)
                {
                    float a = k * math.PI / 4f + ring * 0.4f;
                    float h = grid.HeightAt(centre + new float3(math.cos(a) * r, 0f, math.sin(a) * r));
                    if (!float.IsNaN(h))
                        heights.Add(h);
                }
            }

            return SpawnUseCase.MedianOf(heights, centre.y);
        }

        /// <summary>
        /// A spot for one monster within <paramref name="radius"/> of <paramref name="centre"/> on ground near <paramref name="baseHeight"/>
        /// (<see cref="SpawnUseCase.IsGroundSpot"/>: not over <paramref name="maxRise"/> higher nor <see cref="MAX_DROP"/> lower; and one the
        /// crowd's flow reaches, when it has a field), up to <paramref name="tries"/> random tries; false when none fits.
        /// </summary>
        public static bool TryPickSpot(HordeNavGrid grid, HordeFlowField flow, float3 centre, float baseHeight, float radius, float maxRise,
            int tries, ref Unity.Mathematics.Random random, out float3 at)
        {
            for (int attempt = 0; attempt < tries; attempt++)
            {
                float2 xz = SpawnUseCase.PointInDisc(ref random, centre.xz, radius);
                at = new float3(xz.x, baseHeight, xz.y);
                float h = grid.HeightAt(at);
                if (!SpawnUseCase.IsGroundSpot(h, baseHeight, maxRise, MAX_DROP))
                    continue;
                if (flow != null && flow.HasField && flow.IsUnreachable(at))
                    continue;
                at.y = h;
                return true;
            }

            at = default;
            return false;
        }

        /// <summary>
        /// Lets <paramref name="size"/> crawlers out round <paramref name="centre"/> into <paramref name="horde"/> (they rise out of the
        /// ground), each on its spot (<see cref="TryPickSpot"/>); returns how many came out.
        /// </summary>
        public static int SpawnGroup(IArenaHorde horde, HordeNavGrid grid, HordeFlowField flow, float3 centre, float baseHeight, float radius,
            float maxRise, int tries, int size, ref Unity.Mathematics.Random random)
        {
            int spawned = 0;
            for (int n = 0; n < size; n++)
                if (TryPickSpot(grid, flow, centre, baseHeight, radius, maxRise, tries, ref random, out float3 at)
                    && horde.Spawn(EnemyKind.Crawler, at, 1f, 1f))
                    spawned++;
            return spawned;
        }

        /// <summary>
        /// The next group's timer (the seconds left, shown by the debug panel): held at <paramref name="respawnDelay"/> while any of the
        /// horde is alive, else counted down (<see cref="TimerUseCase.Pace"/>); true when it ran out (<see cref="TimerUseCase.IsDue"/>: a
        /// group is due).
        /// </summary>
        public static bool CountDown(ref float timer, int alive, float respawnDelay, float deltaTime)
        {
            if (alive > 0)
            {
                timer = respawnDelay;
                return false;
            }

            TimerUseCase.Pace(ref timer, deltaTime);
            return TimerUseCase.IsDue(timer);
        }
    }
}
