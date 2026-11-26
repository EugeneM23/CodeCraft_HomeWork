using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): the spider boss, a karakurt - a voxel body (glossy black, red spots on the abdomen) on eight
    /// long thin legs, walking about the sandbox and over the voxel houses (up a wall, over the roof, down the far side).
    /// No fighting yet: only the walk and the legs.
    /// <para>An Atomic entity: <see cref="SpiderInstaller"/> puts it together (its SpiderBody, SpiderLegs, SpiderFootholds,
    /// SpiderLook values), <see cref="SpiderBodyBehaviour"/> and <see cref="SpiderLegsBehaviour"/> tick it from the world
    /// (they stand still on pause) through its UseCases: <see cref="SpiderSteerUseCase"/> (where it goes),
    /// <see cref="SpiderSurfaceUseCase"/> (what it feels round it), <see cref="SpiderBodyUseCase"/> (how the body moves and
    /// sways), <see cref="LegGaitUseCase"/> and <see cref="FootholdUseCase"/> (the legs), <see cref="SpiderLookUseCase"/>
    /// (its voxel shapes), <see cref="SpiderCrumbsUseCase"/> (footfalls on houses). Where it goes is its AI Kit agent's
    /// (<see cref="Graph"/>). P in the sandbox (EnemyTankSpawner).</para>
    /// </summary>
    public static class SpiderBoss
    {
        private const float ARRIVE = 3f;            // m, a wander point is reached
        private const float STUCK_TIME = 7f;        // s with no headway: a new goal

        private static readonly List<MonoEntity> s_alive = new();

        /// <summary>XZ corners of the map it keeps inside (the sandbox's map, a margin in).</summary>
        public static Vector2 MapMin { get; set; } = new(-36f, -36f);

        public static Vector2 MapMax { get; set; } = new(36f, 36f);

        public static int Alive => s_alive.Count;

        /// <summary>The live spiders (the pilot takes the nearest).</summary>
        public static IReadOnlyList<MonoEntity> All => s_alive;

        /// <summary>A spider standing on the surface at <paramref name="at"/>, facing along <paramref name="facing"/>.</summary>
        public static MonoEntity Spawn(Vector3 at, Vector3 facing)
        {
            facing.y = 0f;
            MonoEntity entity = BossAgent.Create<SpiderInstaller>("[SpiderBoss]", at + Vector3.up * SpiderTuning.BodyHeight,
                Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward));
            BossAgent.Attach(entity, entity.GetSpiderBody().agentUp, Graph(), 2f, out _, out _);
            return entity;
        }

        /// <summary>Removes every spider (the debug panel).</summary>
        public static void KillAll()
        {
            for (int i = s_alive.Count - 1; i >= 0; i--)
                if (s_alive[i] != null)
                    Object.Destroy(s_alive[i].gameObject);
            s_alive.Clear();
        }

        /// <summary>A spider put together (<paramref name="alive"/>) or taken apart (SpiderInstaller).</summary>
        internal static void Track(MonoEntity spider, bool alive)
        {
            if (alive)
                s_alive.Add(spider);
            else
                s_alive.Remove(spider);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_alive.Clear();

        /// <summary>
        /// The spider's graph:
        /// <code>
        /// Brain ─► Rest On Roof (1)  up on a house, ≤ 2 stops there, now and then  → Stand 3–6 s → Wander near (6–9 m, half the time back)
        ///       ─► Wander (2)                                                       → Wander (anywhere on the map, arrive 3 m, stuck 7 s)
        /// </code>
        /// It does not chase the player (the user: it roams the map, over the houses). On a house now and then it stops up
        /// there and stands a while (shifting its weight, moving a foot, its fangs working), then turns round or crawls over
        /// to another side, at most twice a house. The body only walks to the goal its agent sets, or stands.
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState rest = g.Decision(new RestOnRoofReasoner(), 1, "Rest On Roof");
            g.Chain(rest,
                new global::AIKit.StandTask { Time = 3f, TimeMax = 6f },
                new global::AIKit.WanderTask
                {
                    AreaMin = MapMin, AreaMax = MapMax, NearMin = 6f, NearMax = 9f, BackChance = 0.5f, Arrive = ARRIVE,
                    StuckTime = STUCK_TIME
                });
            global::AIKit.AgentState wander = g.Decision(new global::AIKit.DailyRoutineReasoner(), 2, "Wander");
            g.Chain(wander, new global::AIKit.WanderTask
            {
                AreaMin = MapMin, AreaMax = MapMax, Arrive = ARRIVE, StuckTime = STUCK_TIME
            });
            return g.Build();
        }
    }
}
