using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// The second half of a mushroom cloud's frame (Game.VoxelBlastSmoke), after shots and tanks have pushed the cubes:
    /// the push dies down and its hole heals, then each cube's matrix (snapped to the 10 cm grid) and colour for
    /// DrawMeshInstanced — fire for a moment, then greys that catch more light the higher they billow.
    /// </summary>
    [BurstCompile]
    public struct VoxelBlastSmokeDrawJob : IJob
    {
        public float3 Origin;
        public float Radius;
        public float DeltaTime;
        public float Drag;   // 1/s, how fast a push dies down
        public float Heal;   // 1/s, how fast its hole heals
        public float Grid;
        public float Clearer;
        public float4 Hot;
        public float4 Dark;
        public float4 Light;
        public int Count;

        [ReadOnly] public NativeArray<byte> Role;
        [ReadOnly] public NativeArray<float3> Anchor;
        [ReadOnly] public NativeArray<float> Age;
        [ReadOnly] public NativeArray<float> Life;
        [ReadOnly] public NativeArray<float> Edge;
        public NativeArray<float3> Position;
        public NativeArray<float3> Velocity;
        public NativeArray<float3> Offset;

        [WriteOnly] public NativeArray<Matrix4x4> Matrices;
        [WriteOnly] public NativeArray<Vector4> Colors;

        /// <summary>
        /// Runs it here, on the calling thread. From this assembly: Burst finds a job's entry point only where it is
        /// scheduled in an assembly that references Burst, and Game does not; called from there it ran as plain C#.
        /// </summary>
        public void RunNow() => this.Run();

        public void Execute()
        {
            float drag = math.exp(-Drag * DeltaTime);
            float heal = math.exp(-Heal * DeltaTime);
            float top = Origin.y + Radius * 2.9f;
            float range = math.max(top - Origin.y, 1e-3f);

            for (int i = 0; i < Count; i++)
            {
                float3 anchor = Anchor[i];
                float3 velocity = Velocity[i] * drag;
                float3 offset = (Position[i] - anchor + velocity * DeltaTime) * heal;
                float3 p = anchor + offset;
                Velocity[i] = velocity;
                Offset[i] = offset;
                Position[i] = p;

                float3 q = math.round(p / Grid) * Grid;
                float edge = Edge[i];
                Matrices[i] = new Matrix4x4
                {
                    m00 = edge, m11 = edge, m22 = edge, m03 = q.x, m13 = q.y, m23 = q.z, m33 = 1f
                };

                float age = Age[i];
                float life = age / Life[i];
                float3 c;
                float alpha;
                if (age < 0.25f)
                {
                    c = math.lerp(Hot.xyz, Dark.xyz, age / 0.25f);
                    alpha = 0.85f;
                }
                else
                {
                    float lit = math.saturate((q.y - Origin.y) / range);
                    c = math.lerp(Dark.xyz, Light.xyz, Smooth(0f, 1f, life * 0.7f + lit * 0.45f));
                    float body = (Role[i] == VoxelBlastSmokeStepJob.ROLE_CAP ? 0.29f : 0.32f) * Clearer;
                    alpha = body * (1f - Smooth(0.45f, 1f, life));
                }

                Colors[i] = new Vector4(c.x, c.y, c.z, alpha);
            }
        }

        /// <summary>Mathf.SmoothStep: from..to by a smoothed, clamped t.</summary>
        private static float Smooth(float from, float to, float t)
        {
            t = math.saturate(t);
            t = -2f * t * t * t + 3f * t * t;
            return to * t + from * (1f - t);
        }
    }
}
