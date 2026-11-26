using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The pool of liquid mud (MudPool, a draft): where it goes, which of its cells are mud, how its height
    /// field waves, how a tank's hull pushes the mud aside and how the mud holds the tank back and splashes,
    /// and the boxes it is drawn with. Cells are an N x N grid, index x + N * z, centred on the pool.
    /// </summary>
    public static class MudPoolUseCase
    {
        public const int N = 48;
        public const float CELL = 0.16f;
        public const float RADIUS = N * CELL * 0.5f - CELL;
        public const float SLAB = 0.3f;
        public const float STEP = 1f / 60f;
        private const float WAVE = 0.55f;
        private const float DAMPING = 0.985f;
        private const float DRAG = 1.6f;
        private const float SINK_DEPTH = 0.85f;

        /// <summary>How far (m) the dug ground under a cell must lie below the surface for the cell to be mud.</summary>
        private const float SURFACE_CLEARANCE = 0.12f;

        private static readonly Color32 MudColour = new(74, 52, 34, 255);

        /// <summary>Where the pool is asked for: 12 m ahead of the player and 9 m to its left.</summary>
        public static Vector3 PickSpot(Vector3 playerPosition, Vector3 playerForward)
        {
            Vector3 forward = Vector3.ProjectOnPlane(playerForward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            return playerPosition + forward * 12f - right * 9f;
        }

        /// <summary>
        /// The <paramref name="k"/>-th place tried round the <paramref name="asked"/> one: the spot itself
        /// first, then out along a widening spiral.
        /// </summary>
        public static Vector3 ComputeCandidate(Vector3 asked, int k)
        {
            float angle = k * 0.9f;
            float reach = k == 0 ? 0f : 4f + k * 1.5f;
            return asked + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * reach;
        }

        /// <summary>Not under the tank: it starts on firm ground and drives in.</summary>
        public static bool IsUnderTank(Vector3 candidate, Vector3 tankPosition) =>
            Vector2.Distance(new Vector2(candidate.x, candidate.z), new Vector2(tankPosition.x, tankPosition.z)) < RADIUS + 6f;

        /// <summary>Voxel ground under <paramref name="c"/> with nothing else (a house, a wall, a tree) in the pool's reach.</summary>
        public static bool TryFindOpenGround(Vector3 c, RaycastHit[] hits, Collider[] near, out RaycastHit ground)
        {
            ground = default;
            int n = Physics.RaycastNonAlloc(c + Vector3.up * 30f, Vector3.down, hits, 80f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                VoxelBody body = hits[i].collider.GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain || hits[i].point.y <= best)
                    continue;
                best = hits[i].point.y;
                ground = hits[i];
            }
            if (ground.collider == null)
                return false;

            int count = Physics.OverlapSphereNonAlloc(ground.point + Vector3.up * (RADIUS + 0.3f), RADIUS + 0.5f, near, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                VoxelBody body = near[i].GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            return true;
        }

        /// <summary>The surface's level over the dug ground: a little under where the ground was struck.</summary>
        public static float ComputeLevel(float groundY) => groundY - 0.12f;

        /// <summary>
        /// Keeps only the cells over the dug ground (the bowl is shallow at its rim; a cell there would stick
        /// out over the grass): <paramref name="inside"/> is set for each cell within the radius whose voxel
        /// ground lies far enough under <paramref name="level"/>.
        /// </summary>
        public static void MarkMudCells(bool[] inside, Vector3 centre, float level, RaycastHit[] hits)
        {
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                Vector2 p = ComputeCellOffset(x, z);
                int i = x + N * z;
                inside[i] = false;
                if (p.magnitude > RADIUS)
                    continue;
                Vector3 at = new(centre.x + p.x, level + 3f, centre.z + p.y);
                if (!TryFindTerrainBelow(at, hits, out float groundY))
                    continue;
                inside[i] = groundY < level - SURFACE_CLEARANCE;
            }
        }

        /// <summary>The highest voxel terrain within 10 m under <paramref name="from"/>.</summary>
        public static bool TryFindTerrainBelow(Vector3 from, RaycastHit[] hits, out float y)
        {
            y = float.MinValue;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, hits, 10f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].collider.GetComponentInParent<VoxelBody>() is { IsTerrain: true } && hits[i].point.y > y)
                    y = hits[i].point.y;
            return y > float.MinValue;
        }

        /// <summary>A cell's offset (m, XZ) from the pool's centre.</summary>
        public static Vector2 ComputeCellOffset(int x, int z) => new((x - (N - 1) * 0.5f) * CELL, (z - (N - 1) * 0.5f) * CELL);

        /// <summary>The tank's solid colliders as one box in its own space.</summary>
        public static Bounds MeasureHull(Rigidbody body) =>
            MeasureBoxColliders(body.transform, new Bounds(Vector3.up, new Vector3(2.2f, 1.6f, 3.6f)));

        // ---------- The mud ----------

        /// <summary>One step of the mud's waves: each cell pulled toward its neighbours' mean, damped, clamped.</summary>
        public static void StepWaves(float[] h, float[] v, bool[] inside) =>
            StepHeightField(h, v, inside, N, WAVE, DAMPING, -SINK_DEPTH, 0.5f);

        /// <summary>
        /// Where the hull is under the surface, the mud is pushed out of it and up round it. False (nothing
        /// done) while the tank is well off the pool.
        /// </summary>
        public static bool Displace(float[] h, float[] v, bool[] inside, Transform tank, in Bounds hullLocal,
            Vector3 poolPosition, float level)
        {
            Vector3 local = tank.InverseTransformPoint(poolPosition);
            if (new Vector2(local.x, local.z).magnitude > RADIUS + 4f)
                return false;

            for (int z = 1; z < N - 1; z++)
            for (int x = 1; x < N - 1; x++)
            {
                int i = x + N * z;
                if (!inside[i])
                    continue;
                Vector2 o = ComputeCellOffset(x, z);
                Vector3 world = new(poolPosition.x + o.x, level + h[i], poolPosition.z + o.y);
                Vector3 p = tank.InverseTransformPoint(world);
                if (p.x < hullLocal.min.x || p.x > hullLocal.max.x || p.z < hullLocal.min.z || p.z > hullLocal.max.z)
                    continue;
                float bottom = tank.TransformPoint(new Vector3(p.x, hullLocal.min.y, p.z)).y - level;
                if (h[i] <= bottom)
                    continue;
                float excess = h[i] - bottom;
                h[i] = bottom;
                v[i] = 0f;
                // The mud goes to the sides and swells there.
                float share = excess * 0.25f;
                v[i - 1] += share; v[i + 1] += share; v[i - N] += share; v[i + N] += share;
            }
            return true;
        }

        /// <summary>Whether a tank with its centre of mass at <paramref name="centreOfMass"/> is in the mud.</summary>
        public static bool IsInMud(Vector3 centreOfMass, Vector3 poolPosition, float level)
        {
            Vector2 flat = new(centreOfMass.x - poolPosition.x, centreOfMass.z - poolPosition.z);
            return flat.magnitude <= RADIUS && centreOfMass.y <= level + 0.6f;
        }

        /// <summary>A tank in the mud is held back: its ground speed after <paramref name="dt"/> s of drag.</summary>
        public static Vector3 ApplyDrag(Vector3 velocity, float dt)
        {
            float keep = Mathf.Exp(-DRAG * dt);
            return new Vector3(velocity.x * keep, velocity.y, velocity.z * keep);
        }

        /// <summary>
        /// A tank moving through the mud throws it: 40 clumps a second per m/s, carried over between frames in
        /// <paramref name="splashDebt"/>, flung out from either side of the hull's bottom. Nothing under 0.5 m/s.
        /// Stops when the debris pool is full.
        /// </summary>
        public static void Splash(VoxelDebris debris, Transform tank, in Bounds hullLocal, Vector3 velocity, float level,
            float dt, ref float splashDebt)
        {
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            if (speed < 0.5f)
                return;
            splashDebt += speed * 40f * dt;
            while (splashDebt >= 1f)
            {
                splashDebt -= 1f;
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 at = tank.TransformPoint(new Vector3(side * hullLocal.extents.x, hullLocal.min.y + 0.2f,
                    Random.Range(hullLocal.min.z, hullLocal.max.z)));
                at.y = Mathf.Max(at.y, level + 0.05f);
                Vector3 throwOut = tank.right * side * Random.Range(1f, 3f) + Vector3.up * Random.Range(2f, 4.5f) - velocity * 0.2f;
                if (debris.Spawn(at, throwOut, JitterColour(MudColour, Random.Range(0.8f, 1.15f)), Random.Range(0.05f, 0.1f)) < 0)
                    break;
            }
        }

        // ---------- Drawing ----------

        /// <summary>
        /// The boxes the mud is drawn with this frame: one per mud cell, swollen ones (over 5 cm up) in
        /// <paramref name="light"/>, the rest in <paramref name="dark"/>.
        /// </summary>
        public static void BuildMatrices(float[] h, bool[] inside, Vector3 poolPosition, float level, Matrix4x4[] dark,
            Matrix4x4[] light, out int darkCount, out int lightCount)
        {
            darkCount = 0;
            lightCount = 0;
            Vector3 size = new(CELL, SLAB, CELL);
            for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int i = x + N * z;
                if (!inside[i])
                    continue;
                Vector2 o = ComputeCellOffset(x, z);
                // Snapped to a 4 cm step: the surface stays blocky, like the voxels round it.
                float y = Mathf.Round((level + h[i]) / 0.04f) * 0.04f - SLAB * 0.5f;
                var m = Matrix4x4.TRS(new Vector3(poolPosition.x + o.x, y, poolPosition.z + o.y), Quaternion.identity, size);
                if (h[i] > 0.05f)
                    light[lightCount++] = m;
                else
                    dark[darkCount++] = m;
            }
        }

        #region Generic

        /// <summary>
        /// One step of a square <paramref name="n"/> x <paramref name="n"/> height field (index x + n * z):
        /// every live inner cell's speed moves <paramref name="wave"/> of the way toward its live neighbours'
        /// mean and is damped by <paramref name="damping"/>; then every live cell's height moves by its speed,
        /// clamped to <paramref name="min"/>..<paramref name="max"/>.
        /// </summary>
        public static void StepHeightField(float[] h, float[] v, bool[] live, int n, float wave, float damping, float min,
            float max)
        {
            for (int z = 1; z < n - 1; z++)
            for (int x = 1; x < n - 1; x++)
            {
                int i = x + n * z;
                if (!live[i])
                    continue;
                float sum = 0f;
                int count = 0;
                if (live[i - 1]) { sum += h[i - 1]; count++; }
                if (live[i + 1]) { sum += h[i + 1]; count++; }
                if (live[i - n]) { sum += h[i - n]; count++; }
                if (live[i + n]) { sum += h[i + n]; count++; }
                float avg = count > 0 ? sum / count : h[i];
                v[i] = (v[i] + (avg - h[i]) * wave) * damping;
            }

            for (int i = 0; i < h.Length; i++)
                if (live[i])
                    h[i] = Mathf.Clamp(h[i] + v[i], min, max);
        }

        /// <summary>
        /// The solid box colliders under <paramref name="root"/> as one box in its own space;
        /// <paramref name="fallback"/> when it has none. Allocates (GetComponentsInChildren): not per frame.
        /// </summary>
        public static Bounds MeasureBoxColliders(Transform root, Bounds fallback)
        {
            bool any = false;
            var b = new Bounds();
            foreach (Collider c in root.GetComponentsInChildren<Collider>())
            {
                if (c.isTrigger || c is not BoxCollider box)
                    continue;
                Vector3 e = box.size * 0.5f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = box.center + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                    Vector3 local = root.InverseTransformPoint(box.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(local, Vector3.zero); any = true; }
                    else b.Encapsulate(local);
                }
            }
            return any ? b : fallback;
        }

        /// <summary><paramref name="colour"/> lightened or darkened by <paramref name="k"/>, clamped at white; alpha opaque.</summary>
        public static Color32 JitterColour(Color32 colour, float k) =>
            new((byte)Mathf.Min(255, colour.r * k), (byte)Mathf.Min(255, colour.g * k), (byte)Mathf.Min(255, colour.b * k), 255);

        #endregion
    }
}
