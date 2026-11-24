using System;
using System.Collections.Generic;
using UnityEngine;

namespace AIKit.Crowd
{
    /// <summary>
    /// Crowd Rule: a decision of a Crowd Rules graph (Docs/AI/AIKit_AllMonsters.md §2.2) — when all its conditions hold
    /// for a member of the crowd, the member's intent is Intent. Its priority is its order in the table. It is not run by
    /// a managed agent: <see cref="CrowdRulesCompiler"/> turns the graph into a table the crowd's Burst job runs for
    /// thousands of members at once.
    /// </summary>
    [Serializable]
    [AIKitNode("AI/Crowd/Crowd Rule", "Task", "aikit.crowd.rule", Simple = true, Endless = true)]
    public sealed class CrowdRuleReasoner : ReasonerTask
    {
        [Tooltip("What the member does when the rule holds (an intent of the crowd's vocabulary)")]
        public string Intent = "";

        [Tooltip("All of them must hold (in this order: the cheap ones first)")]
        public List<CrowdConditionDef> Conditions = new();

        public override bool NeedsTarget => false;

        public override bool Holds(in ReasonerQuery query, out string whyNot)
        {
            whyNot = "a crowd rule: it runs in the crowd's job, not in an agent";
            return false;
        }
    }
}
