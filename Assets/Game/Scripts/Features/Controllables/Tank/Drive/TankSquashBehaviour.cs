using System.Collections.Generic;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Body parts the tank drives over burst from under its tracks: every physics step, while the tank moves, the
    /// pieces of voxel flesh lying in a low band under the hull (VoxelCorpses.Squash) are put away and each pops
    /// into a short splash of sticky goo thrown out to the side it was on (VoxelSpray.Goo). The flesh never
    /// touches the tank (VoxelGibs), so this is the only way the tracks meet it. The sums are TankSquashUseCase's.
    /// </summary>
    public sealed class TankSquashBehaviour : IEntityInit, IEntityFixedTick
    {
        private static readonly Unity.Profiling.ProfilerMarker SquashMarker = new("Crush.Squash");

        private static readonly List<Bounds> Squashed = new(16);
        private static readonly List<VoxelDebris.FleshBurst> Bursts = new(16);

        private readonly Rigidbody _body;
        private BoxCollider _hull;

        public TankSquashBehaviour(Rigidbody body) => _body = body;

        public void Init(IEntity entity) => _hull = PhysicsQueryUseCase.BiggestBox(_body);

        public void FixedTick(IEntity entity, float deltaTime)
        {
            if (_hull == null || !_hull.enabled)
                return;

            // Body parts and blobs of goo lying as debris (a shell's torn body, VoxelSpray.Chunks): the road wheels crush
            // them in the debris step (VoxelTrackRuts.CrushDebris), and each bursts here like a piece of flesh.
            VoxelWorld world = VoxelWorld.Instance;
            if (world != null && world.Debris != null && world.Debris.TakeFleshBursts(Bursts) > 0)
            {
                using (SquashMarker.Auto())
                    for (int i = 0; i < Bursts.Count; i++)
                        if (TankSquashUseCase.Bursts(Bursts[i].Cubes))
                            Burst(Bursts[i].Center, Bursts[i].Volume, Bursts[i].Cubes);
                Bursts.Clear();
            }

            if (VoxelCorpses.CorpseCount == 0)
                return;
            Vector3 velocity = _body.linearVelocity;
            if (!TankSquashUseCase.IsRunningOver(velocity))
                return;

            using (SquashMarker.Auto())
                SquashUnder(velocity);
        }

        /// <summary>The flesh in the band under the hull: put away, each piece a splash of goo and blood on its track.</summary>
        private void SquashUnder(Vector3 velocity)
        {
            Transform frame = _hull.transform;
            Vector3 centre = frame.TransformPoint(_hull.center);
            TankSquashUseCase.Band(centre, Vector3.Scale(_hull.size, frame.lossyScale) * 0.5f, frame.up,
                out Vector3 bandCentre, out Vector3 band);

            if (VoxelCorpses.Squash(bandCentre, frame.rotation, band, Squashed) == 0)
                return;

            for (int i = 0; i < Squashed.Count; i++)
            {
                Bounds piece = Squashed[i];
                Vector3 side = TankSquashUseCase.Side(piece.center, centre, frame.right);
                Vector3 size = piece.size;
                float volume = size.x * size.y * size.z;
                VoxelSpray.Goo(piece.center, Vector3.up + side * 0.7f, TankSquashUseCase.Drops(volume), TankSquashUseCase.GOO_SPEED,
                    0.45f, TankSquashUseCase.Goo, TankSquashUseCase.GOO_SIZE, velocity * TankSquashUseCase.INHERIT,
                    Mathf.Min(0.3f, piece.extents.magnitude * 0.5f));
                // Only the track that ran over it gets bloody, and leaves red prints for a while.
                TankBloodStains.Squash(new Vector3(piece.center.x, piece.min.y, piece.center.z), TankSquashUseCase.Stain(volume));
            }
        }

        /// <summary>
        /// A piece of gore lying as debris that a road wheel crushed (VoxelDebris.FleshBurst): goo out to the side it was on,
        /// and the blood on that track, as for a piece of flesh (FixedTick).
        /// </summary>
        private void Burst(Vector3 centre, float volume, int cubes)
        {
            Transform frame = _hull.transform;
            Vector3 side = TankSquashUseCase.Side(centre, frame.TransformPoint(_hull.center), frame.right);
            float reach = TankSquashUseCase.BurstReach(volume);
            VoxelSpray.Goo(centre + Vector3.up * 0.1f, Vector3.up + side * 0.7f, TankSquashUseCase.Drops(volume),
                TankSquashUseCase.GOO_SPEED, 0.45f, TankSquashUseCase.Goo, TankSquashUseCase.GOO_SIZE,
                _body.linearVelocity * TankSquashUseCase.INHERIT, reach);
            TankBloodStains.Squash(centre - Vector3.up * reach, Mathf.Max(TankSquashUseCase.Stain(volume), 0.3f));
            BurstCount++;
        }

        /// <summary>Pieces of gore lying as debris burst under the tracks since start (tests).</summary>
        public int BurstCount { get; private set; }
    }
}
