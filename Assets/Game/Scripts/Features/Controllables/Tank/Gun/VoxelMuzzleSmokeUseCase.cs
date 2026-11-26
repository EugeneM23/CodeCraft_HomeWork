using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where the cannon's voxel smoke goes (TankVoxelMuzzleSmokeBehaviour): how long the jet is and where a wall cuts it,
    /// where each cube of a shot sits in the jet's spindle or its mushroom cap and how it bursts, the wisp leaking after,
    /// and which slot a new cube takes. Stateless: the cubes' arrays belong to the behaviour, the step is a Burst job.
    /// </summary>
    public static class VoxelMuzzleSmokeUseCase
    {
        /// <summary>A shot's cube: its place in the jet, its velocity after, life, size, jet phase and burst.</summary>
        public struct JetCube
        {
            public Vector3 Local;
            public Vector3 Velocity;
            public float Life;
            public float Size;
            public float Extend;
            public float Burst;
        }

        /// <summary>The jet's length and cap radius from the settings.</summary>
        public static float JetLength(VoxelMuzzleSmokeSettings s) => Mathf.Max(0.1f, s.JetLength);

        public static float TipRadius(VoxelMuzzleSmokeSettings s) => Mathf.Max(0.01f, s.RadiusEnd);

        /// <summary>How far ahead to look for a wall: the jet and most of its cap.</summary>
        public static float ReachProbe(float length, float tipRadius) => length + tipRadius * 0.6f;

        /// <summary>A wall <paramref name="reach"/> ahead: the jet ends short of it, the cap bursting against it.</summary>
        public static float ShortenToWall(float length, float tipRadius, float reach) =>
            Mathf.Max(0.3f, Mathf.Min(length, reach - tipRadius * 0.6f));

        /// <summary>
        /// One cube of a shot: in the mushroom's cap (a ball round the far end, flattened along the barrel, bursting out
        /// across the axis, the brim rolling back), or in the spindle (more cubes further out, its radius swelling late).
        /// The far end arrives last, bursts most, and the cube keeps going on along the jet and out from its axis.
        /// </summary>
        public static JetCube MakeJetCube(VoxelMuzzleSmokeSettings s, float length, float tipRadius, Vector3 forward,
            Vector3 right, Vector3 up)
        {
            float along; // 0 at the muzzle, 1 at the far end.
            Vector3 local;
            Vector3 outward; // Where it bursts to.
            if (Random.value < s.TipShare)
            {
                Vector3 ball = Random.insideUnitSphere * tipRadius;
                float axial = Vector3.Dot(ball, forward);
                Vector3 across = ball - forward * axial;
                local = forward * (length - tipRadius * 0.3f + axial * s.CapFlatten) + across;
                along = 1f;
                Vector3 side = across.sqrMagnitude > 1e-6f ? across.normalized
                    : (right * Random.Range(-1f, 1f) + up * Random.Range(-1f, 1f)).normalized;
                // Out at the rim most (the cap's edge rolls), less in the middle.
                float rim = Mathf.Clamp01(across.magnitude / tipRadius);
                outward = (side * (1f - s.CapCurl * rim) - forward * (s.CapCurl * rim)).normalized;
            }
            else
            {
                along = Mathf.Pow(Random.value, 1f / (1f + Mathf.Max(0f, s.DensityToEnd)));
                float radius = Mathf.Lerp(s.RadiusMuzzle, tipRadius, Mathf.Pow(along, Mathf.Max(0.1f, s.Taper)));
                Vector2 disc = Random.insideUnitCircle * radius;
                local = forward * (length * along) + right * disc.x + up * disc.y;
                Vector3 off = right * disc.x + up * disc.y;
                outward = off.sqrMagnitude > 1e-6f ? off.normalized : Random.onUnitSphere;
            }

            float size = Mathf.Lerp(s.SizeMuzzle, s.SizeEnd, along) * Random.Range(0.75f, 1.25f);
            float extend = Mathf.Max(0.02f, s.ExtendTime * Mathf.Lerp(0.25f, 1f, along) * Random.Range(0.85f, 1.15f));
            Vector3 radial = local - forward * Vector3.Dot(local, forward);
            Vector3 residual = (forward + radial.normalized * 0.6f).normalized * (s.ResidualSpeed * Random.Range(0.5f, 1.5f));

            // The burst: out from the axis (from the blob's centre at the end) and up, strongest at the end.
            float burst = Mathf.Lerp(s.BurstAtMuzzle, 1f, Mathf.Pow(along, Mathf.Max(0f, s.BurstGrowth)));
            Vector3 burstDir = (outward * (1f - s.BurstUp) + Vector3.up * s.BurstUp).normalized;
            residual += burstDir * (s.Burst * burst * Random.Range(0.5f, 1.3f));

            return new JetCube
            {
                Local = local, Velocity = residual, Life = s.Lifetime * Random.Range(0.6f, 1f), Size = size, Extend = extend,
                Burst = burst
            };
        }

        /// <summary>
        /// Wisp cubes owed for <paramref name="deltaTime"/> (for TimerUseCase.TakeWhole): it thins as <paramref name="wispLeft"/> runs out.
        /// </summary>
        public static float WispOwed(float wispLeft, float wispTime, float wispRate, float deltaTime) =>
            wispRate * (wispLeft / wispTime) * deltaTime;

        /// <summary>One small cube leaking from the barrel: along it and up, a little scattered.</summary>
        public static void WispCube(VoxelMuzzleSmokeSettings s, Vector3 forward, out Vector3 velocity, out float life, out float size)
        {
            velocity = forward * Random.Range(0.3f, 0.9f) + Vector3.up * Random.Range(0.2f, 0.6f) + Random.insideUnitSphere * 0.15f;
            life = s.Lifetime * Random.Range(0.4f, 0.7f);
            size = s.WispSize * Random.Range(0.7f, 1.3f);
        }

        /// <summary>A cube lives a twentieth of a second at least.</summary>
        public static float ClampLife(float life) => Mathf.Max(0.05f, life);
    }
}
