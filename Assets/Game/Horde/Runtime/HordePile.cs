using AIKit.Crowd;

namespace Game.Horde
{
    /// <summary>
    /// Where a melee monster is in a heap of bodies at a wall (the user: a crowd that climbs itself over a high wall, as in
    /// «World War Z»): per slot, written by the pile step (<see cref="HordePileJob"/>).
    /// </summary>
    public static class HordePilePhases
    {
        public const byte GROUND = 0;   // on the ground, steered as usual
        public const byte CLIMB = 1;    // on the heap: steered with the others on top, the feet on the heap's surface
        public const byte PIN = 2;      // lies in the heap (its bodies make its height); others run over it
        public const byte SCALE = 3;    // up the wall's face from the top of the heap
        public const byte CREST = 4;    // across the wall's top; past it, it drops down the far side

        /// <summary><see cref="AIKit.Crowd.CrowdPileLayer"/> counts these: the bodies lying in the heap.</summary>
        public const uint HEAP_MASK = 1u << PIN;
    }

    /// <summary>What a monster at a heap decides to do this step (its pile rules, AI Kit), by intent number.</summary>
    public static class HordePileIntents
    {
        public const byte WALK = 0;     // on the ground
        public const byte CLIMB = 1;    // onto the backs ahead / on along the heap
        public const byte PIN = 2;      // lie down in the heap (blocked, pressed, within the ramp)
        public const byte SCALE = 3;    // the wall's top is within reach from here: up the face
        public const byte VAULT = 4;    // at the top: over it and down the other side

        public static readonly string[] Names = { "Walk", "Climb", "Pin", "Scale", "Vault" };
    }

    /// <summary>What a melee monster knows about the heap and the wall ahead, by fact number (the pile rules name them).</summary>
    public static class HordePileFacts
    {
        public const int PHASE = 0;          // its HordePilePhases value
        public const int PILE_HERE = 1;      // the heap under its feet, m
        public const int PILE_AHEAD = 2;     // the heap a step ahead toward the target, m
        public const int WALL_AHEAD = 3;     // 1: a wall it cannot step up stands ahead within the look
        public const int WALL_DIST = 4;      // to the wall's face, m (the look's length when none)
        public const int TOP_GAP = 5;        // the wall's top over its feet, m
        public const int CROSSABLE = 6;      // 1: the wall has a far side within reach (not a house)
        public const int BLOCKED = 7;        // seconds it has hardly got on toward the target
        public const int PRESSURE = 8;       // the crowd still coming on the ground round it (bodies)
        public const int CALM = 9;           // seconds without that pressure (less its own patience), for a body in the heap
        public const int RAMP_ROOM = 10;     // how far the heap here stands over the ramp's line, m (≤ 0: room to lie down)
        public const int ALONG_WALL = 11;     // how far along the wall it stands from the point across from the target, m (the heap's middle)
        public const int REACH_GAP = 12;      // the wall's top over the reach of its arms (its kind's ScaleReach) from where it stands, m (≤ 0: it can grab it)
        public const int SCURRY = 13;         // 1: a swarm's runner up on the mound, in its time of running loops over it (the swarm's look)
        public const int HEAP_REACHES = 14;   // 1: the heap's top at the wall here is within reach of the wall's top (it feeds the crest)
        public const int STALLED = 15;        // seconds it has stood at the wall with the heap under it not growing (the heap stalled short of the top)
        public const int TRY_READY = 16;      // 1: its time to try the bare wall again (an attempt: a moment up it and off it, the user)
        public const int BURIED = 17;         // bodies lying on it in its stack of the heap (0: it lies on top and can get up)
        public const int UNDER_HEAP = 18;     // how far its feet are under the heap's surface where it stands, m (> 0: it is in the heap's foot, not on it)
        public const int GOAL_HEAP = 19;      // 1: the heap round the target itself on open ground (nothing to scale: it is the goal; the ones on it stay on it)

        public static readonly string[] Names =
        {
            "Phase", "Pile Here", "Pile Ahead", "Wall Ahead", "Wall Distance", "Top Gap", "Crossable", "Blocked",
            "Pressure", "Calm", "Ramp Room", "Along Wall", "Reach Gap", "Scurry", "Heap Reaches", "Stalled", "Try Ready", "Buried", "Under Heap",
            "Goal Heap"
        };
    }

    /// <summary>One monster's pile facts in the pile step.</summary>
    internal struct HordePileFactRow : ICrowdFacts
    {
        public float Phase, PileHere, PileAhead, WallAhead, WallDist, TopGap, Crossable, Blocked, Pressure, Calm, RampRoom, AlongWall, ReachGap, Scurry, HeapReaches, Stalled, TryReady, Buried, UnderHeap, GoalHeap;

