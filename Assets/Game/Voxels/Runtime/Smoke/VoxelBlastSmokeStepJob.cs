using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Game.Voxels
{
    /// <summary>
    /// One frame of an air bomb's mushroom cloud (Game.VoxelBlastSmoke): ages the cubes, drops the dead ones (the last
    /// cube takes its place), and puts every cube at its place in the shape plus its own offset. The shape: a cap that
    /// rolls as a ring, a stem drawn up into it, a skirt that runs out over the ground (see VoxelBlastSmoke).
    /// Was C# in Update: 1.2 ms a frame with an air strike's clouds up (perf-check 2026-11-22).
    /// </summary>
    [BurstCompile]
    public struct VoxelBlastSmokeStepJob : IJob
    {
        public const byte ROLE_CAP = 0;
        public const byte ROLE_STEM = 1;

        // The blast's cloud.
        public float3 Origin;
        public float Radius;
        public float Height;
        public float CapWidth;
        public float StemWidth;
        public float SkirtReach;
        public float Rise;
        public float2 Drift;
        public float2 Tilt;
        public float4 Waves; // cap wave: amplitude, phase; skirt wave: amplitude, phase
        public int Lobes;

        public float Time;
        public float DeltaTime;

        /// <summary>Live cubes, [0]; fewer after the step.</summary>
        public NativeArray<int> Count;

        public NativeArray<byte> Role;
        public NativeArray<float> Phi;
        public NativeArray<float> Theta;
        public NativeArray<float> Tube;
        public NativeArray<float> Spin;
        public NativeArray<float3> Lump;
        public NativeArray<float3> Offset;
        public NativeArray<float3> Velocity;
        public NativeArray<float3> Anchor;
        public NativeArray<float3> Position;
        public NativeArray<float> Age;
        public NativeArray<float> Life;
        public NativeArray<float> Size;
        public NativeArray<float> Edge;

        /// <summary>
        /// Runs it here, on the calling thread. From this assembly: Burst finds a job's entry point only where it is
        /// scheduled in an assembly that references Burst, and Game does not; called from there it ran as plain C#.
        /// </summary>
        public void RunNow() => this.Run();

        public void Execute()
        {
            float t = Time;
            float r = Radius;
            // The same for every cube this frame.
            float rise = 1f - math.exp(-t * Rise / 2.4f);
            float spread = 1f - math.exp(-t / 3.2f);
            float capHeight = 1.2f * Height * (r * (0.25f + 1.25f * rise) + 0.05f * r * t);
            float tubeR = r * (0.22f + 0.28f * spread) * math.lerp(1f, CapWidth, 0.5f);
            float3 wind = new float3(Drift.x, 0f, Drift.y) * (t * r * 0.05f) + new float3(Tilt.x, 0f, Tilt.y) * capHeight;
            float lumpScale = 0.5f + 0.9f * spread;
            float rollTurn = 3f * (1f - math.exp(-t / 5f));
            float run = 1f - math.exp(-t / 1.1f);
            float stemBase = r * (0.25f + 0.1f * spread) * StemWidth;
            float ringBase = r * (0.15f + 0.5f * spread) * CapWidth;

            int count = Count[0];
            for (int i = 0; i < count; i++)
            {
                Age[i] += DeltaTime;
                if (Age[i] >= Life[i])
                {
                    count--;
                    Move(count, i);
                    i--;
                    continue;
                }

                float life = Age[i] / Life[i];
                Edge[i] = Size[i] * math.lerp(0.7f, 3f, math.sqrt(math.saturate(life)));

                float3 lump = Lump[i] * lumpScale;
                float phi0 = Phi[i];
                float3 anchor;
                switch (Role[i])
                {
                    case ROLE_CAP:
                    {
                        float ring = ringBase * (1f + Waves.x * math.sin(phi0 * Lobes + Waves.y));
                        float roll = Theta[i] + Spin[i] * rollTurn;
                        float d = tubeR * Tube[i];
                        math.sincos(roll, out float sinRoll, out float cosRoll);
                        float across = ring - cosRoll * d;
                        float up = capHeight + sinRoll * d * 0.75f;
                        math.sincos(phi0 + 0.05f * t * Spin[i], out float s, out float c);
                        anchor = Origin + wind + new float3(c * across, up, s * across) + lump;
                        break;
                    }
                    case ROLE_STEM:
                    {
                        float h = Theta[i] + 0.04f * t * Spin[i];
                        h -= math.floor(h);
                        float width = stemBase * (1.15f - 0.45f * h) * Tube[i];
                        math.sincos(phi0 + 0.1f * t, out float s, out float c);
                        anchor = Origin + wind * h + new float3(c * width, h * capHeight * 0.9f + 0.2f, s * width) + lump;
                        break;
                    }
                    default:
                    {
                        float skirtWave = 1f + Waves.z * math.sin(phi0 * (Lobes + 1) + Waves.w);
                        float across = r * (0.35f + 1.65f * run * Tube[i] * SkirtReach * skirtWave);
                        float up = 0.3f + r * 0.4f * run * Theta[i] * (0.5f + 0.5f * Tube[i]);
                        math.sincos(phi0, out float s, out float c);
                        anchor = Origin + wind * 0.5f + new float3(c * across, up, s * across) + lump;
                        break;
                    }
                }

                Anchor[i] = anchor;
                Position[i] = anchor + Offset[i];
            }

            Count[0] = count;
        }

        private void Move(int from, int to)
        {
            Role[to] = Role[from];
            Phi[to] = Phi[from];
            Theta[to] = Theta[from];
            Tube[to] = Tube[from];
            Spin[to] = Spin[from];
            Lump[to] = Lump[from];
            Position[to] = Position[from];
            Offset[to] = Offset[from];
            Velocity[to] = Velocity[from];
            Anchor[to] = Anchor[from];
            Age[to] = Age[from];
            Life[to] = Life[from];
            Size[to] = Size[from];
            Edge[to] = Edge[from];
        }
    }
}
