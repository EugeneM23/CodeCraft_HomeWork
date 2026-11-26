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

        [Header("Blood mist cloud (BloodMistView)")]
        public bool mistOn = true;

        [Tooltip("Cubes in a puff of amount 1.")]
        public int mistCubes = 19;

        [Tooltip("Edge (m) of a cube at its fullest.")]
        public float mistSize = 1f;

        [Tooltip("How long (s) a cube lives, about.")]
        public float mistLife = 1.09f;

        [Tooltip("0 not seen, 1 solid.")]
        [Range(0f, 1f)] public float mistOpacity = 0.078f;

        [Tooltip("Puff speed (m/s) out of the hit.")]
        public float mistSpeed = 3.5f;

        [Tooltip("How far round (m) the puff starts.")]
        public float mistRadius = 0.25f;

        [Tooltip("Air brake (1/s).")]
        public float mistDrag = 3f;

        [Tooltip("Steady drift (m/s²): below 0 it settles.")]
        public float mistSettle = -0.2f;

        [Tooltip("Cubes snap to this grid (m), as the muzzle smoke.")]
        public float mistGrid = 0.08f;

        public Color mistColour = new(0.32f, 0.015f, 0.015f, 1f);
        public Color mistFadeColour = new(0.18f, 0.01f, 0.01f, 1f);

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
