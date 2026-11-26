using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels.Tests
{
    /// <summary>
    /// The functions the tank's exhaust and cannon smoke jobs take from PuffCloudUseCase give bit for bit what the jobs'
    /// own formulas gave before (copied here as they were), over many random cubes.
    /// </summary>
    public sealed class PuffCloudTankSmokeTests
    {
        private const int CASES = 2000;

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        [Test]
        public void Drift_WithKickAndRise_IsTheExhaustsStep()
        {
            var random = new Unity.Mathematics.Random(7u);
            for (int n = 0; n < CASES; n++)
            {
                float3 vel = random.NextFloat3(-5f, 5f), pos = random.NextFloat3(-50f, 50f), kick = random.NextFloat3(-0.1f, 0.1f);
                float damp = random.NextFloat(0.8f, 1f), rise = random.NextFloat(-0.05f, 0.05f), dt = random.NextFloat(0.001f, 0.05f);

                float3 v = vel * damp + kick;
                v.y += rise;
                float3 p = pos + v * dt;

                Vector3 nv = vel, np = pos;
                PuffCloudUseCase.Drift(ref np, ref nv, damp, kick, new Vector3(0f, rise, 0f), dt);
                Assert.That((Vector3)v == nv && (Vector3)p == np, Is.True, $"case {n}");
                Assert.That(nv.x, Is.EqualTo(v.x));
                Assert.That(np.y, Is.EqualTo(p.y));
            }
        }

        [Test]
        public void Drift_WithRiseOnly_IsTheCannonSmokesStep()
        {
            var random = new Unity.Mathematics.Random(11u);
            for (int n = 0; n < CASES; n++)
            {
                float3 vel = random.NextFloat3(-5f, 5f), pos = random.NextFloat3(-50f, 50f);
                float damp = random.NextFloat(0.8f, 1f), dt = random.NextFloat(0.001f, 0.05f);
                var rise = new float3(0f, random.NextFloat(-0.05f, 0.05f), 0f);

                float3 v = vel * damp + rise;
                float3 p = pos + v * dt;

                Vector3 nv = vel, np = pos;
                PuffCloudUseCase.Drift(ref np, ref nv, damp, Vector3.zero, rise, dt);
                Assert.That(nv.x, Is.EqualTo(v.x), $"case {n}");
                Assert.That(nv.y, Is.EqualTo(v.y), $"case {n}");
                Assert.That(np.z, Is.EqualTo(p.z), $"case {n}");
            }
        }

        [Test]
        public void Alpha_WithFadeStart_IsBothJobsFade()
        {
            var random = new Unity.Mathematics.Random(13u);
            for (int n = 0; n < CASES; n++)
            {
                float t = random.NextFloat(0f, 1f), opacity = random.NextFloat(0f, 1f), fadeStart = random.NextFloat(0f, 1.2f);
                float fadeSpan = math.max(0.01f, 1f - fadeStart);
                float exhaust = opacity * (1f - math.smoothstep(0f, 1f, math.saturate((t - fadeStart) / fadeSpan)));
                float cannon = opacity * (1f - Smooth(math.saturate((t - fadeStart) / fadeSpan)));
                float alpha = PuffCloudUseCase.Alpha(t, opacity, fadeStart);
                Assert.That(alpha, Is.EqualTo(exhaust), $"case {n}");
                Assert.That(alpha, Is.EqualTo(cannon), $"case {n}");
            }
        }

        [Test]
        public void Edge_WithGrowShrinkAndSwell_IsTheCannonSmokesEdge()
        {
            var random = new Unity.Mathematics.Random(17u);
            for (int n = 0; n < CASES; n++)
            {
                float t = random.NextFloat(0f, 1f), size = random.NextFloat(0.05f, 0.5f), swell = random.NextFloat(1f, 3f);
                float grow = Smooth(math.saturate(t / 0.25f));
                float shrink = 1f - 0.5f * Smooth(math.saturate((t - 0.6f) / 0.4f));
                float before = math.lerp(0.4f, 1f, grow) * shrink * swell * size;
                Assert.That(PuffCloudUseCase.Edge(t, size, 0.25f, 0.6f, 0.4f, swell), Is.EqualTo(before), $"case {n}");
            }
        }

        [Test]
        public void SnapAndCubeMatrix_AreTheJobsMatrix()
        {
            var random = new Unity.Mathematics.Random(19u);
            for (int n = 0; n < CASES; n++)
            {
                float3 p = random.NextFloat3(-50f, 50f);
                float grid = n % 3 == 0 ? 0f : random.NextFloat(0.05f, 0.2f);
                float edge = random.NextFloat(0.05f, 0.5f);
                float3 q = grid > 0.001f ? math.round(p / grid) * grid : p;
                var before = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = q.x, m13 = q.y, m23 = q.z, m33 = 1f };
                Assert.That(PuffCloudUseCase.CubeMatrix(PuffCloudUseCase.Snap(p, grid), edge), Is.EqualTo(before), $"case {n}");
            }
        }
    }
}
