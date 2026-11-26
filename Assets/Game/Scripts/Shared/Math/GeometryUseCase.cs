using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Plain geometry on the ground and along paths, shared by every feature: points on a circle, a ring and a footprint,
    /// distances and axes on the ground, a polyline's length and a point along it, a linear falloff with distance.
    /// </summary>
    public static class GeometryUseCase
    {
        /// <summary>Point <paramref name="index"/> of <paramref name="count"/> evenly round a circle of <paramref name="radius"/> about <paramref name="centre"/>, at height <paramref name="y"/>.</summary>
        public static Vector3 PointOnCircle(Vector3 centre, float radius, float y, int index, int count)
        {
            float a = index * Mathf.PI * 2f / count;
            return new Vector3(centre.x + Mathf.Cos(a) * radius, y, centre.z + Mathf.Sin(a) * radius);
        }

        /// <summary>A random point on the ground ring <paramref name="minDistance"/>..<paramref name="maxDistance"/> m round <paramref name="centre"/> (its height kept). Random: the direction, then the distance.</summary>
        public static Vector3 ScatterOnRing(Vector3 centre, float minDistance, float maxDistance)
        {
            Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(minDistance, maxDistance);
            return centre + new Vector3(ring.x, 0f, ring.y);
        }

        /// <summary>A random point over <paramref name="bounds"/>' footprint, <paramref name="inset"/> m in from its sides, at height <paramref name="y"/>. Random: x, then z.</summary>
        public static Vector3 RandomPointInFootprint(Bounds bounds, float inset, float y) =>
            new(Random.Range(bounds.min.x + inset, bounds.max.x - inset), y, Random.Range(bounds.min.z + inset, bounds.max.z - inset));

        /// <summary>The squared length of <paramref name="v"/> on the ground (its height left out).</summary>
        public static float FlatSqrMagnitude(Vector3 v) => new Vector2(v.x, v.z).sqrMagnitude;

        /// <summary>The way from <paramref name="from"/> to <paramref name="to"/> on the ground (its height left out).</summary>
        public static Vector3 Flat(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            return way;
        }

        /// <summary>The ground axes of <paramref name="direction"/>: its forward with the climb dropped, and the right of that.</summary>
        public static void FlattenAxes(Vector3 direction, out Vector3 forward, out Vector3 right)
        {
            forward = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            right = Vector3.Cross(Vector3.up, forward);
        }

        /// <summary>1 up to <paramref name="near"/>, falling linearly to 0 at <paramref name="far"/>.</summary>
        public static float LinearFalloff(float distance, float near, float far) =>
            1f - Mathf.Clamp01((distance - near) / (far - near));

        /// <summary>The length of the polyline <paramref name="path"/> (0 for under two points).</summary>
        public static float PathLength(List<Vector3> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++)
                length += Vector3.Distance(path[i - 1], path[i]);
            return length;
        }

        /// <summary>
        /// The point <paramref name="distance"/> m along <paramref name="path"/> and the way on there; past its end the
        /// end itself. False for a path of under two points.
        /// </summary>
        public static bool SampleAlongPath(List<Vector3> path, float distance, out Vector3 position, out Vector3 direction)
        {
            position = default;
            direction = Vector3.forward;
            float left = distance;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 a = path[i - 1];
                Vector3 b = path[i];
                float length = Vector3.Distance(a, b);
                if (left > length && i < path.Count - 1)
                {
                    left -= length;
                    continue;
                }

                direction = length > 1e-4f ? (b - a) / length : Vector3.forward;
                position = a + direction * Mathf.Min(left, length);
                return true;
            }
            return false;
        }
    }
}
