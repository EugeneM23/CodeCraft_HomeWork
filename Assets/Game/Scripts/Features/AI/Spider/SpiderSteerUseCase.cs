using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Where <see cref="SpiderBoss"/> goes: towards its agent's goal on the plane it stands on (up and over a wall in
    /// the way, back onto the map when it climbed off it), or where the player's keys push it (<see cref="SpiderPilot"/>);
    /// and whether it stands.
    /// </summary>
    public static class SpiderSteerUseCase
    {
        public const float ON_HOUSE = 2.5f;   // m over the ground it started on: it is up on a house

        /// <summary>Stands or walks; just stopped, the first foot shifts soon.</summary>
        public static void Halt(SpiderBodyState s, bool halted)
        {
            if (halted && !s.halted)
                s.fidget = 0.8f;                   // it has just stopped: the first foot shifts soon
            s.halted = halted;
        }

        /// <summary>The player takes the spider over or lets it go: the keys cleared.</summary>
        public static void SetPiloted(SpiderBodyState s, bool on)
        {
            s.piloted = on;
            s.pilotMove = Vector3.zero;
            s.pilotRun = false;
            s.pilotCrouch = false;
            s.pilotReverse = false;
        }

        /// <summary>The direction it wants on the plane it stands on. On a wall with the goal beyond it: straight up and over.</summary>
        public static Vector3 Desired(SpiderBodyState s, Vector3 goal, Vector3 p, Vector2 mapMin, Vector2 mapMax, out bool stop)
        {
            stop = false;
            if (s.halted)
            {
                stop = true; // standing idle: no walking, no turning
                return Vector3.zero;
            }
            if (s.piloted)
                return s.pilotReverse ? -PilotWay(s.pilotMove, s.up) : PilotWay(s.pilotMove, s.up); // backing: it faces away from the way it goes
            return Toward(goal, p, s.up, mapMin, mapMax);
        }

        /// <summary>
        /// The way to <paramref name="goal"/> on the plane of <paramref name="up"/>: on a wall with the goal beyond it,
        /// straight up and over; off the map (it climbed out over an edge house), back in. Zero when there is none. The
        /// centipede's head goes the same way.
        /// </summary>
        public static Vector3 Toward(Vector3 goal, Vector3 p, Vector3 up, Vector2 mapMin, Vector2 mapMax)
        {
            Vector3 to = goal - p;
            Vector3 along = Vector3.ProjectOnPlane(to, up);
            if (up.y < 0.6f && Vector3.Dot(Flat(to), Flat(up)) < 0f)
                along = Vector3.ProjectOnPlane(Vector3.up, up).normalized * 3f + along.normalized;
            // Off the map (it climbed out over an edge house): back in.
            if (p.x < mapMin.x || p.x > mapMax.x || p.z < mapMin.y || p.z > mapMax.y)
                along = Vector3.ProjectOnPlane(ClampToMap(p, mapMin, mapMax) - p, up) + along.normalized * 0.1f;
            return along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.zero;
        }

        /// <summary>
        /// The keys' way on the plane it stands on. On the ground, a roof, a slope: the push taken straight down onto that
        /// plane, so it keeps its heading as seen from above however the body tilts (the user: on a house it turned by
        /// itself while one key was held - the stepped voxel roofs, chimneys and walls near by keep swinging its up, and
        /// the turn from world up to it swung the way). Up a wall, where that leaves nothing: the push turned from world
        /// up to the wall's normal, so pushing towards the wall goes up it and away goes down. Blended between the two.
        /// </summary>
        public static Vector3 PilotWay(Vector3 move, Vector3 up)
        {
            Vector3 flat = Vector3.ProjectOnPlane(move, up);
            Vector3 turned = Vector3.ProjectOnPlane(Quaternion.FromToRotation(Vector3.up, up) * move, up);
            float level = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.55f, up.y));
            Vector3 way = Vector3.Lerp(turned.normalized, flat.normalized, level);
            return way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.zero;
        }

        /// <summary>Share of Speed the keys give: walking or running, as far as the stick is pushed (1 not piloted).</summary>
        public static float PilotPace(SpiderBodyState s) =>
            s.piloted ? (s.pilotRun ? 1f : SpiderTuning.WalkPace) * Mathf.Clamp01(s.pilotMove.magnitude) * (s.pilotReverse ? SpiderTuning.ReversePace : 1f) : 1f;

        /// <summary>Forward, or backwards when backing (the body faces the other way).</summary>
        public static float Heading(SpiderBodyState s) => s.piloted && s.pilotReverse ? -1f : 1f;

        /// <summary>The point kept inside the map's XZ corners.</summary>
        public static Vector3 ClampToMap(Vector3 p, Vector2 mapMin, Vector2 mapMax) =>
            new(Mathf.Clamp(p.x, mapMin.x, mapMax.x), p.y, Mathf.Clamp(p.z, mapMin.y, mapMax.y));

        /// <summary>Up on a house: higher than the ground it started on by <see cref="ON_HOUSE"/>, standing upright.</summary>
        public static bool OnHouse(float y, float groundY, Vector3 up) => y > groundY + ON_HOUSE && up.y > 0.6f;

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
