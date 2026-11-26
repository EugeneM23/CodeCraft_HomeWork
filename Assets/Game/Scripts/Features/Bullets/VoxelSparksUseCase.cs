using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the voxel sparks off a hit (VoxelSparks): where they fly (round the ricochet, off the surface), how
    /// fast, how long and how thick for a shot's power, how they fall, and how bright and stretched they are drawn
    /// (VfxUseCase.Streak) and their flash fades (VfxUseCase.FadeQuadratic). Stateless: the
    /// pool's arrays belong to the component.
    /// </summary>
    public static class VoxelSparksUseCase
    {
        public const float GRAVITY = 14f;
        public const float DRAG = 1.2f;
        public const float FLASH_TIME = 0.07f;
        public const float FLASH_PEAK = 6f;

        /// <summary>Streak stretch per m/s and brightness at birth of a hit's spark.</summary>
        public const float STRETCH = 0.012f;
        public const float BRIGHTNESS = 9f;

        /// <summary>
        /// The surface's normal and the ricochet direction for a hit struck along <paramref name="direction"/> (either may
        /// be zero: straight up, straight back).
        /// </summary>
        public static void Ricochet(Vector3 normal, Vector3 direction, out Vector3 n, out Vector3 bounce)
        {
            n = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            Vector3 d = direction.sqrMagnitude > 1e-6f ? direction.normalized : -n;
            bounce = Vector3.Reflect(d, n);
        }

        /// <summary>Where the sparks start: just off the surface.</summary>
        public static Vector3 SprayPoint(Vector3 point, Vector3 n) => point + n * 0.03f;

        /// <summary>Where the flash lights: a little off the surface.</summary>
        public static Vector3 FlashPoint(Vector3 point, Vector3 n) => point + n * 0.25f;

        /// <summary>
        /// One spark: mostly along the ricochet, fanned wide (the glancing hit throws them on, the square one back out),
        /// never into the surface; faster, longer and thicker for <paramref name="power"/> above 1.
        /// </summary>
        public static void Spark(Vector3 bounce, Vector3 n, float power, out Vector3 velocity, out float life, out float size)
        {
            Vector3 heading = (bounce + Random.insideUnitSphere * 0.75f + n * 0.25f).normalized;
            if (Vector3.Dot(heading, n) < 0.05f)
                heading = (heading + n * 0.6f).normalized;
            velocity = heading * (Random.Range(5f, 17f) * power);
            life = Random.Range(0.18f, 0.55f) * power;
            size = Random.Range(0.025f, 0.05f) * Mathf.Sqrt(power);
        }

        /// <summary>A spark's frame: it slows a little and falls.</summary>
        public static void Fly(ref Vector3 position, ref Vector3 velocity, float damp, float deltaTime)
        {
            Vector3 v = velocity * damp;
            v.y -= GRAVITY * deltaTime;
            velocity = v;
            position += v * deltaTime;
        }
    }
}
