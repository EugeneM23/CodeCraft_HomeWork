using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Game.Horde
{
    /// <summary>
    /// A crowd in two looks: the full mesh near the eyes, and a cut-down one further off - the same clips baked from a lower Mesh
    /// LOD of the same model (its <see cref="HordeArtConfig"/> has the same frame layout). Each frame the visible instances are split
    /// by their distance to the nearer of two eyes (the game camera, and in the editor the Scene view's) and drawn by two
    /// <see cref="HordeRenderer"/>s (the user, 2026-11-25: 30 000 zombies drew 56 M triangles twice a frame; more fps). No
    /// managed allocations per frame.
    /// </summary>
    public sealed class HordeLodRenderer : IDisposable
    {
        private static readonly ProfilerMarker SplitMarker = new("Horde.LodSplit");

        private readonly HordeRenderer _near;
        private readonly HordeRenderer _far;
        private NativeArray<HordeInstance> _nearData;
        private NativeArray<HordeInstance> _farData;
        private NativeArray<int> _counts;

        public HordeLodRenderer(Mesh nearMesh, Material nearMaterial, Mesh farMesh, Material farMaterial, int capacity)
        {
            _near = new HordeRenderer(nearMesh, nearMaterial, capacity);
            _far = new HordeRenderer(farMesh, farMaterial, capacity);
            _nearData = new NativeArray<HordeInstance>(capacity, Allocator.Persistent);
            _farData = new NativeArray<HordeInstance>(capacity, Allocator.Persistent);
            _counts = new NativeArray<int>(2, Allocator.Persistent);
            Capacity = capacity;
        }

        public int Capacity { get; }

        /// <summary>Further than this from both eyes, m, a monster is drawn with the cut-down mesh.</summary>
        public float FarDistance { get; set; } = 35f;

        /// <summary>Drawn near / far in the last <see cref="Draw"/>.</summary>
        public int NearCount { get; private set; }
        public int FarCount { get; private set; }

        /// <summary>
        /// The near ones cast shadows; the far ones never do (the user: shadows, with limits - the shadow pass draws every caster
        /// again for each cascade).
        /// </summary>
        public bool CastShadows
        {
            get => _near.CastShadows;
            set => _near.CastShadows = value;
        }

        public bool ReceiveShadows
        {
            get => _near.ReceiveShadows;
            set
            {
                _near.ReceiveShadows = value;
                _far.ReceiveShadows = value;
            }
        }

        /// <summary>Per-draw look of both meshes (see <see cref="HordeRenderer.SetLook"/>).</summary>
        public void SetLook(float scale, Color tint, Color emission)
        {
            _near.SetLook(scale, tint, emission);
            _far.SetLook(scale, tint, emission);
        }

        /// <summary>
        /// Draws <paramref name="count"/> instances of <paramref name="visible"/> from <paramref name="start"/>: within
        /// <see cref="FarDistance"/> of <paramref name="eye"/> or <paramref name="otherEye"/> with the full mesh, the rest cut down.
        /// </summary>
        public void Draw(NativeArray<HordeInstance> visible, int start, int count, Bounds worldBounds, float3 eye, float3 otherEye)
        {
            count = math.min(count, Capacity);
            if (count <= 0)
                return;
            using (SplitMarker.Auto())
            {
                // Run here, in the horde's own assembly: Burst finds the job (started from the game's code it ran as plain C#).
                new HordeLodSplitJob
                {
                    Source = visible,
                    Start = start,
                    Count = count,
                    Eye = eye,
                    OtherEye = otherEye,
                    FarSq = FarDistance * FarDistance,
                    Near = _nearData,
                    Far = _farData,
                    Counts = _counts
                }.Run();
            }

            NearCount = _counts[0];
            FarCount = _counts[1];
            _near.Upload(_nearData, 0, 0, NearCount);
            _near.Draw(NearCount, worldBounds);
            _far.Upload(_farData, 0, 0, FarCount);
            _far.Draw(FarCount, worldBounds);
        }

        public void Dispose()
        {
            _near.Dispose();
            _far.Dispose();
            if (_nearData.IsCreated) _nearData.Dispose();
            if (_farData.IsCreated) _farData.Dispose();
            if (_counts.IsCreated) _counts.Dispose();
        }
    }

    /// <summary>The visible instances split into the near and the far ones (by the nearer eye).</summary>
    [BurstCompile(CompileSynchronously = true)]
    internal struct HordeLodSplitJob : IJob
    {
        [ReadOnly] public NativeArray<HordeInstance> Source;
        public int Start;
        public int Count;
        public float3 Eye;
        public float3 OtherEye;
        public float FarSq;
        [WriteOnly] public NativeArray<HordeInstance> Near;
        [WriteOnly] public NativeArray<HordeInstance> Far;
        public NativeArray<int> Counts;

        public void Execute()
        {
            int near = 0;
            int far = 0;
            for (int k = 0; k < Count; k++)
            {
                HordeInstance instance = Source[Start + k];
                float3 at = instance.PositionHeading.xyz;
                float d = math.min(math.distancesq(at, Eye), math.distancesq(at, OtherEye));
                if (d <= FarSq)
                    Near[near++] = instance;
                else
                    Far[far++] = instance;
            }

            Counts[0] = near;
            Counts[1] = far;
        }
    }
}
