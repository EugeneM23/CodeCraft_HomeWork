using Unity.Collections;

namespace AIKit.Crowd
{
    /// <summary>
    /// The crowd's decision table run for every member in a Burst job (Docs/AI/AIKit_AllMonsters.md §2.2): the first rule
    /// whose conditions all hold gives the intent; none — the fallback. No managed objects, no allocation.
    /// </summary>
    public static class CrowdRules
    {
        public static byte Evaluate<T>(NativeArray<CrowdRule> rules, NativeArray<CrowdCondition> conditions, ref T facts,
            byte fallback) where T : struct, ICrowdFacts
        {
            for (int r = 0; r < rules.Length; r++)
            {
                CrowdRule rule = rules[r];
                bool holds = true;
                int end = rule.First + rule.Count;
                for (int c = rule.First; c < end; c++)
                {
                    CrowdCondition condition = conditions[c];
                    if (!condition.Test(facts.Get(condition.Fact)))
                    {
                        holds = false;
                        break;
                    }
                }
                if (holds)
                    return rule.Intent;
            }
            return fallback;
        }

        /// <summary>The same on the main thread, over a table's plain arrays (<see cref="CrowdRuleTable.RuleArray"/>).</summary>
        public static byte Evaluate<T>(CrowdRule[] rules, CrowdCondition[] conditions, ref T facts, byte fallback)
            where T : struct, ICrowdFacts
        {
            for (int r = 0; r < rules.Length; r++)
            {
                CrowdRule rule = rules[r];
                bool holds = true;
                int end = rule.First + rule.Count;
                for (int c = rule.First; c < end; c++)
                {
                    if (!conditions[c].Test(facts.Get(conditions[c].Fact)))
                    {
                        holds = false;
                        break;
                    }
                }
                if (holds)
                    return rule.Intent;
            }
            return fallback;
        }
    }
}
