using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The sandbox's pond (SandboxPond): where along the map's edge it goes (open, flat voxel ground nearest the tank),
    /// how its bowl is dug, how much the rain rings it and where a test splash lands.
    /// </summary>
    public static class PondUseCase
    {
        public const float LONG = 24f;          // m, along the map's edge
        public const float SHORT = 16f;         // m, in from it
        public const float BOWL_SLOPE = 12.5f;  // deg: banks the tank drives down and up; about 1 m deep in the middle (the user: the hull under, the turret out)
        public const float BOWL_STEP = 4f;      // m between the bowls dug along the long side
        public const float MAP_HALF = 40f;      // the sandbox's map, SandboxHordeConfig mapMin/mapMax
        public const float EDGE_GAP = 4f;       // m of bank left between the pond and the map's edge
        public const float SPILL_ROOM = 2f;     // m of bank round the pond in the water's rectangle (its basin reaches 1.5 m past the pond)
        public const float DRIZZLE = 0.4f;      // rings a second per m² while it rains: a few, the bog stays still (the user)

        /// <summary>A place along the map's edge: the pond's centre and its size (X, Z).</summary>
        public struct Spot
        {
            public Vector3 Centre;
            public Vector2 Size;
        }

        /// <summary>
        /// Every spot along the four edges into <paramref name="spots"/> (cleared first), the long side along the edge,
        /// nearest <paramref name="origin"/> (the tank) first and none under it.
        /// </summary>
        public static void CollectSpots(List<Spot> spots, Vector3 origin)
        {
            spots.Clear();
            float inset = MAP_HALF - EDGE_GAP - SHORT * 0.5f;
            float run = MAP_HALF - EDGE_GAP - LONG * 0.5f;
            for (float a = -run; a <= run + 0.01f; a += 2f)
            {
                spots.Add(new Spot { Centre = new Vector3(-inset, 0f, a), Size = new Vector2(SHORT, LONG) });
                spots.Add(new Spot { Centre = new Vector3(inset, 0f, a), Size = new Vector2(SHORT, LONG) });
                spots.Add(new Spot { Centre = new Vector3(a, 0f, -inset), Size = new Vector2(LONG, SHORT) });
                spots.Add(new Spot { Centre = new Vector3(a, 0f, inset), Size = new Vector2(LONG, SHORT) });
            }
            // Once at the start: the lambdas' allocations do not matter.
            spots.RemoveAll(s => Mathf.Abs(s.Centre.x - origin.x) < s.Size.x * 0.5f + 4f && Mathf.Abs(s.Centre.z - origin.z) < s.Size.y * 0.5f + 4f);
            spots.Sort((p, q) => FlatSqrMagnitude(p.Centre - origin).CompareTo(FlatSqrMagnitude(q.Centre - origin)));
        }

        /// <summary>The first of <paramref name="spots"/> on open ground (no house, wall or tree), and the ground's height there.</summary>
        public static bool TryFindOpenSpot(List<Spot> spots, RaycastHit[] hits, Collider[] near, out Spot spot, out float groundY)
        {
            spot = default;
            groundY = 0f;
            foreach (Spot s in spots)
                if (IsOpenGround(s.Centre, s.Size, hits, near, out groundY))
                {
                    spot = s;
                    return true;
                }
            return false;
        }

        /// <summary>Flat voxel ground round <paramref name="c"/> with nothing else (a house, a wall, a tree) over the pond.</summary>
        public static bool IsOpenGround(Vector3 c, Vector2 size, RaycastHit[] hits, Collider[] near, out float groundY)
        {
            if (!TryGroundAt(c, hits, out groundY))
                return false;

            // Flat enough: the ground at the corners and the edges' middles is about as high as in the middle.
            for (int k = 0; k < 9; k++)
            {
                var p = new Vector3(c.x + (k % 3 - 1) * size.x * 0.5f, 0f, c.z + (k / 3 - 1) * size.y * 0.5f);
                if (!TryGroundAt(p, hits, out float y) || Mathf.Abs(y - groundY) > 0.35f)
                    return false;
            }

            int count = Physics.OverlapBoxNonAlloc(new Vector3(c.x, groundY + 1.6f, c.z), new Vector3(size.x * 0.5f + 1.5f, 1.4f, size.y * 0.5f + 1.5f),
                near, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                VoxelBody body = near[i].GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            return true;
        }

        /// <summary>The top of the voxel ground straight under <paramref name="c"/> (X, Z); false when there is none.</summary>
        public static bool TryGroundAt(Vector3 c, RaycastHit[] hits, out float groundY)
        {
            groundY = float.MinValue;
            int n = Physics.RaycastNonAlloc(new Vector3(c.x, 30f, c.z), Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                VoxelBody body = hits[i].collider.GetComponentInParent<VoxelBody>();
                if (body != null && body.IsTerrain && hits[i].point.y > groundY)
                    groundY = hits[i].point.y;
            }
            return groundY > float.MinValue;
        }

        /// <summary>A row of overlapping bowls along the long side: a pond with gentle banks all round.</summary>
        public static void Dig(Vector3 centre, Vector2 size, Collider[] near)
        {
            bool alongX = size.x >= size.y;
            float length = Mathf.Max(size.x, size.y);
            float radius = Mathf.Min(size.x, size.y) * 0.5f;
            float reach = (length - 2f * radius) * 0.5f;
            int bowls = CountBowls(size);
            Vector3 axis = alongX ? Vector3.right : Vector3.forward;

            int n = Physics.OverlapBoxNonAlloc(centre, new Vector3(size.x * 0.5f + 1f, 2f, size.y * 0.5f + 1f), near,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            var done = new HashSet<VoxelBody>();
            for (int i = 0; i < n; i++)
            {
                VoxelBody ground = near[i].GetComponentInParent<VoxelBody>();
                if (ground == null || !ground.IsTerrain || !done.Add(ground))
                    continue;
                for (int k = 0; k < bowls; k++)
                {
                    float along = bowls == 1 ? 0f : Mathf.Lerp(-reach, reach, k / (bowls - 1f));
                    ground.CarveCrater(centre + axis * along, radius, BOWL_SLOPE, 0f, 0);
                }
            }
        }

        /// <summary>How many bowls, <see cref="BOWL_STEP"/> apart, a pond of <paramref name="size"/> is dug as.</summary>
        public static int CountBowls(Vector2 size)
        {
            float length = Mathf.Max(size.x, size.y);
            float radius = Mathf.Min(size.x, size.y) * 0.5f;
            float reach = (length - 2f * radius) * 0.5f;
            return Mathf.Max(1, Mathf.CeilToInt(2f * reach / BOWL_STEP) + 1);
        }

        /// <summary>The water's rectangle for a pond of <paramref name="size"/>: the pond and a bank round it.</summary>
        public static Vector2 WaterSize(Vector2 size) => size + Vector2.one * (2f * SPILL_ROOM);

        /// <summary>Rings a second per m² on the pond: a few while it rains, none otherwise.</summary>
        public static float PickDrizzle(bool raining) => raining ? DRIZZLE : 0f;

        /// <summary>Where <paramref name="ray"/> crosses the height <paramref name="level"/> ahead of it; false when it does not.</summary>
        public static bool TryAimAtLevel(Ray ray, float level, out Vector3 point)
        {
            point = default;
            if (Mathf.Abs(ray.direction.y) <= 0.01f)
                return false;
            float t = (level - ray.origin.y) / ray.direction.y;
            point = ray.origin + ray.direction * t;
            return t > 0f;
        }

        #region Generic

        /// <summary>The squared length of <paramref name="v"/> on the ground plane (X, Z).</summary>
        public static float FlatSqrMagnitude(Vector3 v) => new Vector2(v.x, v.z).sqrMagnitude;

        #endregion
    }
}
