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
    ///       ─► Scurry Round The Heap Phase Ground, Scurry                               → Walk
    ///       ─► Step Onto The Top (4) Phase ≤ Pin, Crossable, Top Gap ≤ 1.5, Wall Distance ≤ 3, Goal Heap 0 → Scale (up the last of it, no jump)
    ///       ─► Grab The Top (4)   Phase Ground, Climb or Pin, Crossable, Wall Distance ≤ base row, Reach Gap ≤ 0, Goal Heap 0 → Scale
    ///       ─► Try The Wall       Phase ≤ Climb, Crossable, at the wall, Reach Gap > 0, Blocked, Try Ready, Goal Heap 0 → Scale (a moment, then off)
    ///       ─► Under The Others   Phase Pin, Buried ≥ 1 (others lie on it)                   → Pin
    ///       ─► Give Up            Phase ≤ Pin, Heap Reaches 0, Stalled ≥ 6 s                 → Walk
    ///       ─► Stay At The Wall   Phase Pin, Crossable, at the wall, Reach Gap > 0, Along Wall ≤ 2.5 → Pin
    ///       ─► Hold (5)         Phase Pin, Calm &lt; release                                 → Pin
    ///       ─► Get Up (6)         Phase Pin                                                  → Climb
    ///       ─► Up Onto The Heap   Phase ≤ Climb, Under Heap > 0.35 (its feet in the heap's foot) → Climb
    ///       ─► Lie Round The Target Phase ≤ Climb, Goal Heap 1, Blocked ≥ 0.15, Ramp Room ≤ 0 (no crowd behind needed) → Pin
    ///       ─► Lie Down (7)      Crossable, Blocked ≥ delay, Pressure ≥ min, Ramp Room ≤ 0 (under the ramp line) → Pin
    ///       ─► Stack At The Wall  Phase ≤ Climb, Crossable, at the wall, Top Gap > reach, Blocked, Along Wall ≤ 2.5 → Pin
    ///       ─► Onto The Backs (8) Pile Ahead ≥ onto                                          → Climb
    ///       ─► On The Heap (9)    Phase Climb, Pile Here ≥ 0.12                              → Climb
    ///       (none)                                                                           → Walk
    /// </code>
    /// </summary>
    public static class HordePileRules
    {
        /// <summary>Seconds a heap stalls short of the top before its bodies give up and come down.</summary>
        public const float GIVE_UP = 6f;

        /// <summary>Its feet this far under the heap's surface where it stands, m, and it climbs up onto it before it may lie down.</summary>
        public const float UNDER_HEAP_MAX = 0.35f;

        /// <summary>Held up this long (s) at the heap round the target, it lies down (a row at its foot every 0.35 s took 70 a second in, 100 came).</summary>
        public const float GOAL_LIE = 0.15f;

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
            Rule(g, 5, "Scurry Round The Heap", HordePileIntents.WALK,
                // A swarm's scattered ones on the ground run round the mound's foot for a while (then onto it).
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.GROUND),
                Is(HordePileFacts.SCURRY, CrowdCompare.Equal, 1f));
            Rule(g, 6, "Step Onto The Top", HordePileIntents.SCALE,
                // Already up at the top a little way off the wall (the heap grew under it): it just steps onto the top and over (the
                // user: one stood up there and did nothing).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.TOP_GAP, CrowdCompare.LessOrEqual, 1.5f),
                Is(HordePileFacts.GOAL_HEAP, CrowdCompare.Equal, 0f), // round the target there is nothing to go up
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, 3f));
            Rule(g, 7, "Grab The Top", HordePileIntents.SCALE,
                // Whoever is up at the top goes over first, a body lying in the heap too (the user: the ones on top stood and waited
                // while ones from below went over). Each body keeps its own depth in the heap, so only the top skin is in reach.
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.LessOrEqual, 0f),
                Is(HordePileFacts.GOAL_HEAP, CrowdCompare.Equal, 0f));
            Rule(g, 8, "Try The Wall", HordePileIntents.SCALE,
                // At the wall with the top out of reach: every so often it tries it anyway - a moment up the bare wall and off it
                // again (the user: they all try, and fall without a heap under them).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.CLIMB),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.Greater, 0f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, 0.2f),
                Is(HordePileFacts.TRY_READY, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.PILE_HERE, CrowdCompare.Less, 0.5f), // only with no heap under it: on a heap it climbs the heap
                Is(HordePileFacts.GOAL_HEAP, CrowdCompare.Equal, 0f));
            Rule(g, 9, "Under The Others", HordePileIntents.PIN,
                // Others lie on it: it stays put till they go (the heap grew and slumped from within: bodies came up out of its
                // inside, the user). Only the top of a stack gets up; the heap comes apart from the top down.
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN),
                Is(HordePileFacts.BURIED, CrowdCompare.GreaterOrEqual, 1f));
            Rule(g, 10, "Give Up", HordePileIntents.WALK,
                // The heap stalled short of the top (too few bodies): off it, down to the ground, crowding at the wall; no climbing
                // the bare wall (the user). A swarm never gives its mound up.
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.PIN),
                Is(HordePileFacts.HEAP_REACHES, CrowdCompare.Equal, 0f),
                Is(HordePileFacts.STALLED, CrowdCompare.GreaterOrEqual, GIVE_UP));
            Rule(g, 11, "Stay At The Wall", HordePileIntents.PIN,
                // One of the column stacked at the wall stays there (it got up and lay straight back down, every step: the jitter).
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow + 0.3f),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.Greater, 0f),
                Is(HordePileFacts.ALONG_WALL, CrowdCompare.LessOrEqual, 2.5f),
                Is(HordePileFacts.STALLED, CrowdCompare.Less, GIVE_UP));
            Rule(g, 12, "Hold", HordePileIntents.PIN,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN),
                Is(HordePileFacts.CALM, CrowdCompare.Less, s.ReleaseCalm));
            Rule(g, 13, "Get Up", HordePileIntents.CLIMB,
                Is(HordePileFacts.PHASE, CrowdCompare.Equal, HordePilePhases.PIN));
            Rule(g, 14, "Up Onto The Heap", HordePileIntents.CLIMB,
                // In the heap's foot, bodies lying at its feet: it climbs up onto them before it lies down, so the heap grows on its
                // outside, the newcomers crawling up over the others (it lay down at the bottom and rose up through them, the user).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.CLIMB),
                Is(HordePileFacts.UNDER_HEAP, CrowdCompare.Greater, UNDER_HEAP_MAX));
            Rule(g, 15, "Lie Round The Target", HordePileIntents.PIN,
                // At the heap round the target (on open ground, the user: the cockroaches heap up round it): held up where the heap
                // has room, it lies down - the crowd there never goes on, so no crowd behind is needed.
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.CLIMB),
                Is(HordePileFacts.GOAL_HEAP, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, GOAL_LIE),
                Is(HordePileFacts.RAMP_ROOM, CrowdCompare.LessOrEqual, 0f));
            Rule(g, 16, "Lie Down", HordePileIntents.PIN,
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, s.PinDelay),
                Is(HordePileFacts.PRESSURE, CrowdCompare.GreaterOrEqual, s.MinPressure),
                Is(HordePileFacts.RAMP_ROOM, CrowdCompare.LessOrEqual, 0f),
                Is(HordePileFacts.STALLED, CrowdCompare.Less, GIVE_UP));
            Rule(g, 17, "Stack At The Wall", HordePileIntents.PIN,
                // The last of a wave (no crowd behind any more, the heap slumped short of the top): at the wall, by the heap's
                // middle, it lies down anyway, so the last ones stack a column of bodies up the wall and get over too (the user: the
                // last cockroaches stood at the wall and never got over).
                Is(HordePileFacts.PHASE, CrowdCompare.LessOrEqual, HordePilePhases.CLIMB),
                Is(HordePileFacts.CROSSABLE, CrowdCompare.Equal, 1f),
                Is(HordePileFacts.WALL_DIST, CrowdCompare.LessOrEqual, s.BaseRow + 0.3f),
                Is(HordePileFacts.REACH_GAP, CrowdCompare.Greater, 0f),
                Is(HordePileFacts.BLOCKED, CrowdCompare.GreaterOrEqual, s.PinDelay * 2f),
                Is(HordePileFacts.ALONG_WALL, CrowdCompare.LessOrEqual, 2.5f),
                Is(HordePileFacts.STALLED, CrowdCompare.Less, GIVE_UP));
            Rule(g, 18, "Onto The Backs", HordePileIntents.CLIMB,
                Is(HordePileFacts.PILE_AHEAD, CrowdCompare.GreaterOrEqual, s.ClimbOnto),
                Is(HordePileFacts.STALLED, CrowdCompare.Less, GIVE_UP));
            Rule(g, 19, "On The Heap", HordePileIntents.CLIMB,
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
