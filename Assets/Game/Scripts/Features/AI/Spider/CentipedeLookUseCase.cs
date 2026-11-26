using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The look of <see cref="CentipedeBoss"/> (the user: repulsive, as the roach): domes of boxes, the greasy shine in
    /// blotches, the twitching feelers.
    /// </summary>
    public static class CentipedeLookUseCase
    {
        public const int GREASE_SIZE = 32;   // px, the grease map's side

        // A dome of boxes (the roach's recipe): four layers, each narrower and shorter than the one under it.
        private static readonly float[] DOME_WIDTH = { 1f, 0.86f, 0.64f, 0.36f };
        private static readonly float[] DOME_HEIGHT = { 0.48f, 0.24f, 0.17f, 0.11f };
        private static readonly float[] DOME_DEPTH = { 1f, 0.97f, 0.92f, 0.84f };

        public static int DomeLayers => DOME_WIDTH.Length;

        /// <summary>
        /// Layer <paramref name="layer"/> of a dome: its box's middle and size; <paramref name="y"/> (from the dome's
        /// bottom) is moved up to the next layer's bottom.
        /// </summary>
        public static void DomeLayer(int layer, float z, float width, float height, float depth, ref float y, out Vector3 at, out Vector3 size)
        {
            float h = height * DOME_HEIGHT[layer];
            at = new Vector3(0f, y + h * 0.5f, z);
            size = new Vector3(width * DOME_WIDTH[layer], h, depth * DOME_DEPTH[layer]);
            y += h;
        }

        /// <summary>
        /// Greasy shine in blotches: the smoothness (alpha) of the grease map's pixel, from a noise, so each face has wet
        /// smears and dull skin rather than an even plastic gloss.
        /// </summary>
        public static float GreaseAlpha(int x, int y)
        {
            float n = Mathf.PerlinNoise(x * 0.17f + 5.3f, y * 0.17f + 1.7f) * 0.7f + Mathf.PerlinNoise(x * 0.43f, y * 0.43f + 9f) * 0.3f;
            float wet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 0.6f, n));
            return Mathf.Lerp(0.45f, 1f, wet);
        }

        /// <summary>
        /// Feelers in two joints (the user: they must twitch): a base swinging slowly, a tip flicking nervously - sudden
        /// flicks on top of a quick tremble. The turns of the feeler on <paramref name="side"/> (-1, 1) at time <paramref name="t"/>.
        /// </summary>
        public static void FeelerTurns(float t, float side, out Quaternion root, out Quaternion tip)
        {
            float seed = side > 0f ? 11.3f : 3.7f;
            float yaw = 28f * side + (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f) * 50f;
            float pitch = -12f + (Mathf.PerlinNoise(seed, t * 1.1f) - 0.5f) * 40f;
            root = Quaternion.Euler(pitch, yaw, 0f);
            float flick = Mathf.PerlinNoise(t * 4.5f, seed * 2f) > 0.68f ? Mathf.Sin(t * 40f + seed) * 35f : 0f;
            tip = Quaternion.Euler(Mathf.Sin(t * 9f + seed) * 8f + flick, (Mathf.PerlinNoise(t * 3f, seed + 5f) - 0.5f) * 60f, 0f);
        }
    }
}
