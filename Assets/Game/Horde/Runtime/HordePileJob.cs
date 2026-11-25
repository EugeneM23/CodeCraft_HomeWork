using AIKit.Crowd;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace Game.Horde
{
    /// <summary>
    /// Per melee monster after the steering: what it knows of the wall ahead and the heap of bodies at it (the heap layer,
    /// the grid, the crowd still coming round it), its pile rules' intent (AI Kit), and that intent done — on along the
    /// heap's surface, lying in it, up the face, across the top and off. Writes its next phase, pose and the move.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordePileJob : IJobParallelForBatch
    {
        private const float HALF_PI = math.PI * 0.5f;
        /// <summary>Under this share of its speed toward the target it counts as blocked.</summary>
        private const float BLOCKED_PROGRESS = 0.35f;
        /// <summary>A body in the heap rests this far under its surface (its own share of the heap).</summary>
        private const float OWN_SHARE = 0.25f;
        /// <summary>Over the top it rises this much before it goes across.</summary>
        private const float VAULT_GAP = 0.35f;
        /// <summary>Lying bodies squirm at this share of the crawl's pace.</summary>
        private const float SQUIRM = 0.35f;
        /// <summary>A body in the heap sinks only when its support has gone this far under it.</summary>
        private const float SETTLE = 0.15f;
        /// <summary>A body in the heap keeps this share of its height under it (each its own, between these).</summary>
        private const float HEAP_DEPTH_MIN = 0f, HEAP_DEPTH_MAX = 0.93f; // from the ground up: its bottom bodies stand on it (the heap hung in the air, the user)
        /// <summary>It follows its depth at most this fast, m/s.</summary>
        private const float SINK_RATE = 1.5f;
        /// <summary>Held this long (s) at a crossable wall, a body counts as pressing there (the crowd a ridge lengthens for).</summary>
        private const float PRESSING_BLOCKED = 0.5f;
        /// <summary>A body in the heap counts the crowd behind it on every fourth of these steps a second (spread over the heap).</summary>
        private const float PRESSURE_STEPS_PER_SECOND = 60f;
        /// <summary>This share of the heap's bodies lies in its top quarter.</summary>
        private const float SKIN_SHARE = 0.3f;
        /// <summary>The target's centre stands this far over its feet (the driver lifts it a metre).</summary>
        private const float GOAL_LIFT = 1f;
        /// <summary>Round a tower the horde starts to spread round it this many times the gather range out.</summary>
        private const float SURROUND_REACH = 1.6f;
        /// <summary>On the heap the run plays at least this share of its pace.</summary>
        private const float MIN_STRIDE = 0.8f;
        /// <summary>Up the wall the body's pivot (its feet, the crawl turned nose up) is this far off the face, m.</summary>
        private const float WALL_HUG = 0.05f;
        /// <summary>The crawling body's middle lies this far ahead of its pivot (the feet), m.</summary>
        private const float CREST_BODY = 1f;
        /// <summary>Up a step too steep a climber still gets on at this share of its pace.</summary>
        private const float STEEP_SCRAMBLE = 0.3f;
        /// <summary>A body in the heap with nothing under it comes down this fast, m/s; one off a too steep stack slides at this pace.</summary>
        private const float FALL_RATE = 5f, SLIDE_SPEED = 1.2f;
        /// <summary>Up the wall it starts only this close to its hold on the face, m.</summary>
        private const float FACE_REACHED = 0.15f;
        /// <summary>Over the edge its body tips nose down by up to this, rad.</summary>
        private const float TIP = 1.3f;
        /// <summary>Over the wall's corners its body turns at this rate, 1/s (up the face to flat on the top, flat to over the edge).</summary>
        private const float CORNER_EASE = 5f;
        /// <summary>A swarm's bodies within this of the wall's base row lean up it (or toward the heap's mass) by up to this, rad.</summary>
        private const float WALL_LEAN_RANGE = 2f, WALL_LEAN = 1.25f;
        /// <summary>The heap's cone (not a swarm's bell) is flat this far round its middle at the wall, m.</summary>
        private const float CONE_TOP = 1.6f;
        /// <summary>A swarm's bodies lie from this share of the heap's height up to its top: its skin, no hollow look.</summary>
        private const float SWARM_SKIN = 0.55f;
        /// <summary>This share of a swarm's heap bodies lies in its skin; the rest fill it below.</summary>
        private const float SWARM_SKIN_SHARE = 0.5f;
        /// <summary>The share of a swarm that runs round its mound's foot, and the share of the time they do.</summary>
        private const float FOOT_SHARE = 0.2f, FOOT_TIME = 0.35f;
        /// <summary>Up the wall a climber falls when the heap under it is further down than its reach and this, m.</summary>
        private const float SUPPORT_SLACK = 0.4f;
        /// <summary>A body presses on another only from this far behind it (toward where the crowd comes from), m.</summary>
        private const float PRESSURE_BEHIND = 0.5f;
        /// <summary>A swarm's bodies in the heap: tilt spread (rad), turn spread (rad), and their legs' pace (share of the run).</summary>
        private const float SWARM_TILT = 1.6f, SWARM_TURN = 2.4f, SWARM_TWITCH = 0.6f;
        /// <summary>A swarm's body on top of the heap twitches its legs this share of the time, in bursts at this beat (Hz); one under others lies still.</summary>
        private const float SKIN_TWITCH_TIME = 0.3f, SKIN_TWITCH_BEAT = 0.45f;
        /// <summary>A swarm's body in the heap follows the surface's tilt at this rate, 1/s.</summary>
        private const float SWARM_EASE = 3f;
        /// <summary>Up the wall and over the top a cockroach's run plays at this pace (the sandbox's climb: its speed over the clip's).</summary>
        private const float SWARM_WALL_PACE = 1.5f;
        /// <summary>A swarm's climbers run this far over the mound's line (on the bodies lying on it), m.</summary>
        private const float MOUND_SKIN = 0.25f;
        /// <summary>The mound's line carries its climbers only where its bodies fill this share of its height.</summary>
        private const float MOUND_FULL = 0.85f;
        /// <summary>A swarm's dome is this much wider than the ramp's cone of the same height.</summary>
        private const float DOME_WIDTH = 1.05f;
        /// <summary>A swarm's body in the heap settles outward where the heap stands this far over the mound's line, at this pace (m, m/s).</summary>
        private const float SPREAD_OVER = 0.3f, SPREAD_SPEED = 0.6f;
        /// <summary>The mound's core (this share of its rim round its middle at the wall) does not settle: it is what the climbers go up by.</summary>
        private const float SPREAD_CORE = 0.35f;
        /// <summary>A body on the heap higher than this up it is no crowd coming (it goes over), m.</summary>
        private const float COMING_HEAP = 1.5f;
        /// <summary>The share of a swarm's runners that loop over the mound, the share of the time they do, and their loops' beat (Hz).</summary>
        private const float SCURRY_SHARE = 0.4f, SCURRY_TIME = 0.7f, SCURRY_BEAT = 0.07f;
        /// <summary>A looping runner's pull, times its speed (it outweighs the way to the target).</summary>
        private const float SCURRY_PULL = 4f;
        /// <summary>A swarm's runner dashes to a new random point on its mound every this many seconds (each its own, between these).</summary>
        private const float DASH_MIN = 0.6f, DASH_MAX = 2f;
        /// <summary>The heap reaches when its middle plus a body's reach comes within this of the wall's top, m; it grows when it rises this much, m.</summary>
        private const float REACH_SLACK = -0.2f, HEAP_GROWS = 0.3f;
        /// <summary>The heap's best height a body remembers fades at this rate, m/s.</summary>
        private const float RECORD_FADE = 0.05f;
        /// <summary>The crawl plays this many times its own pace up the wall and over the top.</summary>
        private const float CRAWL_PACE = 2.4f;
        /// <summary>Up the wall, higher than this over the ground, a climber slips off at this chance a second.</summary>
        private const float SLIP_ABOVE = 2f, SLIP_PER_SECOND = 0.12f;
        /// <summary>Up the face the body's middle is this share of its radius off the wall.</summary>
        private const float SCALE_HUG = 0.65f;
        /// <summary><see cref="Tally"/>'s bits.</summary>
        internal const byte PRESSING = 1, AT_GOAL = 2;
        /// <summary>On the heap round the target, within this of its line (full there: no room to lie down), a swarm's runner runs over it, m.</summary>
        private const float GOAL_FULL = 0.3f;
        /// <summary>The crowd coming to the heap round the target is counted for its size this many times its look out.</summary>
        private const float GOAL_COMING = 2f;
        /// <summary>Round the target a cockroach on top of the heap lies this long (s, each lying-down its own, between these, plus the
        /// rules' release calm) and then runs about this long (s) before it may lie down again: they take turns.</summary>
        private const float GOAL_REST_MIN = 1f, GOAL_REST_MAX = 8f, GOAL_RUN_MIN = 1.5f, GOAL_RUN_MAX = 4f;

        [ReadOnly] public NativeArray<float3> Position;
        public NativeArray<float3> NextPosition;
        public NativeArray<HordeState> State;
        public NativeArray<float2> Velocity;
        public NativeArray<float> Heading;
        public NativeArray<float> AnimTime;
        public NativeArray<float> StateTime;
        public NativeArray<float> Pitch;
        [ReadOnly] public NativeArray<float> SpeedScale;
        [ReadOnly] public NativeArray<byte> Kind;
        [ReadOnly] public NativeArray<HordeKind> Kinds;
        [ReadOnly] public NativeArray<byte> PhaseIn;
        public NativeArray<byte> PhaseOut;
        public NativeArray<byte> Pose;
        public NativeArray<float> Blocked;
        public NativeArray<float> Calm;
        public NativeArray<float> Top;
        /// <summary>Per slot: seconds stood at the wall with the heap under it not growing, and the heap's height it last saw grow.</summary>
        public NativeArray<float> Stall;
        /// <summary>Per slot: up the bare wall in a try, minus the seconds of it; else the seconds before the next try.</summary>
        public NativeArray<float> Try;
        /// <summary>Per slot: its place in its cell's stack of the heap (0 at the bottom), -1 not in it; a body's layer, m.</summary>
        [ReadOnly] public NativeArray<int> Rank;
        /// <summary>Per slot: when it lay down in its stack (the stack's order: the later ones on top).</summary>
        public NativeArray<float> Since;
        /// <summary>
        /// Per slot, added up after the step (<see cref="HordePileTallyJob"/>): <see cref="PRESSING"/> when held at a crossable wall
        /// (the crowd the heap's crest lengthens for), <see cref="AT_GOAL"/> when at the heap round the target (the crowd it is sized for).
        /// </summary>
        public NativeArray<byte> Tally;
        /// <summary>The heap round the target on open ground stands this high now, m (<see cref="HordePileSettings.GoalHeap"/>).</summary>
        public float GoalHeight;
        public float LayerStep;
        public NativeArray<float> LastHeap;
        /// <summary>Per slot: the pull toward the heap's middle the steering adds to its wish next step, m/s.</summary>
        public NativeArray<float2> Wish;
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> Sorted;
        public int2 HashSize;
        public float2 HashOrigin;
        public float HashCell;
        public HordeGridView Grid;
        public CrowdPileView Heap;
        [ReadOnly] public NativeArray<CrowdRule> Rules;
        [ReadOnly] public NativeArray<CrowdCondition> Conditions;
        public byte Fallback;
        public HordeTank Tank;
        public HordePileSettings Pile;
        public float DeltaTime;
        /// <summary>Seconds the simulation has run (a swarm's runners' loops keep time by it).</summary>
        public float Clock;
        /// <summary>The heap's crest runs this far each way along the wall from the point across from the target, m (0: a cone).</summary>
        public float Ridge;
        public ProfilerMarker Marker;

        public void Execute(int startIndex, int count)
        {
            Marker.Begin();
            float dt = math.max(DeltaTime, 1e-4f);
            quaternion inverse = math.inverse(Tank.Rotation);
            for (int i = startIndex; i < startIndex + count; i++)
            {
                HordeState state = State[i];
                byte phase = PhaseIn[i];
                Wish[i] = float2.zero;
                Tally[i] = 0;
                if (state != HordeState.Walk)
                {
                    // Dropping off the wall keeps its fall; anything else (biting, riding, down) is off the heap.
                    PhaseOut[i] = HordePilePhases.GROUND;
                    if (state != HordeState.Dropping)
                        Pose[i] = HordePilePoses.NONE;
                    continue;
                }

                HordeKind kind = Kinds[Kind[i]];
                if (kind.Tactic != HordeTactic.Melee || kind.ClimbSpeed > 0f || !Tank.Present)
                {
                    PhaseOut[i] = HordePilePhases.GROUND;
                    Pose[i] = HordePilePoses.NONE;
                    continue;
                }

                float3 p = Position[i];
                float3 n = NextPosition[i];
                float2 dir = math.normalizesafe(Tank.Center.xz - p.xz, new float2(0f, 1f));
                float ground = Grid.HeightAt(p.xz);
                if (math.isnan(ground))
                    ground = p.y;
                // On a ledge's own cell (a tower's top by its rim) it stands on that cell: the blended height dips toward the foot
                // there, so one up at the rim fell, climbed back up, fell again... (the jitter round the cylinder's top, the user).
                float ownCell = CellHeight(p.xz);
                if (!math.isnan(ownCell) && ownCell > ground && ownCell <= p.y + 0.05f)
                    ground = ownCell;
                // Up the face its feet can be over one of the wall's own cells (round a tower the cells' steps stick out past its
                // smooth face): its ground is the one at the foot, behind it. Taken as the wall's top, it saw no wall ahead and was
                // thrown off the face every third step (the crowd at the cylinder jittered, the user).
                if (phase == HordePilePhases.SCALE && ground > p.y + 0.05f)
                {
                    float behind = Grid.HeightAt(p.xz - dir * Grid.CellSize);
                    ground = math.isnan(behind) ? p.y : math.min(behind, p.y);
                }

                // ---- what it knows
                bool wall = Probe(p.xz, dir, ground, out float wallDist, out float top, out bool crossable, out float2 normal);
                if (phase == HordePilePhases.SCALE || phase == HordePilePhases.CREST)
                {
                    // Up the face or on the top: the wall it started on.
                    if (!wall)
                        wallDist = 0f;
                    wall = true;
                    top = Top[i];
                    crossable = true;
                }

                // No wall ahead and the target on open ground near (the user: the cockroaches heap up round their target and run
                // over it as up the wall's heap, not stand round it in ranks): the target is the heap's wall - its hull the face,
                // the heap's height the one its crowd fits in (GoalHeight), and nothing to scale or go over.
                bool goal = false;
                // Counted for the heap's size from twice as far: the crowd still coming to it (sized only for the ones there, it grew
                // behind them and they queued from the target back to the wall, the user: a pool behind the wall).
                bool comingToGoal = false;
                if (Pile.GoalHeap && !wall && phase <= HordePilePhases.PIN && Tank.Center.y - GOAL_LIFT <= ground + Pile.WallRise)
                {
                    float hull = HordeHull.Distance(Tank, math.rotate(inverse, p - Tank.Center));
                    comingToGoal = hull < Pile.Look * GOAL_COMING;
                    if (hull < Pile.Look)
                    {
                        goal = true;
                        wall = true;
                        wallDist = math.max(0f, hull);
                        // The heap's line peaks at its height (RampLine: the top less a body's reach).
                        top = ground + GoalHeight + Pile.ScaleReach - 0.3f;
                        crossable = true;
                        normal = -dir; // round: the heap's middle is the target itself, never a point along a face
                    }
                }

                // The target stands up on the obstacle (a tower, a roof; the user: a horde rings a cylinder and climbs onto it): it
                // needs no far side, the heap rings the target, and nobody is drawn to one spot along it.
                bool goalUp = !goal && wall && Tank.Center.y - GOAL_LIFT >= top - Pile.WallRise;
                if (goalUp)
                    crossable = true;
                // Along the wall to the heap's middle; round a tower, along the ring to its own place there (it lies down only near
                // it, so the ones bound for the far side get there first), and the ramp round a tower is the same all round.
                float along = !wall || goal ? 0f : goalUp ? ArcToOwnSide(i, p.xz) : AlongWall(p.xz, normal);
                float rampAlong = goalUp ? 0f : along;
                // A swarm lies on the ramp's own shape (a soft mound, the user): never over its line, tilted as it slopes.
                // The heap's shape (a cone; a swarm's a bell): no body lies or stands over it, so its foot is always wider than its
                // top (the user: the heap crept up the wall with nothing under it).
                bool mound = wall && crossable && !goalUp;
                float moundTop = mound ? ground + math.max(0f, RampLine(wallDist, rampAlong, top - ground)) : 0f;

                float pileHere = Heap.Sample(p.xz);
                float pileAhead = Heap.Sample(p.xz + dir * Pile.AheadProbe);
                float progress = math.dot(n.xz - p.xz, dir) / dt;
                // Its step into the wall is taken back (OffFace): pressed to it, it gets nowhere (it never counted as blocked there).
                if (wall)
                    progress = math.min(progress, math.max(0f, wallDist - (kind.Radius + Pile.FaceGap)) / dt);
                // A step up the heap steeper than it takes is no step (the move below drops it): it counts as blocked, so it
                // lies down there and the heap grows there (counting the steering's step froze the heap).
                bool steep = phase == HordePilePhases.CLIMB && progress > 0f
                    && Heap.Sample(p.xz + dir * 0.5f) - pileHere > Pile.MaxSlope * 0.5f;
                if (steep)
                    progress = 0f;
                float wishSpeed = kind.Speed * SpeedScale[i];
                float blocked = Blocked[i];
                blocked = progress < BLOCKED_PROGRESS * wishSpeed ? blocked + dt : math.max(0f, blocked - 2f * dt);
                Blocked[i] = blocked;
                // Held at a crossable wall: counted, and a big crowd of them lengthens the heap's crest along the wall.
                // At the heap round the target: counted, the heap is sized for them all.
                Tally[i] = comingToGoal ? AT_GOAL
                    : wall && crossable && !goalUp && wallDist < Pile.GatherRange && phase <= HordePilePhases.CLIMB && blocked > PRESSING_BLOCKED ? PRESSING : (byte)0;

                // The crowd still coming behind it is a scan of the crowd round it (the pile step's cost at 30 000, the user: more
                // fps): counted only where it matters - for one held where it may lie down (Lie Down), and for a body in the heap
                // (its calm: Hold, Get Up), every fourth step each, its calm going on as last counted in between.
                float rampRoom = wall ? pileHere - RampLine(wallDist, rampAlong, top - ground) : Pile.Look;
                bool inHeap = phase == HordePilePhases.PIN;
                bool mayLie = wall && crossable && blocked >= Pile.PinDelay && rampRoom <= 0f;
                bool counts = inHeap ? ((i + (int)(Clock * PRESSURE_STEPS_PER_SECOND)) & 3) == 0 : mayLie;
                float pressure;
                float calm;
                if (goal)
                {
                    // Round the target the crowd never goes on: no crowd counted, the heap holds (its size follows the crowd).
                    pressure = 0f;
                    calm = 0f;
                }
                else if (counts)
                {
                    pressure = Pressure(i, p, dir);
                    calm = pressure < Pile.MinPressure ? Calm[i] + dt : 0f;
                }
                else if (inHeap)
                {
                    calm = Calm[i] > 0f ? Calm[i] + dt : 0f;
                    pressure = calm > 0f ? 0f : Pile.MinPressure;
                }
                else
                {
                    pressure = 0f; // nowhere to lie down here: no crowd counted (as with no wall ahead)
                    calm = Calm[i] + dt;
                }

                Calm[i] = calm;
                if (Try[i] > 0f)
                    Try[i] = math.max(0f, Try[i] - dt); // till its next try at the bare wall

                // Does the heap reach? Its height at its middle by the wall, with a body's reach, against the wall's top. And has it
                // stalled under this one: at the wall, held up, the heap here not growing (a swarm keeps its mound: never stalls).
                bool heapReaches = true;
                float middleHeap = 0f;
                if (wall && crossable && !goalUp && !goal)
                {
                    float2 middle = p.xz + MoundUp(p.xz, normal, wallDist) * MoundRadius(wallDist, AlongWall(p.xz, normal));
                    middleHeap = Heap.Sample(middle);
                    heapReaches = ground + middleHeap + Pile.ScaleReach + REACH_SLACK >= top;
                }

                float stall = Stall[i];
                if (Pile.Swarm || !wall || !crossable || goalUp || goal || heapReaches || wallDist > Pile.GatherRange)
                {
                    stall = 0f;
                    LastHeap[i] = middleHeap;
                }
                else if (middleHeap > LastHeap[i] + HEAP_GROWS)
                {
                    stall = 0f;
                    LastHeap[i] = middleHeap;
                }
                else
                {
                    // Its best height fades slowly: the heap breathing under it (bodies getting up and lying down) is no growth; a new
                    // wave building it past its old best is.
                    LastHeap[i] = math.max(middleHeap, LastHeap[i] - RECORD_FADE * dt);
                    stall = phase == HordePilePhases.PIN || blocked > 0.3f ? stall + dt : math.max(0f, stall - dt);
                }

                Stall[i] = stall;
                float patience = math.frac(i * 0.7548777f + 0.31f) * Pile.ReleaseJitter;
                bool scurry = Scurries(i, phase, mound, moundTop - ground,
                    mound ? MoundRadius(wallDist, rampAlong) / DomeRim(moundTopAt(top - ground)) : 99f);
                // On the heap round the target, where it is full (nowhere to lie down), every runner of a swarm runs over it: there
                // is no wall to go up and over, and pushing on in they stood on its top in ranks.
                if (goal && Pile.Swarm && phase == HordePilePhases.CLIMB && GoalHeight >= 1f
                    && (Try[i] > 0f || rampRoom > -GOAL_FULL && pileHere >= 0.12f))
                    scurry = true;

                var facts = new HordePileFactRow
                {
                    Phase = phase,
                    PileHere = pileHere,
                    PileAhead = pileAhead,
                    WallAhead = wall ? 1f : 0f,
                    WallDist = wall ? wallDist : Pile.Look,
                    TopGap = wall ? top - p.y : 0f,
                    ReachGap = wall ? top - p.y - Pile.ScaleReach : 0f,
                    Scurry = scurry ? 1f : 0f,
                    GoalHeap = goal ? 1f : 0f,
                    HeapReaches = heapReaches ? 1f : 0f,
                    Stalled = stall,
                    TryReady = Try[i] <= 0f ? 1f : 0f,
                    // The bodies on it in its stack: one under others cannot get up (it came up out of the heap's inside, the user).
                    Buried = phase == HordePilePhases.PIN && Rank[i] >= 0
                        ? math.max(0f, math.round(Heap.Cell(p.xz) / LayerStep) - 1f - Rank[i]) : 0f,
                    // In the heap's foot (bodies lying at its feet) it climbs onto them before it lies down: the heap grows on its
                    // outside, the newcomers crawling up over the others (it lay down at the bottom and rose up through them, the user).
                    // Its own stack only (blended, the heap round a tower's foot reached up onto its top and sent the ones up there
                    // climbing again), and no more than the blended surface a climber walks on.
                    UnderHeap = phase <= HordePilePhases.CLIMB ? ground + math.min(Heap.Cell(p.xz), pileHere) - p.y : 0f,
                    Crossable = crossable ? 1f : 0f,
                    Blocked = blocked,
                    Pressure = pressure,
                    // Round a tower the ring holds (its top holds only so many; the last up the face by themselves just fell off again).
                    // Round the target the heap holds as long as its crowd is there - a swarm's lie each a while of its own and get up
                    // to run (the user: the same ones always lay still and the others always ran; they should take turns, teem).
                    Calm = goal && Pile.Swarm ? Clock - Since[i] - GoalRest(i) : goalUp || goal ? -patience : calm - patience,
                    RampRoom = rampRoom,
                    AlongWall = along
                };
                byte intent = CrowdRules.Evaluate(Rules, Conditions, ref facts, Fallback);

                // ---- and does it
                float faceDir = math.atan2(dir.x, dir.y);
                bool atWall = wall && wallDist < Pile.BaseRow;
                // The body (and its arms) stays this far off the face: the feet at the cell edge put half of it in the wall.
                float standoff = kind.Radius + Pile.FaceGap;
                if (intent == HordePileIntents.VAULT)
                {
                    if (phase != HordePilePhases.CREST)
                    {
                        // Over the top: up onto it where it stands.
                        Top[i] = top;
                        PhaseOut[i] = HordePilePhases.CREST;
                        // From where it is on the face: it rises the last bit and its body turns over the corner (no pop, the user).
                        float2 edge = p.xz;
                        NextPosition[i] = new float3(edge.x, math.min(p.y + Pile.ScaleSpeed * dt, top), edge.y);
                        Pitch[i] += (0f - Pitch[i]) * math.min(1f, CORNER_EASE * dt);
                    }
                    else
                    {
                        float2 xz = p.xz + dir * (Pile.CrestSpeed * dt);
                        float under = CellHeight(xz);
                        if (goalUp && !math.isnan(under) && under >= top - Pile.WallRise)
                        {
                            // Up on the top where the target is: it stays up there and walks on.
                            PhaseOut[i] = HordePilePhases.GROUND;
                            NextPosition[i] = new float3(xz.x, math.min(p.y + Pile.ScaleSpeed * dt, top), xz.y);
                            Pose[i] = HordePilePoses.NONE;
                            Pitch[i] = 0f;
                            Velocity[i] = float2.zero;
                            continue;
                        }

                        // It tips over the edge as its body goes past it (the crawl's pivot is at its feet, the body a metre ahead of them:
                        // it hung level over the drop, the user), and drops once its feet are over it, from where it is (moving it to its
                        // middle's place made it jump, the user).
                        float past = 0f;
                        for (int k = 1; k <= 4; k++)
                        {
                            float h = CellHeight(xz + dir * (CREST_BODY * k * 0.25f));
                            if (!math.isnan(h) && h < top - Pile.WallRise)
                                past += 0.25f;
                        }

                        float feet = CellHeight(xz);
                        if (CellHeight(p.xz) >= top - Pile.WallRise && !math.isnan(feet) && feet < top - Pile.WallRise)
                        {
                            // Past the top: off it, down the far side.
                            State[i] = HordeState.Dropping;
                            Blocked[i] = 0f; // over: it runs on from where it lands (the time up the wall was no time held up)
                            Velocity[i] = dir * Pile.VaultOut;
                            StateTime[i] = Pile.VaultUp;
                            AnimTime[i] = 0f;
                            Pose[i] = HordePilePoses.FALL;
                            Pitch[i] = 0f;
                            PhaseOut[i] = HordePilePhases.GROUND;
                            NextPosition[i] = new float3(xz.x, math.min(p.y + Pile.ScaleSpeed * dt, top), xz.y);
                            continue;
                        }

                        PhaseOut[i] = HordePilePhases.CREST;
                        NextPosition[i] = new float3(xz.x, math.min(p.y + Pile.ScaleSpeed * dt, top), xz.y);
                        Pitch[i] += (-TIP * past - Pitch[i]) * math.min(1f, CORNER_EASE * dt); // over the corners smoothly
                    }

                    // Over the top on all fours.
                    Pose[i] = HordePilePoses.CRAWL;
                    Heading[i] = faceDir;
                    Velocity[i] = float2.zero;
                    AnimTime[i] += dt * (Pile.Swarm ? SWARM_WALL_PACE : CRAWL_PACE);
                    continue;
                }

                if (intent == HordePileIntents.SCALE)
                {
                    if (phase != HordePilePhases.SCALE)
                    {
                        Top[i] = top;
                        // The top out of reach: only a try - a moment up the bare wall, then off it (the user).
                        Try[i] = facts.ReachGap > 0f ? -1e-4f : 0f;
                    }

                    PhaseOut[i] = HordePilePhases.SCALE;
                    // Some slip off the wall and fall back onto the heap (the user: they climb the wall and fall off it).
                    float slip = (math.hash(new float2(AnimTime[i], i)) & 0xFFFF) / 65535f;
                    // And nobody hangs on the bare wall: with no heap under it within its reach (the heap slumped, or never got so
                    // high) it falls off (the user: no support of a heap - no going over the wall).
                    float support = ground + math.max(pileHere, Heap.Sample(p.xz - dir * 0.8f));
                    bool unsupported = phase == HordePilePhases.SCALE && p.y - support > Pile.ScaleReach + SUPPORT_SLACK;
                    bool tried = false;
                    if (Try[i] < 0f)
                    {
                        Try[i] -= dt;
                        tried = -Try[i] > Pile.TryTime;
                    }

                    if (unsupported || tried
                        || !Pile.Swarm && phase == HordePilePhases.SCALE && p.y > ground + SLIP_ABOVE && slip < SLIP_PER_SECOND * dt)
                    {
                        // Off the wall; it tries again in a while (each its own).
                        Try[i] = math.lerp(Pile.TryAgainMin, Pile.TryAgainMax, (math.hash(new float2(Clock, i)) & 0xFFFF) / 65535f) * (Pile.Swarm ? 1f : 1.6f);
                        State[i] = HordeState.Dropping;
                        Velocity[i] = -dir * (tried ? 0.6f : 1.6f); // off a try it slides back down, no bounce (the crowd jittered)
                        StateTime[i] = tried ? 0f : 0.5f;
                        AnimTime[i] = 0f;
                        Pose[i] = HordePilePoses.FALL;
                        Pitch[i] = 0f;
                        PhaseOut[i] = HordePilePhases.GROUND;
                        NextPosition[i] = p;
                        continue;
                    }

                    // Against the face (it grabbed the top from up to a body away), then up it: crawling up it, belly to the wall
                    // (the crawl turned nose up; the user: the crawl we baked, for climbing the wall).
                    float hug = WALL_HUG;
                    if (wallDist > hug + FACE_REACHED)
                    {
                        // Not at the face yet: it goes to it over the heap first, on the bodies, and only there starts up (it went up in
                        // the air a body or two off the wall, the user).
                        float2 step = p.xz + dir * math.min(kind.Speed * 0.7f * dt, wallDist - hug);
                        float under = Grid.HeightAt(step);
                        if (math.isnan(under))
                            under = ground;
                        float onHeap = under + Heap.Sample(step);
                        float walkY = onHeap < p.y ? math.max(onHeap, p.y - FALL_RATE * dt) : math.min(onHeap, p.y + Pile.ClimbRate * dt);
                        NextPosition[i] = new float3(step.x, walkY, step.y);
                        Pose[i] = Pile.Swarm ? HordePilePoses.RUN : HordePilePoses.NONE;
                        Pitch[i] += (0f - Pitch[i]) * math.min(1f, CORNER_EASE * dt);
                        Heading[i] = faceDir;
                        Velocity[i] = float2.zero;
                        AnimTime[i] += dt;
                        if (Try[i] < 0f)
                            Try[i] += dt; // the try's moment starts at the face
                        continue;
                    }

                    float2 at = p.xz + dir * math.min(Pile.ScaleSpeed * dt, math.max(0f, wallDist - hug));
                    at = OffFace(at, p.xz, dir, wall, wallDist, hug);
                    NextPosition[i] = new float3(at.x, math.min(p.y + Pile.ScaleSpeed * dt, Top[i]), at.y);
                    Pose[i] = HordePilePoses.CRAWL;
                    Pitch[i] = HALF_PI;
                    Heading[i] = faceDir;
                    Velocity[i] = float2.zero;
                    AnimTime[i] += dt * (Pile.Swarm ? SWARM_WALL_PACE : CRAWL_PACE);
                    continue;
                }

                if (intent == HordePileIntents.PIN)
                {
                    // It lies on the bodies under it in its stack (AI Kit CrowdStackLayer): its rank there × a body's layer. Nothing
                    // under it - it comes down; a heap made so cannot hang in the air (the user).
                    int rank = Rank[i];
                    float rest = rank >= 0 ? ground + rank * LayerStep : p.y;
                    if (wall)
                        rest = math.min(rest, top - 0.4f); // never over the top
                    float y = rest < p.y ? math.max(rest, p.y - FALL_RATE * dt) : math.min(rest, p.y + SINK_RATE * dt);
                    float2 at = OffFace(p.xz, p.xz, dir, wall, wallDist, standoff);
                    // A sand-pile: a body on a stack that stands over a lower neighbour by more than the heap's slope allows slides
                    // off into it, so the heap's foot is always wider than its top (the user).
                    if (rank >= 0)
                        at = SlideDown(at, rank, ground, dt);
                    NextPosition[i] = new float3(at.x, y, at.y);
                    Velocity[i] = float2.zero;
                    bool fresh = phase != HordePilePhases.PIN;
                    // The later on top: one that lies down, or slides onto the next stack, goes on top of it - it climbs up over the
                    // others there, the heap grows on its outside (it grew from within, pushing the others up, the user).
                    if (fresh || math.any((int2)math.floor((at - Heap.Origin) / Heap.CellSize) != (int2)math.floor((p.xz - Heap.Origin) / Heap.CellSize)))
                        Since[i] = Clock;
                    PhaseOut[i] = HordePilePhases.PIN;
                    if (Pile.Swarm)
                    {
                        // A cockroach lies along the heap's surface: up its slope, tilted as it is, all alike (the user: a smooth
                        // heap, not every which way), following it smoothly as the heap grows and slumps.
                        Pose[i] = HordePilePoses.RUN;
                        // By the wall they face it, nose tilted up it (the user: the ones pressed to the wall lay flat).
                        // (Round the target nobody leans: there is no face to lean up, the heap rings it.)
                        float byWall = wall && !goal ? math.saturate(1f - (wallDist - Pile.BaseRow) / WALL_LEAN_RANGE) : 0f;
                        float2 g = Gradient(p.xz);
                        // The heap's slope by the wall is read past its face too, where no body lies: a cliff away from the wall that
                        // stood every body there up on end (the user: a column of them by the wall). Only its rise toward the wall counts.
                        if (byWall > 0f)
                            g -= normal * math.max(0f, math.dot(g, normal));
                        float slopeHere = math.length(g);
                        // ...or toward the heap's mass (its middle), half of them each way (the user: up, or toward the mass of the heap).
                        float2 toMass = MoundUp(p.xz, normal, wallDist);
                        // Against the wall itself all face it, near upright on it (the user: the ones going up the wall lay across it).
                        float wallWay = byWall > 0.75f || math.frac(i * 0.4142135f + 0.29f) < 0.5f ? faceDir : math.atan2(toMass.x, toMass.y);
                        float uphill = byWall > 0.5f ? wallWay : slopeHere <= 0.15f ? faceDir : math.atan2(g.x, g.y);
                        float turn = uphill - Heading[i];
                        turn -= math.floor((turn + math.PI) / (2f * math.PI)) * (2f * math.PI);
                        float ease = math.min(1f, SWARM_EASE * dt);
                        Heading[i] += fresh ? turn : turn * ease;
                        // As with the zombies only the heap's skin moves (the user: by the wall they crawled and crawled in place, the
                        // whole column of them): one under others lies still along the heap, not up the wall; one on top leans up
                        // it and its legs go now and then, each on its own beat.
                        bool skin = facts.Buried < 1f;
                        float tilt = math.max(math.clamp(math.atan(slopeHere), 0f, 1.3f), skin ? byWall * WALL_LEAN : 0f);
                        Pitch[i] = fresh ? tilt : Pitch[i] + (tilt - Pitch[i]) * ease;
                        if (skin && math.frac(Clock * SKIN_TWITCH_BEAT + math.frac(i * 0.3819660f + 0.47f) * 5.3f) < SKIN_TWITCH_TIME)
                            AnimTime[i] += dt * SWARM_TWITCH;
                        continue;
                    }

                    if (fresh)
                        LieDown(i, p.xz, dir, faceDir, pileHere < 0.35f && atWall);
                    // Its pose stays as it lay down (switching it as the heap grows made it twitch); the clawing ones claw on.
                    if (Pose[i] == HordePilePoses.CLAW)
                        AnimTime[i] += dt * (Pitch[i] == 0f ? 1f : SQUIRM);
                    else if (Pose[i] == HordePilePoses.RUN)
                        AnimTime[i] += dt * SWARM_TWITCH;
                    else if (Pose[i] == HordePilePoses.CRAWL)
                        AnimTime[i] += dt * SQUIRM;
                    continue;
                }

                if (intent == HordePileIntents.CLIMB)
                {
                    // On the heap: no step up it steeper than it takes (it stops there, and the heap grows there).
                    float2 move = n.xz - p.xz;
                    float forward = math.dot(move, dir);
                    // Up a step steeper than it takes it only scrambles, slowly: stopped dead, a heap already over the ramp's line (no
                    // room to lie down and ease it) held the whole crowd under it for good (the cockroaches stalled so).
                    if (forward > 0f && Heap.Sample(p.xz + dir * 0.5f) - pileHere > Pile.MaxSlope * 0.5f)
                        move -= dir * (forward * (1f - STEEP_SCRAMBLE));
                    float2 xz = OffFace(p.xz + move, p.xz, dir, wall, wallDist, standoff);
                    float groundNext = Grid.HeightAt(xz);
                    if (math.isnan(groundNext))
                        groundNext = ground;
                    float surface = groundNext + Heap.Sample(xz);
                    if (wall)
                        surface = math.min(surface, top);
                    float y = surface > p.y ? math.min(p.y + Pile.ClimbRate * dt, surface) : math.max(surface, p.y - 6f * dt);
                    NextPosition[i] = new float3(xz.x, y, xz.y);
                    PhaseOut[i] = HordePilePhases.CLIMB;
                    // Up out of the heap it starts afresh: the time it lay held is no time blocked (it lay straight back down, every
                    // step, and the crowd jittered).
                    if (phase == HordePilePhases.PIN)
                    {
                        Blocked[i] = 0f;
                        // Up out of the heap round the target a cockroach runs about a while before it may lie down again (Try: in
                        // a try at a wall the seconds up it; here the seconds it runs).
                        if (goal && Pile.Swarm)
                            Try[i] = math.lerp(GOAL_RUN_MIN, GOAL_RUN_MAX, (math.hash(new float2(Clock, i)) & 0xFFFF) / 65535f);
                    }
                    Wish[i] = facts.Scurry > 0f ? ScurryWish(i, p.xz, normal, wallDist, top - ground, false, goal)
                        : goal ? float2.zero : goalUp ? Surround(i, p.xz, wall, wallDist) : Gather(p.xz, wall, wallDist, normal);
                    if (Pile.Swarm)
                    {
                        // A cockroach runs along the heap's surface, tilted with it the way it runs (no clawing, no lean).
                        Pose[i] = HordePilePoses.RUN;
                        math.sincos(Heading[i], out float hs, out float hc);
                        float2 slopeAt = Gradient(p.xz);
                        float tiltTo = math.clamp(math.atan(math.dot(slopeAt, new float2(hs, hc))), -0.8f, 1.3f);
                        if (wall && !goal)
                            tiltTo = math.max(tiltTo, math.saturate(1f - (wallDist - Pile.BaseRow) / WALL_LEAN_RANGE) * WALL_LEAN);
                        Pitch[i] += (tiltTo - Pitch[i]) * math.min(1f, SWARM_EASE * 2f * dt);
                        float swarmPace = math.length(Velocity[i]) / math.max(wishSpeed, 0.1f);
                        AnimTime[i] += dt * math.max(0f, MIN_STRIDE - swarmPace);
                    }
                    else if (atWall && blocked > (Pose[i] == HordePilePoses.CLAW ? 0.05f : 0.3f))
                    {
                        Pose[i] = HordePilePoses.CLAW;
                        Pitch[i] = 0f;
                    }
                    else if (math.frac(i * 0.3819660f + 0.57f) < Pile.CrawlShare)
                    {
                        Pose[i] = HordePilePoses.CRAWL;
                        Pitch[i] = math.clamp(Slope(p.xz, dir), -0.5f, 1.1f);
                    }
                    else
                    {
                        Pose[i] = HordePilePoses.RUN;
                        Pitch[i] = -0.2f; // leaning into the scramble
                        // Its legs keep going while the crowd holds it back (the steering plays the run at its speed).
                        float pace = math.length(Velocity[i]) / math.max(wishSpeed, 0.1f);
                        AnimTime[i] += dt * math.max(0f, MIN_STRIDE - pace);
                    }

                    continue;
                }

                // Walk: the steering's move on the ground (kept off the face); off a heap that went from under it, it falls.
                float2 walk = OffFace(n.xz, p.xz, dir, wall, wallDist, standoff);
                // Up on a ledge it stays on its cell's height to the rim (the steering's blended height sank it there).
                float standOn = CellHeight(walk);
                float groundY = !math.isnan(standOn) && standOn > n.y && standOn <= p.y + 0.05f ? standOn : n.y;
                NextPosition[i] = new float3(walk.x, groundY, walk.y);
                n = NextPosition[i];
                Wish[i] = facts.Scurry > 0f ? ScurryWish(i, p.xz, normal, wallDist, top - ground, true, goal)
                    : goal ? float2.zero : goalUp ? Surround(i, p.xz, wall, wallDist) : Gather(p.xz, wall, wallDist, normal);
                PhaseOut[i] = HordePilePhases.GROUND;
                if (p.y > ground + 0.3f)
                {
                    float below = Grid.HeightAt(n.xz);
                    if (math.isnan(below))
                        below = ground;
                    NextPosition[i] = new float3(n.x, math.max(below, p.y - 6f * dt), n.z);
                }
                Pose[i] = !Pile.Swarm && atWall && blocked > (Pose[i] == HordePilePoses.CLAW ? 0.05f : 0.3f) ? HordePilePoses.CLAW : HordePilePoses.NONE;
            }

            Marker.End();
        }

        /// <summary>The pose and tilt a body takes as it lies down in the heap (kept while it lies there).</summary>
        private void LieDown(int i, float2 xz, float2 dir, float faceDir, bool bottomRow)
        {
            float seed = math.frac(i * 0.6180339f + 0.123f);
            if (Pile.Swarm)
            {
                // Every which way: tilted with the heap and well off it, turned its own way, legs going.
                Pose[i] = HordePilePoses.RUN;
                Pitch[i] = math.clamp(Slope(xz, dir) + (seed - 0.35f) * SWARM_TILT, -0.7f, 1.45f);
                Heading[i] = faceDir + (math.frac(i * 0.3090170f + 0.71f) - 0.5f) * SWARM_TURN;
                return;
            }

            if (bottomRow)
            {
                // The bottom row against the wall: standing, clawing at it.
                Pose[i] = HordePilePoses.CLAW;
                Pitch[i] = 0f;
                Heading[i] = faceDir;
            }
            else if (seed < Pile.SprawlShare)
            {
                Pose[i] = HordePilePoses.SPRAWL;
                AnimTime[i] = 100f; // the fall's last frame (not looped)
                Pitch[i] = Slope(xz, dir) + (seed - 0.15f) * 0.8f;
            }
            else if (math.frac(i * 0.4142135f + 0.29f) < Pile.CrawlShare)
            {
                Pose[i] = HordePilePoses.CRAWL;
                Pitch[i] = math.clamp(Slope(xz, dir) + (seed - 0.6f) * 0.6f, -0.5f, 1.1f);
            }
            else
            {
                // In the heap: clawing up at the ones above, leaning into the slope.
                Pose[i] = HordePilePoses.CLAW;
                Pitch[i] = math.clamp(-0.25f - Slope(xz, dir) * 0.3f + (seed - 0.6f) * 0.4f, -0.7f, -0.05f);
            }
        }

        /// <summary>
        /// The ramp's height at <paramref name="wallDist"/> from the face and <paramref name="along"/> along it from the heap's middle, for a
        /// wall <paramref name="wallHeight"/> high: at the middle as high as lets the top be grabbed, falling a metre every
        /// <see cref="HordePileSettings.RampRun"/> away from it (a half cone). Bodies lie down only under it
        /// (the user: the heap had grown into a long ridge out from the wall, as the old rule let it lie down further the higher it was).
        /// </summary>
        private float RampLine(float wallDist, float along, float wallHeight) => RampHeight(Pile, wallDist, along, wallHeight);

        /// <summary><see cref="RampLine"/> for <paramref name="pile"/>.</summary>
        private static float RampHeight(in HordePileSettings pile, float wallDist, float along, float wallHeight)
        {
            // Round: it falls with the distance from the heap's middle at the wall, out from it and along it alike (the user:
            // the heap came out square with a straight cut along the wall; it should be round).
            float atFace = math.max(0f, wallHeight - pile.ScaleReach + 0.3f);
            float outward = math.max(0f, wallDist - pile.BaseRow);
            float r = math.sqrt(outward * outward + along * along);
            if (pile.Swarm)
            {
                // A swarm's mound is a bell (the user: round from every side): a flat round top, a smooth fall, and a soft foot
                // easing into the ground; beyond its rim it is under the ground (no room to lie down).
                float rim = DomeRimOf(pile, atFace);
                return r < rim ? atFace * 0.5f * (1f + math.cos(math.PI * r / rim)) : -(r - rim);
            }

            // A cone with a short flat top at the wall: room for a few abreast to go over (a sharp tip let one through at a time).
            return atFace - math.max(0f, r - CONE_TOP) / math.max(pile.RampRun, 0.1f);
        }

        /// <summary>
        /// How high the heap round the target (<see cref="HordePileSettings.GoalHeap"/>) stands to hold <paramref name="bodies"/> bodies of
        /// <paramref name="bodyVolume"/> m³ each round a hull <paramref name="post"/> m across from its middle: its ramp's shape turned
        /// round the target, as tall as holds them (up to <see cref="HordePileSettings.GoalMax"/>), m.
        /// </summary>
        internal static float GoalHeightFor(float bodies, float bodyVolume, float post, in HordePileSettings pile)
        {
            float want = bodies * bodyVolume;
            if (want <= 0f)
                return 0f;
            float lo = 0f;
            float hi = pile.GoalMax;
            if (GoalVolume(hi, post, pile) <= want)
                return hi;
            for (int k = 0; k < 20; k++)
            {
                float mid = (lo + hi) * 0.5f;
                if (GoalVolume(mid, post, pile) < want)
                    lo = mid;
                else
                    hi = mid;
            }

            return hi;
        }

        /// <summary>The heap's volume round the target for a peak <paramref name="height"/> high, m³ (its line turned round the hull).</summary>
        private static float GoalVolume(float height, float post, in HordePileSettings pile)
        {
            const int steps = 64;
            float wallHeight = height + pile.ScaleReach - 0.3f;
            float reach = pile.BaseRow + CONE_TOP + height * math.max(pile.RampRun, 0.1f) * DOME_WIDTH + 0.5f;
            float du = reach / steps;
            float volume = 0f;
            for (int k = 0; k < steps; k++)
            {
                float u = (k + 0.5f) * du;
                volume += 2f * math.PI * (post + u) * math.max(0f, RampHeight(pile, u, 0f, wallHeight)) * du;
            }

            return volume;
        }

        /// <summary>
        /// Round a target up on an obstacle: a pull (m/s) round it toward the monster's own side of it (each one its own angle), so
        /// the horde rings the obstacle instead of heaping up on the side it came from.
        /// </summary>
        /// <summary>The monster's own side of a tower (a unit way out from its centre), each its own angle.</summary>
        private static float2 OwnSide(int i)
        {
            math.sincos(math.frac(i * 0.6180339f + 0.37f) * 2f * math.PI, out float s, out float c);
            return new float2(s, c);
        }

        /// <summary>How far round the tower (along its ring, m) the monster stands from its own side of it.</summary>
        private float ArcToOwnSide(int i, float2 xz)
        {
            float2 from = xz - Tank.Center.xz;
            float r = math.length(from);
            if (r < 0.5f)
                return 0f;
            float cos = math.clamp(math.dot(from / r, OwnSide(i)), -1f, 1f);
            return math.acos(cos) * r;
        }

        private float2 Surround(int i, float2 xz, bool wall, float wallDist)
        {
            if (!wall || wallDist > Pile.GatherRange * SURROUND_REACH)
                return float2.zero;
            float2 from = xz - Tank.Center.xz;
            float r = math.length(from);
            if (r < 0.5f)
                return float2.zero;
            float2 to = OwnSide(i) * r - from;
            float2 radial = from / r;
            float2 tangent = to - radial * math.dot(to, radial);
            float length = math.length(tangent);
            if (length < 0.5f)
                return float2.zero;
            return tangent / length * (Pile.Gather * math.saturate(length / 3f));
        }

        /// <summary>The mound's slope (rise per metre along x and z) at <paramref name="xz"/>: up toward its middle at the wall, as steep as its ramp.</summary>
        private float2 MoundSlope(float2 xz, float2 normal, float wallDist, float wallHeight)
        {
            float2 toMiddle = ToCrest(xz, normal);
            float outward = math.max(0f, wallDist - Pile.BaseRow);
            float2 up = toMiddle - normal * outward;
            float r = math.length(up);
            float atFace = math.max(0f, wallHeight - Pile.ScaleReach + 0.3f);
            float rim = DomeRim(atFace);
            // The bell's slope: flat at its top and at its foot, steepest halfway out.
            float steep = r < rim ? atFace * 0.5f * math.PI / rim * math.sin(math.PI * r / rim) : 0f;
            return math.normalizesafe(up, -normal) * steep;
        }

        /// <summary>A swarm's dome as tall as <paramref name="height"/> reaches this far out from its middle, m.</summary>
        /// <summary>How long a body lies in the heap round the target this time before it gets up to run (its own each time it lay down), s.</summary>
        private float GoalRest(int i) => math.lerp(GOAL_REST_MIN, GOAL_REST_MAX, (math.hash(new float2(Since[i], i)) & 0xFFFF) / 65535f);

        private float DomeRim(float height) => DomeRimOf(Pile, height);

        private static float DomeRimOf(in HordePileSettings pile, float height) => math.max(height * math.max(pile.RampRun, 0.1f) * DOME_WIDTH, 0.5f);

        /// <summary>How far out from the mound's middle at the wall, m.</summary>
        private float MoundRadius(float wallDist, float along)
        {
            float outward = math.max(0f, wallDist - Pile.BaseRow);
            return math.sqrt(outward * outward + along * along);
        }

        /// <summary>The mound's height at its middle for a wall <paramref name="wallHeight"/> high.</summary>
        private float moundTopAt(float wallHeight) => math.max(0f, wallHeight - Pile.ScaleReach + 0.3f);

        /// <summary>A swarm's runner up on the mound in its time of looping over it (a share of them, each its own times).</summary>
        private bool Scurries(int i, byte phase, bool mound, float moundHeight, float outRatio)
        {
            if (!Pile.Swarm || !mound || moundHeight < 1f || phase > HordePilePhases.CLIMB)
                return false;
            // On the ground: a few, now and then, close round the mound's foot (the scattered ones run round it, the user), not
            // a ring of them far out that never gets to the wall (the user).
            if (phase == HordePilePhases.GROUND)
            {
                if (outRatio > 1.25f)
                    return false;
                float seed = math.frac(i * 0.5497f + 0.13f);
                return seed < FOOT_SHARE && math.frac(Clock * SCURRY_BEAT * 1.5f + seed * 7.1f) < FOOT_TIME;
            }
            return Looping(i);
        }

        /// <summary>A swarm's runner of the looping share, in its time of looping (wherever it is).</summary>
        private bool Looping(int i)
        {
            if (!Pile.Swarm)
                return false;
            float seed = math.frac(i * 0.5497f + 0.13f);
            return seed < SCURRY_SHARE && math.frac(Clock * SCURRY_BEAT + seed * 5.3f) < SCURRY_TIME;
        }

        /// <summary>
        /// A swarm's runner's way over its mound: dashes to a random point on it (round its foot, for the scattered ones on the
        /// ground), a new one every 0.6-2 s, each on its own beat - the swarm teems (the user: they ran the same circles, very
        /// plain to see; it should look random). The mound at a wall is the half on its near side round its middle there; the heap
        /// round the target is all round it.
        /// </summary>
        private float2 ScurryWish(int i, float2 xz, float2 normal, float wallDist, float wallHeight, bool round, bool goal)
        {
            float rim = DomeRim(math.max(0f, wallHeight - Pile.ScaleReach + 0.3f));
            float2 centre;
            float reach;
            if (goal)
            {
                centre = Tank.Center.xz;
                reach = math.cmax(Tank.HalfExtents.xz) + Pile.BaseRow + rim;
            }
            else
            {
                centre = xz + ToCrest(xz, normal) - normal * math.max(0f, wallDist - Pile.BaseRow);
                reach = rim;
            }

            float period = DASH_MIN + (DASH_MAX - DASH_MIN) * math.frac(i * 0.7548777f + 0.21f);
            float beat = Clock / period + math.frac(i * 0.5497f + 0.13f) * 13.7f;
            uint h = math.hash(new int2(i, (int)math.floor(beat)));
            math.sincos((h & 0xFFFF) / 65535f * 2f * math.PI, out float s, out float c);
            float spread = (h >> 16) / 65535f;
            float2 way = new float2(s, c);
            if (!goal && math.dot(way, normal) < 0f)
                way -= 2f * math.dot(way, normal) * normal; // the mound is on the wall's near side
            float r = round ? reach * (0.85f + 0.3f * spread) : reach * 0.9f * math.sqrt(spread);
            float2 to = centre + way * r - xz;
            return math.normalizesafe(to, way) * (Kinds[Kind[i]].Speed * SCURRY_PULL);
        }

        /// <summary>Up the mound at <paramref name="xz"/>: toward its middle at the wall (a unit way).</summary>
        private float2 MoundUp(float2 xz, float2 normal, float wallDist)
        {
            float2 toMiddle = ToCrest(xz, normal);
            float outward = math.max(0f, wallDist - Pile.BaseRow);
            return math.normalizesafe(toMiddle - normal * outward, -normal);
        }

        /// <summary>How far along the wall (its face <paramref name="normal"/>) <paramref name="xz"/> is from the heap's crest (<see cref="ToCrest"/>).</summary>
        private float AlongWall(float2 xz, float2 normal) => math.length(ToCrest(xz, normal));

        /// <summary>
        /// The way along the wall (its face <paramref name="normal"/>) from <paramref name="xz"/> to the nearest point of the heap's crest: the
        /// stretch of the wall across from the target, <see cref="Ridge"/> each way (the point itself while the heap is a cone).
        /// </summary>
        private float2 ToCrest(float2 xz, float2 normal)
        {
            float2 to = Tank.Center.xz - xz;
            float2 along = to - normal * math.dot(to, normal);
            float length = math.length(along);
            return length > Ridge ? along * ((length - Ridge) / length) : float2.zero;
        }

        /// <summary>
        /// Near a wall, a pull (m/s) along it toward the point across from the target, added to the steering's wish next step (the
        /// crowd heaps up in one place instead of spreading along the wall). As a wish, not a shift: a shift fought the steering
        /// and the run (the user: they twitched as they ran).
        /// </summary>
        private float2 Gather(float2 xz, bool wall, float wallDist, float2 normal)
        {
            if (!wall || wallDist > Pile.GatherRange)
                return float2.zero;
            float2 along = ToCrest(xz, normal); // to the crest's nearest point: along a ridge nobody is pulled
            float length = math.length(along);
            if (length < 0.3f)
                return float2.zero;
            // Harder the further out (the crowd's shoves pushed the outer ones along the wall faster than a steady pull).
            float pace = Pile.Gather * (1f + length / math.max(Pile.HeapHalfWidth, 0.5f));
            return along / length * (pace * math.saturate(length - 0.3f));
        }

        /// <summary><paramref name="xz"/> pushed back from the wall face (<paramref name="wallDist"/> ahead of <paramref name="from"/>) to <paramref name="standoff"/>.</summary>
        private static float2 OffFace(float2 xz, float2 from, float2 dir, bool wall, float wallDist, float standoff)
        {
            if (!wall)
                return xz;
            float d = wallDist - math.dot(xz - from, dir);
            return d < standoff ? xz - dir * (standoff - d) : xz;
        }

        /// <summary>The heap's slope at <paramref name="xz"/>: its rise per metre along x and z (uphill).</summary>
        private float2 Gradient(float2 xz)
        {
            const float e = 0.5f;
            return new float2(
                Heap.Sample(xz + new float2(e, 0f)) - Heap.Sample(xz - new float2(e, 0f)),
                Heap.Sample(xz + new float2(0f, e)) - Heap.Sample(xz - new float2(0f, e))) / (2f * e);
        }

        /// <summary>
        /// A body at <paramref name="rank"/> in its stack at <paramref name="at"/>, moved toward the lowest neighbour stack when it stands
        /// over it by more than the heap's slope (one cell out per <see cref="HordePileSettings.RampRun"/> of rise): the sand-pile rule.
        /// </summary>
        private float2 SlideDown(float2 at, int rank, float ground, float dt)
        {
            float cs = Heap.CellSize;
            int2 cell = (int2)math.floor((at - Heap.Origin) / cs);
            if (math.any(cell < 0) || math.any(cell >= Heap.Size))
                return at;
            float floor = rank * LayerStep;
            float best = floor;
            float2 to = at;
            for (int k = 0; k < 8; k++)
            {
                int2 o = k == 0 ? new int2(1, 0) : k == 1 ? new int2(-1, 0) : k == 2 ? new int2(0, 1) : k == 3 ? new int2(0, -1)
                    : k == 4 ? new int2(1, 1) : k == 5 ? new int2(-1, 1) : k == 6 ? new int2(1, -1) : new int2(-1, -1);
                int2 c = cell + o;
                if (math.any(c < 0) || math.any(c >= Heap.Size))
                    continue;
                float2 centre = Heap.Origin + ((float2)c + 0.5f) * cs;
                float h = CellHeight(centre);
                if (math.isnan(h) || h > ground + Pile.WallRise)
                    continue; // the wall, or a hole
                float allowed = cs * (k < 4 ? 1f : 1.4142f) / math.max(Pile.RampRun, 0.1f);
                float top = Heap.Height[c.y * Heap.Size.x + c.x];
                if (floor - top > allowed && top < best)
                {
                    best = top;
                    to = centre;
                }
            }

            return math.all(to == at) ? at : at + math.normalizesafe(to - at) * (SLIDE_SPEED * dt);
        }

        /// <summary>The grid's bare cell height at <paramref name="xz"/> (NaN off the grid or over a hole).</summary>
        private float CellHeight(float2 xz)
        {
            int2 c = Grid.CellOf(xz);
            return Grid.InBounds(c) ? Grid.HeightOf(c) : float.NaN;
        }

        /// <summary>The heap's slope along <paramref name="dir"/> as a pitch (+ nose up), rad.</summary>
        private float Slope(float2 xz, float2 dir)
        {
            float rise = Heap.Sample(xz + dir * 0.5f) - Heap.Sample(xz - dir * 0.5f);
            return math.atan(rise);
        }

        /// <summary>
        /// A wall ahead along <paramref name="dir"/> within the look: a rise of more than <see cref="HordePileSettings.WallRise"/>
        /// over <paramref name="ground"/>. Its face's distance, its top, and whether its far side comes within
        /// <see cref="HordePileSettings.MaxWallThickness"/>.
        /// </summary>
        private bool Probe(float2 origin, float2 dir, float ground, out float dist, out float top, out bool crossable,
            out float2 normal)
        {
            dist = Pile.Look;
            normal = -dir;
            top = ground;
            crossable = false;
            float step = Grid.CellSize * 0.5f;
            bool wall = false;
            float wallAt = 0f;
            for (float s = step; s <= Pile.Look + Pile.MaxWallThickness; s += step)
            {
                int2 c = Grid.CellOf(origin + dir * s);
                if (!Grid.InBounds(c))
                    break;
                float h = Grid.HeightOf(c);
                if (math.isnan(h))
                    continue;
                if (!wall)
                {
                    if (s > Pile.Look)
                        break;
                    if (h > ground + Pile.WallRise)
                    {
                        wall = true;
                        wallAt = s;
                        top = h;
                        dist = SmoothFace(origin, dir, s, ground, h, FaceDistance(origin, dir, c, s, out normal), ref normal);
                    }

                    continue;
                }

                if (s - wallAt > Pile.MaxWallThickness)
                    break;
                if (h < top - Pile.WallRise)
                {
                    crossable = true;
                    break;
                }

                top = math.max(top, h);
            }

            return wall;
        }

        /// <summary>
        /// Where the ray from <paramref name="origin"/> along <paramref name="dir"/> meets the wall's outline smoothed between cell centres:
        /// the line halfway up its rise through the bilinear cell heights (marching squares). On a wall along the grid that is the
        /// cells' own edge; round a tower it is a smooth ring, not the cells' steps (the crowd at the cylinder jittered on the
        /// steps, pushed off each one in turn as it moved round, the user). <paramref name="s"/>: where the ray first sampled the wall;
        /// <paramref name="cellEdge"/> and <paramref name="normal"/> (the cell square's) are kept when no crossing is found.
        /// </summary>
        private float SmoothFace(float2 origin, float2 dir, float s, float ground, float wallHeight, float cellEdge, ref float2 normal)
        {
            float level = (ground + wallHeight) * 0.5f;
            float cs = Grid.CellSize;
            float step = cs * 0.25f;
            float from = math.max(0f, s - cs * 1.5f);
            if (SmoothHeight(origin + dir * from, ground) >= level)
                return from > 0f ? cellEdge : 0f; // in a step's inner corner: past the smooth face already
            float hi = -1f;
            for (float t = from + step; t <= s + cs; t += step)
            {
                if (SmoothHeight(origin + dir * t, ground) >= level)
                {
                    hi = t;
                    break;
                }
            }

            if (hi < 0f)
                return cellEdge;
            float lo = hi - step;
            for (int k = 0; k < 6; k++)
            {
                float mid = (lo + hi) * 0.5f;
                if (SmoothHeight(origin + dir * mid, ground) >= level)
                    hi = mid;
                else
                    lo = mid;
            }

            float2 at = origin + dir * hi;
            float e = cs * 0.25f;
            float2 slope = new float2(
                SmoothHeight(at + new float2(e, 0f), ground) - SmoothHeight(at - new float2(e, 0f), ground),
                SmoothHeight(at + new float2(0f, e), ground) - SmoothHeight(at - new float2(0f, e), ground));
            if (math.lengthsq(slope) > 1e-6f)
                normal = -math.normalize(slope);
            return hi;
        }

        /// <summary>The grid's height at <paramref name="xz"/> blended between the four cell centres round it (holes and off the grid as <paramref name="ground"/>).</summary>
        private float SmoothHeight(float2 xz, float ground)
        {
            float2 g = (xz - Grid.Origin) / Grid.CellSize - 0.5f;
            int2 c = (int2)math.floor(g);
            float2 f = g - c;
            float h00 = CellOr(c, ground);
            float h10 = CellOr(c + new int2(1, 0), ground);
            float h01 = CellOr(c + new int2(0, 1), ground);
            float h11 = CellOr(c + new int2(1, 1), ground);
            return math.lerp(math.lerp(h00, h10, f.x), math.lerp(h01, h11, f.x), f.y);
        }

        private float CellOr(int2 cell, float fallback)
        {
            if (!Grid.InBounds(cell))
                return fallback;
            float h = Grid.HeightOf(cell);
            return math.isnan(h) ? fallback : h;
        }

        /// <summary>Where the ray from <paramref name="origin"/> along <paramref name="dir"/> enters the cell's square.</summary>
        private float FaceDistance(float2 origin, float2 dir, int2 cell, float fallback, out float2 normal)
        {
            float2 min = Grid.Origin + (float2)cell * Grid.CellSize;
            float2 max = min + Grid.CellSize;
            float tx = math.abs(dir.x) > 1e-5f ? ((dir.x > 0f ? min.x : max.x) - origin.x) / dir.x : -1e9f;
            float tz = math.abs(dir.y) > 1e-5f ? ((dir.y > 0f ? min.y : max.y) - origin.y) / dir.y : -1e9f;
            float t = math.max(tx, tz);
            // The face it meets: across the axis it enters by, facing back at it.
            normal = tx >= tz ? new float2(-math.sign(dir.x), 0f) : new float2(0f, -math.sign(dir.y));
            return t > -1e8f ? math.max(0f, t) : fallback;
        }

        /// <summary>The crowd still coming behind <paramref name="p"/>: bodies on the ground within the pressure radius, further back from the wall (counted up to twice the calm limit).</summary>
        private float Pressure(int i, float3 p, float2 dir)
        {
            float r = Pile.PressureRadius;
            float r2 = r * r;
            int limit = (int)(Pile.MinPressure * 2f) + 1;
            int rings = (int)math.ceil(r / HashCell);
            int2 own = math.clamp((int2)math.floor((p.xz - HashOrigin) / HashCell), 0, HashSize - 1);
            int found = 0;
            for (int dz = -rings; dz <= rings; dz++)
            for (int dx = -rings; dx <= rings; dx++)
            {
                int2 c = own + new int2(dx, dz);
                if (math.any(c < 0) || math.any(c >= HashSize))
                    continue;
                // A cell wholly ahead of it holds nobody behind it: not looked through (half the scan).
                float2 centre = HashOrigin + ((float2)c + 0.5f) * HashCell;
                if (math.dot(centre - p.xz, dir) > HashCell * 0.71f - PRESSURE_BEHIND)
                    continue;
                int ci = c.y * HashSize.x + c.x;
                int end = CellStart[ci + 1];
                for (int k = CellStart[ci]; k < end; k++)
                {
                    int j = Sorted[k];
                    if (j == i || PhaseIn[j] > HordePilePhases.CLIMB)
                        continue; // on the ground or running up the heap behind it: the crowd still coming
                    if (Looping(j))
                        continue; // a swarm's runner looping over the mound is no crowd coming (it kept the heap pinned for good)
                    if (PhaseIn[j] == HordePilePhases.CLIMB && Heap.Sample(Position[j].xz) > COMING_HEAP)
                        continue; // up on the heap already: going over, not pressing on (the heap drains at the end of a wave)
                    if (math.distancesq(Position[j].xz, p.xz) > r2)
                        continue;
                    // Only the ones behind it (further from the wall) press on: the ones stuck at the wall beside it are no crowd
                    // coming (counted, they kept the last of a wave from ever going up the wall by themselves, the user).
                    if (math.dot(Position[j].xz - p.xz, dir) > -PRESSURE_BEHIND)
                        continue;
                    if (++found >= limit)
                        return found;
                }
            }

            return found;
        }
    }

    /// <summary>
    /// The pile step's tally added up: [0] the bodies held at a crossable wall (the crowd a heap's crest lengthens for), [1] the
    /// ones at the heap round the target (the crowd it is sized for).
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordePileTallyJob : IJob
    {
        [ReadOnly] public NativeArray<byte> Tally;
        public int Count;
        [WriteOnly] public NativeArray<int> Total;

        public void Execute()
        {
            int pressing = 0;
            int atGoal = 0;
            for (int i = 0; i < Count; i++)
            {
                byte t = Tally[i];
                pressing += t & HordePileJob.PRESSING;
                atGoal += (t & HordePileJob.AT_GOAL) >> 1;
            }

            Total[0] = pressing;
            Total[1] = atGoal;
        }
    }
}
