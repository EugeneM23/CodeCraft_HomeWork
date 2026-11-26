using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace AIKit.Crowd
{
    /// <summary>Shape of a <see cref="CrowdStackLayer"/>. Metres.</summary>
    public struct CrowdStackSettings
    {
        /// <summary>World XZ of the layer's min corner.</summary>
        public float2 Origin;
        /// <summary>Cells along X and Z.</summary>
        public int2 Size;
        /// <summary>Side of a square cell (about a body's footprint).</summary>
        public float CellSize;
        /// <summary>How much one body adds to its cell's stack.</summary>
        public float LayerHeight;

        public static CrowdStackSettings Cover(float2 min, float2 max, float cellSize, float layerHeight) => new()
        {
            Origin = min,
            Size = math.max((int2)math.ceil((max - min) / cellSize), 1),
            CellSize = cellSize,
            LayerHeight = layerHeight
        };
    }

    /// <summary>
    /// A crowd's heap as stacks of its own bodies: each step the members with a tag in the mask (the ones lying in the heap)
    /// are put into the cells they lie in, ordered within each cell by an order key of the crowd's (when each lay down: the
    /// later ones on top), and each gets its place in its stack
    /// (<see cref="Ranks"/>: 0 at the bottom). A cell's height is its stack: bodies × <see cref="CrowdStackSettings.LayerHeight"/>.
    /// A member resting at its rank × the layer height always has bodies under it: a heap made this way cannot hang in the air,
    /// and when a body under goes the ones over it come down. The heights read like <see cref="CrowdPileLayer"/>'s
    /// (<see cref="View"/>), over the ground. No managed allocations after construction.
    /// </summary>
    public sealed class CrowdStackLayer : IDisposable
    {
        private NativeArray<int> _cellStart;
        private NativeArray<int> _cursor;
        private NativeArray<int> _members;
        private NativeArray<int> _cellOf;
        private NativeArray<int> _rank;
        private NativeArray<float> _height;

        public CrowdStackLayer(in CrowdStackSettings settings, int capacity)
        {
            if (settings.Size.x <= 0 || settings.Size.y <= 0 || settings.CellSize <= 0f || capacity <= 0)
                throw new ArgumentException("CrowdStackLayer needs a positive size, cell size and capacity.");
            Settings = settings;
            int cells = settings.Size.x * settings.Size.y;
            _cellStart = new NativeArray<int>(cells + 1, Allocator.Persistent);
            _cursor = new NativeArray<int>(cells, Allocator.Persistent);
            _height = new NativeArray<float>(cells, Allocator.Persistent);
            _members = new NativeArray<int>(capacity, Allocator.Persistent);
            _cellOf = new NativeArray<int>(capacity, Allocator.Persistent);
            _rank = new NativeArray<int>(capacity, Allocator.Persistent);
            for (int i = 0; i < capacity; i++)
                _rank[i] = -1;
        }

        public CrowdStackSettings Settings { get; }

        /// <summary>Per member: its place in its cell's stack after the last step (0 at the bottom), -1 not in the heap.</summary>
        public NativeArray<int> Ranks => _rank;

        /// <summary>The stacks' heights over the ground, for a job (read-only); valid while no <see cref="Schedule"/> runs.</summary>
        public CrowdPileView View => new()
        {
            Height = _height,
            Origin = Settings.Origin,
            Size = Settings.Size,
            CellSize = Settings.CellSize
        };

        /// <summary>
        /// One step: stacks the first <paramref name="count"/> members of <paramref name="positions"/> whose
        /// <paramref name="tags"/> value v has bit v set in <paramref name="tagMask"/>, each cell lowest <paramref name="keys"/> at the bottom
        /// (ties by index).
        /// </summary>
        public JobHandle Schedule(NativeArray<float3> positions, NativeArray<byte> tags, uint tagMask, NativeArray<float> keys,
            int count, JobHandle dependsOn = default)
        {
            CrowdStackSettings s = Settings;
            return new CrowdStackJob
            {
                Positions = positions,
                Keys = keys,
                Tags = tags,
                TagMask = tagMask,
                Count = math.min(math.min(count, positions.Length), _rank.Length),
                CellStart = _cellStart,
                Cursor = _cursor,
                Members = _members,
                CellOf = _cellOf,
                Rank = _rank,
                Height = _height,
                Origin = s.Origin,
                Size = s.Size,
                CellSize = s.CellSize,
                LayerHeight = s.LayerHeight
            }.Schedule(dependsOn);
        }

        /// <summary>Flattens the heap at once (a new wave).</summary>
        public void Clear()
        {
            for (int c = 0; c < _height.Length; c++)
                _height[c] = 0f;
            for (int i = 0; i < _rank.Length; i++)
                _rank[i] = -1;
        }

        public void Dispose()
        {
            if (_cellStart.IsCreated) _cellStart.Dispose();
            if (_cursor.IsCreated) _cursor.Dispose();
            if (_members.IsCreated) _members.Dispose();
            if (_cellOf.IsCreated) _cellOf.Dispose();
            if (_rank.IsCreated) _rank.Dispose();
            if (_height.IsCreated) _height.Dispose();
        }
    }

    /// <summary>Counting sort of the tagged members into cells, each cell ordered by its key: ranks and stack heights.</summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct CrowdStackJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float> Keys;
        [ReadOnly] public NativeArray<byte> Tags;
        public uint TagMask;
        public int Count;
        public NativeArray<int> CellStart;
        public NativeArray<int> Cursor;
        public NativeArray<int> Members;
        public NativeArray<int> CellOf;
        public NativeArray<int> Rank;
        public NativeArray<float> Height;
        public float2 Origin;
        public int2 Size;
        public float CellSize;
        public float LayerHeight;

        public void Execute()
        {
            for (int c = 0; c < CellStart.Length; c++)
                CellStart[c] = 0;
            for (int i = 0; i < Rank.Length; i++)
                Rank[i] = -1;

            for (int i = 0; i < Count; i++)
            {
                CellOf[i] = -1;
                if ((TagMask & (1u << Tags[i])) == 0)
                    continue;
                int2 cell = (int2)math.floor((Positions[i].xz - Origin) / CellSize);
                if (math.any(cell < 0) || math.any(cell >= Size))
                    continue;
                int index = cell.y * Size.x + cell.x;
                CellOf[i] = index;
                CellStart[index + 1]++;
            }

            for (int c = 0; c < Cursor.Length; c++)
            {
                CellStart[c + 1] += CellStart[c];
                Cursor[c] = CellStart[c];
            }

            for (int i = 0; i < Count; i++)
            {
                int index = CellOf[i];
                if (index >= 0)
                    Members[Cursor[index]++] = i;
            }

            for (int c = 0; c < Cursor.Length; c++)
            {
                int start = CellStart[c];
                int end = CellStart[c + 1];
                // Lowest key first (ties by index, so the order holds still from step to step).
                for (int a = start + 1; a < end; a++)
                {
                    int m = Members[a];
                    float y = Keys[m];
                    int b = a - 1;
                    while (b >= start && Below(m, y, Members[b]))
                    {
                        Members[b + 1] = Members[b];
                        b--;
                    }

                    Members[b + 1] = m;
                }

                for (int a = start; a < end; a++)
                    Rank[Members[a]] = a - start;
                Height[c] = (end - start) * LayerHeight;
            }
        }

        private bool Below(int m, float y, int other)
        {
            float oy = Keys[other];
            return y < oy || (y == oy && m < other);
        }
    }
}
