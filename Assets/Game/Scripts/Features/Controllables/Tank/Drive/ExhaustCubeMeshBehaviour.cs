using UnityEngine;

namespace Game
{
    /// <summary>
    /// The level's one exhaust cube mesh (ExhaustContextAPI.ExhaustCubeMesh): made with the context, so every tank's
    /// pipes draw the same mesh, and destroyed with it. Added by <see cref="GameContextInstaller"/>.
    /// </summary>
    public sealed class ExhaustCubeMeshBehaviour : IGameContextDispose
    {
        /// <summary>Makes the mesh and puts it into <paramref name="context"/>; this then owns it.</summary>
        public ExhaustCubeMeshBehaviour(IGameContext context)
        {
            Mesh = ExhaustCubesUseCase.BuildMesh();
            if (context.HasExhaustCubeMesh())
                context.SetExhaustCubeMesh(Mesh);
            else
                context.AddExhaustCubeMesh(Mesh);
        }

        public Mesh Mesh { get; private set; }

        public void Dispose(IGameContext context)
        {
            if (context.TryGetExhaustCubeMesh(out Mesh mesh) && ReferenceEquals(mesh, Mesh))
                context.DelExhaustCubeMesh();
            if (Mesh != null && Application.isPlaying)
                Object.Destroy(Mesh);
            else if (Mesh != null)
                Object.DestroyImmediate(Mesh);
            Mesh = null;
        }
    }
}
