using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>How a <see cref="SurfaceWalkUseCase"/> walker feels and moves (its numbers already at its scale).</summary>
    public struct SurfaceWalker
    {
        public float probeAhead;     // m, the ray that finds a wall in front
        public float probeForward;   // m ahead the down-ahead and wrap rays start
        public float height;         // m, the body over the surface
        public float speed;          // m/s
        public float upRate;         // 1/s its up follows the surface
        public float heightRate;     // 1/s it keeps its height
        public float gravity;        // m/s² falling
    }

    /// <summary>
    /// Walking any surface (the spider, the centipede): rays against the voxel world that pass loose things, the up
    /// turning to the surface's with the forward going round with it, the way to a goal on the plane it stands on (up and
    /// over a wall, back onto the map), and a plain walker's sensing and move (rays under it, ahead and round an edge).
    /// </summary>
    public static class SurfaceWalkUseCase
    {
        /// <summary>
        /// The nearest hit along a ray against the voxel world's colliders; tanks, debris and anything loose (a
        /// non-kinematic rigidbody) are passed through, as is anything the ray starts inside.
        /// </summary>
        public static bool Cast(RaycastHit[] hits, Vector3 origin, Vector3 dir, float length, out RaycastHit best)
        {
            int count = Physics.RaycastNonAlloc(origin, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            return PhysicsQueryUseCase.NearestHit(hits, count, true, true, out best);
        }

        /// <summary>The face a ray hit spans a metre and more across it: the rays either side hit it about as far off.</summary>
        public static bool Broad(RaycastHit[] hits, Vector3 from, Vector3 dir, Vector3 side, float distance)
        {
            for (int s = -1; s <= 1; s += 2)
                if (!Cast(hits, from + side * (s * 0.6f), dir, distance + 1.5f, out RaycastHit hit) || Mathf.Abs(hit.distance - distance) > 0.8f)
                    return false;
            return true;
        }

        /// <summary>The up turns towards <paramref name="to"/> by <paramref name="k"/>; the forward goes round with it (on the ground into a wall becomes up the wall).</summary>
        public static void Turn(ref Vector3 up, ref Vector3 forward, Vector3 to, float k)
        {
            Vector3 next = Vector3.Slerp(up, to, k).normalized;
            forward = Quaternion.FromToRotation(up, next) * forward;
            up = next;
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
            if (forward.sqrMagnitude < 1e-4f)
                forward = Vector3.ProjectOnPlane(Vector3.forward, up).normalized;
        }

        /// <summary>
        /// The way to <paramref name="goal"/> on the plane of <paramref name="up"/>: on a wall with the goal beyond it,
        /// straight up and over; off the map (it climbed out over an edge house), back in. Zero when there is none.
        /// </summary>
        public static Vector3 Toward(Vector3 goal, Vector3 p, Vector3 up, Vector2 mapMin, Vector2 mapMax)
        {
            Vector3 to = goal - p;
            Vector3 along = Vector3.ProjectOnPlane(to, up);
            if (up.y < 0.6f && Vector3.Dot(Flat(to), Flat(up)) < 0f)
                along = Vector3.ProjectOnPlane(Vector3.up, up).normalized * 3f + along.normalized;
            if (p.x < mapMin.x || p.x > mapMax.x || p.z < mapMin.y || p.z > mapMax.y)
                along = Vector3.ProjectOnPlane(ClampToMap(p, mapMin, mapMax) - p, up) + along.normalized * 0.1f;
            return along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.zero;
        }

        /// <summary>The point kept inside the map's XZ corners.</summary>
        public static Vector3 ClampToMap(Vector3 p, Vector2 mapMin, Vector2 mapMax) =>
            new(Mathf.Clamp(p.x, mapMin.x, mapMax.x), p.y, Mathf.Clamp(p.z, mapMin.y, mapMax.y));

        /// <summary>
        /// A plain walker's surface at <paramref name="p"/>: the sum of the normals its up should turn to (under it, a wall
        /// ahead weighted by nearness, down ahead, round an outer edge), the point under it (<paramref name="hasSurface"/>),
        /// how far a wall ahead is (<paramref name="ahead"/>).
        /// </summary>
        public static Vector3 Sense(RaycastHit[] hits, in SurfaceWalker w, Vector3 p, Vector3 up, Vector3 forward, out bool hasSurface,
            out Vector3 surface, out float ahead)
        {
            Vector3 normals = Vector3.zero;
            hasSurface = false;
            surface = default;
            ahead = float.MaxValue;
            if (Cast(hits, p + up * 0.4f, -up, w.height * 3f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }
            if (Cast(hits, p, forward, w.probeAhead, out hit))
            {
                ahead = hit.distance;
                normals += hit.normal * ((1f - hit.distance / w.probeAhead) * 3f);
            }
            if (ahead > w.probeForward)
            {
                Vector3 front = p + forward * w.probeForward;
                if (Cast(hits, front + up * 0.4f, -up, w.height * 3f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                else if (Cast(hits, front - up * (w.height + 0.5f), -forward, w.probeForward * 2f, out hit))
                {
                    normals += hit.normal * 1.5f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
            }
            return normals;
        }

        /// <summary>
        /// A plain walker's move this frame: on a surface its up turns to <paramref name="normals"/>, it goes on along its
        /// forward (unless a wall is right ahead) and eases to its height over the surface; with nothing under it it falls.
        /// </summary>
        public static void Move(in SurfaceWalker w, ref Vector3 p, ref Vector3 up, ref Vector3 forward, ref Vector3 fall, Vector3 normals,
            bool hasSurface, Vector3 surface, float ahead, float dt)
        {
            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                fall = Vector3.zero;
                Turn(ref up, ref forward, normals.normalized, SpringUseCase.SmoothRate(dt, w.upRate));
                if (ahead > w.height * 0.8f)
                    p += forward * (w.speed * dt); // smooth: no dashes (the user)
                p = Vector3.Lerp(p, surface + up * w.height, SpringUseCase.SmoothRate(dt, w.heightRate));
            }
            else
            {
                fall += Vector3.down * (w.gravity * dt);
                p += fall * dt;
                Turn(ref up, ref forward, Vector3.up, SpringUseCase.SmoothRate(dt, 3f));
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