        public float Get(int fact) => fact switch
        {
            HordePileFacts.PHASE => Phase,
            HordePileFacts.PILE_HERE => PileHere,
            HordePileFacts.PILE_AHEAD => PileAhead,
            HordePileFacts.WALL_AHEAD => WallAhead,
            HordePileFacts.WALL_DIST => WallDist,
            HordePileFacts.TOP_GAP => TopGap,
            HordePileFacts.CROSSABLE => Crossable,
            HordePileFacts.BLOCKED => Blocked,
            HordePileFacts.PRESSURE => Pressure,
            HordePileFacts.CALM => Calm,
            HordePileFacts.RAMP_ROOM => RampRoom,
            HordePileFacts.ALONG_WALL => AlongWall,
            HordePileFacts.REACH_GAP => ReachGap,
            HordePileFacts.SCURRY => Scurry,
            HordePileFacts.HEAP_REACHES => HeapReaches,
            HordePileFacts.STALLED => Stalled,
            HordePileFacts.TRY_READY => TryReady,
            HordePileFacts.BURIED => Buried,
            HordePileFacts.UNDER_HEAP => UnderHeap,
            HordePileFacts.GOAL_HEAP => GoalHeap,
            _ => 0f
        };
    }

    /// <summary>The pile-up's look and pace (the heap's own shape is <see cref="CrowdPileSettings"/>). Metres, m/s, seconds.</summary>
    public struct HordePileSettings
    {
        /// <summary>The heap layer's cell.</summary>
        public float CellSize;
        /// <summary>Thickness of a layer of bodies.</summary>
        public float LayerHeight;
        /// <summary>Bodies in one layer over a square metre.</summary>
        public float BodiesPerSquareMetre;
        /// <summary>How fast the heap grows and slumps.</summary>
        public float HeapRise, HeapFall;

        /// <summary>It looks this far toward the target for a wall.</summary>
        public float Look;
        /// <summary>A rise taller than this over the ground is a wall (not a curb or a pile of bodies).</summary>
        public float WallRise;
        /// <summary>A wall thicker than this is a house: nobody goes over it.</summary>
        public float MaxWallThickness;
        /// <summary>The heap is read this far ahead (onto the backs).</summary>
        public float AheadProbe;
        /// <summary>A heap at least this high ahead is climbed onto.</summary>
        public float ClimbOnto;
        /// <summary>Within this of a wall the crowd is drawn along it toward the point across from the target, at this pace (m/s): it heaps up in one place.</summary>
        public float GatherRange, Gather;
        /// <summary>Bodies lie down in the heap only within this along the wall from its middle (beyond it they are drawn in).</summary>
        public float HeapHalfWidth;
        /// <summary>The body stays its radius plus this off the wall's face (its arms and the clawing reach forward).</summary>
        public float FaceGap;
        /// <summary>Within this of the wall's face it stands at the wall.</summary>
        public float BaseRow;
        /// <summary>The ramp's run per metre of its height (the heap's foot moves out as it grows).</summary>
        public float RampRun;
        /// <summary>Steepest step up the heap it takes (rise per metre); steeper, it stops and the heap grows there.</summary>
        public float MaxSlope;
        /// <summary>From the heap's top the wall's top is grabbed within this (arms up).</summary>
        public float ScaleReach;
        /// <summary>Up the face, and across the top, m/s.</summary>
        public float ScaleSpeed, CrestSpeed;
        /// <summary>With no heap within reach, a try at the bare wall lasts this long before it falls off (s), and the next comes after this much (s).</summary>
        public float TryTime, TryAgainMin, TryAgainMax;
        /// <summary>Over the top it jumps off at these (out, up), m/s.</summary>
        public float VaultOut, VaultUp;
        /// <summary>Up onto the heap's surface at most this fast; down it falls with this gravity.</summary>
        public float ClimbRate, Gravity;
        /// <summary>Two bodies on the heap push each other only this close in height.</summary>
        public float LayerGap;
        /// <summary>Seconds of hardly getting on before it lies down in the heap.</summary>
        public float PinDelay;
        /// <summary>The crowd coming is counted this far round.</summary>
        public float PressureRadius;
        /// <summary>Fewer coming bodies than this is calm: nobody lies down, the heap's bodies get up.</summary>
        public float MinPressure;
        /// <summary>Seconds of calm before a body in the heap gets up (each one up to <see cref="ReleaseJitter"/> later).</summary>
        public float ReleaseCalm, ReleaseJitter;
        /// <summary>Share of the climbers that scramble on all fours (the crawl) rather than run (and of the heap's bodies that squirm in it rather than claw).</summary>
        public float CrawlShare;
        /// <summary>
        /// A swarm (the cockroaches, the user: another archetype, no more clips, a heap of its own): the bodies in the heap lie
        /// every which way, tilted with the heap and turned each its own way, their legs twitching (the run), never upright
        /// clawing; the ones on it run nose up the slope.
        /// </summary>
        public bool Swarm;
        /// <summary>Share of the heap's bodies that lie sprawled (the fall's last frame) rather than squirm.</summary>
        public float SprawlShare;
        /// <summary>
        /// A big horde's heap is a ridge (the user: a wider heap for 30 000): while more than <see cref="RidgePress"/> bodies are held at
        /// the wall, its crest lengthens along the wall from the point across from the target, <see cref="RidgeRate"/> m/s each way,
        /// up to <see cref="RidgeMax"/> each way (m); a small wave keeps a cone. Back to a cone with a new wave.
        /// </summary>
        public float RidgePress, RidgeRate, RidgeMax;
        /// <summary>
        /// A heap round the target itself on open ground (the user: the cockroaches heap up round their target and run over it as
        /// they do up the wall's heap, not stand round it in ranks): the crowd within the look of the target lies down round it
        /// in a mound as big as holds <see cref="GoalShare"/> of them (its height eased at <see cref="GoalRise"/> up and
        /// <see cref="GoalFall"/> down, m/s, up to <see cref="GoalMax"/>, m), the rest run over it.
        /// </summary>
        public bool GoalHeap;
        public float GoalShare, GoalMax, GoalRise, GoalFall;

