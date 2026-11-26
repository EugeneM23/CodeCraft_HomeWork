using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// One frame of a tank's exhaust cubes (Game.VoxelExhaustCloud), after hulls and walls have pushed them: ages them
    /// and drops the dead ones (the last cube takes the slot), slows, rises and shakes the rest, then each cube's
    /// matrix (snapped to the grid) and colour. Was C# in the cloud's Tick: ~0.2 ms a frame for four tanks under the
    /// stress load (perf-150, 2026-11-23).
    /// </summary>
    [BurstCompile]
    public struct VoxelExhaustStepJob : IJob
    {
        private const float KICK_EDGE = 0.7745967f; // sqrt(3/5)

        public float DeltaTime;
        public float Damp;      // velocity kept this frame
        public float Rise;      // added to the velocity's y this frame
        public float Noise;     // the turbulence's step this frame (a random kick within this radius)
        public float Grid;
        public float Grow;
        public float FadeStart;
        public float Opacity;
        public float4 DarkColor;
        public float4 LightColor;
        public uint Seed;

        /// <summary>Live cubes, [0]; fewer after the step.</summary>
        public NativeArray<int> Count;

        public NativeArray<float3> Position;
        public NativeArray<float3> Velocity;
        public NativeArray<float> Age;
        public NativeArray<float> Life;
        public NativeArray<float> Size;
        public NativeArray<float> Alpha;
        public NativeArray<float> Shade;

        [WriteOnly] public NativeArray<Matrix4x4> Matrices;
        [WriteOnly] public NativeArray<Vector4> Colors;

        /// <summary>
        /// Runs it here, on the calling thread. From this assembly: Burst finds a job's entry point only where it is
        /// scheduled in an assembly that references Burst, and Game does not; called from there it ran as plain C#.
        /// </summary>
        public void RunNow() => this.Run();

        public void Execute()
        {
            var random = new Unity.Mathematics.Random(Seed == 0 ? 1u : Seed);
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
                    Alpha[i] = Alpha[count];
                    Shade[i] = Shade[count];
                    i--;
                    continue;
                }

                // A random kick: was Random.insideUnitSphere * Noise (a ball). A cube of the same variance per axis
                // (half edge sqrt(3/5) of the radius) shakes the smoke the same and needs no root or turn.
                float3 kick = (random.NextFloat3() * 2f - 1f) * (Noise * KICK_EDGE);
                Vector3 v = Velocity[i];
                Vector3 p = Position[i];
                PuffCloudUseCase.Drift(ref p, ref v, Damp, kick, new Vector3(0f, Rise, 0f), DeltaTime);
                Velocity[i] = v;
                Position[i] = p;

                float t = Age[i] / Life[i];
                // Swells fast at first, like the particles' size curve.
                float swell = 1f + (Grow - 1f) * (1f - (1f - t) * (1f - t));
                float edge = Size[i] * swell;
                float alpha = PuffCloudUseCase.Alpha(t, Alpha[i] * Opacity, FadeStart);
                Matrices[i] = PuffCloudUseCase.CubeMatrix(PuffCloudUseCase.Snap(p, Grid), edge);

                float4 c = math.lerp(DarkColor, LightColor, Shade[i]);
                Colors[i] = new Vector4(c.x, c.y, c.z, math.saturate(alpha));
            }

            Count[0] = count;
        }
    }
}
