namespace Game
{
    /// <summary>How the cannon's muzzle smokes: the pooled particle burst or the voxel smoke that replaces it.</summary>
    public static class TankMuzzleSmokeUseCase
    {
        /// <summary>
        /// Whether the pooled particle burst still comes at the muzzle on a shot: unless the voxel smoke's switches turn
        /// it off (Muzzle Smoke (voxel) → Particle Burst). No switches: it comes.
        /// </summary>
        public static bool UsesParticleBurst(VoxelMuzzleSmokeSettings switches) => switches == null || switches.ParticleBurst;
    }
}
