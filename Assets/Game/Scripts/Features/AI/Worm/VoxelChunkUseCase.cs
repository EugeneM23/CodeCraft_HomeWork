using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The shapes and colours of the pieces of our ground the worm breaks off (<see cref="VoxelChunkMesh"/>): how many
    /// voxels a slab or a lump takes, a slab's broken outline, a lump's rough ball, their colours, the palette of a voxel
    /// body, and the open faces of a voxel mesh.
    /// </summary>
    public static class VoxelChunkUseCase
    {
        // ---- Sizes ----

        /// <summary>Voxels a slab <paramref name="size"/> m takes (x across, y thick, z long): at least 2 × 1 × 2.</summary>
        public static Vector3Int SlabCells(Vector3 size, float voxel) =>
            new(Mathf.Max(2, Mathf.RoundToInt(size.x / voxel)), Mathf.Max(1, Mathf.RoundToInt(size.y / voxel)),
                Mathf.Max(2, Mathf.RoundToInt(size.z / voxel)));

        /// <summary>Voxels a lump <paramref name="size"/> m across takes along each side: at least 3.</summary>
        public static int LumpCells(float size, float voxel) => Mathf.Max(3, Mathf.RoundToInt(size / voxel));

        /// <summary>The middle of a slab's column (x, z) relative to the slab's middle, on its flat plane.</summary>
        public static Vector3 ColumnCentre(int x, int z, int nx, int nz, float voxel) =>
            new((x + 0.5f) * voxel - nx * voxel * 0.5f, 0f, (z + 0.5f) * voxel - nz * voxel * 0.5f);

        // ---- Shapes ----

        /// <summary>
        /// The slab's outline, <paramref name="nx"/> × <paramref name="nz"/> columns (true: there): the corners chopped off
        /// diagonally and the edges ragged, the way broken asphalt splits.
        /// </summary>
        public static bool[,] Outline(int nx, int nz)
        {
            bool[,] column = new bool[nx, nz];
            float cut0 = Random.Range(0.1f, 0.35f), cut1 = Random.Range(0.1f, 0.35f);
            float cut2 = Random.Range(0.1f, 0.35f), cut3 = Random.Range(0.1f, 0.35f);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                float u = x / (float)(nx - 1), v = z / (float)(nz - 1);
                // A diagonal chop off each corner, and a little ragged noise along the edges.
                bool corner = u + v < cut0 || (1f - u) + v < cut1 || u + (1f - v) < cut2 || (1f - u) + (1f - v) < cut3;
                bool edge = (x == 0 || z == 0 || x == nx - 1 || z == nz - 1) && Random.value < 0.35f;
                column[x, z] = !corner && !edge;
            }
            return column;
        }

        /// <summary>A column outside the outline or chopped off: the side of its neighbour is open.</summary>
        public static bool IsOpen(bool[,] column, int x, int z) =>
            x < 0 || z < 0 || x >= column.GetLength(0) || z >= column.GetLength(1) || !column[x, z];

        /// <summary>How a lump is stretched (x, y, z): squat and uneven.</summary>
        public static Vector3 RollStretch() => new(Random.Range(0.8f, 1.2f), Random.Range(0.6f, 1f), Random.Range(0.8f, 1.3f));

        /// <summary>The lump's voxel (x, y, z) is solid: inside its stretched, roughened ball of radius <paramref name="r"/> voxels.</summary>
        public static bool IsInLump(int x, int y, int z, float r, Vector3 stretch)
        {
            Vector3 d = new((x + 0.5f - r) / stretch.x, (y + 0.5f - r) / stretch.y, (z + 0.5f - r) / stretch.z);
            return d.magnitude < r * Random.Range(0.75f, 1f);
        }

        /// <summary>Outside the grid or empty.</summary>
        public static bool IsEmpty(bool[,,] solid, int x, int y, int z) =>
            x < 0 || y < 0 || z < 0 || x >= solid.GetLength(0) || y >= solid.GetLength(1) || z >= solid.GetLength(2) ||
            !solid[x, y, z];

        /// <summary>Outside the grid or empty (alpha 0).</summary>
        public static bool IsEmpty(Color32[,,] grid, int x, int y, int z) =>
            x < 0 || y < 0 || z < 0 || x >= grid.GetLength(0) || y >= grid.GetLength(1) || z >= grid.GetLength(2) ||
            grid[x, y, z].a == 0;

        // ---- Colours ----

        /// <summary>The soil under a top colour, when the ground cannot be read: 70 % of it.</summary>
        public static Color32 Darker(Color32 c) => new((byte)(c.r * 0.7f), (byte)(c.g * 0.7f), (byte)(c.b * 0.7f), 255);

        /// <summary>A colour a shade lighter or darker (−15 %..+10 %).</summary>
        public static Color32 Vary(Color32 c)
        {
            float k = Random.Range(0.85f, 1.1f);
            return new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
        }

        /// <summary>A lump's voxel at height <paramref name="y"/> of <paramref name="n"/>: a bit of turf left on top of some, the soil a shade off.</summary>
        public static Color32 LumpColour(int y, int n, Color32 top, Color32 soil) => y >= n - 2 && Random.value < 0.5f ? top : Vary(soil);

        /// <summary>A palette entry for a colour: colours a few shades apart share one (255 entries at most; full — entry 1).</summary>
        public static byte PaletteEntry(NativeArray<Color32> palette, Dictionary<int, byte> index, Color32 c)
        {
            int key = (c.r >> 2) << 12 | (c.g >> 2) << 6 | (c.b >> 2);
            if (index.TryGetValue(key, out byte i))
                return i;
            if (index.Count >= 255)
                return 1;
            byte next = (byte)(index.Count + 1);
            palette[next] = c;
            index[key] = next;
            return next;
        }

        // ---- The mesh: only the outer faces ----

        /// <summary>The faces of one voxel that are open; the top face in c, the rest in side.</summary>
        public static void AddCube(VoxelMeshBuffers mesh, Vector3 min, float s, Color32 c, bool up, bool down, bool left,
            bool right, bool back, bool front, Color32 side)
        {
            Vector3 a = min, b = min + Vector3.one * s;
            if (up) Quad(mesh, new(a.x, b.y, a.z), new(a.x, b.y, b.z), new(b.x, b.y, b.z), new(b.x, b.y, a.z), Vector3.up, c);
            if (down) Quad(mesh, new(a.x, a.y, a.z), new(b.x, a.y, a.z), new(b.x, a.y, b.z), new(a.x, a.y, b.z), Vector3.down, side);
            if (left) Quad(mesh, new(a.x, a.y, a.z), new(a.x, a.y, b.z), new(a.x, b.y, b.z), new(a.x, b.y, a.z), Vector3.left, side);
            if (right) Quad(mesh, new(b.x, a.y, a.z), new(b.x, b.y, a.z), new(b.x, b.y, b.z), new(b.x, a.y, b.z), Vector3.right, side);
            if (back) Quad(mesh, new(a.x, a.y, a.z), new(a.x, b.y, a.z), new(b.x, b.y, a.z), new(b.x, a.y, a.z), Vector3.back, side);
            if (front) Quad(mesh, new(a.x, a.y, b.z), new(b.x, a.y, b.z), new(b.x, b.y, b.z), new(a.x, b.y, b.z), Vector3.forward, side);
        }

        private static void Quad(VoxelMeshBuffers mesh, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, Color32 c)
        {
            int i = mesh.Vertices.Count;
            mesh.Vertices.Add(p0);
            mesh.Vertices.Add(p1);
            mesh.Vertices.Add(p2);
            mesh.Vertices.Add(p3);
            for (int k = 0; k < 4; k++)
            {
                mesh.Normals.Add(n);
                mesh.Colors.Add(c);
            }
            mesh.Triangles.Add(i);
            mesh.Triangles.Add(i + 1);
            mesh.Triangles.Add(i + 2);
            mesh.Triangles.Add(i);
            mesh.Triangles.Add(i + 2);
            mesh.Triangles.Add(i + 3);
        }
    }
}
