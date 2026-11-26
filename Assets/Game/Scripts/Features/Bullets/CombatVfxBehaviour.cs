using UnityEngine;

namespace Game
{
    /// <summary>
    /// The level's shared fire effects: the hit sparks (<see cref="VoxelSparks"/>, GameContext key HitSparks) and the
    /// guns' muzzle fire (<see cref="VoxelMuzzleFire"/>, key MuzzleFire). Made with the context, so the first shot and
    /// the first hit cost nothing, and destroyed with it. Added by <see cref="GameContextInstaller"/>; whoever spawns
    /// sparks or fire takes the instance from the context and hands it on to the UseCases.
    /// </summary>
    public sealed class CombatVfxBehaviour : IGameContextDispose
    {
        /// <summary>Makes both and puts them into <paramref name="context"/>; this then owns them.</summary>
        public CombatVfxBehaviour(IGameContext context)
        {
            Sparks = VoxelSparks.Create();
            Fire = VoxelMuzzleFire.Create();
            if (context.HasHitSparks())
                context.SetHitSparks(Sparks);
            else
                context.AddHitSparks(Sparks);
            if (context.HasMuzzleFire())
                context.SetMuzzleFire(Fire);
            else
                context.AddMuzzleFire(Fire);
        }

        public VoxelSparks Sparks { get; private set; }

        public VoxelMuzzleFire Fire { get; private set; }

        public void Dispose(IGameContext context)
        {
            if (context.TryGetHitSparks(out VoxelSparks sparks) && ReferenceEquals(sparks, Sparks))
                context.DelHitSparks();
            if (context.TryGetMuzzleFire(out VoxelMuzzleFire fire) && ReferenceEquals(fire, Fire))
                context.DelMuzzleFire();
            if (Sparks != null)
                Kill(Sparks.gameObject);
            if (Fire != null)
                Kill(Fire.gameObject);
            Sparks = null;
            Fire = null;
        }

        private static void Kill(GameObject go)
        {
            if (Application.isPlaying)
                Object.Destroy(go);
            else
                Object.DestroyImmediate(go);
        }
    }
}
