using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Pieces of our own ground for the worm (the user: not cubes, our ground with its look): a slab or a lump built of
    /// 0.1 m voxels with the terrain's material (Game/Voxel, vertex colours). A slab's top takes the ground's colour where
    /// it was torn out (grass, road, mud), its sides and underside the soil a little deeper; its outline is broken
    /// unevenly. Only the outer faces are built. Their shapes and colours are <see cref="VoxelChunkUseCase"/>'s; here
    /// the ground is read and the meshes and bodies are made.
    /// </summary>
    public static class VoxelChunkMesh
    {
        private const float DEPTH = 0.35f; // m under the surface the soil colour is read

        private static Material s_material;
        private static readonly VoxelMeshBuffers s_mesh = new();

        /// <summary>
        /// A slab <paramref name="size"/> m (x across, y thick, z long) torn out of the ground where it lay flat at
        /// <paramref name="flatCentre"/> turned by <paramref name="flatRotation"/>. Its pivot is its middle.
        /// </summary>
        public static Transform Slab(Vector3 size, Vector3 flatCentre, Quaternion flatRotation, Transform parent)
        {
            VoxelBody ground = TerrainAt(flatCentre, out float voxel);
            Vector3Int cells = VoxelChunkUseCase.SlabCells(size, voxel);
            int nx = cells.x, ny = cells.y, nz = cells.z;

            // The outline: the corners and edges bitten off unevenly, the way broken asphalt splits.
            bool[,] column = VoxelChunkUseCase.Outline(nx, nz);

            Color32[,] top = new Color32[nx, nz];
            Color32[,] soil = new Color32[nx, nz];
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                Vector3 local = VoxelChunkUseCase.ColumnCentre(x, z, nx, nz, voxel);
                Vector3 world = flatCentre + flatRotation * local;
                top[x, z] = Sample(ground, world + Vector3.up * 0.05f, new Color32(70, 66, 60, 255));
                soil[x, z] = Sample(ground, world + Vector3.down * DEPTH, ColourUseCase.Shade(top[x, z], 0.7f));
            }

            s_mesh.Clear();
            Vector3 half = new(nx * voxel * 0.5f, ny * voxel * 0.5f, nz * voxel * 0.5f);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                if (!column[x, z])
                    continue;
                for (int y = 0; y < ny; y++)
                {
                    Vector3 min = new Vector3(x, y, z) * voxel - half;
                    Color32 c = y == ny - 1 ? top[x, z] : soil[x, z];
                    bool up = y == ny - 1, down = y == 0;
                    bool left = VoxelChunkUseCase.IsOpen(column, x - 1, z), right = VoxelChunkUseCase.IsOpen(column, x + 1, z);
                    bool back = VoxelChunkUseCase.IsOpen(column, x, z - 1), front = VoxelChunkUseCase.IsOpen(column, x, z + 1);
                    // The sides show the soil all the way up: the top layer's edge is the grass's own colour only on top.
                    VoxelChunkUseCase.AddCube(s_mesh, min, voxel, c, up, down, left, right, back, front, soil[x, z]);
                }
            }
            return Finish("[GroundSlab]", parent, ground);
        }

        /// <summary>A lump of soil about <paramref name="size"/> m across, its colour from under the ground at <paramref name="at"/>.</summary>
        public static Transform Lump(float size, Vector3 at, Transform parent)
        {
            VoxelBody ground = TerrainAt(at, out float voxel);
            Color32 soil = Sample(ground, at + Vector3.down * DEPTH, new Color32(78, 60, 42, 255));
            Color32 top = Sample(ground, at + Vector3.up * 0.05f, soil);
            int n = VoxelChunkUseCase.LumpCells(size, voxel);
            float r = n * 0.5f;
            Vector3 stretch = VoxelChunkUseCase.RollStretch();
            bool[,,] solid = new bool[n, n, n];
            for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
                solid[x, y, z] = VoxelChunkUseCase.IsInLump(x, y, z, r, stretch);

            s_mesh.Clear();
            Vector3 half = Vector3.one * (n * voxel * 0.5f);
            for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
            {
                if (!solid[x, y, z])
                    continue;
                // A bit of turf left on one side of some lumps.
                Color32 c0 = VoxelChunkUseCase.LumpColour(y, n, top, soil);
                VoxelChunkUseCase.AddCube(s_mesh, new Vector3(x, y, z) * voxel - half, voxel, c0,
                    VoxelChunkUseCase.IsEmpty(solid, x, y + 1, z), VoxelChunkUseCase.IsEmpty(solid, x, y - 1, z),
                    VoxelChunkUseCase.IsEmpty(solid, x - 1, y, z), VoxelChunkUseCase.IsEmpty(solid, x + 1, y, z),
                    VoxelChunkUseCase.IsEmpty(solid, x, y, z - 1), VoxelChunkUseCase.IsEmpty(solid, x, y, z + 1), c0);
            }
            return Finish("[GroundLump]", parent, ground);
        }

        /// <summary>
        /// A mesh of <paramref name="voxel"/>-sized voxels from a colour grid (alpha 0: empty; below 255: wet, glossy -
        /// Game/Voxel reads alpha as dryness), only the outer faces, with the voxel material. <paramref name="origin"/> is
        /// where the grid's min corner sits in the parent's space. A creature's body (the spider), not a voxel body: no
        /// colliders, nothing breaks.
        /// </summary>
        public static Transform FromGrid(string name, Color32[,,] grid, float voxel, Vector3 origin, Transform parent)
        {
            if (s_material == null)
                TerrainAt(Vector3.zero, out _);
            int nx = grid.GetLength(0), ny = grid.GetLength(1), nz = grid.GetLength(2);
            s_mesh.Clear();
            for (int x = 0; x < nx; x++)
            for (int y = 0; y < ny; y++)
            for (int z = 0; z < nz; z++)
            {
                Color32 c = grid[x, y, z];
                if (c.a == 0)
                    continue;
                VoxelChunkUseCase.AddCube(s_mesh, origin + new Vector3(x, y, z) * voxel, voxel, c,
                    VoxelChunkUseCase.IsEmpty(grid, x, y + 1, z), VoxelChunkUseCase.IsEmpty(grid, x, y - 1, z),
                    VoxelChunkUseCase.IsEmpty(grid, x - 1, y, z), VoxelChunkUseCase.IsEmpty(grid, x + 1, y, z),
                    VoxelChunkUseCase.IsEmpty(grid, x, y, z - 1), VoxelChunkUseCase.IsEmpty(grid, x, y, z + 1), c);
            }
            return Finish(name, parent, null);
        }

        // ---- As real voxel bodies (the user: our ground, and the tank breaks it) ----

        /// <summary>
        /// The slab of <see cref="Slab"/> as a voxel body of our ground: standing (anchored on its bottom layer), with
        /// colliders, so the tank rams through it, shells and blasts bite it, and pieces knocked off fall as rubble.
        /// Its pivot is its middle.
        /// </summary>
        public static Transform SlabBody(Vector3 size, Vector3 flatCentre, Quaternion flatRotation, Transform parent)
        {
            VoxelBody ground = TerrainAt(flatCentre, out float voxel);
            Vector3Int cells = VoxelChunkUseCase.SlabCells(size, voxel);
            int nx = cells.x, ny = cells.y, nz = cells.z;
            bool[,] column = VoxelChunkUseCase.Outline(nx, nz);

            var palette = new Unity.Collections.NativeArray<Color32>(256, Unity.Collections.Allocator.Persistent);
            var index = new Dictionary<int, byte>();
            var voxels = new Unity.Collections.NativeArray<byte>(nx * ny * nz, Unity.Collections.Allocator.Persistent);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                if (!column[x, z])
                    continue;
                Vector3 local = VoxelChunkUseCase.ColumnCentre(x, z, nx, nz, voxel);
                Vector3 world = flatCentre + flatRotation * local;
                Color32 top = Sample(ground, world + Vector3.up * 0.05f, new Color32(70, 66, 60, 255));
                Color32 soil = Sample(ground, world + Vector3.down * DEPTH, ColourUseCase.Shade(top, 0.7f));
                for (int y = 0; y < ny; y++)
                    voxels[x + nx * (y + ny * z)] = VoxelChunkUseCase.PaletteEntry(palette, index, y == ny - 1 ? top : soil);
            }
            return Body("[GroundSlab]", new Unity.Mathematics.int3(nx, ny, nz), voxels, palette, voxel, parent);
        }

        /// <summary>The lump of <see cref="Lump"/> as a voxel body of our ground (see <see cref="SlabBody"/>).</summary>
        public static Transform LumpBody(float size, Vector3 at, Transform parent)
        {
            VoxelBody ground = TerrainAt(at, out float voxel);
            Color32 soil = Sample(ground, at + Vector3.down * DEPTH, new Color32(78, 60, 42, 255));
            Color32 top = Sample(ground, at + Vector3.up * 0.05f, soil);
            int n = VoxelChunkUseCase.LumpCells(size, voxel);
            float r = n * 0.5f;
            Vector3 stretch = VoxelChunkUseCase.RollStretch();

            var palette = new Unity.Collections.NativeArray<Color32>(256, Unity.Collections.Allocator.Persistent);
            var index = new Dictionary<int, byte>();
            var voxels = new Unity.Collections.NativeArray<byte>(n * n * n, Unity.Collections.Allocator.Persistent);
            for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            for (int z = 0; z < n; z++)
            {
                if (!VoxelChunkUseCase.IsInLump(x, y, z, r, stretch))
                    continue;
                Color32 c = VoxelChunkUseCase.LumpColour(y, n, top, soil);
                voxels[x + n * (y + n * z)] = VoxelChunkUseCase.PaletteEntry(palette, index, c);
            }
            return Body("[GroundLump]", new Unity.Mathematics.int3(n, n, n), voxels, palette, voxel, parent);
        }

        private static Transform Body(string name, Unity.Mathematics.int3 size, Unity.Collections.NativeArray<byte> voxels,
            Unity.Collections.NativeArray<Color32> palette, float voxel, Transform parent)
        {
            VoxelBodySettings settings = VoxelBodySettings.Default(voxel);
            settings.Origin = new Unity.Mathematics.float3(-size.x * voxel * 0.5f, -size.y * voxel * 0.5f, -size.z * voxel * 0.5f);
            // Standing on its bottom layer, like a wall: the tank rams it, bites leave it standing, cut-off bits fall.
            settings.Anchor = VoxelAnchor.Ground;
            settings.Colliders = true;
            settings.Layer = 0;
            settings.CraterDepth = 0.8f;
            settings.ColliderCell = 2;
            // The ground's own material: the shared one (the houses') showed its colours pale grey.
            settings.Material = s_material;

            GameObject go = new(name) { layer = 0 };
            go.transform.SetParent(parent, false);
            VoxelBody body = go.AddComponent<VoxelBody>();
            body.Init(size, voxels, palette, settings);
            return go.transform;
        }

        private static VoxelBody TerrainAt(Vector3 at, out float voxel)
        {
            IReadOnlyList<VoxelBody> bodies = VoxelWorld.Bodies;
            VoxelBody best = null;
            for (int i = 0; i < bodies.Count; i++)
            {
                VoxelBody b = bodies[i];
                if (b == null || !b.IsCreated || !b.IsTerrain)
                    continue;
                Bounds bounds = b.WorldBounds;
                if (at.x >= bounds.min.x && at.x <= bounds.max.x && at.z >= bounds.min.z && at.z <= bounds.max.z)
                {
                    best = b;
                    break;
                }
                best ??= b;
            }
            voxel = best != null ? best.VoxelSize * Mathf.Abs(best.transform.lossyScale.x) : 0.1f;
            if (s_material == null && best != null)
            {
                MeshRenderer r = best.GetComponentInChildren<MeshRenderer>();
                if (r != null)
                    s_material = r.sharedMaterial;
            }
            return best;
        }

        private static Color32 Sample(VoxelBody ground, Vector3 at, Color32 fallback) =>
            ground != null && ground.TryGetColor(at, out Color32 c) ? c : fallback;

        private static Transform Finish(string name, Transform parent, VoxelBody ground)
        {
            Mesh mesh = new() { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(s_mesh.Vertices);
            mesh.SetNormals(s_mesh.Normals);
            mesh.SetColors(s_mesh.Colors);
            mesh.SetTriangles(s_mesh.Triangles, 0);
            mesh.RecalculateBounds();

            GameObject go = new(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = s_material != null ? s_material : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            go.AddComponent<DestroyMeshWithObject>().Mesh = mesh;
            return go.transform;
        }

        /// <summary>Frees the built mesh with the piece.</summary>
        private sealed class DestroyMeshWithObject : MonoBehaviour
        {
            public Mesh Mesh;

            private void OnDestroy()
            {
                if (Mesh != null)
                    Destroy(Mesh);
            }
        }
    }
}
