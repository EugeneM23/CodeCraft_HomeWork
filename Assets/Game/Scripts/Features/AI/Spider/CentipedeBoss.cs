using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user): the scolopendra boss, made the spider's way (<see cref="SpiderBoss"/>) - out of cubes, roaming
    /// the sandbox and over the voxel houses. The head walks any surface as the spider's body does (rays under it, ahead
    /// of it and round an edge, its up turning to the mean normal), winding from side to side like a snake; the body - a
    /// long chain of plated segments - follows exactly in the head's track, so it pours up a wall and over a roof after
    /// it. Each segment has a pair of legs that ripple in a wave from the head to the tail. No fighting yet.
    /// <para>An Atomic entity: <see cref="CentipedeInstaller"/> puts it together (its CentipedeBody value),
    /// <see cref="CentipedeHeadBehaviour"/> and <see cref="CentipedeBodyBehaviour"/> tick it from the world (they stand
    /// still on pause) through <see cref="SurfaceWalkUseCase"/> (the head, as the spider walks), <see cref="CentipedeBodyUseCase"/>
    /// (the track and the wave), <see cref="LegGaitUseCase"/> (the legs, a stepping-foot gait) and
    /// <see cref="CentipedeLookUseCase"/>. Where it goes is its AI Kit agent's (<see cref="Graph"/>).</para>
    /// I in the sandbox (EnemyTankSpawner).
    /// </summary>
    public static class CentipedeBoss
    {
        private const int SEGMENTS = CentipedeBodyUseCase.SEGMENTS;
        private const float SIZE = CentipedeBodyUseCase.SIZE;
        private const float GAP = CentipedeBodyUseCase.GAP;
        private const float HEIGHT = CentipedeBodyUseCase.HEIGHT;
        private const float ARRIVE = 3f;
        private const float STUCK_TIME = 7f;

        private static readonly List<MonoEntity> s_alive = new();

        public static Vector2 MapMin { get; set; } = new(-36f, -36f);
        public static Vector2 MapMax { get; set; } = new(36f, 36f);
        public static int Alive => s_alive.Count;

        /// <summary>A point of the head's track.</summary>
        public struct Sample
        {
            public Vector3 Position;
            public Vector3 Up;
            public Vector3 Forward;
        }

        /// <summary>A plated segment with its pair of legs (two pieces each) and the soft link to the one ahead.</summary>
        public sealed class Segment
        {
            public Transform Root;
            public Transform[] Upper = new Transform[2];
            public Transform[] Lower = new Transform[2];
            public SteppingFoot[] Legs = { new(), new() };
            public Vector3 Velocity;
            public Transform Link;   // the soft piece between it and the one ahead (the user: segments in between)
        }

        /// <summary>A feeler in two joints: its base and its tip, on a side (-1, 1).</summary>
        public struct Feeler
        {
            public Transform Root;
            public Transform Tip;
            public float Side;
        }

        /// <summary>A centipede on the surface at <paramref name="at"/>, facing along <paramref name="facing"/>.</summary>
        public static MonoEntity Spawn(Vector3 at, Vector3 facing)
        {
            facing.y = 0f;
            MonoEntity entity = BossAgent.Create<CentipedeInstaller>("[CentipedeBoss]", at + Vector3.up * (HEIGHT * SIZE),
                Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward), SIZE);
            CentipedeBodyState body = entity.GetCentipedeBody();
            BossAgent.Attach(entity, body.agentUp, Graph(), 1.5f, out _, out _, body.head);
            return entity;
        }

        public static void KillAll()
        {
            for (int i = s_alive.Count - 1; i >= 0; i--)
                if (s_alive[i] != null)
                    Object.Destroy(s_alive[i].gameObject);
            s_alive.Clear();
        }

        /// <summary>A centipede put together (<paramref name="alive"/>) or taken apart (CentipedeInstaller).</summary>
        internal static void Track(MonoEntity centipede, bool alive)
        {
            if (alive)
                s_alive.Add(centipede);
            else
                s_alive.Remove(centipede);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_alive.Clear();

        /// <summary>
        /// The centipede's graph: <c>Brain ─► Wander (1) → Wander (anywhere on the map, arrive 3 m, stuck 7 s)</c>.
        /// </summary>
        public static global::AIKit.BehaviorGraph Graph()
        {
            var g = new global::AIKit.BrainGraphBuilder();
            global::AIKit.AgentState wander = g.Decision(new global::AIKit.DailyRoutineReasoner(), 1, "Wander");
            g.Chain(wander, new global::AIKit.WanderTask
            {
                AreaMin = MapMin, AreaMax = MapMax, Arrive = ARRIVE, StuckTime = STUCK_TIME
            });
            return g.Build();
        }
    }
}
