using System.Collections.Generic;
using UnityEngine;

namespace AIKit.Crowd
{
    /// <summary>
    /// Turns a Crowd Rules graph (its Crowd Rule decisions, by priority) into the table a crowd's Burst job runs
    /// (<see cref="CrowdRules.Evaluate{T}"/>). An unknown fact or intent name is an error in the console and the rule
    /// is left out.
    /// </summary>
    public static class CrowdRulesCompiler
    {
        public static CrowdRuleTable Compile(BehaviorGraph graph, CrowdVocabulary vocabulary, string fallback)
        {
            var found = new List<CrowdRuleReasoner>();
            graph.VisitNodes(node =>
            {
                if (node is CrowdRuleReasoner rule && !found.Contains(rule))
                    found.Add(rule);
            });
            found.Sort((a, b) => a.Priority.CompareTo(b.Priority));

            var rules = new List<CrowdRule>(found.Count);
            var conditions = new List<CrowdCondition>();
            foreach (CrowdRuleReasoner rule in found)
            {
                int intent = vocabulary.IntentOf(rule.Intent);
                if (intent < 0)
                {
                    Debug.LogError($"Crowd rules: no intent \"{rule.Intent}\" in the crowd's vocabulary");
                    continue;
                }
                int first = conditions.Count;
                bool ok = true;
                foreach (CrowdConditionDef c in rule.Conditions)
                {
                    int fact = vocabulary.FactOf(c.Fact);
                    if (fact < 0)
                    {
                        Debug.LogError($"Crowd rules: no fact \"{c.Fact}\" in the crowd's vocabulary");
                        ok = false;
                        break;
                    }
                    conditions.Add(new CrowdCondition((byte)fact, c.Compare, c.Value));
                }
                if (!ok)
                {
                    conditions.RemoveRange(first, conditions.Count - first);
                    continue;
                }
                rules.Add(new CrowdRule { First = (ushort)first, Count = (byte)(conditions.Count - first), Intent = (byte)intent });
            }
            int fallbackIntent = Mathf.Max(0, vocabulary.IntentOf(fallback));
            return new CrowdRuleTable(rules.ToArray(), conditions.ToArray(), (byte)fallbackIntent);
        }
    }
}
