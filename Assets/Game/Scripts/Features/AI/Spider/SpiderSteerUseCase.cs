using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Where a spider (<see cref="SpiderBoss"/>) goes: towards its agent's goal on the plane it stands on (up and over a wall in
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

        /// <summary>
        /// This frame's intent: its up handed to its agent; driven by the player (<see cref="SpiderPilot"/>) the agent's
        /// goal is not read and with no push on the keys it stands; else it takes the agent's goal and halt (none: it
        /// keeps its goal and walks).
        /// </summary>
        public static void ReadIntent(SpiderBodyState s, Atomic.Elements.IValue<Vector3> goal, Atomic.Elements.IValue<bool> halted)
        {
            if (s.agentUp.Value != s.up)
                s.agentUp.Value = s.up;
            if (s.piloted)
            {
                Halt(s, s.pilotMove.sqrMagnitude < 0.01f);
                return;
            }
            if (goal != null)
                s.goal = goal.Value;
            Halt(s, halted != null && halted.Value);
        }

        /// <summary>The player's keys this frame (<see cref="SpiderPilot"/>): the push on the flat, at a run, held low, backing up.</summary>
        public static void Pilot(SpiderBodyState s, Vector3 move, bool run, bool crouch, bool reverse)
        {
            s.pilotMove = move;
            s.pilotRun = run;
            s.pilotCrouch = crouch;
            s.pilotReverse = reverse;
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
            return SurfaceWalkUseCase.Toward(goal, p, s.up, mapMin, mapMax);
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

        /// <summary>Up on a house: higher than the ground it started on by <see cref="ON_HOUSE"/>, standing upright.</summary>
        public static bool OnHouse(float y, float groundY, Vector3 up) => y > groundY + ON_HOUSE && up.y > 0.6f;
    }
}
