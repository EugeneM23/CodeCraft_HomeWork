using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// What <see cref="SpiderBoss"/> feels round its body each frame: the surface under it, a wall (or an overhang, or a
    /// low ceiling) ahead, a low thing to step over, a roof across a gap, a wall beside it, the face round an outer edge.
    /// Their normals, weighted, are what its up turns to (<see cref="SpiderBodyUseCase.Move"/>).
    /// </summary>
    public static class SpiderSurfaceUseCase
    {
        public const float PROBE_AHEAD = 2.2f;     // m, the ray that finds a wall in front
        public const float PROBE_FORWARD = 1.5f;   // m, how far ahead the down-ahead and wrap rays start

        // ---- Across a narrow gap (the user: between two houses its legs reach across - it can walk the roofs) ----
        public const float BRIDGE_FROM = 2.5f, BRIDGE_REACH = 5f;   // m ahead of the body a roof across a gap is looked for
        public const float BRIDGE_HOLD = 0.4f;   // s the body holds level over the gap after it last saw the far roof

        // ---- Low things in the way: stepped over, not climbed ----
        public const float LOW_TOP = 1f;         // m over its body's height above its middle: a wall that ends below that is low
        public const float STEP_UP_HOLD = 0.5f;  // s the body keeps over a low thing's top after it last saw it

        // ---- A wall beside it ----
        public const float SIDE_PROBE = 2.8f;    // m to either side it looks for a wall
        public const float SIDE_ROOM = 2.2f;     // m it keeps its middle off a wall beside it
        public const float SIDE_LEAN = 1.2f;     // how much a wall beside it rolls its body, against the rays' 1

        // ---- An overhang ahead ----
        public const float HEADROOM = 1.4f;      // m over its middle it also looks ahead for an overhang (a porch roof)
        public const float CEILING_AHEAD = 1.2f, CEILING_CLEAR = 1.8f;   // m: a ceiling this near over a spot this far ahead is too low to go under

        /// <summary>
        /// The surface round the body at <paramref name="p"/>: the sum of the normals its up should turn to, the point
        /// under it (<paramref name="hasSurface"/>), how far a wall ahead is (<paramref name="ahead"/>). Also keeps the
        /// wall ahead, the low thing, the bridge and the wall beside in <paramref name="s"/> for the move and the legs.
        /// </summary>
        public static Vector3 Sense(SpiderBodyState s, Vector3 p, float dt, out bool hasSurface, out Vector3 surface, out float ahead)
        {
            Vector3 normals = Vector3.zero;
            hasSurface = false;
            surface = default;
            ahead = float.MaxValue;
            float heading = SpiderSteerUseCase.Heading(s);

            s.bridge -= dt;
            if (Cast(s.hits, p + s.up * 0.5f, -s.up, SpiderTuning.BodyHeight * 2.5f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }
            else if (s.bridge > 0f)
            {
                // Over a gap between two roofs (Bridge): nothing under it - it holds its height and keeps level.
                normals += s.up;
                surface = p - s.up * SpiderBodyUseCase.Height(s, dt);
                hasSurface = true;
            }

            // A wall in front, looked for further the faster it goes (the user: it should see the house coming, turn its
            // body up onto it in time and set its front feet on it, not run its body into it): the closer, the more the
            // body turns up onto it - more steeply as it nears. Backing up, behind it.
            float probe = SpiderBodyUseCase.Probe(s);
            s.wallDistance = float.MaxValue;
            s.stepUpFor -= dt;
            if (Cast(s.hits, p, s.forward * heading, probe, out hit)
                && (hit.distance <= PROBE_AHEAD || Broad(s.hits, p, s.forward * heading, Vector3.Cross(s.forward, s.up).normalized, hit.distance))) // far off: a house's face, not a lamp post
            {
                if (Low(s, p, hit, dt, out Vector3 top))
                {
                    // A low thing (a chimney, a parapet, a car - the user: it got stuck trying to climb a chimney): it is
                    // not climbed like a wall; the body rises over its top and walks on over it.
                    s.stepUp = top;
                    s.stepUpFor = STEP_UP_HOLD;
                }
                else
                {
                    ahead = hit.distance;
                    float w = 1f - hit.distance / probe;
                    normals += hit.normal * (w * 3f + w * w * 3f);
                    s.wallNormal = hit.normal;
                    s.wallPoint = hit.point;
                    s.wallDistance = hit.distance;
                }
            }
            // Over its back too: an overhang ahead (a porch's roof, a balcony, an eave) is a wall to climb from outside,
            // not a hole to creep under (the user: by a house it got stuck - it had walked in under a porch roof, a metre
            // over its back, and its legs had no room).
            if (s.wallDistance == float.MaxValue && s.up.y > 0.6f
                && Cast(s.hits, p + s.up * HEADROOM, s.forward * heading, probe, out RaycastHit eave)
                && Vector3.Dot(eave.normal, s.forward * heading) < -0.5f)
            {
                ahead = Mathf.Min(ahead, eave.distance);
                float w = 1f - eave.distance / probe;
                normals += eave.normal * (w * 3f + w * w * 3f);
                s.wallNormal = eave.normal;
                s.wallPoint = eave.point;
                s.wallDistance = eave.distance;
                s.stepUpFor = 0f; // not a low thing to step over: what is low was the gap under it
            }
            // A low ceiling just ahead, over where its back would be (it is about to creep in under a porch roof): it does
            // not go in; it stops and turns its body up the overhang's front instead, to climb onto it from outside.
            else if (s.up.y > 0.6f && Cast(s.hits, p + s.forward * (CEILING_AHEAD * heading), s.up, CEILING_CLEAR, out RaycastHit ceiling)
                     && Vector3.Dot(ceiling.normal, s.up) < -0.5f)
            {
                ahead = Mathf.Min(ahead, CEILING_AHEAD * 0.5f);
                normals += -s.forward * heading * 2f;
                s.wallNormal = -s.forward * heading;
                s.wallPoint = ceiling.point;
                s.wallDistance = CEILING_AHEAD;
            }

            // A wall beside it (the user: by a house its legs had nowhere to go and folded up): it rolls a little so its
            // underside turns towards the wall - the legs on that side go up the wall, the others down - and keeps off it.
            SideWalls(s, p, ref normals);

            if (ahead > PROBE_FORWARD)
            {
                // Ahead the way it goes: backing up, behind it (the user: backing off a roof it went over the edge blind).
                Vector3 front = p + s.forward * (PROBE_FORWARD * heading);
                if (Cast(s.hits, front + s.up * 0.5f, -s.up, SpiderTuning.BodyHeight * 2.5f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                // Nothing under the front, but a roof (or any flat top) across a narrow gap at about its own height
                // (the user: between two houses it climbed down into the alley though its legs reach across): it goes
                // over the gap level, its feet on both edges, and does not wrap down the wall.
                else if (Bridge(s, p, dt, out _))
                {
                    normals += s.up * 1.5f;
                    s.bridge = BRIDGE_HOLD;
                    if (!hasSurface)
                    {
                        surface = p - s.up * SpiderBodyUseCase.Height(s, dt);
                        hasSurface = true;
                    }
                }
                // Nothing under the front: an outer edge (the top of a wall, a roof's eave). Under the edge and back:
                // the face round the corner.
                else if (Cast(s.hits, front - s.up * (SpiderTuning.BodyHeight + 0.6f), -s.forward * heading, PROBE_FORWARD * 2f, out hit))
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

        /// <summary>A flat top (a roof) 2.5-5 m ahead at about its own height, upright as it is: it can go over to it level.</summary>
        public static bool Bridge(SpiderBodyState s, Vector3 p, float dt, out Vector3 across)
        {
            across = default;
            if (s.up.y < 0.5f)
                return false;
            float heading = SpiderSteerUseCase.Heading(s);
            for (float d = BRIDGE_FROM; d <= BRIDGE_REACH; d += 0.5f)
            {
                Vector3 at = p + s.forward * (d * heading);
                if (Cast(s.hits, at + s.up, -s.up, SpiderBodyUseCase.Height(s, dt) + 2.5f, out RaycastHit hit) && Vector3.Dot(hit.normal, s.up) > 0.6f)
                {
                    across = hit.point;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The face it is heading into ends low (a chimney, a parapet, a car): nothing there a little over its body's
        /// height above its middle. Its top, straight down just past the face. Upright only.
        /// </summary>
        public static bool Low(SpiderBodyState s, Vector3 p, RaycastHit wall, float dt, out Vector3 top)
        {
            top = default;
            if (s.up.y < 0.6f)
                return false;
            float over = SpiderBodyUseCase.Height(s, dt) + LOW_TOP;
            Vector3 dir = s.forward * SpiderSteerUseCase.Heading(s);
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f)
                return false;
            dir.Normalize();
            if (Cast(s.hits, p + Vector3.up * over, dir, wall.distance + 1.5f, out _))
                return false; // the face goes on up: a house's wall, climbed
            if (!Cast(s.hits, wall.point + dir * 0.4f + Vector3.up * (over + 0.5f), Vector3.down, over + 3f, out RaycastHit hit))
                return false;
            top = hit.point;
            return true;
        }

        /// <summary>
        /// A wall beside it rolls its body towards it (adds to <paramref name="normals"/>) and, nearer than
        /// <see cref="SIDE_ROOM"/>, pushes the body off it. Not up a wall: what is beside it there is the ground or a corner.
        /// </summary>
        public static void SideWalls(SpiderBodyState s, Vector3 p, ref Vector3 normals)
        {
            s.sideFor = 0f;
            s.sidePush = Vector3.zero;
            if (s.up.y < 0.6f)
                return; // up a wall: what is beside it is the ground or a corner, not a wall to keep off
            Vector3 right = Vector3.Cross(s.up, s.forward).normalized;
            for (int side = -1; side <= 1; side += 2)
            {
                if (!Cast(s.hits, p, right * side, SIDE_PROBE, out RaycastHit hit) || Mathf.Abs(hit.normal.y) > 0.5f)
                    continue; // nothing, or not a house's wall (the ground beside a spider up a wall pushed it off: a jerk)
                float w = 1f - hit.distance / SIDE_PROBE;
                normals += hit.normal * (w * SIDE_LEAN);
                if (hit.distance < SIDE_ROOM)
                {
                    s.sidePush += Vector3.ProjectOnPlane(hit.normal, s.up).normalized * (SIDE_ROOM - hit.distance);
                    s.sideFor = 1f;
                }
            }
        }

        /// <summary>The face a ray hit spans a metre and more across it: the rays either side hit it about as far off.</summary>
        public static bool Broad(RaycastHit[] hits, Vector3 from, Vector3 dir, Vector3 side, float distance)
        {
            for (int s = -1; s <= 1; s += 2)
                if (!Cast(hits, from + side * (s * 0.6f), dir, distance + 1.5f, out RaycastHit hit) || Mathf.Abs(hit.distance - distance) > 0.8f)
                    return false;
            return true;
        }

        /// <summary>
        /// The nearest hit along a ray against the voxel world's colliders; tanks, debris and anything loose (a
        /// non-kinematic rigidbody) are passed through, as is anything the ray starts inside.
        /// </summary>
        public static bool Cast(RaycastHit[] hits, Vector3 origin, Vector3 dir, float length, out RaycastHit best)
        {
            best = default;
            int count = Physics.RaycastNonAlloc(origin, dir, hits, length, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= nearest || hit.distance <= 0f)
                    continue;
                Rigidbody body = hit.rigidbody;
                if (body != null && !body.isKinematic)
                    continue;
                nearest = hit.distance;
                best = hit;
            }
            return nearest < float.MaxValue;
        }
    }
}
