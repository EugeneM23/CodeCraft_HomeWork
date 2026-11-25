using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Game.Horde
{
    // Burst jobs of the horde: navigation (grid rays, flow field, A*) and the crowd step (spatial
    // hash, steering, contacts, totals, render prep).
    // CompileSynchronously: the editor would otherwise run the first calls as plain C# while Burst
    // compiles in the background, and a load-time BuildAll would take ten times longer.

    /// <summary>One downward ray from <c>RayTop</c> over the centre of every cell of the dirty rects.</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeBuildRaysJob : IJob
    {
        [ReadOnly] public NativeArray<int4> Rects;
        [WriteOnly] public NativeArray<int> Cells;
        [WriteOnly] public NativeArray<RaycastCommand> Commands;
        public PhysicsScene Scene;
        public QueryParameters Query;
        public float2 Origin;
        public int Width;
        public float CellSize;
        public float RayTop;
        public float RayLength;

        public void Execute()
        {
            int n = 0;
            for (int r = 0; r < Rects.Length; r++)
            {
                int4 rect = Rects[r];
                for (int z = rect.y; z <= rect.w; z++)
                for (int x = rect.x; x <= rect.z; x++)
                {
                    float2 xz = Origin + (new float2(x, z) + 0.5f) * CellSize;
                    Cells[n] = z * Width + x;
                    Commands[n] = new RaycastCommand(Scene, new Vector3(xz.x, RayTop, xz.y), Vector3.down, Query, RayLength);
                    n++;
                }
            }
        }
    }

    /// <summary>Hit height, or NaN where the ray found nothing.</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeReadHitsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<RaycastHit> Hits;
        [WriteOnly] public NativeArray<float> Results;

        public void Execute(int i)
        {
            RaycastHit hit = Hits[i];
            float3 normal = hit.normal;
            Results[i] = math.lengthsq(normal) > 0.5f ? hit.point.y : HordeNavGrid.NO_GROUND;
        }
    }

    /// <summary>Copies the read heights into the grid and counts the ones that moved.</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeApplyHeightsJob : IJob
    {
        private const float EPSILON = 0.001f;

        [ReadOnly] public NativeArray<int> Cells;
        [ReadOnly] public NativeArray<float> Results;
        public NativeArray<float> Heights;
        public NativeArray<int> Changed;
        public int Count;

        public void Execute()
        {
            int changed = 0;
            for (int i = 0; i < Count; i++)
            {
                int cell = Cells[i];
                float before = Heights[cell];
                float after = Results[i];
                bool same = math.isnan(before) ? math.isnan(after) : math.abs(before - after) <= EPSILON;
                if (same)
                    continue;

                Heights[cell] = after;
                changed++;
            }

            Changed[0] = changed;
        }
    }

    /// <summary>
    /// Binary min-heap of cell indices keyed by an int array, with a position index for decrease-key.
    /// <c>Pos</c>: -1 not seen, -2 closed, otherwise the slot in <c>Items</c>.
    /// </summary>
    internal struct HordeCellHeap
    {
        public const int NOT_SEEN = -1;
        public const int CLOSED = -2;

        public NativeArray<int> Items;
        public NativeArray<int> Pos;
        public NativeArray<int> Key;
        public int Count;

        public void Push(int cell)
        {
            Items[Count] = cell;
            Pos[cell] = Count;
            Count++;
            SiftUp(Count - 1);
        }

        /// <summary>The key of a queued cell went down.</summary>
        public void Decrease(int cell) => SiftUp(Pos[cell]);

        public int Pop()
        {
            int top = Items[0];
            Pos[top] = CLOSED;
            Count--;
            if (Count > 0)
            {
                int last = Items[Count];
                Items[0] = last;
                Pos[last] = 0;
                SiftDown(0);
            }

            return top;
        }

        private void SiftUp(int slot)
        {
            int cell = Items[slot];
            int key = Key[cell];
            while (slot > 0)
            {
                int parent = (slot - 1) >> 1;
                int other = Items[parent];
                if (Key[other] <= key)
                    break;
                Items[slot] = other;
                Pos[other] = slot;
                slot = parent;
            }

            Items[slot] = cell;
            Pos[cell] = slot;
        }

        private void SiftDown(int slot)
        {
            int cell = Items[slot];
            int key = Key[cell];
            while (true)
            {
                int child = slot * 2 + 1;
                if (child >= Count)
                    break;
                if (child + 1 < Count && Key[Items[child + 1]] < Key[Items[child]])
                    child++;
                int other = Items[child];
                if (Key[other] >= key)
                    break;
                Items[slot] = other;
                Pos[other] = slot;
                slot = child;
            }

            Items[slot] = cell;
            Pos[cell] = slot;
        }
    }

    /// <summary>
    /// Step rule and 8-neighbour table shared by the grid and the jobs: 4 orthogonal (cost 10), then
    /// 4 diagonal (cost 14). Its own static class, so Burst never runs the grid's static constructor.
    /// </summary>
    internal static class HordeNavRules
    {
        public const int COUNT = 8;
        public const int ORTHOGONAL_COST = 10;
        public const int DIAGONAL_COST = 14;

        /// <summary>Heights close enough to step between. False when either is NaN (no ground).</summary>
        public static bool Steppable(float a, float b, float maxStep) => math.abs(a - b) <= maxStep;

        /// <summary>
        /// The step rule on raw heights: move from <paramref name="a"/> by <paramref name="d"/> (each axis
        /// -1..1). A diagonal also needs both cells it squeezes past to connect to both ends.
        /// </summary>
        public static bool CanMove(NativeArray<float> heights, int2 size, float maxStep, int2 a, int2 d)
        {
            int2 b = a + d;
            if (math.any(b < 0) || math.any(b >= size))
                return false;

            float ha = heights[a.y * size.x + a.x];
            float hb = heights[b.y * size.x + b.x];
            if (!Steppable(ha, hb, maxStep))
                return false;
            if (d.x == 0 || d.y == 0)
                return true;

            float hx = heights[a.y * size.x + b.x];
            float hz = heights[b.y * size.x + a.x];
            return Steppable(ha, hx, maxStep) && Steppable(hx, hb, maxStep)
                && Steppable(ha, hz, maxStep) && Steppable(hz, hb, maxStep);
        }

        public static int2 Offset(int i)
        {
            switch (i)
            {
                case 0: return new int2(1, 0);
                case 1: return new int2(-1, 0);
                case 2: return new int2(0, 1);
                case 3: return new int2(0, -1);
                case 4: return new int2(1, 1);
                case 5: return new int2(-1, 1);
                case 6: return new int2(1, -1);
                default: return new int2(-1, -1);
            }
        }

        public static int Cost(int i) => i < 4 ? ORTHOGONAL_COST : DIAGONAL_COST;

        /// <summary>Inverse of <see cref="Offset"/> for a non-zero offset.</summary>
        public static int DirectionIndex(int2 d)
        {
            if (d.y == 0) return d.x > 0 ? 0 : 1;
            if (d.x == 0) return d.y > 0 ? 2 : 3;
            if (d.y > 0) return d.x > 0 ? 4 : 5;
            return d.x > 0 ? 6 : 7;
        }

        /// <summary>Octile distance in the same 10/14 units.</summary>
        public static int Octile(int2 a, int2 b)
        {
            int2 d = math.abs(a - b);
            return ORTHOGONAL_COST * math.cmax(d) + (DIAGONAL_COST - ORTHOGONAL_COST) * math.cmin(d);
        }
    }

    /// <summary>
    /// Per cell, a bit for each of the 8 directions a walker may move in (bit n = <see cref="HordeNavRules.Offset"/>(n)).
    /// The step rule is symmetric, so the same bits say who may come in. Computed once per grid
    /// snapshot; the searches then test bits instead of comparing heights.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeEdgeMaskJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Heights;
        [WriteOnly] public NativeArray<byte> Edges;
        public int2 Size;
        public float MaxStep;

        public void Execute(int index)
        {
            int2 cell = new int2(index % Size.x, index / Size.x);
            int mask = 0;
            for (int n = 0; n < HordeNavRules.COUNT; n++)
                if (HordeNavRules.CanMove(Heights, Size, MaxStep, cell, HordeNavRules.Offset(n)))
                    mask |= 1 << n;
            Edges[index] = (byte)mask;
        }
    }

    /// <summary>
    /// Dijkstra from the target cell (and the walkable ground round it): cost of every cell to the target. Edge costs are only 10 and 14,
    /// so the queue is Dial's: 15 buckets in a ring, each an intrusive doubly linked list through
    /// <c>Next</c>/<c>Prev</c> (a cell whose cost drops is moved to its new bucket), O(1) per step.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeFlowDistanceJob : IJob
    {
        private const int BUCKETS = HordeNavRules.DIAGONAL_COST + 1;
        private const int NONE = -1;
        private const int OUTSIDE = -2;

        [ReadOnly] public NativeArray<byte> Edges;
        public NativeArray<int> Distance;
        public NativeArray<int> Next;
        public NativeArray<int> Prev;
        public int2 Size;
        public int2 Target;
        /// <summary>Walkable cells within this many cells of the target are targets too (the ground under the hull).</summary>
        public int SeedRadius;
        /// <summary>Nothing walkable was seeded: the nearest walkable cell within this many cells is the target instead.</summary>
        public int FallbackRadius;

        public void Execute()
        {
            for (int i = 0; i < Distance.Length; i++)
            {
                Distance[i] = int.MaxValue;
                Prev[i] = OUTSIDE;
            }

            var heads = new NativeArray<int>(BUCKETS, Allocator.Temp);
            for (int b = 0; b < BUCKETS; b++)
                heads[b] = NONE;

            int target = Target.y * Size.x + Target.x;
            Distance[target] = 0;
            Link(ref heads, target, 0);
            int queued = 1;
            bool seeded = Edges[target] != 0;

            // The target cell may be a hole or a rubble top no one can step onto: seed from the walkable ground round it.
            int radiusSq = SeedRadius * SeedRadius;
            for (int dz = -SeedRadius; dz <= SeedRadius; dz++)
            for (int dx = -SeedRadius; dx <= SeedRadius; dx++)
            {
                if (dx * dx + dz * dz > radiusSq)
                    continue;
                int index = Seedable(Target + new int2(dx, dz));
                if (index < 0)
                    continue;
                Distance[index] = 0;
                Link(ref heads, index, 0);
                queued++;
                seeded = true;
            }

            if (!seeded)
            {
                int best = -1;
                int bestSq = int.MaxValue;
                for (int dz = -FallbackRadius; dz <= FallbackRadius; dz++)
                for (int dx = -FallbackRadius; dx <= FallbackRadius; dx++)
                {
                    int sq = dx * dx + dz * dz;
                    if (sq >= bestSq || sq > FallbackRadius * FallbackRadius)
                        continue;
                    int index = Seedable(Target + new int2(dx, dz));
                    if (index < 0)
                        continue;
                    best = index;
                    bestSq = sq;
                }

                if (best >= 0)
                {
                    Distance[best] = 0;
                    Link(ref heads, best, 0);
                    queued++;
                }
            }

            for (int cost = 0; queued > 0; cost++)
            {
                int bucket = cost % BUCKETS;
                while (heads[bucket] != NONE)
                {
                    int index = heads[bucket];
                    Unlink(ref heads, index, bucket);
                    queued--;

                    int mask = Edges[index];
                    if (mask == 0)
                        continue;

                    int2 cell = new int2(index % Size.x, index / Size.x);
                    for (int n = 0; n < HordeNavRules.COUNT; n++)
                    {
                        if ((mask & (1 << n)) == 0)
                            continue;

                        int2 next = cell + HordeNavRules.Offset(n);
                        int nextIndex = next.y * Size.x + next.x;
                        int nextCost = cost + HordeNavRules.Cost(n);
                        int old = Distance[nextIndex];
                        if (nextCost >= old)
                            continue;

                        if (Prev[nextIndex] != OUTSIDE)
                            Unlink(ref heads, nextIndex, old % BUCKETS);
                        else
                            queued++;
                        Distance[nextIndex] = nextCost;
                        Link(ref heads, nextIndex, nextCost % BUCKETS);
                    }
                }
            }

            heads.Dispose();
        }

        /// <summary>Index of a cell in the grid with a walkable way out that is not a target yet, else -1.</summary>
        private int Seedable(int2 cell)
        {
            if (math.any(cell < 0) || math.any(cell >= Size))
                return -1;
            int index = cell.y * Size.x + cell.x;
            return Edges[index] != 0 && Distance[index] != 0 ? index : -1;
        }

        private void Link(ref NativeArray<int> heads, int index, int bucket)
        {
            int head = heads[bucket];
            Next[index] = head;
            Prev[index] = NONE;
            if (head != NONE)
                Prev[head] = index;
            heads[bucket] = index;
        }

        private void Unlink(ref NativeArray<int> heads, int index, int bucket)
        {
            int prev = Prev[index];
            int next = Next[index];
            if (prev == NONE)
                heads[bucket] = next;
            else
                Next[prev] = next;
            if (next != NONE)
                Prev[next] = prev;
            Prev[index] = OUTSIDE;
        }
    }

    /// <summary>Per cell, the unit direction toward its cheapest walkable neighbour.</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeFlowDirectionJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<byte> Edges;
        [ReadOnly] public NativeArray<int> Distance;
        [WriteOnly] public NativeArray<float2> Direction;
        public int2 Size;

        public void Execute(int index)
        {
            int best = Distance[index];
            if (best == int.MaxValue || best == 0)
            {
                Direction[index] = float2.zero;
                return;
            }

            int mask = Edges[index];
            int2 cell = new int2(index % Size.x, index / Size.x);
            int2 bestOffset = int2.zero;
            for (int n = 0; n < HordeNavRules.COUNT; n++)
            {
                if ((mask & (1 << n)) == 0)
                    continue;
                int2 next = cell + HordeNavRules.Offset(n);
                int cost = Distance[next.y * Size.x + next.x];
                if (cost < best)
                {
                    best = cost;
                    bestOffset = HordeNavRules.Offset(n);
                }
            }

            Direction[index] = math.normalizesafe((float2)bestOffset);
        }
    }

    /// <summary>
    /// A* from start to goal over the step rule, then the cell path pulled tight by grid line of sight.
    /// Per-cell arrays are valid only where <c>Stamp</c> equals <c>Generation</c>, so nothing is cleared
    /// between searches. When the goal is cut off, the path leads to the reached cell closest to it.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeAStarJob : IJob
    {
        [ReadOnly] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<byte> Edges;
        public NativeArray<int> G;
        public NativeArray<int> F;
        public NativeArray<int> Parent;
        public NativeArray<int> Stamp;
        public NativeArray<int> HeapItems;
        public NativeArray<int> HeapPos;
        public NativeList<int> Cells;
        public NativeList<float3> Path;
        /// <summary>[0] status (<see cref="HordePathStatus"/>), [1] expanded cells.</summary>
        public NativeArray<int> Result;
        public int Generation;
        public int2 Size;
        public float2 Origin;
        public float CellSize;
        public int2 Start;
        public int2 Goal;
        public float3 StartPosition;
        public float3 GoalPosition;

        public void Execute()
        {
            Cells.Clear();
            Path.Clear();
            Result[1] = 0;

            int start = Index(Start);
            int goal = Index(Goal);
            if (math.isnan(Heights[start]))
            {
                Result[0] = (int)HordePathStatus.Failed;
                return;
            }

            var heap = new HordeCellHeap { Items = HeapItems, Pos = HeapPos, Key = F };
            Touch(start);
            G[start] = 0;
            F[start] = HordeNavRules.Octile(Start, Goal);
            Parent[start] = -1;
            heap.Push(start);

            int closest = start;
            int closestH = F[start];
            int expanded = 0;
            bool found = false;

            while (heap.Count > 0)
            {
                int index = heap.Pop();
                expanded++;
                if (index == goal)
                {
                    found = true;
                    break;
                }

                int2 cell = new int2(index % Size.x, index / Size.x);
                int h = HordeNavRules.Octile(cell, Goal);
                if (h < closestH)
                {
                    closestH = h;
                    closest = index;
                }

                int g = G[index];
                int mask = Edges[index];
                for (int n = 0; n < HordeNavRules.COUNT; n++)
                {
                    int2 d = HordeNavRules.Offset(n);
                    if ((mask & (1 << n)) == 0)
                        continue;

                    int2 next = cell + d;
                    int nextIndex = Index(next);
                    Touch(nextIndex);
                    int pos = HeapPos[nextIndex];
                    if (pos == HordeCellHeap.CLOSED)
                        continue;

                    int nextG = g + HordeNavRules.Cost(n);
                    if (nextG >= G[nextIndex])
                        continue;

                    G[nextIndex] = nextG;
                    F[nextIndex] = nextG + HordeNavRules.Octile(next, Goal);
                    Parent[nextIndex] = index;
                    if (pos == HordeCellHeap.NOT_SEEN)
                        heap.Push(nextIndex);
                    else
                        heap.Decrease(nextIndex);
                }
            }

            Result[1] = expanded;
            int end = found ? goal : closest;
            Result[0] = (int)(found ? HordePathStatus.Found : HordePathStatus.Partial);

            for (int c = end; c != -1; c = Parent[c])
                Cells.Add(c);
            Reverse();
            Pull(found);
        }

        private void Touch(int index)
        {
            if (Stamp[index] == Generation)
                return;
            Stamp[index] = Generation;
            G[index] = int.MaxValue;
            HeapPos[index] = HordeCellHeap.NOT_SEEN;
        }

        private void Reverse()
        {
            for (int i = 0, j = Cells.Length - 1; i < j; i++, j--)
            {
                int t = Cells[i];
                Cells[i] = Cells[j];
                Cells[j] = t;
            }
        }

        /// <summary>Greedy string pulling: keep a waypoint only where the straight line breaks.</summary>
        private void Pull(bool found)
        {
            int count = Cells.Length;
            Path.Add(new float3(StartPosition.x, Heights[Cells[0]], StartPosition.z));
            if (count == 1)
            {
                if (found)
                    Path.Add(new float3(GoalPosition.x, Heights[Cells[0]], GoalPosition.z));
                return;
            }

            int anchor = 0;
            for (int j = 2; j < count; j++)
            {
                if (LineWalkable(Cell(Cells[anchor]), Cell(Cells[j])))
                    continue;
                anchor = j - 1;
                Path.Add(Center(Cells[anchor]));
            }

            int last = Cells[count - 1];
            Path.Add(found ? new float3(GoalPosition.x, Heights[last], GoalPosition.z) : Center(last));
        }

        /// <summary>
        /// Walks the cells the segment between two cell centres crosses; every step must obey the step
        /// rule. A segment through a corner exactly counts as a diagonal step.
        /// </summary>
        private bool LineWalkable(int2 a, int2 b)
        {
            int2 delta = b - a;
            int2 sign = (int2)math.sign(delta);
            int2 n = math.abs(delta);
            int2 cur = a;
            int ix = 0;
            int iy = 0;
            while (ix < n.x || iy < n.y)
            {
                long lhs = (long)(1 + 2 * ix) * n.y;
                long rhs = (long)(1 + 2 * iy) * n.x;
                int2 step;
                if (lhs == rhs)
                {
                    step = sign;
                    ix++;
                    iy++;
                }
                else if (lhs < rhs)
                {
                    step = new int2(sign.x, 0);
                    ix++;
                }
                else
                {
                    step = new int2(0, sign.y);
                    iy++;
                }

                if ((Edges[Index(cur)] & (1 << HordeNavRules.DirectionIndex(step))) == 0)
                    return false;
                cur += step;
            }

            return true;
        }

        private int Index(int2 cell) => cell.y * Size.x + cell.x;

        private int2 Cell(int index) => new int2(index % Size.x, index / Size.x);

        private float3 Center(int index)
        {
            float2 xz = Origin + ((float2)Cell(index) + 0.5f) * CellSize;
            return new float3(xz.x, Heights[index], xz.y);
        }
    }

    // ====================================================================== crowd step

    /// <summary>
    /// Read-only view of the nav grid for the crowd jobs: heights (the grid's own array, never
    /// written while a step runs) and the readable flow field directions.
    /// </summary>
    internal struct HordeGridView
    {
        [ReadOnly] public NativeArray<float> Heights;
        [ReadOnly] public NativeArray<float2> Flow;
        public int2 Size;
        public float2 Origin;
        public float CellSize;
        public float MaxStep;

        public int2 CellOf(float2 xz) => (int2)math.floor((xz - Origin) / CellSize);

        public bool InBounds(int2 cell) => math.all(cell >= 0) && math.all(cell < Size);

        public float HeightOf(int2 cell) => Heights[cell.y * Size.x + cell.x];

        public float2 FlowOf(int2 cell) => InBounds(cell) ? Flow[cell.y * Size.x + cell.x] : float2.zero;

        /// <summary>Same as <see cref="HordeNavGrid.HeightAt"/>: bilinear over steppable neighbours; NaN off the grid or over a hole.</summary>
        public float HeightAt(float2 xz)
        {
            int2 own = CellOf(xz);
            if (!InBounds(own))
                return HordeNavGrid.NO_GROUND;
            float h0 = HeightOf(own);
            if (math.isnan(h0))
                return HordeNavGrid.NO_GROUND;

            float2 p = (xz - Origin) / CellSize - 0.5f;
            int2 c0 = (int2)math.floor(p);
            float2 f = p - c0;
            float h00 = Sample(c0, h0);
            float h10 = Sample(c0 + new int2(1, 0), h0);
            float h01 = Sample(c0 + new int2(0, 1), h0);
            float h11 = Sample(c0 + new int2(1, 1), h0);
            return math.lerp(math.lerp(h00, h10, f.x), math.lerp(h01, h11, f.x), f.y);
        }

        /// <summary>
        /// A walker in <paramref name="from"/> may move into the neighbour <paramref name="to"/>: the
        /// grid's step rule, plus a straight drop down a ledge, plus any move out of a cell with no
        /// ground (so nobody stays stuck where the ground vanished). Never into a cell with no ground.
        /// </summary>
        public bool CanEnter(int2 from, int2 to)
        {
            if (!InBounds(to))
                return false;
            float ht = HeightOf(to);
            if (math.isnan(ht))
                return false;
            if (!InBounds(from))
                return true;
            int2 d = to - from;
            if (math.any(math.abs(d) > 1))
                return false;
            float hf = HeightOf(from);
            if (math.isnan(hf))
                return true;
            if (HordeNavRules.CanMove(Heights, Size, MaxStep, from, d))
                return true;
            return ht < hf - MaxStep && (d.x == 0 || d.y == 0);
        }

        /// <summary>
        /// A walker at <paramref name="from"/> may be put at <paramref name="to"/> (a short shove): every cell on the
        /// way is entered by <see cref="CanEnter"/>, so a shove never lands on a roof or in a wall.
        /// </summary>
        public bool CanTravel(float2 from, float2 to)
        {
            int2 cell = CellOf(from);
            int2 end = CellOf(to);
            for (int guard = 0; guard < 8 && !math.all(cell == end); guard++)
            {
                int2 next = cell + math.clamp(end - cell, -1, 1);
                if (!CanEnter(cell, next))
                    return false;
                cell = next;
            }

            return math.all(cell == end);
        }

        /// <summary>
        /// Nothing on the grid stands above the straight line from <paramref name="from"/> to <paramref name="to"/>
        /// (sampled every cell; the end cells are left out: the shooter's own and the target's).
        /// </summary>
        public bool LineOfSight(float3 from, float3 to)
        {
            float2 d = to.xz - from.xz;
            int steps = math.min((int)math.ceil(math.length(d) / CellSize), 256);
            for (int s = 1; s < steps - 1; s++)
            {
                float t = (float)s / steps;
                int2 cell = CellOf(from.xz + d * t);
                if (!InBounds(cell))
                    continue;
                float h = HeightOf(cell);
                if (!math.isnan(h) && h > math.lerp(from.y, to.y, t))
                    return false;
            }

            return true;
        }

        private float Sample(int2 cell, float h0)
        {
            if (!InBounds(cell))
                return h0;
            float h = HeightOf(cell);
            return HordeNavRules.Steppable(h, h0, MaxStep) ? h : h0;
        }
    }

    /// <summary>Where a point is relative to the tank's hull box.</summary>
    internal static class HordeHull
    {
        public static float3 ToLocal(in HordeTank tank, quaternion inverse, float3 p) => math.rotate(inverse, p - tank.Center);

        /// <summary>Signed XZ distance from a local point to the box (negative inside).</summary>
        public static float Distance(in HordeTank tank, float3 local)
        {
            float2 q = math.abs(local.xz) - tank.HalfExtents.xz;
            return math.length(math.max(q, 0f)) + math.min(math.max(q.x, q.y), 0f);
        }
    }

    /// <summary>
    /// Counting sort of the live monsters into <see cref="HordeSimulation.HASH_CELL"/> cells: <c>CellStart[c]..CellStart[c+1]</c> are
    /// the slots of <c>Sorted</c> holding the monsters of cell c. Monsters off the hash area go to its border.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeHashJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Position;
        [ReadOnly] public NativeArray<HordeState> State;
        public NativeArray<int> CellStart;
        public NativeArray<int> Cursor;
        public NativeArray<int> CellIndex;
        public NativeArray<int> Sorted;
        public int2 HashSize;
        public float2 HashOrigin;
        public float HashCell;
        public ProfilerMarker Marker;

        public void Execute()
        {
            Marker.Begin();
            for (int c = 0; c < CellStart.Length; c++)
                CellStart[c] = 0;

            for (int i = 0; i < Position.Length; i++)
            {
                // Riders are up on the tank: the crowd neither pushes them nor is pushed by them.
                if (!HordeStates.IsLive(State[i]) || State[i] == HordeState.Riding)
                {
                    CellIndex[i] = -1;
                    continue;
                }

                int2 cell = math.clamp((int2)math.floor((Position[i].xz - HashOrigin) / HashCell), 0, HashSize - 1);
                int index = cell.y * HashSize.x + cell.x;
                CellIndex[i] = index;
                CellStart[index + 1]++;
            }

            for (int c = 0; c < Cursor.Length; c++)
            {
                CellStart[c + 1] += CellStart[c];
                Cursor[c] = CellStart[c];
            }

            for (int i = 0; i < Position.Length; i++)
            {
                int index = CellIndex[i];
                if (index < 0)
                    continue;
                Sorted[Cursor[index]] = i;
                Cursor[index]++;
            }

            Marker.End();
        }
    }

    /// <summary>
    /// Per monster: the wish plus separation from neighbours in the hash cells within the separation radius; velocity
    /// eases toward it, the heading turns at a bounded rate. The move obeys the grid step rule (sliding along a blocked
    /// axis), and the feet go to the surface height. Writes <c>NextPosition</c>.
    /// Melee wish: the flow field toward the tank, straight at it when close, slower near the hull. Ranged wish: away
    /// from the tank inside <see cref="HordeKind.BackOff"/>; standing within <see cref="HordeKind.StopDistance"/> with the hull
    /// in sight; else in with the crowd over the flow field.
    /// Emerging monsters stand.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeSteerJob : IJobParallelForBatch
    {
        private const float DIRECT_RANGE = 3f;
        private const float GOLDEN_ANGLE = 2.39996323f;
        private const float ANIM_WRAP = 600f;
        /// <summary>Mouth height over the feet at render scale 1 (the line of sight starts there).</summary>
        private const float MOUTH = 2f;

        [ReadOnly] public NativeArray<float3> Position;
        [ReadOnly] public NativeArray<HordeState> State;
        [ReadOnly] public NativeArray<float> SpeedScale;
        /// <summary>Per slot, 1: crawls (HordeSettings.CrawlShare): slower, at the crawl clip's root speed.</summary>
        [ReadOnly] public NativeArray<byte> Crawling;
        /// <summary>Per slot: a climber's body pitch (rad, + nose up), eased toward the wall it is on.</summary>
        public NativeArray<float> Pitch;
        [ReadOnly] public NativeArray<byte> Kind;
        [ReadOnly] public NativeArray<HordeKind> Kinds;
        [ReadOnly] public NativeArray<int> CellStart;
        [ReadOnly] public NativeArray<int> Sorted;
        [ReadOnly] public NativeArray<int> Slot;
        [ReadOnly] public NativeArray<float4> Obstacles;
        [WriteOnly] public NativeArray<float3> NextPosition;
        public NativeArray<float2> Velocity;
        public NativeArray<float> Heading;
        public NativeArray<float> AnimTime;
        public HordeGridView Grid;
        public int2 HashSize;
        public float2 HashOrigin;
        public float HashCell;
        public HordeSettings Settings;
        public HordeTank Tank;
        public HordeRing Ring;
        /// <summary>Two of the biggest bodies of the kind table touch within this, m (the contact's reach).</summary>
        public float TouchRange;
        public int ObstacleCount;
        public float DeltaTime;
        public float Clock;
        public ProfilerMarker Marker;

        /// <summary>On — a melee monster's intent comes from its crowd rules (AI Kit); off — from the chain in the code (A/B).</summary>
        public bool UseRules;
        [ReadOnly] public NativeArray<AIKit.Crowd.CrowdRule> Rules;
        [ReadOnly] public NativeArray<AIKit.Crowd.CrowdCondition> RuleConditions;
        public byte RuleFallback;

        /// <summary>The pile-up is on (HordeSimulation.Pile): bodies in the heap, up the wall or over it are not steered
        /// here (the pile step moves them), and bodies on different layers of the heap do not push each other.</summary>
        public bool PileOn;
        /// <summary>Per slot: the pile phase as of the last step (HordePilePhases).</summary>
        [ReadOnly] public NativeArray<byte> PilePhase;
        /// <summary>Two bodies on the heap push each other only this close in height, m.</summary>
        public float PileLayerGap;
        /// <summary>Bodies on the heap push each other this much of the usual.</summary>
        private const float PILE_SHOVE = 0.35f;
        /// <summary>Per slot: the pile step's pull toward the heap's middle, added to the wish, m/s.</summary>
        [ReadOnly] public NativeArray<float2> PileWish;
        /// <summary>With the pile-up on, one on the ground touching a body ahead (within this share of their radii added) queues behind it.</summary>
        private const float QUEUE_TOUCH = 1.1f;
        /// <summary>Per slot: seconds it has hardly got on toward the target (the pile step's, last step), read for the ones it touches.</summary>
        [ReadOnly] public NativeArray<float> PileBlocked;
        /// <summary>A body held up this long (s) is queued behind; one that runs on is not.</summary>
        private const float QUEUE_HELD = 0.5f;
        /// <summary>
        /// Per slot (<see cref="HordeSettings.StraightWhenClear"/>): 1 while the straight way at the tank was clear when last looked
        /// at (every <see cref="STRAIGHT_EVERY"/> steps, each on its own step).
        /// </summary>
        public NativeArray<byte> Straight;
        private const int STRAIGHT_EVERY = 8;
        /// <summary>The flow field's way may turn this far off the straight one (cos 50°) and it still runs straight.</summary>
        private const float STRAIGHT_COS = 0.643f;

        /// <summary>Within this far round the ring it heads straight for its place; further, it walks round the ring, m.</summary>
        private const float RING_DIRECT = 1f;
        /// <summary>It stands this close to its place, m.</summary>
        private const float RING_ARRIVE = 0.08f;
        /// <summary>It slows down over this distance from its place, m.</summary>
        private const float RING_SLOW = 1f;

        public void Execute(int startIndex, int count)
        {
            Marker.Begin();
            quaternion inverse = math.inverse(Tank.Rotation);
            float radius = Settings.SeparationRadius;
            float radiusSq = radius * radius;
            // Hash cells round the own one that a neighbour within the radius or touching can be in (1 with the
            // crowd's own kinds; the brute's body reaches a ring further).
            int rings = math.max(1, (int)math.ceil(math.max(radius, TouchRange) / HashCell));
            float blend = 1f - math.exp(-Settings.Acceleration * DeltaTime);
            float maxTurn = Settings.TurnRate * DeltaTime;

            for (int i = startIndex; i < startIndex + count; i++)
            {
                HordeState state = State[i];
                float3 p = Position[i];
                if (state != HordeState.Walk && state != HordeState.Attack)
                {
                    NextPosition[i] = p;
                    Pitch[i] = 0f;
                    if (state == HordeState.Dropping)
                        AnimTime[i] += DeltaTime; // its run plays in the air; the contact job moves it
                    else if (state == HordeState.Emerging || state == HordeState.Riding || state == HordeState.Knocked)
                    {
                        Velocity[i] = float2.zero;
                        AnimTime[i] += DeltaTime;
                    }

                    continue;
                }

                byte pilePhase = PileOn ? PilePhase[i] : HordePilePhases.GROUND;
                if (pilePhase >= HordePilePhases.PIN)
                {
                    // Lying in the heap, up the wall or on its top: the pile step moves it.
                    NextPosition[i] = p;
                    Velocity[i] = float2.zero;
                    continue;
                }

                HordeKind kind = Kinds[Kind[i]];
                float2 xz = p.xz;
                int2 cell = Grid.CellOf(xz);

                float2 wish = float2.zero;
                float2 toTank = float2.zero;
                bool atHull = false;
                // A weaver (a share of the kind) snakes along at a steady run: only its path bends, it never freezes
                // (the user: the snake is the trajectory on the ground, not stopping in the chase).
                bool weaver = kind.Weave > 0f && math.frac(i * 0.5698403f + 0.7713f) < kind.Weave;
                if (Tank.Present)
                {
                    toTank = Tank.Center.xz - xz;
                    float speed = kind.Speed * SpeedScale[i];
                    if (kind.Jerk > 0f && !weaver)
                    {
                        // Stop-and-go, each on its own beat: a dash, a freeze, a dash (the cockroaches).
                        float beat = math.frac(Clock * (1.1f + math.frac(i * 0.618034f) * 0.9f) + i * 0.381966f);
                        float go = beat < 0.62f ? 1.45f : 0.08f;
                        speed *= math.lerp(1f, go, kind.Jerk);
                    }
                    // A crawler on the ground goes at the crawl clip's root speed against the run's (no hand sliding).
                    if (Crawling[i] != 0 && Settings.RunClipSpeed > 0.1f)
                        speed *= Settings.CrawlClipSpeed / Settings.RunClipSpeed;
                    if (kind.Tactic == HordeTactic.Ranged)
                        wish = RangedWish(p, cell, toTank, kind, speed);
                    else
                    {
                        float3 local = HordeHull.ToLocal(Tank, inverse, p);
                        float hull = HordeHull.Distance(Tank, local);
                        int slot = Slot[i];
                        bool ringed = Ring.Active && kind.Radius <= Ring.MaxRadius;
                        bool attacking = state == HordeState.Attack;
                        bool freeClimber = kind.ClimbSpeed > 0f && slot < 0 && !attacking;
                        byte choice;
                        if (UseRules)
                        {
                            // AI Kit: the crowd rules decide (Docs/AI/AIKit_AllMonsters.md §2); the default rules are
                            // the chain below, word for word.
                            var facts = new HordeMeleeFacts
                            {
                                Climber = kind.ClimbSpeed > 0f,
                                HasPlace = slot >= 0,
                                Attacking = attacking,
                                Ringed = ringed,
                                Hull = hull,
                                NearPlace = hull < DIRECT_RANGE + Ring.Standoff,
                                NearWaitRow = hull < Ring.WaitStandoff + Settings.SlowRadius,
                                Overruns = freeClimber && Overruns(i, kind, p, cell, toTank, hull)
                            };
                            choice = AIKit.Crowd.CrowdRules.Evaluate(Rules, RuleConditions, ref facts, RuleFallback);
                        }
                        else if (freeClimber && Overruns(i, kind, p, cell, toTank, hull))
                            choice = HordeIntents.OVERRUN;
                        else if (ringed && slot >= 0 && attacking)
                            choice = HordeIntents.STAND;
                        else if (ringed && slot >= 0 && hull < DIRECT_RANGE + Ring.Standoff)
                            choice = HordeIntents.TO_PLACE;
                        else if (ringed && slot < 0 && hull < Ring.WaitStandoff + Settings.SlowRadius)
                            choice = HordeIntents.WAIT_ROW;
                        else
                            choice = HordeIntents.CHASE;

                        if (choice == HordeIntents.TO_PLACE && slot < 0)
                            choice = HordeIntents.WAIT_ROW;   // no place of its own to go to

                        if (choice == HordeIntents.OVERRUN)
                            wish = math.normalizesafe(toTank) * speed; // no place at the hull: straight at it, over the houses
                        else if (choice == HordeIntents.STAND)
                            wish = float2.zero;   // at the hull: it stands and bites, the hull may turn under it
                        else if (choice == HordeIntents.TO_PLACE)
                            wish = ToRing(local.xz, HordeHullRing.SlotParam(slot, Ring.Count, Ring.Length), Ring.Standoff,
                                Ring.WaitStandoff, speed);
                        else if (choice == HordeIntents.WAIT_ROW)
                        {
                            // No free place on the ring: it waits a body further out, where it stands now round the hull.
                            float waitAt = HordeHullRing.Param(local.xz, Ring.Half, Ring.WaitStandoff);
                            wish = ToRing(local.xz, waitAt, Ring.WaitStandoff, Ring.WaitStandoff, speed);
                        }
                        else
                        {
                            float2 dir = Grid.FlowOf(cell);
                            if (math.lengthsq(dir) < 0.25f || hull < DIRECT_RANGE)
                                dir = math.normalizesafe(toTank);
                            else if (Settings.StraightWhenClear && StraightClear(i, xz, dir, toTank))
                                dir = math.normalizesafe(toTank); // nothing in the way: straight at it, not the flow's eight ways
                            atHull = hull < Settings.AttackReach;
                            float slow = math.saturate((hull - Settings.AttackReach) / math.max(Settings.SlowRadius, 0.01f));
                            speed *= math.lerp(0.3f, 1f, slow);
                            if (state == HordeState.Attack)
                                speed = math.min(speed, 0.4f);
                            wish = dir * speed;
                        }
                    }
                }

                // The pile-up's pull along a wall toward the heap's middle (the last pile step's): it turns the wish, never
                // speeds it up (added to it, the ones at the wall ran off like rockets, the user).
                if (PileOn && math.lengthsq(PileWish[i]) > 0f)
                {
                    float pace = math.length(wish);
                    float2 turned = wish + PileWish[i];
                    // One standing at the wall still edges in toward the middle (at 0.3 the crowd's shoves left it out at the side).
                    wish = pace > 0.1f ? math.normalizesafe(turned) * pace : turned * 0.8f;
                }

                // Separation (a soft push within the separation radius) and contact (bodies closer than their radii
                // added are moved apart outright). The own cell first, then ring by ring, so a dense crowd never fills
                // the neighbour budget with far ones before the near.
                float2 push = float2.zero;
                float2 contact = float2.zero;
                int seen = 0;
                int touching = 0;
                // In a crush (the crowd at its target, on a tower's top) the ones behind pressed on into the ones ahead for good and
                // the contacts threw them about every step (the user: strong jitter at the cylinder). With the pile-up on, one on
                // the ground queues: no wish into a body it touches ahead, only past it - a body held up there (biting the target, or
                // hardly getting on for a while: the pile step's Blocked). Behind one that runs on it runs on: queued behind every
                // body it touched, a running crowd stopped and went (the user: the ones over the wall pooled behind it).
                bool queue = PileOn && pilePhase == HordePilePhases.GROUND;
                var ahead = new FixedList128Bytes<float2>();
                int2 hashCell = math.clamp((int2)math.floor((xz - HashOrigin) / HashCell), 0, HashSize - 1);
                for (int ring = 0; ring <= rings && seen < Settings.MaxNeighbours; ring++)
                for (int dz = -ring; dz <= ring && seen < Settings.MaxNeighbours; dz++)
                for (int dx = -ring; dx <= ring && seen < Settings.MaxNeighbours; dx++)
                {
                    if (math.max(math.abs(dx), math.abs(dz)) != ring)
                        continue;
                    int2 c = hashCell + new int2(dx, dz);
                    if (math.any(c < 0) || math.any(c >= HashSize))
                        continue;
                    int ci = c.y * HashSize.x + c.x;
                    int end = CellStart[ci + 1];
                    for (int k = CellStart[ci]; k < end && seen < Settings.MaxNeighbours; k++)
                    {
                        int j = Sorted[k];
                        if (j == i)
                            continue;
                        if (PileOn && !PileTouch(pilePhase, PilePhase[j], p.y, Position[j].y))
                            continue;
                        float2 d = xz - Position[j].xz;
                        float d2 = math.lengthsq(d);
                        float touch = kind.Radius + Kinds[Kind[j]].Radius;
                        if (d2 >= radiusSq && d2 >= touch * touch)
                            continue;
                        if (d2 < 1e-8f)
                        {
                            // Same spot: split by a direction of its own.
                            math.sincos(i * GOLDEN_ANGLE, out float s, out float co);
                            d = new float2(co, s) * 1e-3f;
                            d2 = 1e-6f;
                        }

                        float dist = math.sqrt(d2);
                        float2 away = d / dist;
                        if (dist < radius)
                            push += away * (1f - dist / radius);
                        if (dist < touch)
                        {
                            contact += away * ((touch - dist) * 0.5f);
                            touching++;
                        }
                        if (queue && dist < touch * QUEUE_TOUCH && ahead.Length < ahead.Capacity
                            && (State[j] == HordeState.Attack || PileBlocked[j] >= QUEUE_HELD))
                            ahead.Add(-away);

                        seen++;
                    }
                }

                // Bodies outside the crowd (the sandbox's skinned zombies) do not give way: the monster steps out alone.
                for (int o = 0; o < ObstacleCount; o++)
                {
                    float4 body = Obstacles[o];
                    float touch = kind.Radius + body.w;
                    float2 d = xz - body.xz;
                    float d2 = math.lengthsq(d);
                    if (body.w <= 0f || d2 >= touch * touch || d2 < 1e-8f)
                        continue;
                    float dist = math.sqrt(d2);
                    contact += d / dist * (touch - dist);
                    push += d / dist;
                }

                // A weaver's way swings side to side, each on its own beat, at the same speed (the wish is turned, not
                // shortened); on the ground only, not up a wall.
                if (weaver && math.lengthsq(wish) > 0.01f && math.lengthsq(toTank) > WEAVE_NEAR * WEAVE_NEAR
                    && !OffSurface(p, cell))
                {
                    float hz = WEAVE_HZ_MIN + math.frac(i * 0.3819660f + 0.17f) * (WEAVE_HZ_MAX - WEAVE_HZ_MIN);
                    float angle = WEAVE_ANGLE_MIN + math.frac(i * 0.7071068f + 0.41f) * (WEAVE_ANGLE_MAX - WEAVE_ANGLE_MIN);
                    float swing = angle * math.sin(Clock * hz * 2f * math.PI + i * 2.39996323f);
                    math.sincos(swing, out float ws, out float wc);
                    wish = new float2(wish.x * wc + wish.y * ws, -wish.x * ws + wish.y * wc);
                }

                float2 intent = wish; // where it means to go, before the crowd shoves it about
                // On the heap bodies shove each other less (they climb over, not apart): full shoves made them jitter.
                float shove = pilePhase == HordePilePhases.CLIMB ? PILE_SHOVE : 1f;
                wish += push * (Settings.SeparationStrength * shove);
                if (queue)
                {
                    // Queued: neither its own wish nor the shoves of the ones behind go on into a body it touches, nor into the
                    // hull it bites (passed on, they crushed the front ones against it).
                    if (atHull && ahead.Length < ahead.Capacity && math.lengthsq(toTank) > 1e-4f)
                        ahead.Add(math.normalize(toTank));
                    for (int pass = 0; pass < 2; pass++)
                    for (int a = 0; a < ahead.Length; a++)
                    {
                        float into = math.dot(wish, ahead[a]);
                        if (into > 0f)
                            wish -= ahead[a] * into;
                    }
                }

                float2 v = math.lerp(Velocity[i], wish, blend);

                // Heading: face the way it goes, or the tank while standing. In a crush its velocity flicks about with
                // every shove (the user: they twitched in a crowd), so a slow one faces where it means to go, small
                // turns are let be, and the rest are eased into rather than snapped to.
                float heading = Heading[i];
                bool creeping = math.lengthsq(v) < 0.8f * 0.8f;
                float2 face = !creeping ? v : math.lengthsq(intent) > 0.04f ? intent : toTank;
                if (math.lengthsq(face) > 1e-4f)
                {
                    float target = math.atan2(face.x, face.y);
                    float delta = target - heading;
                    delta -= math.floor((delta + math.PI) / (2f * math.PI)) * (2f * math.PI);
                    if (!creeping || math.abs(delta) > 0.25f)
                    {
                        float eased = delta * math.min(1f, 10f * DeltaTime);
                        heading += math.clamp(eased, -maxTurn, maxTurn);
                        heading -= math.floor((heading + math.PI) / (2f * math.PI)) * (2f * math.PI);
                    }
                }

                // Move by the grid's step rule. The contact correction is capped, and by time rather than per frame (a
                // crowd squeezed hard spreads smoothly over a few tenths of a second instead of jittering apart).
                float2 shift = contact * (Settings.ContactStiffness * shove);
                // With the pile-up on, the contacts are shared out: in a crush every neighbour pushed in full at once, the step
                // overshot and the bodies rocked to and fro at the cap every step (the jitter at the cylinder's top, the user).
                if (PileOn && touching > 2)
                    shift *= 2f / touching;
                float shiftLength = math.length(shift);
                float maxShift = kind.Radius * math.min(0.5f, 15f * DeltaTime); // 5 jammed the streams in the holes (the user)
                if (shiftLength > maxShift)
                    shift *= maxShift / shiftLength;
                float2 next = xz + v * DeltaTime + shift;
                int2 nextCell = Grid.CellOf(next);
                if (kind.ClimbSpeed > 0f)
                {
                    // A climber: up any wall, over the roof, down the other side (no step rule, no slide along walls).
                    float pace = math.saturate(math.length(v) / math.max(kind.Speed * 0.5f, 0.1f));
                    float climbY = Climb(p, cell, v, ref next, kind.ClimbSpeed * pace * DeltaTime, out float pitchTo, out float2 wallFace);
                    Pitch[i] += (pitchTo - Pitch[i]) * math.min(1f, PITCH_EASE * DeltaTime);
                    if (math.lengthsq(wallFace) > 0f)
                    {
                        // On a wall: straight up it or straight down it, head first (the crowd's shoves along the wall
                        // turned it sideways, the user), turned to quickly.
                        float up = math.atan2(wallFace.x, wallFace.y);
                        float turn = up - heading;
                        turn -= math.floor((turn + math.PI) / (2f * math.PI)) * (2f * math.PI);
                        heading += turn * math.min(1f, PITCH_EASE * DeltaTime);
                        heading -= math.floor((heading + math.PI) / (2f * math.PI)) * (2f * math.PI);
                    }
                    NextPosition[i] = new float3(next.x, climbY, next.y);
                    Velocity[i] = v;
                    Heading[i] = heading;
                    float climbRate = state == HordeState.Attack ? 1f : math.length(v) / math.max(Settings.RunClipSpeed * kind.RenderScale, 0.1f);
                    float climbT = AnimTime[i] + DeltaTime * climbRate;
                    AnimTime[i] = climbT > ANIM_WRAP ? climbT - ANIM_WRAP : climbT;
                    continue;
                }

                Pitch[i] = 0f;
                if (!math.all(nextCell == cell) && !Grid.CanEnter(cell, nextCell))
                {
                    var alongX = new float2(next.x, xz.y);
                    var alongZ = new float2(xz.x, next.y);
                    int2 cellX = Grid.CellOf(alongX);
                    int2 cellZ = Grid.CellOf(alongZ);
                    if (math.all(cellX == cell) || Grid.CanEnter(cell, cellX))
                    {
                        next = alongX;
                        v.y = 0f;
                    }
                    else if (math.all(cellZ == cell) || Grid.CanEnter(cell, cellZ))
                    {
                        next = alongZ;
                        v.x = 0f;
                    }
                    else
                    {
                        next = xz;
                        v = float2.zero;
                    }
                }

                float y = Grid.HeightAt(next);
                NextPosition[i] = new float3(next.x, math.isnan(y) ? p.y : y, next.y);
                Velocity[i] = v;
                Heading[i] = heading;

                float clipSpeed = Crawling[i] != 0 ? Settings.CrawlClipSpeed : Settings.RunClipSpeed;
                float rate = state == HordeState.Attack ? 1f : math.length(v) / math.max(clipSpeed * kind.RenderScale, 0.1f);
                float t = AnimTime[i] + DeltaTime * rate;
                AnimTime[i] = t > ANIM_WRAP ? t - ANIM_WRAP : t;
            }

            Marker.End();
        }

        /// <summary>
        /// Two bodies push each other in the pile-up: on the ground with the ground and with the heap's bottom row; on the
        /// heap only with the others on it at about its height; never with one up the wall or over it.
        /// </summary>
        private bool PileTouch(byte self, byte other, float selfY, float otherY)
        {
            if (other >= HordePilePhases.SCALE)
                return false;
            if (self == HordePilePhases.GROUND)
                return other == HordePilePhases.GROUND || (other == HordePilePhases.PIN && otherY < selfY + PileLayerGap);
            return other == HordePilePhases.CLIMB && math.abs(selfY - otherY) < PileLayerGap;
        }

        /// <summary>
        /// Wish toward the ring point at arc length <paramref name="target"/> of the ring <paramref name="standoff"/> off
        /// the hull: round the ring the shorter way while it is far along it, slowing down near the point, zero on it.
        /// </summary>
        private float2 ToRing(float2 local, float target, float standoff, float travel, float speed)
        {
            float2 aim = HordeHullRing.Approach(local, target, Ring.Half, standoff, travel, RING_DIRECT);
            float2 to = aim - local;
            float d = math.length(to);
            if (d < RING_ARRIVE)
                return float2.zero;
            float2 world = math.rotate(Tank.Rotation, new float3(to.x, 0f, to.y)).xz;
            return math.normalizesafe(world) * (speed * math.saturate(d / RING_SLOW));
        }

        /// <summary>
        /// The straight way at the tank is clear (<see cref="HordeSettings.StraightWhenClear"/>): within 50° of the flow field's way
        /// <paramref name="flow"/>, and walkable by the grid's step rule for <see cref="HordeSettings.StraightLook"/> m. Looked at
        /// every <see cref="STRAIGHT_EVERY"/> steps (each on its own step), kept in <see cref="Straight"/> between.
        /// </summary>
        private bool StraightClear(int i, float2 xz, float2 flow, float2 toTank)
        {
            if (((i + (int)(Clock * 60f)) % STRAIGHT_EVERY) != 0)
                return Straight[i] != 0;
            float dist = math.length(toTank);
            float2 way = toTank / math.max(dist, 1e-4f);
            bool clear = math.dot(way, flow) >= STRAIGHT_COS && WalkLine(xz, xz + way * math.min(Settings.StraightLook, dist));
            Straight[i] = clear ? (byte)1 : (byte)0;
            return clear;
        }

        /// <summary>Every cell on the straight line from <paramref name="from"/> to <paramref name="to"/> is entered from the one before by the grid's step rule.</summary>
        private bool WalkLine(float2 from, float2 to)
        {
            float2 d = to - from;
            int steps = (int)math.ceil(math.length(d) / (Grid.CellSize * 0.5f));
            int2 cell = Grid.CellOf(from);
            for (int s = 1; s <= steps; s++)
            {
                int2 next = Grid.CellOf(from + d * ((float)s / steps));
                if (math.all(next == cell))
                    continue;
                if (!Grid.CanEnter(cell, next))
                    return false;
                cell = next;
            }

            return true;
        }

        // ---- Climbers (the cockroaches, the user): with no place at the hull they run straight over the houses ----

        /// <summary>Feet this far over or under a cell's surface are on it, m; more is a wall.</summary>
        private const float CLIMB_TOL = 0.3f;
        /// <summary>It looks this far ahead for the wall it would climb, m.</summary>
        private const float CLIMB_PROBE = 0.3f;
        /// <summary>Its spot at a wall: this far inside its own cell from the edge, m.</summary>
        private const float CLIMB_EDGE = 0.03f;
        /// <summary>A rise this high on the straight line to the tank is something to go over (a house), not a curb, m.</summary>
        private const float OVERRUN_RISE = 1.2f;
        /// <summary>It looks this far along the straight line for one, m.</summary>
        private const float OVERRUN_LOOK = 16f;
        /// <summary>Closer than this to the hull (beyond the ring's waiting place) it goes with the crowd, m.</summary>
        private const float OVERRUN_CLEAR = 3f;
        /// <summary>The body turns to the wall at this rate, 1/s.</summary>
        private const float PITCH_EASE = 16f;
        private const float HALF_PI = math.PI * 0.5f;
        /// <summary>A weaver's swing to either side of its way, rad, and its beat, Hz (each its own within the range).</summary>
        private const float WEAVE_ANGLE_MIN = 0.8f;  // wide (the user: a broad snake that breaks the swarm's outline): at ~4.5 m/s and these beats
        private const float WEAVE_ANGLE_MAX = 1.1f;  // it swings some 2-4 m to either side
        private const float WEAVE_HZ_MIN = 0.22f;   // a swing every 2.5-4.5 s
        private const float WEAVE_HZ_MAX = 0.4f;
        /// <summary>Closer than this to the tank a weaver runs straight in (to its place at the hull), m.</summary>
        private const float WEAVE_NEAR = 8f;

        /// <summary>
        /// A climber with no place at the hull goes straight at the tank (over what stands in the way) instead of along the
        /// flow field: one of the kind's <see cref="HordeKind.Overrun"/> share, away from the hull, and with a house on the
        /// straight line ahead or already up a wall or on a roof.
        /// </summary>
        private bool Overruns(int i, in HordeKind kind, float3 p, int2 cell, float2 toTank, float hull)
        {
            if (kind.Overrun <= 0f || math.frac(i * 0.7548777f + 0.2113249f) >= kind.Overrun)
                return false;
            if (hull < Ring.WaitStandoff + Settings.SlowRadius + OVERRUN_CLEAR)
                return false;
            if (!Grid.InBounds(cell))
                return false;
            float here = Grid.HeightOf(cell);
            if (math.isnan(here))
                return false;
            if (OffSurface(p, cell) || math.lengthsq(Grid.FlowOf(cell)) < 0.25f)
                return true; // up a wall, or on a roof (no way off it on the flow field)
            float d = math.length(toTank);
            if (d < 1e-3f)
                return false;
            float2 dir = toTank / d;
            float look = math.min(OVERRUN_LOOK, d - OVERRUN_CLEAR);
            for (float s = Grid.CellSize; s < look; s += Grid.CellSize)
            {
                int2 c = Grid.CellOf(p.xz + dir * s);
                if (!Grid.InBounds(c))
                    break;
                float h = Grid.HeightOf(c);
                if (!math.isnan(h) && h > p.y + OVERRUN_RISE)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// A climber's move to <paramref name="next"/> (changed when it holds at a wall) and the height of its feet: up a
        /// wall ahead at its cell's edge, over the top onto the roof, over an edge and down the wall belly to it, else on the
        /// surface. Never into a cell with no ground or off the grid. <paramref name="pitch"/>: + nose up a wall, - down one.
        /// </summary>
        /// <summary>
        /// Up a wall (or hanging down one): the feet are well over the walked surface at its spot. The surface is the
        /// grid's blended height, not the bare cell's, so a climber on the ramp the blend makes over a step is on it.
        /// </summary>
        private bool OffSurface(float3 p, int2 cell)
        {
            if (!Grid.InBounds(cell))
                return false;
            float surface = Grid.HeightAt(p.xz);
            if (math.isnan(surface))
                surface = Grid.HeightOf(cell);
            return !math.isnan(surface) && p.y > surface + CLIMB_TOL;
        }

        private float Climb(float3 p, int2 cell, float2 v, ref float2 next, float step, out float pitch, out float2 face)
        {
            pitch = 0f;
            face = float2.zero;
            float here = Grid.InBounds(cell) ? Grid.HeightOf(cell) : HordeNavGrid.NO_GROUND;
            if (math.isnan(here))
            {
                // No ground under it (the ground went): out by the usual rule.
                float y0 = Grid.HeightAt(next);
                return math.isnan(y0) ? p.y : y0;
            }

            int2 nextCell = Grid.CellOf(next);
            if (!math.all(nextCell == cell) && (!Grid.InBounds(nextCell) || math.isnan(Grid.HeightOf(nextCell))))
            {
                next = p.xz; // never into a hole or off the grid
                nextCell = cell;
            }

            // What is just ahead the way it goes.
            float2 dir = math.normalizesafe(v);
            int2 probeCell = Grid.CellOf(p.xz + dir * CLIMB_PROBE);
            bool edge = !math.all(probeCell == cell) && math.lengthsq(dir) > 0f && Grid.InBounds(probeCell);
            float ahead = edge ? Grid.HeightOf(probeCell) : here;
            if (math.isnan(ahead))
            {
                edge = false;
                ahead = here;
            }

            // A step the walkers take (within the grid's max step) is ground, not a wall: the grid's height blends over
            // it, so the climber runs up and down it like the rest instead of stopping, standing on end and going on
            // (the user: they ran in jerks).
            if (edge && ahead > p.y + CLIMB_TOL && ahead - here > Grid.MaxStep)
            {
                // A wall up ahead: at this cell's edge, up it.
                next = ClampInto(next, cell);
                pitch = HALF_PI;
                face = AxisToward(cell, probeCell, true); // head up it, square to the wall
                return math.min(p.y + step, ahead);
            }

            if (OffSurface(p, cell))
            {
                if (edge && ahead >= p.y - CLIMB_TOL)
                {
                    // At the top of the wall: over the edge onto the roof.
                    if (math.all(Grid.CellOf(next) == cell))
                        return p.y;
                    float top = Grid.HeightAt(next);
                    return math.isnan(top) ? ahead : top;
                }

                // On a wall above the ground under it: down it, held to the wall.
                next = p.xz;
                pitch = -HALF_PI;
                face = AwayFromWall(cell, here, dir); // head down, its back to the wall
                return math.max(p.y - step, here);
            }

            if (edge && ahead < p.y - CLIMB_TOL && here - ahead > Grid.MaxStep)
            {
                // Over an edge: just past it, and down the wall.
                next = ClampInto(math.all(nextCell == probeCell) ? next : p.xz + dir * CLIMB_PROBE, probeCell);
                pitch = -HALF_PI;
                face = -AxisToward(probeCell, cell, true);
                return math.max(p.y - step, ahead);
            }

            float y = Grid.HeightAt(next);
            return math.isnan(y) ? p.y : y;
        }

        /// <summary>
        /// The axis way (a unit step along x or z) from <paramref name="from"/> toward the neighbour <paramref name="to"/>;
        /// for a diagonal one, the axis whose cell is the higher (<paramref name="higher"/>) or the lower: square to the wall.
        /// </summary>
        private float2 AxisToward(int2 from, int2 to, bool higher)
        {
            int2 d = math.clamp(to - from, -1, 1);
            if (d.x == 0 || d.y == 0)
                return d;
            float hx = Grid.InBounds(from + new int2(d.x, 0)) ? Grid.HeightOf(from + new int2(d.x, 0)) : float.NaN;
            float hz = Grid.InBounds(from + new int2(0, d.y)) ? Grid.HeightOf(from + new int2(0, d.y)) : float.NaN;
            if (math.isnan(hx)) return new float2(0f, d.y);
            if (math.isnan(hz)) return new float2(d.x, 0f);
            return (hx > hz) == higher ? new float2(d.x, 0f) : new float2(0f, d.y);
        }

        /// <summary>Away from the highest of the four neighbours above <paramref name="here"/> (the wall it is on); else along <paramref name="dir"/>.</summary>
        private float2 AwayFromWall(int2 cell, float here, float2 dir)
        {
            float best = here + CLIMB_TOL;
            float2 face = dir;
            for (int k = 0; k < 4; k++)
            {
                int2 d = k == 0 ? new int2(1, 0) : k == 1 ? new int2(-1, 0) : k == 2 ? new int2(0, 1) : new int2(0, -1);
                int2 c = cell + d;
                if (!Grid.InBounds(c))
                    continue;
                float h = Grid.HeightOf(c);
                if (h > best)
                {
                    best = h;
                    face = -(float2)d;
                }
            }

            return face;
        }

        /// <summary><paramref name="point"/> moved inside <paramref name="cell"/> by <see cref="CLIMB_EDGE"/> from its edges.</summary>
        private float2 ClampInto(float2 point, int2 cell)
        {
            float2 min = Grid.Origin + (float2)cell * Grid.CellSize + CLIMB_EDGE;
            float2 max = Grid.Origin + (float2)(cell + 1) * Grid.CellSize - CLIMB_EDGE;
            return math.clamp(point, min, max);
        }

        private float2 RangedWish(float3 p, int2 cell, float2 toTank, in HordeKind kind, float speed)
        {
            float d = math.length(toTank);
            if (d < 1e-3f)
                return float2.zero;
            if (d < kind.BackOff)
                return -toTank / d * speed;
            // In range and the hull in sight: it stands and shoots. Otherwise it walks in with the crowd.
            if (d <= kind.StopDistance && Grid.LineOfSight(p + new float3(0f, MOUTH * kind.RenderScale * Settings.BodyScale, 0f), Tank.Center))
                return float2.zero;
            float2 dir = Grid.FlowOf(cell);
            if (math.lengthsq(dir) < 0.25f)
                dir = toTank / d;
            return dir * speed;
        }
    }

    /// <summary>
    /// Per monster after the move: direct hits and blasts of this step, then the tank. Under the hull of a tank at or
    /// above the crush speed (the box swept along this step's move, leading side only): crushed, if its kind is.
    /// Touching the hull: pushed out of it where the grid lets it go, and attacking (bite damage of this step into
    /// <c>AttackDamage</c>). Emerging monsters count down and take damage and crushes, nothing else. Ranged monsters
    /// fire a shot when their interval is up, the hull is in range and in sight. Deaths go to the queue.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeContactJob : IJobParallelForBatch
    {
        /// <summary>Feet may be this far below the hull box and still be under it.</summary>
        private const float BELOW_HULL = 1.2f;

        /// <summary>Gravity of a monster jumping down out of a house (HordeState.Dropping), m/s².</summary>
        private const float DROP_GRAVITY = 20f;

        /// <summary>Its velocity: out of the hole and up (the jump); read here.</summary>
        [ReadOnly] public NativeArray<float2> Velocity;

        /// <summary>A knocked-down monster pops once its middle is this share of its radius inside the hull's footprint (hidden under it).</summary>
        private const float COVERED = 0.5f;

        /// <summary>A knocked-down monster the moving hull touches is dragged on by this share of the hull's travel: the hull overtakes it.</summary>
        private const float KNOCK_DRAG = 0.4f;
        /// <summary>Blasts measure from this height over the feet.</summary>
        private const float CHEST = 0.8f;
        /// <summary>Mouth height over the feet at render scale 1 (the shot starts there).</summary>
        private const float MOUTH = 2f;


        public NativeArray<float3> Position;
        public NativeArray<HordeState> State;
        public NativeArray<float> Health;
        public NativeArray<float> StateTime;
        /// <summary>Reset to 0 when a monster is knocked down: the fall plays from its start.</summary>
        public NativeArray<float> AnimTime;
        public NativeArray<float> Cooldown;
        [ReadOnly] public NativeArray<float> MaxHealth;
        [WriteOnly] public NativeArray<float> AttackDamage;
        [ReadOnly] public NativeArray<float> Heading;
        [ReadOnly] public NativeArray<byte> Kind;
        [ReadOnly] public NativeArray<float> DamageScale;
        [ReadOnly] public NativeArray<HordeKind> Kinds;
        [ReadOnly] public NativeArray<HordeAreaDamage> Areas;
        public NativeQueue<HordeDeathEvent>.ParallelWriter Deaths;
        public NativeQueue<HordeShot>.ParallelWriter Shots;
        public HordeGridView Grid;
        public HordeSettings Settings;
        public HordeTank Tank;
        /// <summary>The pile phase this step wrote (with the pile-up on): one on a heap is off the hull.</summary>
        [ReadOnly] public NativeArray<byte> PilePhase;
        public bool PileOn;
        public float DeltaTime;
        public ProfilerMarker Marker;

        public void Execute(int startIndex, int count)
        {
            Marker.Begin();
            quaternion inverse = math.inverse(Tank.Rotation);
            float2 flatVelocity = Tank.Velocity.xz;
            bool crushing = math.length(flatVelocity) >= Settings.CrushSpeed;
            float2 localVelocity = math.rotate(inverse, new float3(flatVelocity.x, 0f, flatVelocity.y)).xz;
            float2 sweep = localVelocity * DeltaTime;

            for (int i = startIndex; i < startIndex + count; i++)
            {
                AttackDamage[i] = 0f;
                HordeState state = State[i];
                if (!HordeStates.IsLive(state))
                    continue;

                HordeKind kind = Kinds[Kind[i]];
                float r = kind.Radius;
                float3 p = Position[i];
                float hp = Health[i];
                if (hp <= 0f)
                {
                    Die(i, p, HordeDeathCause.Damaged);
                    continue;
                }

                float2 shove = float2.zero;
                for (int a = 0; a < Areas.Length; a++)
                {
                    HordeAreaDamage area = Areas[a];
                    float dist = math.distance(p + new float3(0f, CHEST * kind.RenderScale * Settings.BodyScale, 0f), area.Center);
                    if (dist >= area.Radius + r)
                        continue;
                    float edge = math.saturate(dist / area.Radius);
                    hp -= area.Damage * math.lerp(1f, area.MinFactor, edge);
                    if (area.Push > 0f)
                        shove += math.normalizesafe(p.xz - area.Center.xz, new float2(0f, 1f)) * (area.Push * (1f - edge));
                }

                if (state != HordeState.Riding && math.lengthsq(shove) > 1e-4f)
                {
                    float2 to = p.xz + shove;
                    if (Grid.CanTravel(p.xz, to))
                    {
                        float y = Grid.HeightAt(to);
                        p = new float3(to.x, math.isnan(y) ? p.y : y, to.y);
                        Position[i] = p;
                    }
                }

                Health[i] = hp;
                if (hp <= 0f)
                {
                    Die(i, p, HordeDeathCause.Explosion);
                    continue;
                }

                // A rider is placed from outside (HordeRiders): hits and blasts only, no crush, shove, bite or shot here.
                if (state == HordeState.Riding)
                    continue;

                if (state == HordeState.Dropping)
                {
                    // Out of a house: on with its velocity (Velocity out, StateTime up) under gravity; it walks on landing.
                    float up = StateTime[i];
                    float2 flight = Velocity[i];
                    float3 next = p + new float3(flight.x, up, flight.y) * DeltaTime;
                    up -= DROP_GRAVITY * DeltaTime;
                    float ground = Grid.HeightAt(next.xz);
                    if (math.isnan(ground))
                        ground = next.y - 1f;
                    if (up < 0f && next.y <= ground)
                    {
                        next.y = ground;
                        State[i] = HordeState.Walk;
                        StateTime[i] = 0f;
                    }
                    else
                    {
                        StateTime[i] = up;
                    }

                    Position[i] = next;
                    continue;
                }

                if (state == HordeState.Knocked)
                {
                    // Down: no steering, bite or shot. The hull rolling onto it pops it (a crush, under the tracks); touched
                    // by the moving hull it is dragged on a little, so the hull overtakes it; left lying it dies there.
                    float lying = StateTime[i] + DeltaTime;
                    StateTime[i] = lying;
                    if (Tank.Present)
                    {
                        float3 local = HordeHull.ToLocal(Tank, inverse, p);
                        float2 q = math.abs(local.xz) - Tank.HalfExtents.xz;
                        bool level = local.y < Tank.HalfExtents.y && local.y > -Tank.HalfExtents.y - BELOW_HULL;
                        if (level && q.x < -r * COVERED && q.y < -r * COVERED)
                        {
                            Die(i, p, HordeDeathCause.Crushed);
                            continue;
                        }

                        if (level && q.x < r && q.y < r && math.lengthsq(sweep) > 1e-8f)
                        {
                            float2 to = p.xz + math.rotate(Tank.Rotation, new float3(sweep.x, 0f, sweep.y)).xz * KNOCK_DRAG;
                            if (Grid.CanTravel(p.xz, to))
                            {
                                float y = Grid.HeightAt(to);
                                p = new float3(to.x, math.isnan(y) ? p.y : y, to.y);
                                Position[i] = p;
                            }
                        }
                    }

                    if (lying >= Settings.KnockLie)
                    {
                        Die(i, p, HordeDeathCause.Fell);
                        continue;
                    }

                    continue;
                }

                bool emerging = state == HordeState.Emerging;
                if (emerging)
                {
                    float left = StateTime[i] - DeltaTime;
                    StateTime[i] = math.max(left, 0f);
                    if (left <= 0f)
                    {
                        state = HordeState.Walk;
                        emerging = false;
                    }
                }
                else
                {
                    state = HordeState.Walk;
                }

                if (Tank.Present)
                {
                    float3 local = HordeHull.ToLocal(Tank, inverse, p);
                    float2 q = math.abs(local.xz) - Tank.HalfExtents.xz;
                    bool level = local.y < Tank.HalfExtents.y && local.y > -Tank.HalfExtents.y - BELOW_HULL;
                    bool crushable = kind.Crushable && (kind.CrushBelowHealth <= 0f || hp <= kind.CrushBelowHealth * MaxHealth[i]);
                    if (level && crushing && crushable && InCrushZone(local.xz, q, sweep, localVelocity, r, Tank.HalfExtents.xz))
                    {
                        // Run into: knocked down (the fall from its start), not popped; the hull rolling onto it does that.
                        State[i] = HordeState.Knocked;
                        StateTime[i] = 0f;
                        AnimTime[i] = 0f;
                        continue;
                    }

                    // On a heap (lying in it, running over it: the pile step keeps it off the target) it neither bites the hull nor is
                    // pushed off it: pushed out to the ground it fell out of the heap round the target (the cockroaches heap up round it).
                    bool onHeap = PileOn && PilePhase[i] != HordePilePhases.GROUND;
                    if (!emerging && !onHeap)
                    {
                        if (level && q.x < r && q.y < r)
                        {
                            // Overlaps the hull: while its middle is outside the bare hull, straight out from the hull's middle to the padded box's
                            // edge (along the shallower side, a pivoting hull's corner would push a monster along its
                            // leading face and carry it round with the tank, as if it were a part of it); elsewhere out
                            // along the shallower side; else the other side, if the grid lets it go there (not up on a
                            // roof, not into a wall); else it stays where it is.
                            float penX = r - q.x;
                            float penZ = r - q.y;
                            float2 padded = Tank.HalfExtents.xz + r;
                            float2 away = math.abs(local.xz);
                            float scale = math.min(padded.x / math.max(away.x, 1e-4f), padded.y / math.max(away.y, 1e-4f));
                            float3 radial = new float3(local.x * scale, local.y, local.z * scale);
                            float3 alongX = local;
                            alongX.x += math.select(-penX, penX, local.x >= 0f);
                            float3 alongZ = local;
                            alongZ.z += math.select(-penZ, penZ, local.z >= 0f);
                            float3 second = penX < penZ ? alongX : alongZ;
                            // Straight out while its middle is still outside the bare hull (a turning hull's face or
                            // corner reached it: pushed straight out it keeps its bearing, along the face's normal it
                            // would ride round with the face like a paddle); with its middle inside (a monster the hull
                            // drove onto), the shortest way out, to the side.
                            bool shell = (q.x > 0f || q.y > 0f) && math.lengthsq(local.xz) > 1e-6f;
                            float2 to = (math.rotate(Tank.Rotation, shell ? radial : second) + Tank.Center).xz;
                            if (!Grid.CanTravel(p.xz, to))
                                to = (math.rotate(Tank.Rotation, second) + Tank.Center).xz;
                            if (Grid.CanTravel(p.xz, to))
                            {
                                float y = Grid.HeightAt(to);
                                p = new float3(to.x, math.isnan(y) ? p.y : y, to.y);
                                Position[i] = p;
                            }

                            state = HordeState.Attack;
                        }
                        else if (level && math.length(math.max(q, 0f)) < r + Settings.AttackReach)
                        {
                            state = HordeState.Attack;
                        }
                    }
                }

                if (!emerging && kind.Tactic == HordeTactic.Ranged && kind.ShotInterval > 0f)
                {
                    float cd = Cooldown[i] - DeltaTime;
                    if (cd <= 0f)
                    {
                        cd = 0f;
                        float3 mouth = p + new float3(0f, MOUTH * kind.RenderScale * Settings.BodyScale, 0f);
                        if (Tank.Present && math.distance(mouth.xz, Tank.Center.xz) <= kind.ShotRange
                            && Grid.LineOfSight(mouth, Tank.Center))
                        {
                            Shots.Enqueue(new HordeShot
                            {
                                Origin = mouth, Target = Tank.Center, Damage = kind.ShotDamage * DamageScale[i], Speed = kind.ShotSpeed
                            });
                            cd = kind.ShotInterval;
                        }
                    }

                    Cooldown[i] = cd;
                }

                State[i] = state;
                float damage = state == HordeState.Attack ? kind.BiteDps * DeltaTime : 0f;
                if (kind.Tactic == HordeTactic.Melee && kind.HitInterval > 0f)
                {
                    // Blows: the first one lands at contact, then one every HitInterval while it stays at the hull.
                    float cd = math.max(Cooldown[i] - DeltaTime, 0f);
                    if (state == HordeState.Attack && cd <= 0f)
                    {
                        damage += kind.HitDamage;
                        cd = kind.HitInterval;
                    }

                    Cooldown[i] = cd;
                }

                AttackDamage[i] = damage * DamageScale[i];
            }

            Marker.End();
        }

        /// <summary>
        /// A monster at <paramref name="local"/> (hull space, <paramref name="q"/> its per-axis gap to the hull box) is
        /// under the hull of a fast tank: inside the box padded by half a body, or in front of a leading face within a
        /// body's radius plus the way the hull goes this step (<paramref name="sweep"/>). The push-out keeps a monster a
        /// body's radius off the hull, so the sweep alone would have to outrun it; with the body's radius in the reach
        /// the crush does not depend on the frame rate. Only the leading side: the hull does not crush backwards.
        /// </summary>
        private static bool InCrushZone(float2 local, float2 q, float2 sweep, float2 velocity, float r, float2 half)
        {
            float pad = r * 0.5f;
            if (q.x < pad && q.y < pad)
                return true;
            if (math.dot(local, velocity) <= 0f)
                return false;

            float2 lead = math.abs(sweep) + pad;
            float2 hi = half + pad + math.select(float2.zero, lead, sweep > 1e-5f);
            float2 lo = -half - pad - math.select(float2.zero, lead, sweep < -1e-5f);
            return math.all(local > lo) && math.all(local < hi);
        }

        private void Die(int i, float3 p, HordeDeathCause cause)
        {
            State[i] = HordeState.Dying;
            Deaths.Enqueue(new HordeDeathEvent { Index = i, Position = p, Heading = Heading[i], Cause = cause, Kind = Kind[i] });
        }
    }

    /// <summary>
    /// The shots in flight: ballistic move, a hit inside the hull box (padded) is damage to the tank (summed into
    /// <c>Totals[2]</c>), a hit on the grid's ground or a wall ends it. Then the shots fired this step join (their arc
    /// reaches the hull's centre where it is now), and every shot goes to the instance list. Events: fired, hit tank,
    /// hit ground.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeProjectileJob : IJob
    {
        public const float GRAVITY = 9.81f;
        /// <summary>A shot is gone after this many seconds (a hole in the ground under it).</summary>
        public const float MAX_AGE = 5f;

        public NativeArray<HordeProjectile> Projectiles;
        public NativeArray<int> Count;
        public NativeQueue<HordeShot> Fired;
        public NativeList<HordeInstance> Instances;
        public NativeList<HordeShotEvent> Events;
        public NativeArray<float> Totals;
        public HordeGridView Grid;
        public HordeTank Tank;
        public float HitPad;
        public float DeltaTime;
        public ProfilerMarker Marker;

        public void Execute()
        {
            Marker.Begin();
            Instances.Clear();
            Events.Clear();
            quaternion inverse = math.inverse(Tank.Rotation);
            float damage = 0f;
            int n = Count[0];
            int i = 0;
            while (i < n)
            {
                HordeProjectile shot = Projectiles[i];
                shot.Velocity.y -= GRAVITY * DeltaTime;
                shot.Position += shot.Velocity * DeltaTime;
                shot.Age += DeltaTime;

                bool gone = false;
                if (Tank.Present)
                {
                    float3 local = math.abs(math.rotate(inverse, shot.Position - Tank.Center));
                    if (math.all(local <= Tank.HalfExtents + HitPad))
                    {
                        damage += shot.Damage;
                        Events.Add(new HordeShotEvent { Position = shot.Position, Type = HordeShotEventType.HitTank });
                        gone = true;
                    }
                }

                if (!gone)
                {
                    float h = Grid.HeightAt(shot.Position.xz);
                    if ((!math.isnan(h) && shot.Position.y <= h) || shot.Age > MAX_AGE)
                    {
                        Events.Add(new HordeShotEvent
                        {
                            Position = new float3(shot.Position.x, math.isnan(h) ? shot.Position.y : h, shot.Position.z),
                            Type = HordeShotEventType.HitGround
                        });
                        gone = true;
                    }
                }

                if (gone)
                {
                    Projectiles[i] = Projectiles[n - 1];
                    n--;
                    continue;
                }

                Projectiles[i] = shot;
                i++;
            }

            while (Fired.TryDequeue(out HordeShot fired))
            {
                if (n >= Projectiles.Length)
                    continue;
                float3 d = fired.Target - fired.Origin;
                float flight = math.max(math.length(d.xz) / math.max(fired.Speed, 0.1f), 0.2f);
                float3 velocity = new float3(d.x / flight, (d.y + 0.5f * GRAVITY * flight * flight) / flight, d.z / flight);
                Projectiles[n++] = new HordeProjectile { Position = fired.Origin, Velocity = velocity, Damage = fired.Damage };
                Events.Add(new HordeShotEvent { Position = fired.Origin, Type = HordeShotEventType.Fired });
            }

            for (int k = 0; k < n; k++)
            {
                HordeProjectile shot = Projectiles[k];
                Instances.Add(new HordeInstance
                {
                    PositionHeading = new float4(shot.Position, math.atan2(shot.Velocity.x, shot.Velocity.z)),
                    Animation = new float4(0f, 0f, 0f, 0f)
                });
            }

            Count[0] = n;
            Totals[2] = damage;
            Marker.End();
        }
    }

    /// <summary>
    /// Totals of the step: [0] bite damage, [1] live monsters within the near radius of the tank, [3] biting monsters,
    /// [4..6] the biter nearest to the hull's centre ([2] is the shots' damage, written by <see cref="HordeProjectileJob"/>).
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeTotalsJob : IJob
    {
        [ReadOnly] public NativeArray<float> AttackDamage;
        [ReadOnly] public NativeArray<float3> Position;
        [ReadOnly] public NativeArray<HordeState> State;
        public NativeArray<float> Totals;
        public HordeTank Tank;
        public float NearRadius;

        public void Execute()
        {
            float damage = 0f;
            int near = 0;
            int biters = 0;
            float nearest = float.MaxValue;
            float3 biter = float3.zero;
            float nearSq = NearRadius * NearRadius;
            for (int i = 0; i < State.Length; i++)
            {
                HordeState s = State[i];
                if (!HordeStates.IsLive(s))
                    continue;
                float bite = AttackDamage[i];
                damage += bite;
                if (!Tank.Present)
                    continue;
                float d2 = math.distancesq(Position[i].xz, Tank.Center.xz);
                if (d2 < nearSq)
                    near++;
                if (bite > 0f)
                {
                    biters++;
                    if (d2 < nearest)
                    {
                        nearest = d2;
                        biter = Position[i];
                    }
                }
            }

            Totals[0] = damage;
            Totals[1] = near;
            Totals[3] = biters;
            Totals[4] = biter.x;
            Totals[5] = biter.y;
            Totals[6] = biter.z;
        }
    }

    /// <summary>
    /// Live monsters inside the camera frustum into the instance list: position, heading, the two VAT rows to blend
    /// (attack clip at the hull, idle when standing or emerging, run otherwise) and the kind in <c>Animation.w</c>.
    /// An emerging monster is drawn sunk into the ground by what is left of its rise.
    /// </summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeRenderJob : IJobParallelForBatch
    {
        /// <summary>A pitched body is culled by a sphere at least this big, m (its length off its feet).</summary>
        private const float PITCHED_CULL_RADIUS = 2f;
        private const float IDLE_SPEED_SQ = 0.3f * 0.3f;

        [ReadOnly] public NativeArray<float3> Position;
        [ReadOnly] public NativeArray<HordeState> State;
        [ReadOnly] public NativeArray<float> Heading;
        [ReadOnly] public NativeArray<float> AnimTime;
        [ReadOnly] public NativeArray<float2> Velocity;
        [ReadOnly] public NativeArray<float> StateTime;
        [ReadOnly] public NativeArray<byte> Kind;
        [ReadOnly] public NativeArray<HordeKind> Kinds;
        [ReadOnly] public NativeArray<float4> Planes;
        public NativeList<HordeInstance>.ParallelWriter Instances;
        public HordeClip Run;
        public HordeClip Attack;
        public HordeClip Idle;
        /// <summary>The crawl row, for the monsters that crawl (<see cref="Crawling"/>): on the ground they play it moving or not.</summary>
        public HordeClip Crawl;
        [ReadOnly] public NativeArray<byte> Crawling;
        /// <summary>Per slot: a climber's pitch (rad), packed into the heading for the shader.</summary>
        [ReadOnly] public NativeArray<float> Pitch;
        /// <summary>The fall (not looped): a knocked-down monster plays it once and lies in its last frame.</summary>
        public HordeClip Fall;
        /// <summary>Per slot: the clip the pile-up shows instead (HordePilePoses; 0: the usual one).</summary>
        [ReadOnly] public NativeArray<byte> PilePose;
        public bool Cull;
        public float EmergeTime;
        /// <summary>Height of the bounding sphere centre over the feet, and its radius (at render scale 1).</summary>
        public float2 CullSphere;
        /// <summary>Model height over the Regax's at the same render scale (<see cref="HordeSettings.BodyScale"/>).</summary>
        public float BodyScale;
        public ProfilerMarker Marker;

        public void Execute(int startIndex, int count)
        {
            Marker.Begin();
            var batch = new NativeList<HordeInstance>(count, Allocator.Temp);
            for (int i = startIndex; i < startIndex + count; i++)
            {
                HordeState state = State[i];
                // Riders are drawn by their owner at the tank's pose of this frame (HordeRiders), not a step late.
                if (!HordeStates.IsLive(state) || state == HordeState.Riding)
                    continue;

                byte kindIndex = Kind[i];
                HordeKind kind = Kinds[kindIndex];
                float3 p = Position[i];
                if (Cull)
                {
                    float3 c = p + new float3(0f, CullSphere.x * kind.RenderScale * BodyScale, 0f);
                    float radius = CullSphere.y * kind.RenderScale * BodyScale;
                    // A pitched body (up a wall, tilted in a heap) reaches its length off its feet: a long low one (the cockroach,
                    // its sphere a third of a metre) vanished at the screen's edge while still in view (the user).
                    if (Pitch[i] != 0f)
                        radius = math.max(radius, PITCHED_CULL_RADIUS);
                    bool visible = true;
                    for (int k = 0; k < Planes.Length; k++)
                    {
                        float4 plane = Planes[k];
                        if (math.dot(plane.xyz, c) + plane.w < -radius)
                        {
                            visible = false;
                            break;
                        }
                    }

                    if (!visible)
                        continue;
                }

                if (state == HordeState.Emerging)
                    p.y -= kind.EmergeDepth * BodyScale * math.saturate(StateTime[i] / math.max(EmergeTime, 0.01f));

                // A crawler stays down: the crawl clip, frozen where it stopped (its time moves with its speed).
                byte pose = PilePose[i];
                HordeClip clip = pose == HordePilePoses.CRAWL ? Crawl
                    : pose == HordePilePoses.CLAW ? Attack
                    : pose == HordePilePoses.SPRAWL || pose == HordePilePoses.FALL ? Fall
                    : pose == HordePilePoses.RUN ? Run
                    : state == HordeState.Knocked ? Fall
                    : state == HordeState.Attack ? Attack
                    : Crawling[i] != 0 && state != HordeState.Emerging ? Crawl
                    : state == HordeState.Emerging || math.lengthsq(Velocity[i]) < IDLE_SPEED_SQ ? Idle : Run;
                float3 frame = clip.Sample(AnimTime[i]);
                batch.AddNoResize(new HordeInstance
                {
                    PositionHeading = new float4(p, HordeInstance.HeadingAndPitch(Heading[i], Pitch[i])), // a climber tilts to the wall
                    // The kind in the whole part (the sort reads (int)w), the monster's own tint seed in the fraction
                    // (HordeVAT: hue and saturation a little off, the user), kept 0.01..0.99 so 0 still means none.
                    Animation = new float4(frame, HordeInstance.KindAndSeed(kindIndex, i))
                });
            }

            if (batch.Length > 0)
                Instances.AddRangeNoResize(batch); // one reservation per batch, not one per monster
            batch.Dispose();
            Marker.End();
        }
    }

    /// <summary>Sorts the visible instances by kind (<c>Animation.w</c>): kind k is <c>Start[k]</c>..+<c>Counts[k]</c> of <c>Sorted</c>.</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordePartitionJob : IJob
    {
        [ReadOnly] public NativeList<HordeInstance> Unsorted;
        public NativeList<HordeInstance> Sorted;
        public NativeArray<int> Starts;
        public NativeArray<int> Counts;

        public void Execute()
        {
            int kinds = Counts.Length;
            for (int k = 0; k < kinds; k++)
                Counts[k] = 0;
            for (int i = 0; i < Unsorted.Length; i++)
                Counts[math.clamp((int)Unsorted[i].Animation.w, 0, kinds - 1)]++;
            int start = 0;
            for (int k = 0; k < kinds; k++)
            {
                Starts[k] = start;
                start += Counts[k];
            }

            Sorted.ResizeUninitialized(Unsorted.Length);
            for (int k = 0; k < kinds; k++)
                Counts[k] = 0;
            for (int i = 0; i < Unsorted.Length; i++)
            {
                HordeInstance instance = Unsorted[i];
                int k = math.clamp((int)instance.Animation.w, 0, kinds - 1);
                Sorted[Starts[k] + Counts[k]] = instance;
                Counts[k]++;
            }
        }
    }
}
