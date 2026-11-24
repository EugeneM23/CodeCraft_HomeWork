using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Wander: picks a point and goes there — anywhere in the area (Near Max 0), or Near Min…Near Max metres from where
    /// it stands (with Back Chance straight back the way it came). Done within Arrive of it (and standing upright, when
    /// Upright: a climber on a wall has not arrived); Failed when it has made no headway for Stuck Time seconds. With a
    /// body that finds its own way (<see cref="IGoalActuator"/>) the body walks there; any other walks straight at it.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Actions/Movement/Wander", "Task", "aikit.task.wander", Success = "Arrived", Failure = "Stuck", Simple = true)]
    public sealed class WanderTask : AgentTask
    {
        private sealed class Mem
        {
            public Vector3 Point;
            public float Best;
            public float SinceBest;
        }

        [Tooltip("The area's lower corner, world X and Z")]
        public Vector2 AreaMin = new(-36f, -36f);

        [Tooltip("The area's upper corner, world X and Z")]
        public Vector2 AreaMax = new(36f, 36f);

        [Tooltip("0 — anywhere in the area; else a point this far from where it stands at most, metres")]
        [Min(0f)] public float NearMax;

        [Min(0f)] public float NearMin;

        [Tooltip("With Near: the share of times it goes straight back the way it came")]
        [Range(0f, 1f)] public float BackChance;

        [Tooltip("Done within this many metres of the point (flat)")]
        [Min(0f)] public float Arrive = 3f;

        [Tooltip("Arrives only standing upright (a climber on a wall has not)")]
        public bool Upright = true;

        [Tooltip("No headway for this many seconds: Stuck")]
        [Min(0f)] public float StuckTime = 7f;

        /// <summary>The point it goes to now (debug, gizmos).</summary>
        public Vector3 PointOf(AgentContext context) => Memory<Mem>(context).Point;

        protected override void OnEnter(AgentContext context)
        {
            base.OnEnter(context);
            Mem m = Memory<Mem>(context);
            Vector3 p = context.Position;
            if (NearMax > 0f)
            {
                Vector3 back = -(context.Actuator != null ? context.Actuator.Body.Forward : Vector3.forward);
                back.y = 0f;
                Vector3 way = context.Range(0f, 1f) < BackChance && back.sqrMagnitude > 0.04f
                    ? back.normalized
                    : Quaternion.Euler(0f, context.Range(0f, 360f), 0f) * Vector3.forward;
                m.Point = Clamp(p + way * context.Range(NearMin, Mathf.Max(NearMin, NearMax)));
            }
            else
            {
                m.Point = new Vector3(context.Range(AreaMin.x, AreaMax.x), 0f, context.Range(AreaMin.y, AreaMax.y));
            }
            m.Best = Flat(m.Point - p).magnitude;
            m.SinceBest = 0f;
        }

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            Mem m = Memory<Mem>(context);
            float distance = Flat(m.Point - context.Position).magnitude;
            bool upright = !Upright || context.Actuator == null || context.Actuator.Body.Up.y > 0.6f;
            if (distance < Arrive && upright)
                return TaskStatus.Success;

            if (distance < m.Best - 1f)
            {
                m.Best = distance;
                m.SinceBest = 0f;
            }
            else if ((m.SinceBest += dt) > StuckTime)
            {
                return TaskStatus.Failure;
            }

            if (context.Actuator is IGoalActuator walker)
                walker.GoTo(m.Point);
            else if (context.Actuator != null && distance > 1e-3f)
                context.Actuator.Move(Flat(m.Point - context.Position) / distance);
            return TaskStatus.Running;
        }

        private Vector3 Clamp(Vector3 p) =>
            new(Mathf.Clamp(p.x, AreaMin.x, AreaMax.x), p.y, Mathf.Clamp(p.z, AreaMin.y, AreaMax.y));

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
