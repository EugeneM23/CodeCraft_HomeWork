using Game.Voxels;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A straight run of a village wooden picket fence, built of voxels and breakable: posts sunk in
    /// the ground, two rails behind, weathered pickets in front. The posts' bottom layer is the
    /// anchor, so whatever a shell or a tank cuts off from the posts falls down. Its layout is
    /// <see cref="ArenaFenceUseCase"/>'s.
    /// </summary>
    /// <remarks>
    /// The object's position is one end of the run, on the ground; the run goes along +X, or +Z
    /// when built along Z. Only whole-voxel, grid-aligned boxes: no slopes, no rotations.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ArenaFence : MonoBehaviour
    {
        private const float VOXEL_SIZE = ArenaFenceUseCase.VOXEL_SIZE;

        private static readonly Color PicketColor = new(0.42f, 0.36f, 0.28f);
        private static readonly Color PostColor = new(0.3f, 0.24f, 0.17f);
        private static readonly Color RailColor = new(0.36f, 0.29f, 0.2f);

        private VoxelBody _body;
        private int _length;
        private int _height;
        private bool _alongZ;

        /// <summary>How many voxels each column of the run is lifted to follow the ground.</summary>
        private int[] _lift;

        /// <summary>
        /// Builds the fence once: <paramref name="length"/> metres long, along +X or +Z, its pickets
        /// varied by <paramref name="seed"/>, its colliders on <paramref name="layer"/>.
        /// </summary>
        /// <param name="groundAt">
        /// Optional: the ground height (world Y) at a distance (m) along the run. When given, the
        /// fence steps with the ground column by column and the object is moved down to the lowest
        /// ground, its posts sunk half a voxel.
        /// </param>
        public void Build(float length, bool alongZ, int seed, int layer, System.Func<float, float> groundAt = null)
        {
            if (_body != null)
                return;

            _length = ArenaFenceUseCase.VoxelLength(length);
            _alongZ = alongZ;
            _lift = new int[_length];
            int maxLift = 0;
            if (groundAt != null)
            {
                maxLift = ArenaFenceUseCase.FollowGround(groundAt, _lift, out float minGround);
                Vector3 position = transform.position;
                transform.position = new Vector3(position.x, ArenaFenceUseCase.BaseY(minGround), position.z);
            }

            _height = ArenaFenceUseCase.HEIGHT + maxLift;
            int3 size = ArenaFenceUseCase.GridSize(_length, _height, alongZ);

            var voxels = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            MeshVoxelizer.FillShades(palette, 1 + ArenaFenceUseCase.PICKET * MeshVoxelizer.VARIANTS, PicketColor, 0.12f);
            MeshVoxelizer.FillShades(palette, 1 + ArenaFenceUseCase.POST * MeshVoxelizer.VARIANTS, PostColor, 0.12f);
            MeshVoxelizer.FillShades(palette, 1 + ArenaFenceUseCase.RAIL * MeshVoxelizer.VARIANTS, RailColor, 0.12f);

            ArenaFenceUseCase.Fill(voxels, size, _lift, alongZ, (uint)seed);

            var go = new GameObject("Voxels") { layer = layer };
            go.transform.SetParent(transform, false);

            VoxelBodySettings settings = VoxelBodySettings.Default(VOXEL_SIZE);
            // The run starts at the object; across the run the fence is centred on it.
            settings.Origin = ArenaFenceUseCase.Origin(alongZ);
            settings.Anchor = VoxelAnchor.Ground;
            settings.Colliders = true;
            settings.Layer = layer;
            settings.Density = 600f;
            settings.CraterDepth = 1f;
            settings.Split = true;
            settings.ColliderCell = 1;

            _body = go.AddComponent<VoxelBody>();
            _body.Init(size, voxels, palette, settings);
        }

        private void OnDrawGizmosSelected()
        {
            if (_length == 0)
                return;
            Gizmos.matrix = transform.localToWorldMatrix;
            float run = _length * VOXEL_SIZE;
            float height = _height * VOXEL_SIZE;
            float depth = ArenaFenceUseCase.DEPTH * VOXEL_SIZE;
            Vector3 extent = _alongZ ? new Vector3(depth, height, run) : new Vector3(run, height, depth);
            Vector3 centre = _alongZ ? new Vector3(0f, height * 0.5f, run * 0.5f) : new Vector3(run * 0.5f, height * 0.5f, 0f);
            Gizmos.DrawWireCube(centre, extent);
        }
    }
}
