using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Zombie Move (the skinned zombie): one of its body's moves, every step while its decision holds — Chase (the level's
    /// A* to the tank, straight at it without a way), Take Place (its place on the hull ring, round the hull), Stand At
    /// Hull (stands and faces the tank). Bite — starts a bite at the tank and is Done when it is over.
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Actions/Zombie Move", "Task", "game.task.zombie-move", Success = "Done", Simple = true, NeverFails = true)]
    public sealed class ZombieMoveTask : AgentTask
    {
        public enum Move
        {
            Chase,
            TakePlace,
            StandAtHull,
            Bite
        }

        [Tooltip("Which of its body's moves")]
        public Move Do = Move.Chase;

        protected override void OnEnter(AgentContext context)
        {
            base.OnEnter(context);
            if (Do == Move.Bite && context.Actuator is ZombieActuator body && !body.Zombie.Biting)
                body.Zombie.BeginBite();
        }

        protected override TaskStatus OnTick(AgentContext context, float dt)
        {
            if (context.Actuator is not ZombieActuator body)
                return TaskStatus.Success;

            ZombieChaseBehaviour z = body.Zombie;
            switch (Do)
            {
                case Move.Bite:
                    z.FaceTank();
                    return z.Biting ? TaskStatus.Running : TaskStatus.Success;
                case Move.StandAtHull:
                    z.StandAtHull();
                    break;
                case Move.TakePlace:
                    z.GoToPlace();
                    break;
                default:
                    z.ChaseTank(dt);
                    break;
            }
            return TaskStatus.Running;
        }
    }
}
