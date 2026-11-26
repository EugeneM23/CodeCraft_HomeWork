using Unity.Mathematics;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// Blood soaked into the ground (the user: it becomes part of the ground for good, the tracks spread and mix it, it
    /// never goes). A few shades, each in <see cref="LEVELS"/> steps from fresh to churned: every time the tracks churn it,
    /// it goes a step toward the earth's brown, and the last step stays a visible red-brown. So the ground takes at most
    /// <see cref="SHADES"/> x <see cref="LEVELS"/> palette slots for blood, however much is spilled.
    /// </summary>
    public static class VoxelBlood
    {
        /// <summary>Three shades of red blood, then three of the cockroaches' yellowish slime (<see cref="SLIME"/>).</summary>
        public const int SHADES = 6;

        /// <summary>The first slime shade: the cockroaches' goo soaks in as voxels too, not as tiles (the user).</summary>
        public const int SLIME = 3;
        public const int LEVELS = 4;

        /// <summary>
        /// How a landed drop's stain is drawn (VoxelWorld.SoakBlood), tuned on the debug panel's «Враги» tab. The user,
        /// 2026-11-25: twice as big, and no two stains alike.
        /// </summary>
        public static float StainScale = 2f;

        /// <summary>Each stain's size is scaled by a random factor within 1 ± this.</summary>
        public static float StainJitter = 0.45f;

        /// <summary>Most extra blots round a stain (0..this, random): a ragged edge, an oval, a spatter.</summary>
        public static int StainBlots = 3;

        /// <summary>How far out (stain radii) the blots lie, at most.</summary>
        public static float StainBlotReach = 1.8f;

        /// <summary>Share of a stain's voxels that take the blood, lowest and highest: one stain solid, another speckled.</summary>
        public static float StainSolidMin = 0.6f;
        public static float StainSolidMax = 0.95f;

        /// <summary>Share of the way to <see cref="Earth"/> each churned step goes: the last step is 45 % earth.</summary>
        private const float DILUTE_STEP = 0.15f;

        /// <summary>
        /// Fresh blood soaked in, very dark red (sRGB; the user, 2026-11-25: «багрово тёмное», then «темнее, слишком фиолетовая»: no blue):
        /// wet, as the alpha says (see MeshVoxelizer.WithWetness). Was 0.27/0.018/0.014, 0.19/0.012/0.009, 0.12/0.007/0.006.
        /// </summary>
        private static readonly Color[] Fresh =
        {
            new(0.16f, 0.008f, 0.008f), new(0.105f, 0.005f, 0.005f), new(0.065f, 0.003f, 0.003f),
            // Slime: a dark yellowish ochre, about as dark as the blood so it does not stand out.
            new(0.36f, 0.31f, 0.07f), new(0.27f, 0.23f, 0.05f), new(0.19f, 0.16f, 0.035f)
        };

        /// <summary>The earth it mixes toward (dark: churned blood reads as dark red-brown, not as pink).</summary>
        private static readonly Color Earth = new(0.25f, 0.15f, 0.08f);

        /// <summary>
        /// The earth red blood mixes toward: <see cref="Earth"/> with less green, so even the darkest shade fully churned
        /// keeps red over 2.2x its green and still reads as blood (<see cref="IsRed"/>; with Earth it was ~2.1x, and a shot
        /// cleaned it off the tank). The red is Earth's, so how dark each step is does not change. Slime keeps Earth: it
        /// needs the green to stay yellowish.
        /// </summary>
        private static readonly Color BloodEarth = new(0.25f, 0.13f, 0.08f);

        private static readonly Color32[] s_colours = Build();

        private static Color32[] Build()
        {
            var colours = new Color32[SHADES * LEVELS];
            for (int s = 0; s < SHADES; s++)
            for (int l = 0; l < LEVELS; l++)
            {
                Color c = Color.Lerp(Fresh[s], s < SLIME ? BloodEarth : Earth, l * DILUTE_STEP);
                // Wet when fresh, drier as it is churned in.
                colours[s * LEVELS + l] = MeshVoxelizer.WithWetness(c, Mathf.Lerp(0.4f, 0.15f, l / (LEVELS - 1f)));
            }

            return colours;
        }

        /// <summary>The colour of blood of a shade at a step of churning (0 fresh .. LEVELS - 1).</summary>
        public static Color32 Colour(int shade, int level) =>
            s_colours[math.clamp(shade, 0, SHADES - 1) * LEVELS + math.clamp(level, 0, LEVELS - 1)];

        /// <summary>
        /// Whether a drop of this colour is blood (it soaks into the ground) rather than acid, skin or anything else that
        /// lies as it is: clearly red, not bright.
        /// </summary>
        public static bool IsBlood(float4 color) => IsRed(color) || IsSlime(color);

        public static bool IsBlood(Color32 color) => IsBlood(new float4(color.r, color.g, color.b, 255f) / 255f);

        private static bool IsRed(float4 color) =>
            color.x > 0.04f && color.x > color.y * 2.2f && color.x > color.z * 2.2f && color.x < 0.85f;

        /// <summary>The cockroaches' goo: yellowish (red and green close, little blue), not bright.</summary>
        private static bool IsSlime(float4 color) =>
            color.x > 0.08f && color.x < 0.8f && color.y > color.x * 0.7f && color.y < color.x * 1.05f && color.z < color.y * 0.5f;

        /// <summary>The shade a drop of this colour soaks in as: its kind (blood or slime), then how dark it is.</summary>
        public static int ShadeOf(float4 color) => IsSlime(color)
            ? SLIME + (color.x > 0.4f ? 0 : color.x > 0.28f ? 1 : 2)
            : color.x > 0.3f ? 0 : color.x > 0.2f ? 1 : 2;
    }
}
