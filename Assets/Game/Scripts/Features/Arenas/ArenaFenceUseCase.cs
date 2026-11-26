using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The voxel layout of an <see cref="ArenaFence"/>: its size in voxels, how it steps with the ground, where posts,
    /// rails and pickets go and which pickets are missing or snapped off. Stateless: the fence keeps its body and
    /// passes its grid in.
    /// </summary>
    /// <remarks>
    /// A grid cell is (u, y, w): u along the run, y up, w across the run (depth). Only whole-voxel, grid-aligned
    /// boxes: no slopes, no rotations.
    /// </remarks>
    public static class ArenaFenceUseCase
    {
        public const float VOXEL_SIZE = 0.1f;
        public const int HEIGHT = 13;
        public const int DEPTH = 3;

        /// <summary>Distance between posts in voxels (about 1.8 m).</summary>
        public const int POST_SPACING = 18;
        public const int POST_WIDTH = 2;

        /// <summary>Pickets stand at w = 0, rails at w = 1, posts fill w = 1..2.</summary>
        public const int PICKET_W = 0;
        public const int RAIL_W = 1;

        public const int LOW_RAIL = 3;
        public const int HIGH_RAIL = 9;
        public const int RAIL_HEIGHT = 2;
        public const int PICKET_BOTTOM = 1;

        /// <summary>Share of pickets missing altogether, and of those snapped off short (weathered look).</summary>
        public const uint MISSING_PERCENT = 8;
        public const uint BROKEN_PERCENT = 6;

        /// <summary>Materials: the palette holds <see cref="MeshVoxelizer.VARIANTS"/> shades of each.</summary>
        public const int PICKET = 0;
        public const int POST = 1;
        public const int RAIL = 2;

        /// <summary>Columns of a run <paramref name="length"/> metres long (at least 4).</summary>
        public static int VoxelLength(float length) => math.max(4, Mathf.RoundToInt(length / VOXEL_SIZE));

        /// <summary>
        /// Steps the fence with the ground: <paramref name="lift"/>[u] gets how many voxels column u is lifted over the
        /// lowest ground, <paramref name="groundAt"/> being the ground height (world Y) at a distance (m) along the run.
        /// Returns the highest lift; <paramref name="minGround"/> is the lowest ground.
        /// </summary>
        public static int FollowGround(System.Func<float, float> groundAt, int[] lift, out float minGround)
        {
            int length = lift.Length;
            int maxLift = 0;
            var ground = new float[length];
            minGround = float.MaxValue;
            for (int u = 0; u < length; u++)
            {
                ground[u] = groundAt((u + 0.5f) * VOXEL_SIZE);
                minGround = math.min(minGround, ground[u]);
            }

            for (int u = 0; u < length; u++)
            {
                lift[u] = math.max(0, Mathf.RoundToInt((ground[u] - minGround) / VOXEL_SIZE));
                maxLift = math.max(maxLift, lift[u]);
            }

            return maxLift;
        }

        /// <summary>Height (world Y) of the fence's object over the lowest ground: its posts sunk half a voxel.</summary>
        public static float BaseY(float minGround) => minGround - VOXEL_SIZE * 0.5f;

        /// <summary>The grid's size in voxels (x, y, z) for a run of <paramref name="length"/> columns, <paramref name="height"/> high.</summary>
        public static int3 GridSize(int length, int height, bool alongZ) =>
            alongZ ? new int3(DEPTH, height, length) : new int3(length, height, DEPTH);

        /// <summary>The grid's origin: the run starts at the object; across the run the fence is centred on it.</summary>
        public static float3 Origin(bool alongZ) =>
            alongZ
                ? new float3(-DEPTH * 0.5f * VOXEL_SIZE, 0f, 0f)
                : new float3(0f, 0f, -DEPTH * 0.5f * VOXEL_SIZE);

        /// <summary>
        /// Fills the grid: posts at both ends and about every 1.8 m between, rails from post to post,
        /// pickets on every other column in front of the rails. Everything is face-connected: rails
        /// butt onto the posts, every picket lies on the low rail. On uneven ground each column is
        /// lifted by its own step; posts reach down to the bottom (anchor) layer, and a rail at a
        /// step spans the heights of its neighbours' rails too, so the two still share a face.
        /// </summary>
        public static void Fill(NativeArray<byte> voxels, int3 size, int[] lift, bool alongZ, uint seed)
        {
            int length = lift.Length;
            int last = length - POST_WIDTH;
            int spans = math.max(1, (int)math.round(last / (float)POST_SPACING));
            var isPost = new bool[length];
            for (int i = 0; i <= spans; i++)
            {
                int start = (int)math.round(i * last / (float)spans);
                for (int u = start; u < start + POST_WIDTH; u++)
                    isPost[u] = true;
            }

            for (int u = 0; u < length; u++)
            {
                int columnLift = lift[u];
                if (isPost[u])
                {
                    for (int y = 0; y < columnLift + HEIGHT; y++)
                    for (int w = RAIL_W; w < DEPTH; w++)
                        Set(voxels, size, alongZ, u, y, w, POST, seed);
                    continue;
                }

                int lowLift = math.min(columnLift, math.min(lift[math.max(0, u - 1)], lift[math.min(length - 1, u + 1)]));
                int highLift = math.max(columnLift, math.max(lift[math.max(0, u - 1)], lift[math.min(length - 1, u + 1)]));
                for (int y = lowLift + LOW_RAIL; y < highLift + LOW_RAIL + RAIL_HEIGHT; y++)
                    Set(voxels, size, alongZ, u, y, RAIL_W, RAIL, seed);
                for (int y = lowLift + HIGH_RAIL; y < highLift + HIGH_RAIL + RAIL_HEIGHT; y++)
                    Set(voxels, size, alongZ, u, y, RAIL_W, RAIL, seed);

                // One picket wide, one voxel gap: pickets on odd columns.
                if ((u & 1) == 0)
                    continue;
                uint roll = Hash(seed, u, 7, 0) % 100;
                if (roll < MISSING_PERCENT)
                    continue;
                int top = roll < MISSING_PERCENT + BROKEN_PERCENT
                    ? LOW_RAIL + RAIL_HEIGHT + (int)(Hash(seed, u, 11, 0) % 3) // snapped off above the low rail
                    : 10 + (int)(Hash(seed, u, 13, 0) % 3); // 10..12: tops above the high rail
                for (int y = columnLift + PICKET_BOTTOM; y < columnLift + top; y++)
                    Set(voxels, size, alongZ, u, y, PICKET_W, PICKET, seed);
            }
        }

        /// <summary>A cheap integer hash of a grid cell and the seed.</summary>
        public static uint Hash(uint seed, int a, int b, int c)
        {
            uint h = seed * 0x9E3779B1u ^ (uint)a * 0x85EBCA77u ^ (uint)b * 0xC2B2AE3Du ^ (uint)c * 0x27D4EB2Fu;
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            h *= 0x297A2D39u;
            h ^= h >> 15;
            return h;
        }

        /// <summary>Writes one voxel of a material, a shade picked by the hash; (u, y, w) is run, height, depth.</summary>
        private static void Set(NativeArray<byte> voxels, int3 size, bool alongZ, int u, int y, int w, int material, uint seed)
        {
            int x = alongZ ? w : u;
            int z = alongZ ? u : w;
            int shade = (int)(Hash(seed, u, y, w) % MeshVoxelizer.VARIANTS);
            voxels[x + size.x * (y + size.y * z)] = (byte)(1 + material * MeshVoxelizer.VARIANTS + shade);
        }
    }
}
