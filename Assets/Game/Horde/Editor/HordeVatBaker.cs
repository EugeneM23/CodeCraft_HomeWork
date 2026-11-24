using UnityEditor;
using UnityEngine;

namespace Game.Horde.EditorTools
{
    /// <summary>
    /// Tools/Horde/Bake Regax VAT and Bake Zombie VAT: the horde's skinned monsters baked by AI Kit's crowd baker
    /// (AIKit.Crowd.EditorTools.CrowdVatBaker) from their <see cref="HordeBakeProfile"/> assets in
    /// <c>Assets/Game/Horde/Art/</c> (also bakeable from Window > AI Kit > Crowd Bake). The Regax: SK_Rapax; the zombie:
    /// SM_Chr_Zombie_Male_01 of the PolygonApocalypse characters, its humanoid clips in <c>Assets/Game/Animations/Zombie</c>.
    /// Re-baking overwrites the assets in place (their GUIDs stay).
    /// </summary>
    public static class HordeVatBaker
    {
        public const string OUTPUT_FOLDER = "Assets/Game/Horde/Art";
        public const string CONFIG_PATH = OUTPUT_FOLDER + "/RegaxHordeArtConfig.asset";
        public const string ZOMBIE_CONFIG_PATH = OUTPUT_FOLDER + "/ZombieHordeArtConfig.asset";
        public const string REGAX_PROFILE = OUTPUT_FOLDER + "/RegaxHordeBakeProfile.asset";
        public const string ZOMBIE_PROFILE = OUTPUT_FOLDER + "/ZombieHordeBakeProfile.asset";

        [MenuItem("Tools/Horde/Bake Regax VAT")]
        public static void BakeRegaxFromMenu() => Debug.Log(Bake());

        [MenuItem("Tools/Horde/Bake Zombie VAT")]
        public static void BakeZombieFromMenu() => Debug.Log(BakeZombie());

        /// <summary>Bakes the Regax; returns a short report.</summary>
        public static string Bake() => BakeProfile(REGAX_PROFILE);

        /// <summary>Bakes the zombie (making its vivid atlas first if it is not there); returns a short report.</summary>
        public static string BakeZombie()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(ZombieAtlas.VIVID) == null)
                ZombieAtlas.Make();
            return BakeProfile(ZOMBIE_PROFILE);
        }

        private static string BakeProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<HordeBakeProfile>(path);
            return profile != null ? profile.Bake() : "HordeVatBaker: no profile " + path;
        }
    }
}
