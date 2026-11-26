using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace AIKit.Crowd
{
    /// <summary>Shape and tuning of a <see cref="CrowdPileLayer"/>. Distances in metres, rates in m/s.</summary>
    public struct CrowdPileSettings
    {
        /// <summary>World XZ of the layer's min corner.</summary>
        public float2 Origin;
        /// <summary>Cells along X and Z.</summary>
        public int2 Size;
        /// <summary>Side of a square cell.</summary>
        public float CellSize;
        /// <summary>Thickness of one layer of bodies.</summary>
        public float LayerHeight;
        /// <summary>Bodies that make one full layer over a square metre.</summary>
        public float BodiesPerSquareMetre;
        /// <summary>The pile grows toward its bodies' height at most this fast (bodies crawl in under the others).</summary>
        public float RiseRate;
        /// <summary>It sinks at most this fast when its bodies leave (the heap slumps rather than vanishing).</summary>
        public float FallRate;
        /// <summary>Highest pile.</summary>
        public float MaxHeight;

        public static CrowdPileSettings Cover(float2 min, float2 max, float cellSize = 0.5f) => new()
        {
            Origin = min,
            Size = math.max((int2)math.ceil((max - min) / cellSize), 1),
            CellSize = cellSize,
            LayerHeight = 0.6f,
            BodiesPerSquareMetre = 1.2f,
            RiseRate = 2.5f,
            FallRate = 3f,
            MaxHeight = 12f
        };
    }

    /// <summary>
    /// A crowd's height layer: a heap of its own bodies on a grid, from where they lie, not from physics. Every step the
    /// members with a tag in the mask (the ones lying in the heap) are counted into the cells round them; a cell's heap is
    /// as high as its bodies make in layers, smoothed over its neighbours, and eases there at <see cref="CrowdPileSettings.RiseRate"/>
    /// / <see cref="CrowdPileSettings.FallRate"/>. A crowd reads it (<see cref="View"/>) for the floor of the members
    /// walking on top: a ramp of bodies at a wall grows as more lie down and slumps when they get up.
    /// <para>Heights are over the ground (the crowd's own ground is added by its reader). No managed allocations after construction.</para>
    /// </summary>
    public sealed class CrowdPileLayer : IDisposable
    {
        private NativeArray<float> _count;
        private NativeArray<float> _height;

        public CrowdPileLayer(in CrowdPileSettings settings)
        {
            if (settings.Size.x <= 0 || settings.Size.y <= 0 || settings.CellSize <= 0f)
                throw new ArgumentException("CrowdPileLayer needs a positive size and cell size.");
            Settings = settings;
            int cells = settings.Size.x * settings.Size.y;
            _count = new NativeArray<float>(cells, Allocator.Persistent);
            _height = new NativeArray<float>(cells, Allocator.Persistent);
        }

        public CrowdPileSettings Settings { get; set; }

        /// <summary>The heap for a job (read-only); valid while no <see cref="Schedule"/> runs.</summary>
        public CrowdPileView View => new()
        {
            Height = _height,
            Origin = Settings.Origin,
            Size = Settings.Size,
            CellSize = Settings.CellSize
        };

        /// <summary>
        /// One step: counts the first <paramref name="count"/> members of <paramref name="positions"/> whose
        /// <paramref name="tags"/> value v has bit v set in <paramref name="tagMask"/>, and eases the heap over
        /// <paramref name="deltaTime"/>.
        /// </summary>
        public JobHandle Schedule(NativeArray<float3> positions, NativeArray<byte> tags, uint tagMask, int count,
            float deltaTime, JobHandle dependsOn = default)
        {
            CrowdPileSettings s = Settings;
            JobHandle splat = new CrowdPileSplatJob
            {
                Positions = positions,
                Tags = tags,
                TagMask = tagMask,
                Count = math.min(count, positions.Length),
                Cells = _count,
                Origin = s.Origin,
                Size = s.Size,
                CellSize = s.CellSize
            }.Schedule(dependsOn);

            return new CrowdPileShapeJob
            {
                Cells = _count,
                Height = _height,
                Size = s.Size,
                // Height of one body spread over one cell.
                PerBody = s.LayerHeight / math.max(s.BodiesPerSquareMetre * s.CellSize * s.CellSize, 1e-3f),
                MaxHeight = s.MaxHeight,
                Rise = s.RiseRate * deltaTime,
                Fall = s.FallRate * deltaTime
            }.Schedule(_height.Length, 256, splat);
        }

        /// <summary>Flattens the heap at once (a new wave).</summary>
        public void Clear()
        {
            for (int i = 0; i < _height.Length; i++)
                _height[i] = 0f;
        }

        public void Dispose()
        {
            if (_count.IsCreated) _count.Dispose();
            if (_height.IsCreated) _height.Dispose();
        }
    }

    /// <summary>A <see cref="CrowdPileLayer"/>'s heights for reading in a job.</summary>
    public struct CrowdPileView
    {
        [ReadOnly] public NativeArray<float> Height;
        public float2 Origin;
        public int2 Size;
        public float CellSize;

        public bool IsCreated => Height.IsCreated;

        /// <summary>The heap over the ground at <paramref name="xz"/>, bilinear between cell centres; 0 off the layer.</summary>
        public float Sample(float2 xz)
        {
            if (!Height.IsCreated)
                return 0f;
            float2 p = (xz - Origin) / CellSize - 0.5f;
            int2 c0 = (int2)math.floor(p);
            float2 f = p - c0;
            float h00 = At(c0);
            float h10 = At(c0 + new int2(1, 0));
            float h01 = At(c0 + new int2(0, 1));
            float h11 = At(c0 + new int2(1, 1));
            return math.lerp(math.lerp(h00, h10, f.x), math.lerp(h01, h11, f.x), f.y);
        }

        /// <summary>The height of the one cell <paramref name="xz"/> lies in (no blending: a stack's own height); 0 off the layer.</summary>
        public float Cell(float2 xz) => Height.IsCreated ? At((int2)math.floor((xz - Origin) / CellSize)) : 0f;

        private float At(int2 cell) =>
            math.all(cell >= 0) && math.all(cell < Size) ? Height[cell.y * Size.x + cell.x] : 0f;
    }

    /// <summary>Counts the tagged members into the cells round them (bilinear, so a body moving a little moves the heap a little).</summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct CrowdPileSplatJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<byte> Tags;
        public uint TagMask;
        public int Count;
        public NativeArray<float> Cells;
        public float2 Origin;
        public int2 Size;
        public float CellSize;

        public void Execute()
        {
            for (int c = 0; c < Cells.Length; c++)
                Cells[c] = 0f;
            for (int i = 0; i < Count; i++)
            {
                if ((TagMask & (1u << Tags[i])) == 0)
                    continue;
                float2 p = (Positions[i].xz - Origin) / CellSize - 0.5f;
                int2 c0 = (int2)math.floor(p);
                float2 f = p - c0;
                Add(c0, (1f - f.x) * (1f - f.y));
                Add(c0 + new int2(1, 0), f.x * (1f - f.y));
                Add(c0 + new int2(0, 1), (1f - f.x) * f.y);
                Add(c0 + new int2(1, 1), f.x * f.y);
            }
        }

        private void Add(int2 cell, float w)
        {
            if (math.any(cell < 0) || math.any(cell >= Size))
                return;
            int index = cell.y * Size.x + cell.x;
            Cells[index] += w;
        }
    }

    /// <summary>Per cell: the bodies round it (3×3, weighted) as a height, eased toward.</summary>
    [BurstCompile(CompileSynchronously = true)]
    public struct CrowdPileShapeJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float> Cells;
        public NativeArray<float> Height;
        public int2 Size;
        public float PerBody;
        public float MaxHeight;
        public float Rise;
        public float Fall;

        public void Execute(int index)
        {
            int2 cell = new int2(index % Size.x, index / Size.x);
            float sum = 0f;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 c = cell + new int2(dx, dz);
                if (math.any(c < 0) || math.any(c >= Size))
                    continue;
                float w = (dx == 0 ? 2f : 1f) * (dz == 0 ? 2f : 1f); // 4 / 2 / 1, sums to 16
                sum += Cells[c.y * Size.x + c.x] * w;
            }

            float target = math.min(sum / 16f * PerBody, MaxHeight);
            float h = Height[index];
            Height[index] = h + math.clamp(target - h, -Fall, Rise);
        }
    }
}
