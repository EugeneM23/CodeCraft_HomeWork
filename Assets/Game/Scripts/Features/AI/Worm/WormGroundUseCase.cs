using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The worm's ground (the user: the cracks are in the ground, never stuck on the buildings): where the voxel ground's
    /// surface is, whether something stands on it, bites out of it and sprays of its crumbs. The ray buffer is the
    /// caller's.
    /// </summary>
    public static class WormGroundUseCase
    {
        /// <summary>The voxel ground's surface under a point (houses, roofs, tanks and debris are passed through).</summary>
        public static bool TryGetGround(Vector3 above, RaycastHit[] hits, out Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(above.x, 60f, above.z), Vector3.down, hits, 120f, ~0,
                QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            point = above;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= best || !IsGround(hit.collider))
                    continue;
                best = hit.distance;
                point = hit.point;
            }
            return best < float.MaxValue;
        }

        /// <summary>Something standing on the ground at this point (a house, a wall): no slabs heave up there.</summary>
        public static bool IsCovered(Vector3 ground, RaycastHit[] hits)
        {
            int count = Physics.RaycastNonAlloc(ground + Vector3.up * 0.3f, Vector3.up, hits, 6f, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                    continue; // debris, tanks
                if (!IsGround(hit.collider))
                    return true;
            }
            return false;
        }

        /// <summary>A bite out of the voxel ground alone: the houses and walls round it are spared.</summary>
        public static void Bite(Vector3 centre, float radius, float force, int debris)
        {
            VoxelBody ground = TerrainUnder(centre);
            if (ground == null)
                return;
            int taken = ground.CarveSphere(centre, radius, force, debris);
            VoxelSignals.RaiseCarved(centre, radius, taken);
        }

        /// <summary>
        /// A spray of our ground's crumbs (the user: bright and juicy): <paramref name="count"/> voxel cubes in the colours
        /// of the ground at <paramref name="at"/> — its top (grass, road) and the soil under it — thrown up at
        /// <paramref name="minSpeed"/>..<paramref name="maxSpeed"/> m/s and out round a spot of <paramref name="spread"/> m;
        /// one in eight a bigger clod.
        /// </summary>
        public static void Crumbs(Vector3 at, int count, float minSpeed, float maxSpeed, float spread)
        {
            VoxelDebris debris = VoxelWorld.Instance != null ? VoxelWorld.Instance.Debris : null;
            VoxelBody ground = TerrainUnder(at);
            if (debris == null)
                return;
            Color32 top = new(60, 90, 30, 255), soil = new(80, 58, 36, 255);
            if (ground != null)
            {
                if (ground.TryGetColor(at + Vector3.up * 0.05f, out Color32 t))
                    top = t;
                if (ground.TryGetColor(at + Vector3.down * 0.35f, out Color32 s))
                    soil = s;
            }
            for (int i = 0; i < count; i++)
            {
                RollCrumb(at, spread, minSpeed, maxSpeed, top, soil, out Vector3 from, out Vector3 velocity, out Color32 c,
                    out float size);
                if (debris.Spawn(from, velocity, c, size) < 0)
                    break; // the debris is full
            }
        }

        /// <summary>
        /// One crumb of <see cref="Crumbs"/>: where it starts, how it is thrown (up, leaning out from the middle), its
        /// colour (the top's or the soil's, a shade off) and its size (one in eight a bigger clod).
        /// </summary>
        public static void RollCrumb(Vector3 at, float spread, float minSpeed, float maxSpeed, Color32 top, Color32 soil,
            out Vector3 from, out Vector3 velocity, out Color32 colour, out float size)
        {
            Vector2 disc = Random.insideUnitCircle * spread;
            from = at + new Vector3(disc.x, 0.05f, disc.y);
            // Up, leaning out from the middle.
            Vector3 outward = new Vector3(disc.x, 0f, disc.y) + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 0.6f;
            Vector3 dir = (Vector3.up * Random.Range(1.2f, 2.2f) + outward.normalized * Random.Range(0.3f, 1f)).normalized;
            float speed = Random.Range(minSpeed, maxSpeed);
            bool clod = Random.value < 0.125f;
            Color32 c = Random.value < 0.4f ? top : soil;
            float k = Random.Range(0.8f, 1.15f);
            colour = new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
            velocity = dir * speed;
            size = clod ? Random.Range(0.18f, 0.3f) : Random.Range(0.07f, 0.13f);
        }

        private static bool IsGround(Collider collider)
        {
            if (collider == null)
                return false;
            VoxelBody body = collider.GetComponentInParent<VoxelBody>();
            return body != null && body.IsTerrain;
        }

        private static VoxelBody TerrainUnder(Vector3 at)
        {
            var bodies = VoxelWorld.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody b = bodies[i];
                if (b == null || !b.IsCreated || !b.IsTerrain)
                    continue;
                Bounds bounds = b.WorldBounds;
                if (at.x >= bounds.min.x && at.x <= bounds.max.x && at.z >= bounds.min.z && at.z <= bounds.max.z)
                    return b;
            }
            return null;
        }
    }
}
