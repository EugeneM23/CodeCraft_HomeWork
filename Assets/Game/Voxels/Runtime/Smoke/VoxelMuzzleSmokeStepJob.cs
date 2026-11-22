using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// One frame of a cannon's voxel smoke (Game.TankVoxelMuzzleSmokeBehaviour), after shots and tanks have pushed the
    /// cubes: ages them and drops the dead ones (the last cube takes the slot), flies a jet cube from the muzzle to its
    /// place, lets a free one creep apart and rise, then each cube's matrix (snapped to the grid) and colour — fire
    /// for a moment, then smoke greying as it thins. Was C# in LateTick: 0.6 ms a frame under machine-gun and cannon
    /// fire (perf-check 2026-11-22).
    /// </summary>
    [BurstCompile]
    public struct VoxelMuzzleSmokeStepJob : IJob
    {
        public float DeltaTime;
        public float Damp;          // velocity kept this frame
        public float3 Rise;         // added to the velocity this frame
        public float Grid;
        public float Creep;
        public float BurstCreep;
        public float BurstSwell;
        public float EjectSharpness;
        public float Opacity;
        public float FadeStart;
        public float HotTime;
        public float4 HotColor;     // already times its glow
        public float4 SmokeColor;
        public float4 FadeColor;

        /// <summary>Live cubes, [0]; fewer after the step.</summary>
        public NativeArray<int> Count;

        public NativeArray<float3> Position;
        public NativeArray<float3> Velocity;
        public NativeArray<float> Age;
        public NativeArray<float> Life;
        public NativeArray<float> Size;
        public NativeArray<float3> Start;
        public NativeArray<float3> Offset;
        public NativeArray<float> Extend;
        public NativeArray<float> Burst;
        public NativeArray<int> Shot;

        [WriteOnly] public NativeArray<Matrix4x4> Matrices;
        [WriteOnly] public NativeArray<Vector4> Colors;

        /// <summary>
        /// Runs it here, on the calling thread. From this assembly: Burst finds a job's entry point only where it is
        /// scheduled in an assembly that references Burst, and Game does not; called from there it ran as plain C#.
        /// </summary>
        public void RunNow() => this.Run();

        public void Execute()
        {
            float sharp = math.max(1f, EjectSharpness);
            float fadeSpan = math.max(0.01f, 1f - FadeStart);
            float hotTime = math.max(0.001f, HotTime);
            int count = Count[0];

            for (int i = 0; i < count; i++)
            {
                Age[i] += DeltaTime;
                if (Age[i] >= Life[i])
                {
                    count--;
                    Position[i] = Position[count];
                    Velocity[i] = Velocity[count];
                    Age[i] = Age[count];
                    Life[i] = Life[count];
                    Size[i] = Size[count];
                    Start[i] = Start[count];
                    Offset[i] = Offset[count];
                    Extend[i] = Extend[count];
                    Burst[i] = Burst[count];
                    Shot[i] = Shot[count];
                    i--;
                    continue;
                }

                float age = Age[i];
                if (Extend[i] > 0f)
                {
                    // Jet phase: spat out fast, braking into its place in the jet.
                    float x = age / Extend[i];
                    if (x < 1f)
                        Position[i] = Start[i] + Offset[i] * (1f - math.pow(1f - x, sharp));
                    else
                    {
                        Position[i] = Start[i] + Offset[i];
                        Extend[i] = 0f;
                    }
                }
                else
                {
                    float3 v = Velocity[i];
                    // A slowed cube keeps creeping sideways, along where it was already heading: the cloud spreads.
                    float flat = math.sqrt(v.x * v.x + v.z * v.z);
                    if (flat > 1e-4f)
                    {
                        float push = Creep * (1f + (BurstCreep - 1f) * Burst[i]) * DeltaTime / flat;
                        v.x += v.x * push;
                        v.z += v.z * push;
                    }
                    v = v * Damp + Rise;
                    Velocity[i] = v;
                    Position[i] += v * DeltaTime;
                }

                float t = age / Life[i];
                // Swells from 40 % to its full edge, holds, then shrinks by half as it thins.
                float grow = Smooth(math.saturate(t / 0.25f));
                float shrink = 1f - 0.5f * Smooth(math.saturate((t - 0.6f) / 0.4f));
                // Bursting smoke keeps swelling over its life.
                float swell = 1f + (BurstSwell - 1f) * Burst[i] * math.saturate(t * 1.5f);
                float edge = math.lerp(0.4f, 1f, grow) * shrink * swell * Size[i];
                float alpha = Opacity * (1f - Smooth(math.saturate((t - FadeStart) / fadeSpan)));

                float3 p = Position[i];
                if (Grid > 0.001f)
                    p = math.round(p / Grid) * Grid;
                Matrices[i] = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };

                float3 c;
                if (age < HotTime)
                {
                    // Fire: bright and nearly solid, cooling to smoke.
                    float k = age / hotTime;
                    c = math.lerp(HotColor.xyz, SmokeColor.xyz, k);
                    alpha = math.lerp(math.max(alpha, 0.85f), alpha, k);
                }
                else
                    c = math.lerp(SmokeColor.xyz, FadeColor.xyz, math.saturate(t));

                Colors[i] = new Vector4(c.x, c.y, c.z, alpha);
            }

            Count[0] = count;
        }

        /// <summary>Mathf.SmoothStep(0, 1, t) for t in 0..1.</summary>
        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
