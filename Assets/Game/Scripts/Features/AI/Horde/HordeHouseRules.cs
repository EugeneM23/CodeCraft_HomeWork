using AIKit;
using AIKit.Crowd;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The houses' group decisions as AI Kit rule graphs (Docs/AI/AIKit_AllMonsters.md §2.4), asked by the house bodies
    /// (SandboxHouseRoaches, HouseZombies) instead of their own checks — the same checks and shares the user approved,
    /// the same random rolls in the same order. Off with the horde's toggle («Орда: решения через AI Kit»): the old code.
    /// <list type="bullet">
    /// <item><b>Roach house, hit</b> (<see cref="Release"/>): release when it has not poured for 6 s.</item>
    /// <item><b>Each roach out</b> (<see cref="Exit"/>): out of a window (55 %), through the roof (40 %), else the
    /// shell's hole; no windows — the roof; no roof holes — the windows, else the hole.</item>
    /// <item><b>Zombie house, a carve</b> (<see cref="Stream"/>): open a stream where the carve went through a stocked
    /// room's outer wall, unless a stream is already there.</item>
    /// </list>
    /// </summary>
    public static class HordeHouseRules
    {
        // ---- Roach house, hit ----
        public const int SINCE_POUR = 0;
        public const byte WAIT = 0, RELEASE = 1;
        public const float POUR_GAP = 6f;

        // ---- Each roach out ----
        public const int HAS_WINDOWS = 0, HAS_ROOF_HOLES = 1, ROLL = 2;
        public const byte HOLE = 0, WINDOW = 1, ROOF = 2;
        public const float TO_WINDOWS = 0.55f, TO_ROOF = 0.4f;

        // ---- Zombie house, a carve ----
        public const int STOCK = 0, THROUGH_WALL = 1, KNOWN_HOLE = 2;
        public const byte NONE = 0, OPEN_STREAM = 1;

        private static readonly CrowdVocabulary s_release = new(new[] { "Since Pour" }, new[] { "Wait", "Release" });
        private static readonly CrowdVocabulary s_exit = new(new[] { "Has Windows", "Has Roof Holes", "Roll" }, new[] { "Hole", "Window", "Roof" });
        private static readonly CrowdVocabulary s_stream = new(new[] { "Stock", "Through Wall", "Known Hole" }, new[] { "None", "Open Stream" });

        private static CrowdRuleTable s_releaseRules, s_exitRules, s_streamRules;

        public static BehaviorGraph ReleaseGraph()
        {
            var g = new BrainGraphBuilder();
            g.Decision(Rule("Release", C("Since Pour", CrowdCompare.GreaterOrEqual, POUR_GAP)), 1, "Release");
            return g.Build();
        }

        public static BehaviorGraph ExitGraph()
        {
            var g = new BrainGraphBuilder();
            g.Decision(Rule("Window", C("Has Windows", CrowdCompare.Equal, 1f), C("Roll", CrowdCompare.Less, TO_WINDOWS)), 1, "Window");
            g.Decision(Rule("Roof", C("Has Windows", CrowdCompare.Equal, 0f), C("Has Roof Holes", CrowdCompare.Equal, 1f)), 2, "Roof (no windows)");
            g.Decision(Rule("Roof", C("Has Roof Holes", CrowdCompare.Equal, 1f), C("Roll", CrowdCompare.Less, TO_WINDOWS + TO_ROOF)), 3, "Roof");
            g.Decision(Rule("Window", C("Has Windows", CrowdCompare.Equal, 1f), C("Roll", CrowdCompare.Less, TO_WINDOWS + TO_ROOF)), 4, "Window (no roof holes)");
            g.Decision(Rule("Hole"), 5, "Hole");
            return g.Build();
        }

        public static BehaviorGraph StreamGraph()
        {
            var g = new BrainGraphBuilder();
            g.Decision(Rule("Open Stream", C("Stock", CrowdCompare.Greater, 0f), C("Through Wall", CrowdCompare.Equal, 1f),
                C("Known Hole", CrowdCompare.Equal, 0f)), 1, "Open Stream");
            return g.Build();
        }

        public static byte Release(float sincePour)
        {
            var f = new CrowdFactRow();
            f.Set(SINCE_POUR, sincePour);
            return Ask(ref s_releaseRules, ReleaseGraph, s_release, "Wait", ref f);
        }

        public static byte Exit(bool hasWindows, bool hasRoofHoles, float roll)
        {
            var f = new CrowdFactRow();
            f.Set(HAS_WINDOWS, hasWindows);
            f.Set(HAS_ROOF_HOLES, hasRoofHoles);
            f.Set(ROLL, roll);
            return Ask(ref s_exitRules, ExitGraph, s_exit, "Hole", ref f);
        }

        public static byte Stream(int stock, bool throughWall, bool knownHole)
        {
            var f = new CrowdFactRow();
            f.Set(STOCK, stock);
            f.Set(THROUGH_WALL, throughWall);
            f.Set(KNOWN_HOLE, knownHole);
            return Ask(ref s_streamRules, StreamGraph, s_stream, "None", ref f);
        }

        private static byte Ask(ref CrowdRuleTable table, System.Func<BehaviorGraph> graph, CrowdVocabulary words,
            string fallback, ref CrowdFactRow facts)
        {
            if (table == null)
            {
                table = CrowdRulesCompiler.Compile(graph(), words, fallback);
                table.Dispose();                          // its plain arrays stay; nothing native to leak
            }
            return CrowdRules.Evaluate(table.RuleArray, table.ConditionArray, ref facts, table.Fallback);
        }

        private static CrowdRuleReasoner Rule(string intent, params CrowdConditionDef[] conditions)
        {
            var rule = new CrowdRuleReasoner { Intent = intent };
            rule.Conditions.AddRange(conditions);
            return rule;
        }

        private static CrowdConditionDef C(string fact, CrowdCompare compare, float value) => new(fact, compare, value);
    }
}
