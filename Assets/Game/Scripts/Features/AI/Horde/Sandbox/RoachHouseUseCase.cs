using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The cockroach houses' outsides (SandboxHouseRoaches): the band round a house (<see cref="RoachHouseSurface"/>) -
    /// where on it a point is, its walls' normals rounded over the corners - and the house's walls, windows and roof read
    /// off its colliders and glass.
    /// </summary>
    /// <remarks>
    /// The rays look for the house's own colliders: a hit counts when the nearest <c>TBody</c> up the collider's parents
    /// is the house's body (its VoxelBody in the game; any component in the tests, where a bare VoxelBody has no grid).
    /// </remarks>
    public static class RoachHouseUseCase
    {
        // Smoothness (the user: jerks at corners and ledges looked like bugs).
        public const float CORNER = 0.22f;        // m either side of a corner the wall's normal is rounded over
        public const float OFF_WALL = 0.05f;      // m out from the wall's face
        public const float INSIDE_DEPTH = 1.1f;   // m in through the window before it is out of sight
        public const float WINDOW_JOIN = 0.9f;    // m: glass voxels this close are one window

        // ------------------------------------------------------------------ the band

        // The wall at u: a corner, the way along it and its outward normal.
        private static void Wall(RoachHouseSurface surface, float u, out Vector3 start, out Vector3 along, out Vector3 normal, out float s)
        {
            u = Mathf.Repeat(u, surface.Length);
            if (u < surface.Lx) { start = new Vector3(surface.XMin, 0f, surface.ZMin); along = Vector3.right; normal = Vector3.back; s = u; return; }
            u -= surface.Lx;
            if (u < surface.Lz) { start = new Vector3(surface.XMax, 0f, surface.ZMin); along = Vector3.forward; normal = Vector3.right; s = u; return; }
            u -= surface.Lz;
            if (u < surface.Lx) { start = new Vector3(surface.XMax, 0f, surface.ZMax); along = Vector3.left; normal = Vector3.forward; s = u; return; }
            u -= surface.Lx;
            start = new Vector3(surface.XMin, 0f, surface.ZMax); along = Vector3.back; normal = Vector3.left; s = u;
        }

        /// <summary>The point of the band at (u, v), <see cref="OFF_WALL"/> out from the wall's face.</summary>
        public static Vector3 Point(this RoachHouseSurface surface, float u, float v)
        {
            Wall(surface, u, out Vector3 start, out Vector3 along, out _, out float s);
            Vector3 p = start + along * s + surface.SmoothNormal(u) * OFF_WALL;
            p.y = surface.Ground + v;
            return p;
        }

        /// <summary>The outward normal of the wall at u.</summary>
        public static Vector3 Normal(this RoachHouseSurface surface, float u)
        {
            Wall(surface, u, out _, out _, out Vector3 normal, out _);
            return normal;
        }

        /// <summary>
        /// The wall's normal, rounded over the corners: within <see cref="CORNER"/> of one it turns half-way to the
        /// next wall's at the corner itself, so a roach going round it turns with it instead of flipping 90° in a frame.
        /// </summary>
        public static Vector3 SmoothNormal(this RoachHouseSurface surface, float u)
        {
            Wall(surface, u, out _, out Vector3 along, out Vector3 normal, out float s);
            float length = Mathf.Abs(along.x) > 0.5f ? surface.Lx : surface.Lz;
            if (s < CORNER)
                return Vector3.Slerp(normal, surface.Normal(u - s - 0.01f), 0.5f * (1f - s / CORNER));
            if (length - s < CORNER)
                return Vector3.Slerp(normal, surface.Normal(u + (length - s) + 0.01f), 0.5f * (1f - (length - s) / CORNER));
            return normal;
        }

        /// <summary>The way along the wall at u (u grows that way).</summary>
        public static Vector3 Along(this RoachHouseSurface surface, float u)
        {
            Wall(surface, u, out _, out Vector3 along, out _, out _);
            return along;
        }

        // The (u, v) of a point on (or near) the band: the wall it faces by its normal.
        public static Vector2 Coords(this RoachHouseSurface surface, Vector3 p, Vector3 normal)
        {
            float v = p.y - surface.Ground;
            if (normal.z < -0.5f) return new Vector2(Mathf.Clamp(p.x - surface.XMin, 0f, surface.Lx), v);
            if (normal.x > 0.5f) return new Vector2(surface.Lx + Mathf.Clamp(p.z - surface.ZMin, 0f, surface.Lz), v);
            if (normal.z > 0.5f) return new Vector2(surface.Lx + surface.Lz + Mathf.Clamp(surface.XMax - p.x, 0f, surface.Lx), v);
            return new Vector2(2f * surface.Lx + surface.Lz + Mathf.Clamp(surface.ZMax - p.z, 0f, surface.Lz), v);
        }

        // From a to b round the band the short way.
        public static float Delta(this RoachHouseSurface surface, float a, float b)
        {
            float d = Mathf.Repeat(b - a, surface.Length);
            return d > surface.Length * 0.5f ? d - surface.Length : d;
        }

        // The (u, v) way as a direction on the wall at u.
        public static Vector3 OnBand(RoachHouseSurface s, float u, Vector2 way) => s.Along(u) * way.x + Vector3.up * way.y;

        // Which of the band's four walls a point is nearest to (its outward normal).
        public static Vector3 NearestFace(RoachHouseSurface s, Vector3 p)
        {
            float[] d = { Mathf.Abs(p.x - s.XMin), Mathf.Abs(p.x - s.XMax), Mathf.Abs(p.z - s.ZMin), Mathf.Abs(p.z - s.ZMax) };
            int best = 0;
            for (int i = 1; i < 4; i++)
                if (d[i] < d[best])
                    best = i;
            return best switch { 0 => Vector3.left, 1 => Vector3.right, 2 => Vector3.back, _ => Vector3.forward };
        }

        // ------------------------------------------------------------------ the house

        /// <summary>
        /// A roach house measured (SandboxHouseRoaches, once): its walls as a band, its windows, the band's top kept
        /// a little over the highest window. Null: no body, or walls too short to crawl about.
        /// </summary>
        /// <remarks>Its parts are tested on their own: <see cref="Measure{TBody}"/>, <see cref="JoinGlass"/>,
        /// <see cref="PlaceWindows"/> and <see cref="FitTop"/>.</remarks>
        public static RoachHouse MeasureHouse(VoxelStructure structure, RaycastHit[] wallHits)
        {
            if (structure == null)
                return null;
            VoxelBody body = structure.GetComponentInChildren<VoxelBody>();
            if (body == null)
                return null;
            RoachHouseSurface surface = Measure(body, body.WorldBounds, wallHits);
            if (surface == null)
                return null;
            var house = new RoachHouse { Root = structure.transform, Body = body, Middle = body.WorldBounds.center, Surface = surface, Windows = FindWindows(body, surface) };
            FitTop(surface, house.Windows);
            return house;
        }

        /// <summary>The band's top: not much over the highest window (they crawl about the floors), 1.5 m at least.</summary>
        public static void FitTop(RoachHouseSurface surface, List<RoachHouseWindow> windows)
        {
            float topWindow = 0f;
            foreach (RoachHouseWindow w in windows)
                topWindow = Mathf.Max(topWindow, w.Spot.y);
            surface.Top = Mathf.Max(1.5f, Mathf.Min(surface.Top, topWindow + 1.2f));
        }

        // The house's walls, found with rays at them from outside (its bounds hold the roof's overhang and the porch too):
        // each side's face is the middle of what the rays hit.
        /// <param name="b">The body's world bounds.</param>
        public static RoachHouseSurface Measure<TBody>(TBody body, Bounds b, RaycastHit[] wallHits) where TBody : Component
        {
            float ground = b.min.y;
            var hits = new List<float>(16);
            float Face(Vector3 normal)
            {
                hits.Clear();
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                float half = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z))));
                float reach = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(normal.x), 0f, Mathf.Abs(normal.z))));
                foreach (float f in new[] { -0.6f, -0.3f, 0f, 0.3f, 0.6f })
                    foreach (float h in new[] { 1f, 2.2f })
                    {
                        Vector3 from = new Vector3(b.center.x, ground + h, b.center.z) + along * (f * half) + normal * (reach + 3f);
                        float outer = float.MinValue;
                        int count = Physics.RaycastNonAlloc(from, -normal, wallHits, reach + 3f, ~0, QueryTriggerInteraction.Ignore);
                        for (int k = 0; k < count; k++)
                        {
                            Component owner = wallHits[k].collider.GetComponentInParent<TBody>();
                            if (owner == body)
                                outer = Mathf.Max(outer, Vector3.Dot(wallHits[k].point, normal));
                        }
                        if (outer > float.MinValue)
                            hits.Add(outer);
                    }
                // Per ray the outermost hit is the wall (or something in front of it); the middle of them is the wall.
                // None: the bounds less half a metre.
                return SpawnUseCase.MedianOf(hits, Vector3.Dot(b.center, normal) + reach - 0.5f);
            }

            var s = new RoachHouseSurface
            {
                XMax = Face(Vector3.right),
                XMin = -Face(Vector3.left),
                ZMax = Face(Vector3.forward),
                ZMin = -Face(Vector3.back),
                Ground = ground,
                Top = b.size.y * 0.6f
            };
            return s.Lx > 1f && s.Lz > 1f ? s : null;
        }

        // The top of the house's body at (x, z): the first hit of a ray down from over it.
        /// <param name="b">The body's world bounds.</param>
        public static bool RoofAt<TBody>(TBody body, Bounds b, float x, float z, RaycastHit[] wallHits, out float y) where TBody : Component
        {
            y = 0f;
            var from = new Vector3(x, b.max.y + 2f, z);
            int count = Physics.RaycastNonAlloc(from, Vector3.down, wallHits, b.size.y + 4f, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int k = 0; k < count; k++)
                if (wallHits[k].point.y > y || !found)
                {
                    Component owner = wallHits[k].collider.GetComponentInParent<TBody>();
                    if (owner == body)
                    {
                        y = wallHits[k].point.y;
                        found = true;
                    }
                }
            return found;
        }

        // How far in from the band's point the house's real face is (the first hit going in), or the fallback.
        /// <param name="body">The house's body: its colliders are under it, on its layer.</param>
        public static float WallDepth(Component body, Vector3 pos, Vector3 normal, float fallback, RaycastHit[] hits)
        {
            if (body == null)
                return fallback;
            Vector3 from = pos + normal * 1.5f;
            int n = Physics.RaycastNonAlloc(from, -normal, hits, 5f, 1 << body.gameObject.layer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (hits[i].distance < best && hits[i].collider.transform.IsChildOf(body.transform))
                    best = hits[i].distance;
            return best < float.MaxValue ? best - 1.5f : fallback;
        }

        // ------------------------------------------------------------------ the windows

        // The glass voxels gathered into windows, each placed on the band.
        /// <remarks>Its parts are tested on their own: <see cref="JoinGlass"/> and <see cref="PlaceWindows"/>.</remarks>
        public static List<RoachHouseWindow> FindWindows(VoxelBody body, RoachHouseSurface surface)
        {
            var windows = new List<RoachHouseWindow>();
            int count = body.GlassCount;
            if (count == 0)
                return windows;
            var clusters = new List<(Vector3 sum, int n)>();
            int step = Mathf.Max(1, count / 2000); // a big house's glass, sampled
            for (int i = 0; i < count; i += step)
            {
                if (!body.TryGetGlassPoint(i, out Vector3 p))
                    continue;
                JoinGlass(clusters, p);
            }

            PlaceWindows(clusters, body.WorldBounds.center, surface, windows);
            return windows;
        }

        /// <summary>A glass voxel into the first window it is close to (<see cref="WINDOW_JOIN"/>), else a window of its own.</summary>
        public static void JoinGlass(List<(Vector3 sum, int n)> clusters, Vector3 p)
        {
            int best = -1;
            for (int c = 0; c < clusters.Count; c++)
            {
                Vector3 centre = clusters[c].sum / clusters[c].n;
                if (Mathf.Abs(centre.x - p.x) < WINDOW_JOIN && Mathf.Abs(centre.z - p.z) < WINDOW_JOIN
                    && Mathf.Abs(centre.y - p.y) < WINDOW_JOIN * 1.4f)
                {
                    best = c;
                    break;
                }
            }
            if (best < 0)
                clusters.Add((p, 1));
            else
                clusters[best] = (clusters[best].sum + p, clusters[best].n + 1);
        }

        /// <summary>
        /// Each gathered window placed on the band: the middle of its glass, the way out through it (the side of the
        /// house's <paramref name="middle"/> it is on) and its (u, v).
        /// </summary>
        public static void PlaceWindows(List<(Vector3 sum, int n)> clusters, Vector3 middle, RoachHouseSurface surface, List<RoachHouseWindow> windows)
        {
            foreach (var c in clusters)
            {
                Vector3 centre = c.sum / c.n;
                Vector3 outward = centre - new Vector3(middle.x, centre.y, middle.z);
                outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z) ? new Vector3(Mathf.Sign(outward.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(outward.z));
                windows.Add(new RoachHouseWindow { Glass = centre, Out = outward, Spot = surface.Coords(centre, outward) });
            }
        }
    }
}
