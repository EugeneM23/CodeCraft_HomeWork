using System.Collections.Generic;
using UnityEngine;

namespace AIKit.Crowd.EditorTools
{
    /// <summary>What <see cref="CrowdVatBaker"/> wrote: the assets, the rows of each clip and the numbers a game config wants.</summary>
    public sealed class CrowdBakeResult
    {
        public bool success;
        public string report;

        public Mesh mesh;
        public Mesh corpseMesh;
        public Texture2D vat;
        public Material material;

        public int vertexCount;

        /// <summary>Animation rows (the normal rows follow them: the texture is twice as tall).</summary>
        public int frameCount;

        public readonly List<CrowdBakeRow> rows = new();

        /// <summary>Bounds of every baked frame, model space.</summary>
        public Bounds bounds;

        public int triangles;
        public int sourceTriangles;
        public int meshLod;

        /// <summary>Model scale applied to reach <see cref="CrowdBakeProfile.height"/> (1: as authored).</summary>
        public float scale = 1f;

        /// <summary>The row of the clip called <paramref name="name"/>; null if none was baked.</summary>
        public CrowdBakeRow Row(string name)
        {
            foreach (CrowdBakeRow row in rows)
                if (row.name == name)
                    return row;
            return null;
        }
    }
}
