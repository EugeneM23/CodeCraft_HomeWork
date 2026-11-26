using Game.Horde;

namespace Game.AIKit.Adapters
{
    /// <summary>What a dead horde monster leaves where it fell.</summary>
    public static class HordeCorpseUseCase
    {
        /// <summary>
        /// Whether a whole corpse lies where the monster died. Not one popped under the tank's hull (crushed): its blood
        /// comes from under the tracks instead. A shell's direct hit (torn) leaves one only while the torn body throws no
        /// chunks (<paramref name="tornChunks"/> off, VoxelSpray.TornChunks), or nothing of it would be left (the user,
        /// 2026-11-25: «оставь труп зомби после смерти»).
        /// </summary>
        public static bool LeavesCorpse(HordeDeathCause cause, bool torn, bool tornChunks) =>
            cause != HordeDeathCause.Crushed && (!torn || !tornChunks);
    }
}
