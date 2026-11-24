using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Tank Shot (sensor): does the tank have a shot at the Brain's target — the player sees it (it is on screen; the
    /// user: a tank shoots only from where it is seen) and the line from its gun is not blocked (voxel walls do not
    /// block: a shell goes through them). Writes the answer into the flag Store Flag, every Interval seconds.
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Senses/Tank Shot", "Sensor", "game.sensor.tank-shot")]
    public sealed class TankShotSensorTask : SensorTask
    {
        private const float VIEW_MARGIN = 0.05f;

        [Tooltip("The flag it writes: on — a shot")]
        [VariableName(VariableType.Bool)] public string StoreFlag = "Has Shot";

        [Tooltip("The variable with what it aims at")]
        [VariableName(VariableType.Transform)] public string Target = "Target";

        [Tooltip("Only from where the player sees it: off screen there is no shot")]
        public bool OnScreenOnly = true;

        private static Camera s_camera;

        private sealed class Mem
        {
            public float LookIn;
        }

        public TankShotSensorTask()
        {
            Tag = "";
            Interval = 0.1f;
        }

        protected override float Reach(AgentContext context) => 0f;

        protected override bool Sees(AgentContext context, Transform candidate, bool isSeen) => false;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            if (context == null || string.IsNullOrEmpty(StoreFlag))
                return TaskStatus.Running;

            Mem m = OwnMemory<Mem>(context);
            m.LookIn -= dt;
            if (m.LookIn > 0f)
                return TaskStatus.Running;
            m.LookIn = Mathf.Max(0f, Interval.Get(context));

            Transform target = context.Blackboard.Get<Transform>(Target);
            bool shot = target != null && context.Actuator is TankAIBrain tank
                        && (!OnScreenOnly || OnScreen(tank.transform.position))
                        && tank.Line(tank.AimPointOf(target), target) != TankAIBrain.LineOfFire.Blocked;
            if (context.Blackboard.Get(StoreFlag, false) != shot)
                context.Blackboard.Set(StoreFlag, shot);
            return TaskStatus.Running;
        }

        private static bool OnScreen(Vector3 position)
        {
            if (s_camera == null)
                s_camera = Camera.main; // perf-ok: looked up again only once the cached camera is gone
            if (s_camera == null)
                return true;
            Vector3 view = s_camera.WorldToViewportPoint(position);
            return view.z > 0f && view.x > VIEW_MARGIN && view.x < 1f - VIEW_MARGIN
                   && view.y > VIEW_MARGIN && view.y < 1f - VIEW_MARGIN;
        }
    }
}
