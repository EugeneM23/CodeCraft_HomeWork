using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Zombie Situation (the skinned zombie): where it stands against the player's tank — Bite (it bites now or can start
    /// one), At Hull (the hull within the bite, a place on the ring held), Near Hull (within 4 m of the hull: go for its
    /// place), Tank (the tank is there at all: chase it).
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Decisions/Zombie Situation", "Task", "game.reasoner.zombie-situation", Simple = true, Endless = true)]
    public sealed class ZombieSituationReasoner : ReasonerTask
    {
        public enum Situation
        {
            Bite,
            AtHull,
            NearHull,
            Tank
        }

        [Tooltip("What must be so for it to hold")]
        public Situation When = Situation.Tank;

        public override bool NeedsTarget => false;

        public override bool Holds(in ReasonerQuery query, out string whyNot)
        {
            whyNot = null;
            if (query.Context?.Actuator is not ZombieActuator body)
            {
                whyNot = "not a skinned zombie";
                return false;
            }

            ZombieChaseBehaviour z = body.Zombie;
            bool holds = When switch
            {
                Situation.Bite => z.Biting || z.CanBite,
                Situation.AtHull => z.AtHull,
                Situation.NearHull => z.NearHull,
                _ => z.HasTank
            };
            if (!holds)
                whyNot = When switch
                {
                    Situation.Bite => "cannot bite now",
                    Situation.AtHull => "not at its place on the hull",
                    Situation.NearHull => "far from the hull",
                    _ => "no tank"
                };
            return holds;
        }
    }
}
