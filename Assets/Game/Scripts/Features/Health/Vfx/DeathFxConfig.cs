using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The numbers of a monster's death and of the shots that kill it, as the user tuned them on the shooting range
    /// (2026-11-25): the HE hit's blood fan, the ricochet skill's reach, the shell's smoke and its reach over creatures,
    /// the blood mist cloud. One asset at <c>Assets/Game/Resources/DeathFxConfig.asset</c>; without it the
    /// code defaults apply. The debug panel's «Враги» tab changes the loaded asset live (GoreDebugCommands).
    /// </summary>
    [CreateAssetMenu(fileName = "DeathFxConfig", menuName = "Game/Combat/Death FX Config")]
    public sealed class DeathFxConfig : ScriptableObject
    {
        public const string RESOURCE_PATH = "DeathFxConfig";

        [Header("HE hit on a monster (ShellHitSparksUseCase.EmitFlesh)")]
        [Tooltip("The blood flies on along the shot, away from the tank; off: back at the tank as it once did.")]
        public bool fleshAway = true;

        [Tooltip("How wide the blood fan opens when it flies away (0 a jet, 1 wide; it was 0.9 back at the tank).")]
        public float fleshAwaySpread = 0.6f;

        [Tooltip("How much the fan rises: its way is (out + up × this); it was 0.35.")]
        public float fleshUp = 1.4f;

        [Header("Ricochet skill (ShellBounceUseCase)")]
        [Tooltip("The skill works for the machine gun too: a bullet turns off the monster it struck to the next one.")]
        public bool ricochetMachineGun = true;

        [Tooltip("With no enemy in reach the bounce flies off to a random side; off: it does not happen.")]
        public bool ricochetRandomWhenAlone = true;

        [Header("Shell blast (ExplosionUseCase)")]
        [Tooltip("The blast effect's smoke only where the shell struck the ground (not a monster, not a wall).")]
        public bool smokeOnlyOnGround = true;

        [Tooltip("How much a struck surface must face up (y of its normal) to count as ground.")]
        [Range(0f, 1f)] public float groundNormalY = 0.6f;

        [Tooltip("Share of the blast's area in which creatures are hit: 0.5 is half the area (the radius × 0.71).")]
        [Range(0.05f, 1f)] public float creatureArea = 0.5f;

        [Header("Blood mist cloud (BloodMistView, PuffCloudUseCase)")]
        public bool mistOn = true;

        [Tooltip("The cloud's cubes: how many, how big, how long, how clear, how fast, how they settle and their colours.")]
        public PuffLook mist = new()
        {
            cubes = 19, size = 1f, life = 1.09f, opacity = 0.078f, speed = 3.5f, radius = 0.25f, drag = 3f, settle = -0.2f,
            grid = 0.08f, colour = new Color(0.32f, 0.015f, 0.015f, 1f), fadeColour = new Color(0.18f, 0.01f, 0.01f, 1f)
        };

        [Header("Bits of meat (MeatChunksView, MeatChunkUseCase)")]
        [Tooltip("Blood-coloured physics cubes instead of the drops a death and an HE hit throw up and to the sides.")]
        public MeatLook meat = new();

        private static DeathFxConfig s_default;

        /// <summary>The asset from Resources, or one made with the code defaults.</summary>
        public static DeathFxConfig Load()
        {
            DeathFxConfig config = Resources.Load<DeathFxConfig>(RESOURCE_PATH);
            if (config != null)
                return config;

            if (s_default == null)
            {
                s_default = CreateInstance<DeathFxConfig>();
                s_default.name = "DeathFxConfig (defaults)";
                s_default.hideFlags = HideFlags.DontSave;
            }

            return s_default;
        }
    }
}
