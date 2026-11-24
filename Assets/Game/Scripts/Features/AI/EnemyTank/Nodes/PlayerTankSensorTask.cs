using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Player Tank (sensor): the player's tank while it is alive and its hull is within Radius — no physics query, no tag
    /// search (the level has one player tank). Writes it into Store In.
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Senses/Player Tank", "Sensor", "game.sensor.player-tank")]
    public sealed class PlayerTankSensorTask : SensorTask
    {
        [Tooltip("Sees the player's tank within this many metres of its hull")]
        [Min(0f)] public float Radius = 500f;

        private static readonly PlayerTank s_player = new();

        public PlayerTankSensorTask()
        {
            Tag = "";
            Interval = 0.1f;
        }

        protected override float Reach(AgentContext context) => Radius;

        protected override bool Sees(AgentContext context, Transform candidate, bool isSeen) => true;

        protected override Transform Look(AgentContext context, Transform seen)
        {
            s_player.Refresh();
            if (!s_player.IsPresent)
                return null;
            return s_player.DistanceToHull(context.Position) <= Radius ? s_player.Transform : null;
        }
    }
}
