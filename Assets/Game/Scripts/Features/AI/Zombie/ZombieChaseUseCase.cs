using System.Collections.Generic;
using AIKit;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A skinned zombie's moves (<see cref="ZombieChaseBehaviour"/>): when to plan the path again, where the path or
    /// the tank leads, how it goes round the hull to its place on the ring, the soft push from the other zombies and
    /// what goes to the walker at the end of its step. Stateless: the behaviour keeps its timer, its navigator and
    /// what it pressed, and passes them in.
    /// </summary>
    public static class ZombieChaseUseCase
    {
        /// <summary>Seconds between path plans while far.</summary>
        public const float REPLAN = 1f;

        /// <summary>Within this far round the ring it heads straight for its place, m.</summary>
        public const float RING_DIRECT = 1f;

        /// <summary>Closer than this to its aim on the ring it stands, m.</summary>
        public const float ARRIVE = 0.1f;

        /// <summary>It slows down within this of its aim on the ring, m.</summary>
        public const float SLOW = 1f;

        /// <summary>Other zombies within this push it aside (softly; the motor keeps them 1.1 m apart outright), m.</summary>
        public const float SEPARATION = 1.6f;

        public const float SEPARATION_WEIGHT = 0.8f;

        /// <summary>Below this squared length nothing is pressed.</summary>
        public const float STILL = 1e-4f;

        /// <summary>The way from <paramref name="from"/> to <paramref name="to"/> on the ground (no height).</summary>
        public static Vector3 Flat(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            return way;
        }

        /// <summary>
        /// The path is planned again every <see cref="REPLAN"/> s, or at once when the navigator has none: true then,
        /// and the timer starts over.
        /// </summary>
        public static bool ShouldReplan(ref float sincePlan, float deltaTime, bool navigatorIdle)
        {
            if (TimerUseCase.Repeat(ref sincePlan, deltaTime, REPLAN))
                return true;
            if (!navigatorIdle)
                return false;
            sincePlan = 0f;
            return true;
        }

        /// <summary>The planner has no way for it (no grid, or it stands off it): it goes straight at the tank.</summary>
        public static bool IsLost(NavVerdict verdict) => verdict == NavVerdict.NoGraph || verdict == NavVerdict.OffGraph;

        /// <summary>Far: where the path leads; no path (yet) — straight at the tank.</summary>
        public static Vector3 ChaseDirection(bool pathPressed, Vector3 pathDirection, Vector3 toTank)
        {
            if (pathPressed)
                return pathDirection;
            return toTank.sqrMagnitude > 1e-6f ? toTank.normalized : Vector3.zero;
        }

        /// <summary>
        /// Near: to its place on the ring round the hull (or, holding none, along the waiting row a place further out),
        /// round the hull, not through it, behind the ones already at their places; in at its own. Zero at its aim or
        /// with no ring.
        /// </summary>
        /// <param name="slot">Its place on the ring, -1 none.</param>
        /// <param name="count">Places on the ring (<see cref="ZombieRing.Count"/>).</param>
        /// <param name="half">The hull's half size (<see cref="ZombieRing.Half"/>).</param>
        /// <param name="length">The ring's length, m (<see cref="ZombieRing.Length"/>).</param>
        public static Vector3 ToPlace(Vector3 p, Vector3 centre, Vector3 right, Vector3 forward, int slot, int count,
            float2 half, float length)
        {
            if (count == 0)
                return Vector3.zero;

            float2 local = ZombieRing.ToLocal(p, centre, right, forward);
            float standoff;
            float target;
            if (slot >= 0)
            {
                standoff = ZombieRing.STANDOFF;
                target = HordeHullRing.SlotParam(slot, count, length);
            }
            else
            {
                standoff = ZombieRing.STANDOFF + ZombieRing.SPACING;
                target = HordeHullRing.Param(local, half, standoff);
            }

            float2 aim = HordeHullRing.Approach(local, target, half, standoff, ZombieRing.STANDOFF + ZombieRing.SPACING,
                RING_DIRECT);
            float2 to = aim - local;
            float d = math.length(to);
            if (d < ARRIVE)
                return Vector3.zero;
            Vector3 world = right * to.x + forward * to.y;
            world.y = 0f;
            return world.normalized * Mathf.Clamp01(d / SLOW);
        }

        /// <summary>A soft push away from the other skinned zombies near (the motor's hard keep-apart is the backstop).</summary>
        public static Vector3 Separation(ZombieChaseBehaviour self, Vector3 p, List<ZombieChaseBehaviour> members)
        {
            Vector3 push = Vector3.zero;
            for (int i = 0; i < members.Count; i++)
            {
                ZombieChaseBehaviour other = members[i];
                if (other == self)
                    continue;
                Vector3 d = p - other.Position;
                d.y = 0f;
                float distance = d.magnitude;
                if (distance >= SEPARATION || distance < 1e-4f)
                    continue;
                push += d / distance * (1f - distance / SEPARATION);
            }

            return push;
        }

        /// <summary>
        /// A move of its own plus the soft push from the others, at most unit; standing (<paramref name="face"/>), it
        /// faces the tank.
        /// </summary>
        public static Vector3 Press(Vector3 move, Vector3 separation, out bool face)
        {
            move += separation * SEPARATION_WEIGHT;
            if (move.sqrMagnitude > 1f)
                move.Normalize();
            face = move.sqrMagnitude <= STILL;
            return move;
        }

        /// <summary>
        /// The end of its step: what was pressed goes to the walker; standing and told to face, it turns to the tank.
        /// </summary>
        public static void Drive(IAgentActuator walker, Vector3 move, bool face, bool hasTank, Vector3 toTank,
            float deltaTime)
        {
            if (move.sqrMagnitude > STILL)
                walker.Move(move, move.magnitude);
            else if (face && hasTank)
                walker.Face(toTank);
            walker.Apply(deltaTime);
        }
    }
}
