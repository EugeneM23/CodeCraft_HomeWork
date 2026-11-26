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
        /// <summary>A cube swells to its full edge over this share of its life, and shrinks by half from SHRINK_FROM over SHRINK_SPAN.</summary>
        private const float GROW_TIME = 0.25f;
        private const float SHRINK_FROM = 0.6f;
        private const float SHRINK_SPAN = 0.4f;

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
                    Vector3 drifted = v;
                    Vector3 p = Position[i];
                    PuffCloudUseCase.Drift(ref p, ref drifted, Damp, Vector3.zero, Rise, DeltaTime);
                    Velocity[i] = drifted;
                    Position[i] = p;
                }

                float t = age / Life[i];
                // Swells from 40 % to its full edge, holds, then shrinks by half as it thins; bursting smoke keeps swelling.
                float swell = 1f + (BurstSwell - 1f) * Burst[i] * math.saturate(t * 1.5f);
                float edge = PuffCloudUseCase.Edge(t, Size[i], GROW_TIME, SHRINK_FROM, SHRINK_SPAN, swell);
                float alpha = PuffCloudUseCase.Alpha(t, Opacity, FadeStart);
                Matrices[i] = PuffCloudUseCase.CubeMatrix(PuffCloudUseCase.Snap(Position[i], Grid), edge);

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
    }
}
