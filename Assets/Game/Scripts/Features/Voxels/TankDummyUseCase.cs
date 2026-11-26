using System.Collections.Generic;
using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The target tank's rules (TankDummy): how its voxel hull is hollowed out under the armour, the hull's roof
    /// and the turret's floor opened into one space, the inside laid out in the hollow (engine, shells, panel,
    /// levers, seats), the seated crewmen, their palette and bodies, and where the sandbox puts two of them.
    /// </summary>
    public static class TankDummyUseCase
    {
        /// <summary>Voxel size (m) of the inside and the crew, and the hull's when its model says nothing.</summary>
        public const float VOXEL = 0.05f;

        /// <summary>The turret ring (m) opened in the hull's roof, inside the turret's own armour.</summary>
        public const float TURRET_RING = 0.75f;

        /// <summary>Fewer voxels than this left of a crewman cut to the hollow: no crewman.</summary>
        public const int MIN_CREWMAN_VOXELS = 60;

        /// <summary>What the sandbox targets look for ground on: 0, 3, 10, 14 and 16 (not the tanks' own layer).</summary>
        public const int SANDBOX_GROUND = (1 << 0) | (1 << 3) | (1 << 10) | (1 << 14) | (1 << 16);

        /// <summary>A crewman's grid, in voxels.</summary>
        public static readonly int3 CrewmanSize = new(8, 16, 12);

        /// <summary>The smallest inside (voxels) worth furnishing.</summary>
        private static readonly int3 MinInside = new(10, 8, 20);

        private static readonly Color32[] Colours =
        {
            default,
            new(96, 92, 58, 255), // 1 khaki
            new(70, 68, 42, 255), // 2 dark khaki
            new(214, 168, 132, 255), // 3 face
            new(48, 52, 40, 255), // 4 helmet
            new(30, 26, 22, 255), // 5 boots, levers
            new(92, 54, 34, 255), // 6 seat leather
            new(70, 74, 78, 255), // 7 panel
            new(170, 210, 120, 255), // 8 dial glow
            new(120, 124, 128, 255), // 9 engine metal
            new(60, 62, 66, 255), // 10 engine dark
            new(196, 160, 72, 255), // 11 brass shell
            new(110, 110, 110, 255), // 12 shell tip
            new(40, 40, 40, 255), // 13 eyes
        };

        /// <summary>
        /// Empties the hull only deep inside: a voxel goes when every voxel within the armour's
        /// thickness along each axis is solid too. Returns the hollow (what was taken, plus what was
        /// empty already and shut in), where the inside is put. The caller disposes it.
        /// </summary>
        public static NativeArray<bool> HollowOut(MeshVoxelizer.Result grid, float armour, float cell)
        {
            int3 s = grid.Size;
            int wall = math.max(2, Mathf.RoundToInt(armour / cell));
            int count = s.x * s.y * s.z;
            var hollow = new NativeArray<bool>(count, Allocator.Persistent);
            NativeArray<byte> v = grid.Voxels;
            int Index(int x, int y, int z) => x + s.x * (y + s.y * z);
            bool Solid(int x, int y, int z) =>
                x >= 0 && y >= 0 && z >= 0 && x < s.x && y < s.y && z < s.z && v[Index(x, y, z)] != 0;

            for (int z = 0; z < s.z; z++)
            for (int y = 0; y < s.y; y++)
            for (int x = 0; x < s.x; x++)
            {
                if (!Solid(x, y, z))
                    continue;
                bool deep = true;
                for (int d = 1; d <= wall && deep; d++)
                    deep = Solid(x + d, y, z) && Solid(x - d, y, z) && Solid(x, y + d, z) && Solid(x, y - d, z) &&
                           Solid(x, y, z + d) && Solid(x, y, z - d);
                if (deep)
                    hollow[Index(x, y, z)] = true;
            }

            for (int i = 0; i < count; i++)
                if (hollow[i])
                    v[i] = 0;

            // Empty cells shut in by the hull (a voxelizer that leaves meshes hollow) are hollow too.
            var outside = new NativeArray<bool>(count, Allocator.Temp);
            var queue = new Queue<int3>();
            for (int z = 0; z < s.z; z++)
            for (int y = 0; y < s.y; y++)
            for (int x = 0; x < s.x; x++)
            {
                if (x != 0 && y != 0 && z != 0 && x != s.x - 1 && y != s.y - 1 && z != s.z - 1)
                    continue;
                if (Solid(x, y, z))
                    continue;
                outside[Index(x, y, z)] = true;
                queue.Enqueue(new int3(x, y, z));
            }

            while (queue.Count > 0)
            {
                int3 p = queue.Dequeue();
                for (int k = 0; k < 6; k++)
                {
                    int3 n = p;
                    n[k >> 1] += (k & 1) == 0 ? 1 : -1;
                    if (math.any(n < 0) || math.any(n >= s) || Solid(n.x, n.y, n.z) || outside[Index(n.x, n.y, n.z)])
                        continue;
                    outside[Index(n.x, n.y, n.z)] = true;
                    queue.Enqueue(n);
                }
            }

            for (int i = 0; i < count; i++)
                if (v[i] == 0 && !outside[i])
                    hollow[i] = true;
            outside.Dispose();
            return hollow;
        }

        /// <summary>
        /// Opens the hull's roof under the turret (a ring of the turret's size round its pivot, in the hull's local
        /// space), so the turret and the hull are one space and the commander sits over the crew.
        /// </summary>
        public static void OpenHullRoof(MeshVoxelizer.Result grid, NativeArray<bool> hollow, Vector3 pivot, float cell)
        {
            int3 s = grid.Size;
            float radius = TURRET_RING;
            for (int z = 0; z < s.z; z++)
            for (int x = 0; x < s.x; x++)
            {
                float3 local = grid.Origin + new float3(x + 0.5f, 0f, z + 0.5f) * cell;
                if ((local.x - pivot.x) * (local.x - pivot.x) + (local.z - pivot.z) * (local.z - pivot.z) > radius * radius)
                    continue;
                int top = -1;
                for (int y = s.y - 1; y >= 0 && top < 0; y--)
                    if (hollow[x + s.x * (y + s.y * z)])
                        top = y;
                if (top < 0)
                    continue;
                // Everything over the column's hollow goes, up to the top of the grid.
                for (int y = top + 1; y < s.y; y++)
                {
                    int i = x + s.x * (y + s.y * z);
                    grid.Voxels[i] = 0;
                    hollow[i] = true;
                }
            }
        }

        /// <summary>
        /// Opens the turret's floor under its hollow (before its body is made: it sits over the hull, nothing
        /// between) and finds the commander's seat, in the middle, on that open floor. False: no hollow, no seat.
        /// </summary>
        public static bool OpenTurretFloor(MeshVoxelizer.Result grid, NativeArray<bool> hollow, float cell, out float3 seat)
        {
            seat = default;
            int3 s = grid.Size;
            int3 lo = new int3(int.MaxValue);
            int3 hi = new int3(int.MinValue);
            for (int z = 0; z < s.z; z++)
            for (int x = 0; x < s.x; x++)
            {
                int bottom = -1;
                for (int y = 0; y < s.y && bottom < 0; y++)
                    if (hollow[x + s.x * (y + s.y * z)])
                        bottom = y;
                if (bottom < 0)
                    continue;
                // Everything under the column's hollow goes: the turret has no floor.
                for (int y = 0; y < bottom; y++)
                {
                    int i = x + s.x * (y + s.y * z);
                    grid.Voxels[i] = 0;
                    hollow[i] = true;
                }
                lo = math.min(lo, new int3(x, 0, z));
                hi = math.max(hi, new int3(x, bottom, z));
            }

            if (lo.x > hi.x)
                return false;
            seat = grid.Origin + new float3((lo.x + hi.x) * 0.5f, 0f, (lo.z + hi.z) * 0.5f) * cell;
            return true;
        }

        /// <summary>Whether a point in the hull's local space lies in the hollow.</summary>
        public static bool IsInHollow(MeshVoxelizer.Result grid, NativeArray<bool> hollow, float cell, float3 local)
        {
            int3 s = grid.Size;
            var g = (int3)math.floor((local - grid.Origin) / cell);
            return math.all(g >= 0) && math.all(g < s) && hollow[g.x + s.x * (g.y + s.y * g.z)];
        }

        /// <summary>
        /// The inside, laid out in the hollow's box and cut to the hollow itself: its own (coarser) grid of
        /// <see cref="VOXEL"/> over the hollow's box, in the hull's local space, from <paramref name="min"/>.
        /// The seats' spots (voxels of that grid) go to <paramref name="seats"/>. False: the hollow is too small,
        /// nothing is allocated. The caller owns <paramref name="voxels"/>.
        /// </summary>
        public static bool FurnishInside(MeshVoxelizer.Result grid, NativeArray<bool> hollow, float cell, List<int3> seats,
            out float3 min, out int3 size, out NativeArray<byte> voxels)
        {
            int3 s = grid.Size;
            int3 lo = new int3(int.MaxValue);
            int3 hi = new int3(int.MinValue);
            for (int z = 0; z < s.z; z++)
            for (int y = 0; y < s.y; y++)
            for (int x = 0; x < s.x; x++)
                if (hollow[x + s.x * (y + s.y * z)])
                {
                    lo = math.min(lo, new int3(x, y, z));
                    hi = math.max(hi, new int3(x, y, z));
                }

            // The inside has its own (coarser) grid over the hollow's box, in the hull's local space.
            min = grid.Origin + (float3)lo * cell;
            size = (int3)math.floor((float3)(hi - lo + 1) * cell / VOXEL);
            voxels = default;
            if (math.any(size < MinInside))
                return false;

            int3 box = size;
            float3 from = min;
            NativeArray<byte> filled = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            bool Inside(int3 p) =>
                math.all(p >= 0) && math.all(p < box) && IsInHollow(grid, hollow, cell, from + ((float3)p + 0.5f) * VOXEL);

            void Box(int3 a, int3 b, byte m)
            {
                for (int z = a.z; z <= b.z; z++)
                for (int y = a.y; y <= b.y; y++)
                for (int x = a.x; x <= b.x; x++)
                {
                    var p = new int3(x, y, z);
                    if (Inside(p))
                        filled[x + box.x * (y + box.y * z)] = m;
                }
            }

            int engine = size.z * 3 / 10;
            // The engine in the stern (−z): a block with a darker head and pipes.
            Box(new int3(2, 0, 0), new int3(size.x - 3, size.y * 6 / 10, engine - 2), 9);
            Box(new int3(4, size.y * 6 / 10, 2), new int3(size.x - 5, size.y * 7 / 10, engine - 4), 10);
            for (int x = 4; x < size.x - 4; x += 4)
                Box(new int3(x, 2, engine - 1), new int3(x + 1, size.y * 5 / 10, engine - 1), 10);

            // Shells upright along the left side, in the middle.
            for (int z = engine + 2; z < engine + 2 + size.z * 3 / 10; z += 3)
            {
                Box(new int3(0, 0, z), new int3(1, 9, z + 1), 11);
                Box(new int3(0, 10, z), new int3(1, 11, z + 1), 12);
            }

            // In front (+z): the panel across the bow, levers before the driver.
            int front = size.z - 1;
            Box(new int3(1, size.y / 2, front - 1), new int3(size.x - 2, size.y * 8 / 10, front), 7);
            for (int x = 3; x < size.x - 3; x += 3)
                Box(new int3(x, size.y * 7 / 10, front - 2), new int3(x, size.y * 7 / 10, front - 2), 8);
            int lx = size.x / 4;
            Box(new int3(lx - 2, 0, front - 6), new int3(lx - 2, size.y / 2, front - 6), 5);
            Box(new int3(lx + 2, 0, front - 6), new int3(lx + 2, size.y / 2, front - 6), 5);

            // Seats: two in front, two under the turret.
            seats.Clear();
            seats.Add(new int3(size.x / 4, 0, front - 12));
            seats.Add(new int3(size.x * 3 / 4, 0, front - 12));
            seats.Add(new int3(size.x / 4, 0, engine + size.z / 4));
            seats.Add(new int3(size.x * 3 / 4, 0, engine + size.z / 4));
            foreach (int3 seat in seats)
            {
                Box(seat + new int3(-3, 0, -3), seat + new int3(3, 3, 3), 6);
                Box(seat + new int3(-3, 4, -4), seat + new int3(3, 12, -3), 6);
            }

            voxels = filled;
            return true;
        }

        /// <summary>Where a crewman sits on a seat of the inside's grid (in the hull's local space).</summary>
        public static float3 PlaceOnSeat(float3 insideMin, int3 seat) => insideMin + (float3)(seat + new int3(0, 4, 0)) * VOXEL;

        /// <summary>
        /// A seated crewman, in khaki with a helmet, cut to the hollow (<see cref="CrewmanSize"/> voxels from
        /// <paramref name="at"/>). False: too little of him fits, nothing is kept. The caller owns <paramref name="voxels"/>.
        /// </summary>
        public static bool TryLayOutCrewman(MeshVoxelizer.Result grid, NativeArray<bool> hollow, float cell, float3 seat,
            out float3 at, out NativeArray<byte> voxels)
        {
            int3 size = CrewmanSize;
            float3 origin = seat - new float3(size.x / 2, 0, 3) * VOXEL;
            at = origin;
            NativeArray<byte> filled = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            int solid = 0;
            void Box(int3 a, int3 b, byte m)
            {
                for (int z = a.z; z <= b.z; z++)
                for (int y = a.y; y <= b.y; y++)
                for (int x = a.x; x <= b.x; x++)
                {
                    if (!IsInHollow(grid, hollow, cell, origin + (new float3(x, y, z) + 0.5f) * VOXEL))
                        continue;
                    filled[x + size.x * (y + size.y * z)] = m;
                    solid++;
                }
            }

            Box(new int3(1, 0, 3), new int3(6, 2, 10), 2); // thighs, forward
            Box(new int3(1, 0, 10), new int3(6, 1, 11), 5); // boots
            Box(new int3(1, 3, 2), new int3(6, 9, 5), 1); // torso
            Box(new int3(0, 6, 3), new int3(0, 9, 7), 1); // arms
            Box(new int3(7, 6, 3), new int3(7, 9, 7), 1);
            Box(new int3(2, 10, 2), new int3(5, 13, 5), 3); // head
            Box(new int3(2, 12, 6), new int3(2, 12, 6), 13); // eyes
            Box(new int3(5, 12, 6), new int3(5, 12, 6), 13);
            Box(new int3(1, 14, 1), new int3(6, 15, 6), 4); // helmet
            if (solid < MIN_CREWMAN_VOXELS)
            {
                filled.Dispose();
                voxels = default;
                return false;
            }

            voxels = filled;
            return true;
        }

        /// <summary>The inside's and the crew's colours; the caller owns the array.</summary>
        public static NativeArray<Color32> BuildPalette()
        {
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            for (int i = 0; i < Colours.Length; i++)
                palette[i] = Colours[i];
            return palette;
        }

        /// <summary>The hull's and the turret's armour body: a blast bites a little under half as far into it as into brick.</summary>
        public static VoxelBodySettings MakeArmourSettings(float cell, float3 origin, int layer)
        {
            VoxelBodySettings settings = VoxelBodySettings.Default(cell);
            settings.Origin = origin;
            settings.Anchor = VoxelAnchor.Largest;
            settings.Colliders = true;
            settings.Layer = layer;
            // Armour: a blast bites a little under half as far into it as into brick.
            settings.Toughness = 0.45f;
            settings.Density = 7800f;
            settings.FractureSpeed = 4f;
            return settings;
        }

        /// <summary>The inside's and a crewman's body: as heavy as water, with colliders.</summary>
        public static VoxelBodySettings MakeInsideSettings(float3 origin, int layer)
        {
            VoxelBodySettings settings = VoxelBodySettings.Default(VOXEL);
            settings.Origin = origin;
            settings.Anchor = VoxelAnchor.Largest;
            settings.Colliders = true;
            settings.Layer = layer;
            settings.Density = 1000f;
            return settings;
        }

        /// <summary>The ground's height under the player's tank, or NaN without ground yet (the voxel terrain is built after load).</summary>
        public static float FindGroundUnder(Vector3 player) =>
            Physics.Raycast(player + Vector3.up * 5f, Vector3.down, out RaycastHit under, 50f, SANDBOX_GROUND,
                QueryTriggerInteraction.Ignore)
                ? under.point.y
                : float.NaN;

        /// <summary>
        /// Where sandbox target <paramref name="index"/> (0 or 1) stands: ahead of the player's tank, one to each
        /// side. Its root sits where the player's tank root sits over its ground: same model, same pivot. The
        /// ground under each is looked up past the tanks (their layer is not in the mask); without ground under the
        /// player (<paramref name="playerGround"/> NaN) the player's height is kept.
        /// </summary>
        public static Vector3 PlaceSandboxTarget(Vector3 player, Vector3 forward, Vector3 right, float playerGround, int index)
        {
            Vector3 at = player + forward * (18f + 6f * index) + right * (index == 0 ? -5f : 5f);
            at.y = player.y;
            if (!float.IsNaN(playerGround) && Physics.Raycast(at + Vector3.up * 30f, Vector3.down, out RaycastHit hit,
                    60f, SANDBOX_GROUND, QueryTriggerInteraction.Ignore))
                at.y += hit.point.y - playerGround;
            return at;
        }

        #region Generic

        /// <summary>A direction flat on the ground (normalized) and its right: Cross(up, flat).</summary>
        public static void FlattenAxes(Vector3 direction, out Vector3 forward, out Vector3 right)
        {
            forward = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            right = Vector3.Cross(Vector3.up, forward);
        }

        #endregion
    }
}
