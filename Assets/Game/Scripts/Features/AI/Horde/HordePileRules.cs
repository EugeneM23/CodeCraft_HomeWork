using AIKit;
using AIKit.Crowd;
using Game.Horde;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The pile-up's rules (the user: a crowd that climbs itself over a high wall, «World War Z»): what a melee monster does
    /// at a wall it cannot step up, as an AI Kit graph of Crowd Rule decisions compiled into the table the horde's pile step
    /// runs for every monster (HordeSimulation.EnablePile). The values are <see cref="HordePileSettings.Default"/>'s.
    /// <code>
    /// Brain ─► Over The Top (1)   Phase Scale, Top Gap ≤ 0.35                                → Vault
    ///       ─► Across (2)         Phase Crest                                                → Vault
    ///       ─► Up The Face (3)    Phase Scale                                                → Scale
    ///       ─► Scurry Over The Heap Phase Climb, Scurry                                  → Climb
    ///       ─► Step Onto The Top (4) Phase ≤ Pin, Crossable, Top Gap ≤ 1.5, Wall Distance ≤ 3 → Vault
    ///       ─► Grab The Top (4)   Phase Ground, Climb or Pin, Crossable, Wall Distance ≤ base row, Reach Gap ≤ 0        → Scale
    ///       ─► Hold (5)           Phase Pin, Calm &lt; release                                 → Pin
    ///       ─► Last Ones Off The Heap  Phase ≤ Pin, Crossable, Wall Distance ≤ 2, Calm ≥ release, Along Wall ≤ 2.5, Pile Here ≥ 2, Top Gap ≤ 6 → Scale
    ///       ─► Get Up (6)         Phase Pin                                                  → Climb
    ///       ─► Lie Down (7)       Crossable, Blocked ≥ delay, Pressure ≥ min, Ramp Room ≤ 0 (under the ramp line) → Pin
    ///       ─► Stack At The Wall  Phase ≤ Climb, Crossable, at the wall, Top Gap > reach, Blocked, Along Wall ≤ 2.5 → Pin
    ///       ─► Onto The Backs (8) Pile Ahead ≥ onto                                          → Climb
    ///       ─► On The Heap (9)    Phase Climb, Pile Here ≥ 0.12                              → Climb
    ///       (none)                                                                           → Walk
    /// </code>
    /// </summary>
    public static class HordePileRules
    {
        public static readonly CrowdVocabulary Vocabulary = new(HordePileFacts.Names, HordePileIntents.Names);

        public static BehaviorGraph Graph()
        {
            HordePileSettings s = HordePileSettings.Default;
            var g = new BrainGraphBuilder();
            Rule(g, 1, "Over The Top", HordePileIntents.VAULT,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.SCALE),
                Is(HordePileFacts.TOP_GAP, CrowdCompare.LessOrEqual, 0.35f));
            Rule(g, 2, "Across", HordePileIntents.VAULT,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.CREST));
            Rule(g, 3, "Up The Face", HordePileIntents.SCALE,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.SCALE));
            Rule(g, 4, "Scurry Over The Heap", HordePileIntents.CLIMB,
                // A share of a swarm runs loops over its mound for a while before it goes up (the user: like a real swarm of insects).
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.CLIMB),
                Is(HordePileFacts.SCURRY, CrowdCompare.Equal, 1f));
            Rule(g, 5, "Step Onto The Top", HordePileIntents.VAULT,
                // Already up at the top a little way off the wall (the heap grew under it): it just steps onto the top and over (the
                // user: one stood up there and did nothing).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.TOP_GAP, CrowdCompare.LessOrEqual, 1.5f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, 3f));
            Rule(g, 6, "Grab The Top", HordePileIntents.SCALE,
                // Whoever is up at the top goes over first, a body lying in the heap too (the user: the ones on top stood and waited
                // while ones from below went over). Each body keeps its own depth in the heap, so only the top skin is in reach.
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.LessOrEqual, 0f));
            Rule(g, 7, "Last Ones Off The Heap", HordePileIntents.SCALE,
                // No crowd behind for a while (the end of a wave): the ones up on the heap by its middle go up the wall from the
                // heap's top, each at its own time (its patience in the Calm fact); the ones lower down get up and climb the heap
                // first. Never off the bare ground (the user: going up the bare wall was not climbing in a heap).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, 2f),
                Is(HordePileFacts.CALM, CrowdCompare.GreaterOrEqual, s.ReleaseCalm),
                Is(HordePileFacts.ALONG_WALL, CrowdCompare.LessOrEqual, 2.5f),
                Is(HordePileFacts.PILE_HERE, CrowdCompare.GreaterOrEqual, 2f),
                Is(HordePileFacts.TOP_GAP, CrowdCompare.LessOrEqual, 6f));
            Rule(g, 8, "Hold", HordePileIntents.PIN,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN),
                Is(HordePileFacts.CALM, CrowdCompare.Less, s.ReleaseCalm));
            Rule(g, 9, "Get Up", HordePileIntents.CLIMB,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN));
            Rule(g, 10, "Lie Down", HordePileIntents.PIN,
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, s.PinDelay),
                Is(HordePileFacts.PRESSURE, CrowdCompare.GreaterOrEqual, s.MinPressure),
                Is(HordePileFacts.RAMP_ROOM, CrowdCompare.LessOrEqual, 0f));
            Rule(g, 11, "Stack At The Wall", HordePileIntents.PIN,
                // The last of a wave (no crowd behind any more, the heap slumped short of the top): at the wall, by the heap's
                // middle, it lies down anyway, so the last ones stack a column of bodies up the wall and get over too (the user: the
                // last cockroaches stood at the wall and never got over).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.CLIMB),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow + 0.3f),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.Greater, 0f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, s.PinDelay * 2f),
                Is(HordePileFacts.ALONG_WALL, CrowdCompare.LessOrEqual, 2.5f));
            Rule(g, 12, "Onto The Backs", HordePileIntents.CLIMB,
                Is(HordePileFacts.PILE_AHEAD, CrowdCompare.GreaterOrEqual, s.ClimbOnto));
            Rule(g, 13, "On The Heap", HordePileIntents.CLIMB,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.CLIMB),
                Is(HordePileFacts.PILE_HERE, CrowdCompare.GreaterOrEqual, 0.12f));
            return g.Build();
        }

        /// <summary>The default graph compiled; its owner disposes it.</summary>
        public static CrowdRuleTable Compile() =>
            CrowdRulesCompiler.Compile(Graph(), Vocabulary, HordePileIntents.Names[HordePileIntents.WALK]);

        private static void Rule(BrainGraphBuilder g, int priority, string name, byte intent, params CrowdConditionDef[] conditions)
        {
            var rule = new CrowdRuleReasoner { Intent = HordePileIntents.Names[intent] };
            rule.Conditions.AddRange(conditions);
            g.Decision(rule, priority, name);
        }

        private static CrowdConditionDef Is(int fact, CrowdCompare compare, float value) =>
            new(HordePileFacts.Names[fact], compare, value);
    }
}
