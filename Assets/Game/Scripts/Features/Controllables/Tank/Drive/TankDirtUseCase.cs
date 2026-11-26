using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the mud caked onto the tank (TankDirtBehaviour): how a splash adds and wets it, a shot's jolt sheds
    /// it, it dries, and standing still it melts away; when a change is worth sending to the renderers; and the height
    /// range it is drawn over. Stateless: the dirt, wetness and time standing still belong to the behaviour.
    /// </summary>
    public static class TankDirtUseCase
    {
        /// <summary>Seconds fresh mud takes to dry.</summary>
        public const float DRY_TIME = 30f;

        /// <summary>Smallest change in dirt or wetness worth sending to the renderers.</summary>
        public const float EPSILON = 0.004f;

        /// <summary>Seconds standing still before the mud starts to melt.</summary>
        public const float MELT_DELAY = 2f;

        /// <summary>Seconds standing still that melt the dirtiest tank clean.</summary>
        public const float MELT_TIME = 45f;

        /// <summary>Slowest (m/s) the tank counts as moving.</summary>
        public const float STILL_SPEED = 0.3f;

        /// <summary>Slowest turn (rad/s) the tank counts as moving.</summary>
        public const float STILL_TURN = 0.15f;

        /// <summary>Adds <paramref name="amount"/> of dirt (1 = caked to the top) and wets it; nothing for none.</summary>
        public static void Splash(ref float dirt, ref float wet, float amount)
        {
            if (amount <= 0f)
                return;
            dirt = Mathf.Min(1f, dirt + amount);
            wet = 1f;
        }

        /// <summary>The dirt left after shedding a <paramref name="share"/> of it: 1 leaves the tank clean.</summary>
        public static float Shed(float dirt, float share) => dirt * (1f - Mathf.Clamp01(share));

        /// <summary>Wetness after drying for <paramref name="deltaTime"/>.</summary>
        public static float Dry(float wet, float deltaTime) => Mathf.Max(0f, wet - deltaTime / DRY_TIME);

        /// <summary>Whether the tank moves or turns enough to count as moving.</summary>
        public static bool IsMoving(Vector3 velocity, float yawRate) =>
            velocity.sqrMagnitude > STILL_SPEED * STILL_SPEED || Mathf.Abs(yawRate) > STILL_TURN;

        /// <summary>
        /// Standing still for <see cref="MELT_DELAY"/> seconds, the mud starts to drain off; moving again stops it at once.
        /// Returns the dirt left.
        /// </summary>
        public static float Melt(float dirt, ref float still, bool moving, float deltaTime)
        {
            if (dirt <= 0f)
                return dirt;
            still = moving ? 0f : still + deltaTime;
            return still > MELT_DELAY ? Mathf.Max(0f, dirt - deltaTime / MELT_TIME) : dirt;
        }

        /// <summary>Whether the dirt or wetness moved far enough from what the renderers have to send it again.</summary>
        public static bool WorthSending(float dirt, float wet, float sentDirt, float sentWet) =>
            Mathf.Abs(dirt - sentDirt) >= EPSILON || Mathf.Abs(wet - sentWet) >= EPSILON;

        /// <summary>Widens <paramref name="low"/>..<paramref name="high"/> by the heights of a mesh's box corners in the tank's space.</summary>
        public static void WidenHeights(Bounds bounds, Matrix4x4 frame, ref float low, ref float high)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float y = frame.MultiplyPoint3x4(corner).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
        }
    }
}
