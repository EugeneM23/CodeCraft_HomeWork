using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Ally Gunnery: one think of an ally tank's guns (put it on the On Tick of its decisions) — the nearest enemy within
    /// 18 m (zombies and enemy tanks): a moment to react, then a gun picked for it (cannon, machine gun or both) and kept
    /// a while; with nobody about it may back up the player's last shot, else aims where the player looks.
    /// Prototype: the guns' own choice is still one block (AllyTankBrain.Gunnery); it becomes its own decisions once AI
    /// Kit has a second brain layer for the turret (Docs/AI/AIKit_AllMonsters.md).
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Actions/Ally Gunnery", "Task", "game.task.ally-gunnery", Success = "Done", Simple = true, NeverFails = true)]
    public sealed class AllyGunneryTask : AgentTask
    {
        public override bool IsInstant => true;

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            Transform player = context.BrainTarget != null ? context.BrainTarget : context.Target;
            if (context.Actuator is AllyTankBrain ally && player != null)
                ally.Gunnery(player);
            return TaskStatus.Success;
        }
    }
}
