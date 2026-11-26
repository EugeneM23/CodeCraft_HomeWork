using UnityEngine;

namespace Game
{
    /// <summary>
    /// What every pooled voxel effect does the same way (blood, exhaust, track clumps, muzzle smoke and fire, sparks):
    /// which slot of a fixed pool a new cube takes, how a flash of light fades, and how a
    /// spark is drawn. Stateless: pools and counts belong to the effect and come in by ref.
    /// </summary>
    public static class VfxUseCase
    {
        /// <summary>
        /// The slot a new particle takes in a pool of <paramref name="capacity"/>: the next free one, or a random old one
        /// when the pool is full.
        /// </summary>
        public static int TakeSlot(ref int count, int capacity) => count < capacity ? count++ : Random.Range(0, capacity);

        /// <summary>A flash fading from <paramref name="peak"/> to nothing over <paramref name="life"/>, quadratically.</summary>
        public static float FadeQuadratic(float peak, float age, float life)
        {
            float f = 1f - Mathf.Clamp01(age / life);
            return peak * f * f;
        }

        /// <summary>
        /// A spark drawn at <paramref name="t"/> of its life: stretched along its flight by <paramref name="stretch"/> per
        /// m/s (a streak, not a dot), thinning, white-hot to yellow to orange-red, <paramref name="brightness"/> times
        /// bright at birth (enough to bloom) and 3 at the end.
        /// </summary>
        public static void Streak(Vector3 position, Vector3 velocity, float size, float t, float stretch, float brightness,
            out Matrix4x4 matrix, out Vector4 colour)
        {
            float speed = velocity.magnitude;
            float length = size + speed * stretch;
            Quaternion look = speed > 0.01f ? Quaternion.LookRotation(velocity / speed) : Quaternion.identity;
            float width = size * (1f - 0.5f * t);
            matrix = Matrix4x4.TRS(position, look, new Vector3(width, width, length));
            Color hot = Color.Lerp(new Color(1f, 0.95f, 0.75f), new Color(1f, 0.55f, 0.12f), Mathf.Clamp01(t * 1.6f));
            Color c = Color.Lerp(hot, new Color(0.9f, 0.18f, 0.04f), Mathf.Clamp01(t * 2f - 1f)) * Mathf.Lerp(brightness, 3f, t);
            colour = new Vector4(c.r, c.g, c.b, 1f);
        }
    }
}
