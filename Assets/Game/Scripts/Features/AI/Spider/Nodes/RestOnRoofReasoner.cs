using System;
using AIKit;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Rest On Roof (the spider, the user): up on a house it now and then stops and stands a while — at most Max Stops on
    /// one house, not before After seconds up there, about Chance times a second. Once taken it holds till its chain ends
    /// (stand, then a few metres over the roof). Back on the ground the count starts again.
    /// </summary>
    [Serializable]
    [AIKitNode("Game/Decisions/Rest On Roof", "Task", "game.reasoner.rest-on-roof", Simple = true, Endless = true)]
    public sealed class RestOnRoofReasoner : ReasonerTask
    {
        private sealed class Mem
        {
            public SpiderBodyState Body;   // the spider's (SpiderBody), found once
            public bool Looked;
            public float LastTime = -1f;
            public float OnHouseFor;
            public int Stops;
            public bool Wants;
        }

        [Min(0)] public int MaxStops = 2;

        [Tooltip("Seconds up on a house before the first stop")]
        [Min(0f)] public float After = 1.5f;

        [Tooltip("Chance a second of a stop, once After is over")]
        [Min(0f)] public float Chance = 1f;

        public override bool NeedsTarget => false;

        public override void Observe(AgentContext context, in TargetFacts facts)
        {
            Mem m = Memory<Mem>(context);
            if (!m.Looked)
            {
                m.Looked = true;
                Atomic.Entities.MonoEntity spider = context.Self != null ? context.Self.GetComponentInParent<Atomic.Entities.MonoEntity>() : null;
                m.Body = spider != null && spider.TryGetSpiderBody(out SpiderBodyState body) ? body : null;
            }
            float now = context.LocalTime;
            float dt = m.LastTime < 0f ? 0f : now - m.LastTime;
            m.LastTime = now;

            if (m.Body == null || !OnHouse(m.Body))
            {
                m.OnHouseFor = 0f;
                m.Stops = 0;
                m.Wants = false;
                return;
            }
            m.OnHouseFor += dt;
            if (!m.Wants && m.Stops < MaxStops && m.OnHouseFor > After && context.Range(0f, 1f) < dt * Chance)
                m.Wants = true;
        }

        public override bool Holds(in ReasonerQuery query, out string whyNot)
        {
            whyNot = null;
            if (query.IsCurrent && !query.ChainEnded)
                return true;                              // standing, then a few metres on: till its chain ends
            Mem m = Memory<Mem>(query.Context);
            if (m.Wants)
                return true;
            whyNot = m.Body == null ? "no spider body" : !OnHouse(m.Body) ? "not up on a house"
                : m.Stops >= MaxStops ? "stood enough on this house" : "not now";
            return false;
        }

        // Up on a house: higher than the ground it started on, standing upright (SpiderSteerUseCase.OnHouse).
        private static bool OnHouse(SpiderBodyState body) => SpiderSteerUseCase.OnHouse(body.root.position.y, body.groundY, body.up);

        public override void Taken(AgentContext context, in TargetFacts facts)
        {
            Mem m = Memory<Mem>(context);
            m.Wants = false;
            m.Stops++;
            m.OnHouseFor = 0f;
        }
    }
}
