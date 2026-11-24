using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Escort Spot (sensor): the spot an escort keeps beside its leader (the variable Leader) — Behind metres back and
    /// Aside metres to the escort's own side (an ally tank's side; two allies do not fight for one spot), kept on the
    /// map. Writes the spot into Store Point and the escort's distance to it into Store Distance.
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Senses/Escort Spot", "Sensor", "game.sensor.escort-spot")]
    public sealed class EscortSpotSensorTask : SensorTask
    {
        [VariableName(VariableType.Transform)] public string Leader = "Target";

        [VariableName(VariableType.Vector3)] public string StorePoint = "Spot";

        [VariableName(VariableType.Float)] public string StoreDistance = "Spot Distance";

        [Min(0f)] public float Behind = 9f;

        [Min(0f)] public float Aside = 6f;

        private sealed class SpotMem
        {
            public float LookIn;
        }

        public EscortSpotSensorTask()
        {
            Tag = "";
            Interval = 0.1f;
        }

        protected override float Reach(AgentContext context) => 0f;

        protected override bool Sees(AgentContext context, Transform candidate, bool isSeen) => false;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            if (context == null)
                return TaskStatus.Running;

            SpotMem m = OwnMemory<SpotMem>(context);
            m.LookIn -= dt;
            if (m.LookIn > 0f)
                return TaskStatus.Running;
            m.LookIn = Mathf.Max(0f, Interval.Get(context));

            Transform leader = context.Blackboard.Get<Transform>(Leader);
            if (leader == null)
            {
                context.Blackboard.Set(StoreDistance, 0f);
                return TaskStatus.Running;
            }

            float side = context.Actuator is AllyTankBrain ally ? ally.Side : 1f;
            Vector3 back = leader.forward;
            back.y = 0f;
            back.Normalize();
            Vector3 right = leader.right;
            right.y = 0f;
            right.Normalize();
            Vector3 spot = leader.position - back * Behind + right * (Aside * side);
            // Kept on the map: at the sandbox's start the player stands at its west edge, the spot behind was over the void.
            spot.x = Mathf.Clamp(spot.x, AllyTankBrain.MapMin.x, AllyTankBrain.MapMax.x);
            spot.z = Mathf.Clamp(spot.z, AllyTankBrain.MapMin.y, AllyTankBrain.MapMax.y);
            Vector3 flat = spot - context.Position;
            flat.y = 0f;
            context.Blackboard.Set(StorePoint, spot);
            context.Blackboard.Set(StoreDistance, flat.magnitude);
            return TaskStatus.Running;
        }
    }
}
