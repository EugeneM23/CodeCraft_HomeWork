using System;
using Unity.Collections;

namespace AIKit.Crowd
{
    /// <summary>A compiled crowd table (its rules and their conditions) owned by its crowd; Dispose frees it.</summary>
    public sealed class CrowdRuleTable : IDisposable
    {
        public NativeArray<CrowdRule> Rules;
        public NativeArray<CrowdCondition> Conditions;
        public byte Fallback;

        public CrowdRuleTable(CrowdRule[] rules, CrowdCondition[] conditions, byte fallback)
        {
            Rules = new NativeArray<CrowdRule>(rules, Allocator.Persistent);
            Conditions = new NativeArray<CrowdCondition>(conditions.Length > 0 ? conditions : new CrowdCondition[1], Allocator.Persistent);
            Fallback = fallback;
        }

        public bool IsCreated => Rules.IsCreated;

        public void Dispose()
        {
            if (Rules.IsCreated)
                Rules.Dispose();
            if (Conditions.IsCreated)
                Conditions.Dispose();
        }
    }
}
