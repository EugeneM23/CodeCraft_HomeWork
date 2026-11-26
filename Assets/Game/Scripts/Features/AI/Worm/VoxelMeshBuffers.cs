using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>The lists a voxel mesh is built into (<see cref="VoxelChunkUseCase.AddCube"/>), reused from one mesh to the next.</summary>
    public sealed class VoxelMeshBuffers
    {
        public List<Vector3> Vertices { get; } = new();

        public List<Vector3> Normals { get; } = new();

        public List<Color32> Colors { get; } = new();

        public List<int> Triangles { get; } = new();

        /// <summary>Empties them for the next mesh (their capacity stays).</summary>
        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            Colors.Clear();
            Triangles.Clear();
        }
    }
}
