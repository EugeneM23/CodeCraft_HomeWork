using AIKit;
using AIKit.Crowd;
using Game.Horde;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's crowd rules (Docs/AI/AIKit_AllMonsters.md §2): what a melee monster does this step, as an AI Kit graph
    /// of Crowd Rule decisions, compiled into the table the steering job runs for every monster (no objects per monster).
    /// The default rules are the steering job's own chain, word for word. <see cref="Enabled"/> off — the job uses that
    /// chain in the code instead (A/B in the debug panel).
    /// </summary>
    public static class HordeCrowdRules
    {
        /// <summary>On — the horde decides by its crowd rules; off — by the chain in the code. The debug panel's toggle.</summary>
        public static bool Enabled { get; set; } = true;

        public static readonly CrowdVocabulary Vocabulary = new(HordeFacts.Names, HordeIntents.Names);

        /// <summary>
        /// The default graph:
        /// <code>
        /// Brain ─► Overrun (1)    Climber, no place, not attacking, Overruns  → Overrun (straight at the tank, over the houses)
        ///       ─► Stand (2)      Ringed, has a place, attacking              → Stand (bites at its place)
        ///       ─► To Place (3)   Ringed, has a place, near the place         → To Place
        ///       ─► Wait Row (4)   Ringed, no place, near the waiting row      → Wait Row
        ///       ─► Chase (5)                                                  → Chase (the flow field)
        /// </code>
        /// </summary>
        public static BehaviorGraph Graph()
        {
            var g = new BrainGraphBuilder();
            Rule(g, 1, HordeIntents.OVERRUN,
                Is(HordeFacts.CLIMBER, true), Is(HordeFacts.HAS_PLACE, false), Is(HordeFacts.ATTACKING, false),
                Is(HordeFacts.OVERRUNS, true));
            Rule(g, 2, HordeIntents.STAND, Is(HordeFacts.RINGED, true), Is(HordeFacts.HAS_PLACE, true), Is(HordeFacts.ATTACKING, true));
            Rule(g, 3, HordeIntents.TO_PLACE, Is(HordeFacts.RINGED, true), Is(HordeFacts.HAS_PLACE, true), Is(HordeFacts.NEAR_PLACE, true));
            Rule(g, 4, HordeIntents.WAIT_ROW, Is(HordeFacts.RINGED, true), Is(HordeFacts.HAS_PLACE, false), Is(HordeFacts.NEAR_WAIT_ROW, true));
            Rule(g, 5, HordeIntents.CHASE);
            return g.Build();
        }

        /// <summary>The default graph compiled; its owner disposes it.</summary>
        public static CrowdRuleTable Compile() =>
            CrowdRulesCompiler.Compile(Graph(), Vocabulary, HordeIntents.Names[HordeIntents.CHASE]);

        public static readonly CrowdVocabulary LeapVocabulary = new(HordeLeapFacts.Facts, HordeLeapFacts.Intents);

        private static CrowdRuleTable s_leap;

        /// <summary>
        /// The riders' leap rules: <c>Brain ─► Leap (1) Leaps, Height OK, In Reach, Lucky, not Fell Recently → Leap</c>;
        /// otherwise it stays. The same checks HordeRiders made in its code, in the same order.
        /// </summary>
        public static BehaviorGraph LeapGraph()
        {
            var g = new BrainGraphBuilder();
            var leap = new CrowdRuleReasoner { Intent = HordeLeapFacts.Intents[HordeLeapFacts.LEAP] };
            leap.Conditions.Add(new CrowdConditionDef(HordeLeapFacts.Facts[HordeLeapFacts.LEAPS], CrowdCompare.Equal, 1f));
            leap.Conditions.Add(new CrowdConditionDef(HordeLeapFacts.Facts[HordeLeapFacts.HEIGHT_OK], CrowdCompare.Equal, 1f));
            leap.Conditions.Add(new CrowdConditionDef(HordeLeapFacts.Facts[HordeLeapFacts.IN_REACH], CrowdCompare.Equal, 1f));
            leap.Conditions.Add(new CrowdConditionDef(HordeLeapFacts.Facts[HordeLeapFacts.LUCKY], CrowdCompare.Equal, 1f));
            leap.Conditions.Add(new CrowdConditionDef(HordeLeapFacts.Facts[HordeLeapFacts.FELL_RECENTLY], CrowdCompare.Equal, 0f));
            g.Decision(leap, 1, "Leap");
            return g.Build();
        }

        /// <summary>The leap rules compiled once (plain arrays: the riders decide on the main thread).</summary>
        public static CrowdRuleTable LeapRules
        {
            get
            {
                if (s_leap == null)
                {
                    s_leap = CrowdRulesCompiler.Compile(LeapGraph(), LeapVocabulary, HordeLeapFacts.Intents[HordeLeapFacts.STAY]);
                    s_leap.Dispose();             // its plain arrays stay; nothing native to leak
                }
                return s_leap;
            }
        }

        private static void Rule(BrainGraphBuilder g, int priority, byte intent, params CrowdConditionDef[] conditions)
        {
            var rule = new CrowdRuleReasoner { Intent = HordeIntents.Names[intent] };
            rule.Conditions.AddRange(conditions);
            g.Decision(rule, priority, HordeIntents.Names[intent]);
        }

        private static CrowdConditionDef Is(int fact, bool yes) =>
            new(HordeFacts.Names[fact], CrowdCompare.Equal, yes ? 1f : 0f);
    }
}