        public static HordePileSettings Default => new()
        {
            CellSize = 1f, // a stack's cell: about a lying body's footprint (a body adds a 0.57 m layer to it)
            LayerHeight = 0.8f,
            BodiesPerSquareMetre = 1.4f,
            HeapRise = 2.5f,
            HeapFall = 1.6f,
            Look = 13f,
            WallRise = 1.5f,
            MaxWallThickness = 10f, // the user's wall is 6.5 m thick; a house is still more
            AheadProbe = 0.7f,
            ClimbOnto = 0.16f,
            GatherRange = 8f,
            Gather = 2f,
            HeapHalfWidth = 6f,
            FaceGap = -0.1f, // the grid's wall cell starts up to half a cell before the face: a body a little inside its radius stands at the face
            BaseRow = 1.0f,
            RampRun = 0.9f,
            MaxSlope = 1.25f,
            ScaleReach = 2.6f, // a zombie's arms up from the heap's top: an honest reach (the user: no support, no going over)
            ScaleSpeed = 1.3f,
            TryTime = 0.35f,
            TryAgainMin = 1f,
            TryAgainMax = 3.5f,
            CrestSpeed = 1.6f,
            VaultOut = 1.5f,
            VaultUp = 0.6f, // it tips over the edge rather than jumping
            ClimbRate = 3f,
            Gravity = 14f,
            LayerGap = 0.55f,
            PinDelay = 0.35f,
            PressureRadius = 5f,
            MinPressure = 6f,
            ReleaseCalm = 1.2f,
            ReleaseJitter = 1.6f,
            CrawlShare = 0f, // the user, 2026-11-25: no crawl for now
            SprawlShare = 0f, // the user, 2026-11-25: the still sprawled bodies stuck out of the heap like planks
            RidgePress = 1000f, // held at the wall: a wave of 1200 peaks at ~500, 3500 cockroaches at ~650, 30 000 zombies at ~2600
            RidgeRate = 1f,
            RidgeMax = 20f,
            GoalHeap = false,
            GoalShare = 0.85f,
            GoalMax = 8f,
            GoalRise = 1f,
            GoalFall = 0.3f
        };
    }

    /// <summary>A clip a monster at the heap shows in place of its usual one (per slot, read by the render prep).</summary>
    internal static class HordePilePoses
    {
        public const byte NONE = 0;
        public const byte CRAWL = 1;
        public const byte CLAW = 2;     // the attack: clawing at the wall
        public const byte SPRAWL = 3;   // the fall's last frame: lying
        public const byte FALL = 4;     // the fall from its start: dropping off the wall
        public const byte RUN = 5;      // the run, never the idle: scrambling up the heap, along the top (slowed by the crowd they idled, the user)
    }
}
