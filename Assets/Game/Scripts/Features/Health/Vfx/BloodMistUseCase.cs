using UnityEngine;

namespace Game
{
    /// <summary>
    /// The blood mist cloud (the user, 2026-11-25: like the cannon's smoke): puffs of see-through cubes out of a hit or a
    /// death, braking hard, settling slowly, swelling and thinning away. Everything it needs comes in: the cubes
    /// (<see cref="BloodMistCubes"/>, owned by BloodMistView) and the numbers (<see cref="DeathFxConfig"/>).
    /// </summary>
    public static class BloodMistUseCase
    {
        /// <summary>How much a puff leans on its way (the rest is all round).</summary>
        private const float AIM_SHARE = 0.6f;

        /// <summary>A cube's edge from 40 % of its full size swells to all of it over the first fifth of its life.</summary>
        private const float GROW_TIME = 0.2f;

        /// <summary>It shrinks by half over the last 40 % of its life, and thins from 35 % of it.</summary>
        private const float SHRINK_FROM = 0.6f;
        private const float FADE_FROM = 0.35f;

        /// <summary>
        /// A puff of <c>config.mistCubes × amount</c> cubes at <paramref name="at"/>, leaning along
        /// <paramref name="direction"/> (zero: up). Returns how many were put in (0 with the mist off).
        /// </summary>
        public static int Puff(BloodMistCubes cubes, Vector3 at, Vector3 direction, float amount, DeathFxConfig config)
        {
            if (cubes == null || config == null || !config.mistOn)
                return 0;
            int count = Mathf.RoundToInt(config.mistCubes * amount);
            Vector3 aim = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            for (int k = 0; k < count; k++)
            {
                int i = cubes.Count < cubes.Capacity ? cubes.Count++ : Random.Range(0, cubes.Capacity);
                Vector3 heading = (aim * AIM_SHARE + Random.insideUnitSphere).normalized;
                cubes.Position[i] = at + Random.insideUnitSphere * config.mistRadius;
                cubes.Velocity[i] = heading * (config.mistSpeed * Random.Range(0.3f, 1f)) + Vector3.up * Random.Range(0f, 0.6f);
                cubes.Age[i] = 0f;
                cubes.Life[i] = config.mistLife * Random.Range(0.6f, 1.15f);
                cubes.Size[i] = config.mistSize * Random.Range(0.6f, 1.3f);
            }

            return Mathf.Max(0, count);
        }

        /// <summary>
        /// The cubes a frame on: aged, the ones past their life taken out (the last moves into the gap), the rest braked
        /// by the air (<c>mistDrag</c>), drifting by <c>mistSettle</c> and moved.
        /// </summary>
        public static void Step(BloodMistCubes cubes, float deltaTime, DeathFxConfig config)
        {
            if (cubes == null || config == null || deltaTime <= 0f)
                return;
            // The air's brake: the speed eases to nothing with time constant 1 / drag (SpringUseCase.SmoothFactor).
            float damp = config.mistDrag > 0f ? 1f - SpringUseCase.SmoothFactor(deltaTime, 1f / config.mistDrag) : 1f;
            var drift = new Vector3(0f, config.mistSettle * deltaTime, 0f);
            for (int i = 0; i < cubes.Count; i++)
            {
                cubes.Age[i] += deltaTime;
                if (cubes.Age[i] >= cubes.Life[i])
                {
                    int last = --cubes.Count;
                    cubes.Position[i] = cubes.Position[last];
                    cubes.Velocity[i] = cubes.Velocity[last];
                    cubes.Age[i] = cubes.Age[last];
                    cubes.Life[i] = cubes.Life[last];
                    cubes.Size[i] = cubes.Size[last];
                    i--;
                    continue;
                }

                cubes.Velocity[i] = cubes.Velocity[i] * damp + drift;
                cubes.Position[i] += cubes.Velocity[i] * deltaTime;
            }
        }

        /// <summary>A cube's edge at <paramref name="t"/> of its life (0..1) whose full edge is <paramref name="size"/>.</summary>
        public static float Edge(float t, float size)
        {
            float grow = Mathf.SmoothStep(0f, 1f, t / GROW_TIME);
            float shrink = 1f - 0.5f * Mathf.SmoothStep(0f, 1f, (t - SHRINK_FROM) / (1f - SHRINK_FROM));
            return Mathf.Lerp(0.4f, 1f, grow) * shrink * size;
        }

        /// <summary>A cube's opacity at <paramref name="t"/> of its life (0..1): full, then thinning to none.</summary>
        public static float Alpha(float t, float opacity) =>
            opacity * (1f - Mathf.SmoothStep(0f, 1f, (t - FADE_FROM) / (1f - FADE_FROM)));

        /// <summary><paramref name="p"/> snapped to a <paramref name="grid"/> (m; 0 or less: as it is), the voxel look.</summary>
        public static Vector3 Snap(Vector3 p, float grid) => grid > 0.001f
            ? new Vector3(Mathf.Round(p.x / grid) * grid, Mathf.Round(p.y / grid) * grid, Mathf.Round(p.z / grid) * grid)
            : p;

        /// <summary>The draw of cube <paramref name="i"/>: its matrix and its colour with opacity in w.</summary>
        public static void Look(BloodMistCubes cubes, int i, DeathFxConfig config, out Matrix4x4 matrix, out Vector4 colour)
        {
            float t = cubes.Age[i] / cubes.Life[i];
            float edge = Edge(t, cubes.Size[i]);
            Vector3 p = Snap(cubes.Position[i], config.mistGrid);
            Color c = Color.Lerp(config.mistColour, config.mistFadeColour, t);
            matrix = new Matrix4x4 { m00 = edge, m11 = edge, m22 = edge, m03 = p.x, m13 = p.y, m23 = p.z, m33 = 1f };
            colour = new Vector4(c.r, c.g, c.b, Alpha(t, config.mistOpacity));
        }
    }
}
