using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Game.Voxels;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.EditorTools
{
    /// <summary>
    /// Bakes the PolygonApocalypse buildings into our voxel grids (the user: «наши воксельные дома иногда слишком далеко
    /// по дизайну от тех, что в паке»): every triangle of the pack's prefab is rasterised into 0.1 m voxels (a voxel
    /// touched by a face is solid), its colour read from the pack's atlas at that point and matched to the nearest of
    /// our palette's building materials (glass stays glass; leaf cards cut by their alpha), all at one scale (the
    /// pack's storey to ours: <see cref="SCALE"/>), hollowed above the lower storeys. Walls (long vertical runs) and what touches them
    /// bear. The grids go to Resources/TownModels as run-length bytes; the town blueprints 28-56 build from them
    /// (VoxelStructure.TownModels.cs), so the pack itself is not needed to play.
    /// </summary>
    public static class ApocalypseModelBaker
    {
        private const string PREFABS = "Assets/3rdParty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_";
        private const string OUT = "Assets/Game/Voxels/Resources/TownModels";
        private const float VOXEL = 0.1f;
        /// <summary>The pack's storey (3.13 m: two to a high-rise stack of 6.26 m) to ours (2.8 m, 28 voxels).</summary>
        private const float SCALE = 2.8f / 3.13f;

        /// <summary>Voxels over the ground up to which the inside is kept whole: the ground storey.</summary>
        private const int LOWER = 3 + 28;

        /// <summary>How deep (voxels, across) the upper storeys are kept from their facades.</summary>
        private const int FACADE = 2;

        /// <summary>Over this many solid voxels a building gets the thin facades (Trim thin) and thicker ground posts.</summary>
        private const int HEAVY = 100000;
        private const int MARGIN = 6;   // voxels of room round the building for the bushes and rubble at its foot

        /// <summary>Our palette's building materials (VoxelStructure.Material order) a pack colour may become.</summary>
        private static readonly string[] Candidates =
        {
            "_brick", "_mortar", "_concrete", "_roof", "_wood", "_brickRed", "_brickYellow", "_stucco", "_stone", "_trim",
            "_frame", "_door", "_slate", "_floorWood", "_pot", "_joint", "_wallpaper1", "_wallpaper2", "_wallpaper3",
            "_panel", "_furniture", "_fabric", "_linen", "_iron", "_carpet", "_leaves", "_leavesDark", "_muddyGrass", "_dryGrass",
            "_paintLight", "_paintOchre", "_paintTeal", "_plank", "_paintRed"
        };

        /// <summary>The material enum's field names in order (VoxelStructure.Material).</summary>
        private static readonly string[] Fields =
        {
            "_brick", "_mortar", "_concrete", "_roof", "_wood", "_mudDry", "_mudWet", "_grass", "_dryGrass", "_dirt", "_rock",
            "_grassLush", "_grassPale", "_bark", "_leaves", "_leavesDark", "_needles", "_muddyGrass", "_brickRed", "_brickYellow",
            "_stucco", "_stone", "_trim", "_glass", "_frame", "_door", "_slate", "_floorWood", "_pot", "_cobble", "_joint",
            "_flagstone", "_kerb", "_wallpaper1", "_wallpaper2", "_wallpaper3", "_panel", "_furniture", "_fabric", "_linen",
            "_iron", "_carpet", "_cobbleWarm", "_cobbleDark",
            "_paintLight", "_paintOchre", "_paintTeal", "_plank", "_paintRed"
        };

        [MenuItem("Tools/Village/Bake PolygonApocalypse Models")]
        public static void BakeAll()
        {
            var log = new System.Text.StringBuilder();
            string only = Environment.GetEnvironmentVariable("AP_ONLY");
            Directory.CreateDirectory(OUT);
            foreach ((int bp, string pack) in VoxelStructure.ApocalypseModels)
            {
                if (!string.IsNullOrEmpty(only) && Array.IndexOf(only.Split(','), pack) < 0)
                    continue;
                try
                {
                    log.AppendLine(Bake(pack));
                }
                catch (Exception e)
                {
                    log.AppendLine($"{pack}: FAILED {e}");
                }
            }

            AssetDatabase.Refresh();
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/apocalypse-bake.txt", log.ToString());
            Debug.Log("[Bake]\n" + log);
        }

        /// <summary>
        /// The pieces a baked building is put together from: one prefab, or the high-rise kit (a ground storey, two
        /// storeys a stack, each stack 6.26 m over the one under it, the roof at the last stack's height).
        /// </summary>
        internal static IEnumerable<(string piece, float y)> Pieces(string key)
        {
            const float STACK = 6.26f;
            switch (key)
            {
                case "HighRise_Medium_01":
                    yield return ("HighRise_Medium_01_Base_01", 0f);
                    yield return ("HighRise_Medium_01_Stack_01", 0f);
                    yield return ("HighRise_Medium_01_Stack_01", STACK);
                    yield return ("HighRise_Medium_01_Roof_01", STACK);
                    break;
                case "HighRise_Medium_01_Ruin":
                    yield return ("HighRise_Medium_01_Base_01", 0f);
                    yield return ("HighRise_Medium_01_Stack_01", 0f);
                    yield return ("HighRise_Medium_01_Stack_Destroyed_01", STACK);
                    break;
                case "HighRise_Large_01":
                    yield return ("HighRise_Large_01_Base_01", 0f);
                    yield return ("HighRise_Large_01_Stack_01", 0f);
                    yield return ("HighRise_Large_01_Stack_01", STACK);
                    yield return ("HighRise_Large_01_Roof_01", STACK);
                    break;
                default:
                    yield return (key, 0f);
                    break;
            }
        }

        private struct Tri
        {
            public Vector3 A, B, C;
            public Vector2 UA, UB, UC;
            public int Source;   // which texture / material
        }

        private sealed class Surface
        {
            public Texture2D Texture;
            public Color Tint = Color.white;
            public bool Glass, Leaves;
        }

        private static string Bake(string pack)
        {
            // A building of kit pieces (the high-rises): each piece at its height, one under the other.
            var go = new GameObject(pack);
            foreach ((string piece, float y) in Pieces(pack))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PREFABS + piece + ".prefab");
                if (prefab == null)
                {
                    Object.DestroyImmediate(go);
                    return $"{pack}: no prefab {piece} (import the PolygonApocalypse pack into Assets/3rdParty/PolygonApocalypse: it is not in git)";
                }
                GameObject part = Object.Instantiate(prefab, go.transform);
                part.transform.localPosition = new Vector3(0f, y, 0f);
            }
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            var tris = new List<Tri>();
            var surfaces = new List<Surface>();
            var byMaterial = new Dictionary<Material, int>();
            try
            {
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy)
                        continue;
                    MeshFilter f = r.GetComponent<MeshFilter>();
                    Mesh mesh = f != null ? f.sharedMesh : null;
                    if (mesh == null)
                        continue;
                    Matrix4x4 m = r.transform.localToWorldMatrix;
                    Vector3[] v = mesh.vertices;
                    Vector2[] uv = mesh.uv;
                    Material[] mats = r.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        Material mat = mats.Length > 0 ? mats[Mathf.Min(s, mats.Length - 1)] : null;
                        int source = SurfaceOf(mat, surfaces, byMaterial);
                        int[] idx = mesh.GetTriangles(s);
                        for (int i = 0; i + 2 < idx.Length; i += 3)
                            tris.Add(new Tri
                            {
                                A = m.MultiplyPoint3x4(v[idx[i]]), B = m.MultiplyPoint3x4(v[idx[i + 1]]), C = m.MultiplyPoint3x4(v[idx[i + 2]]),
                                UA = uv.Length > 0 ? uv[idx[i]] : Vector2.zero, UB = uv.Length > 0 ? uv[idx[i + 1]] : Vector2.zero,
                                UC = uv.Length > 0 ? uv[idx[i + 2]] : Vector2.zero, Source = source
                            });
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }

            if (tris.Count == 0)
                return $"{pack}: no triangles";

            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (Tri t in tris)
            {
                min = Vector3.Min(min, Vector3.Min(t.A, Vector3.Min(t.B, t.C)));
                max = Vector3.Max(max, Vector3.Max(t.A, Vector3.Max(t.B, t.C)));
            }

            Color[] palette = Palette(out int[] candidateIds);
            // One scale for every building (the user: «будем мерить всё в окнах»): the pack's storey (3.13 m, its
            // window about 1.1 x 1.5 m) becomes ours (2.8 m, 28 voxels; the window about 10 x 13 voxels), so a five
            // storey block stands five storeys over a bungalow and over our tank. Weight is cut by hollowing instead.
            const float scale = SCALE;
            Grid grid = Rasterise(tris, surfaces, min, max, scale, palette, candidateIds);
            Smooth(grid);
            Smooth(grid);
            int raw = Count(grid);
            var basis = (byte[])grid.Mat.Clone();
            Trim(grid);
            Hollow(grid);
            // The heavy ones (the user chose «thinner facades»): the upper storeys' walls one voxel, the slabs and roof
            // two, the thin posts of the ground storey a ring thicker so a few shells do not bring the whole block down.
            bool heavy = grid.Solid > HEAVY;
            if (heavy)
            {
                grid.Mat = basis;
                Trim(grid, true);
                Hollow(grid);
                Thicken(grid);
            }
            Weather(grid, Stable(pack));

            Bearing(grid);
            Write(pack, grid, scale);
            return $"{pack}: scale {scale:F3}, grid {grid.X}x{grid.Y}x{grid.Z}, solid {grid.Solid} (before hollowing {raw}){(heavy ? ", heavy: thin facades" : "")}, triangles {tris.Count}, " +
                   $"{(max.x - min.x) * scale:F1} x {(max.z - min.z) * scale:F1} x {(max.y - min.y) * scale:F1} m";
        }

        private static int SurfaceOf(Material mat, List<Surface> surfaces, Dictionary<Material, int> byMaterial)
        {
            if (mat != null && byMaterial.TryGetValue(mat, out int known))
                return known;
            var s = new Surface();
            if (mat != null)
            {
                string n = mat.name.ToLowerInvariant();
                s.Glass = n.Contains("glass");
                s.Leaves = n.Contains("overgrowth") || n.Contains("foliage") || n.Contains("leaf") || n.Contains("plant") || n.Contains("ivy");
                Texture tex = null;
                foreach (string p in new[] { "_MainTex", "_BaseMap", "_Albedo" })
                    if (mat.HasProperty(p) && mat.GetTexture(p) != null) { tex = mat.GetTexture(p); break; }
                if (tex != null)
                {
                    string path = AssetDatabase.GetAssetPath(tex);
                    if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    {
                        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        t.LoadImage(File.ReadAllBytes(path));
                        // A quarter the size, each texel the mean of 4 x 4: the atlas's fine grain (planks, mortar
                        // lines) would come out as a chequer of materials; our own shading draws that.
                        s.Texture = Shrink(t, 4);
                        Object.DestroyImmediate(t);
                    }
                }
                if (mat.HasProperty("_Color"))
                    s.Tint = mat.GetColor("_Color");
            }

            surfaces.Add(s);
            if (mat != null)
                byMaterial[mat] = surfaces.Count - 1;
            return surfaces.Count - 1;
        }

        private static int Count(Grid g)
        {
            int n = 0;
            foreach (byte v in g.Mat)
                if (v != 0)
                    n++;
            return n;
        }

        /// <summary>
        /// The weight cut at our true scale (the user's «правильные соотношения размеров»): no voxel deeper than two
        /// in from open air (walls and slabs at most four, solid masses hollow); above the two lower storeys only the
        /// facades (<see cref="FACADE"/> voxels in from outside) and the roof (the top four voxels of every column)
        /// stay: the upper floors' insides, their slabs and partitions, go.
        /// </summary>
        private static void Hollow(Grid g)
        {
            int X = g.X, Y = g.Y, Z = g.Z;
            int At(int x, int y, int z) => x + X * (y + Y * z);
            var src = (byte[])g.Mat.Clone();
            bool Empty(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= X || y >= Y || z >= Z || src[At(x, y, z)] == 0;

            // Depth from open air, up to 3.
            var depth = new byte[src.Length];
            for (int i = 0; i < src.Length; i++)
                depth[i] = src[i] == 0 ? (byte)0 : (byte)3;
            for (int z = 0; z < Z; z++)
            for (int y = 0; y < Y; y++)
            for (int x = 0; x < X; x++)
                if (depth[At(x, y, z)] != 0 && (Empty(x - 1, y, z) || Empty(x + 1, y, z) || Empty(x, y - 1, z) || Empty(x, y + 1, z)
                                                || Empty(x, y, z - 1) || Empty(x, y, z + 1)))
                    depth[At(x, y, z)] = 1;
            for (int z = 0; z < Z; z++)
            for (int y = 0; y < Y; y++)
            for (int x = 0; x < X; x++)
            {
                int i = At(x, y, z);
                if (depth[i] != 3)
                    continue;
                bool nearSkin = false;
                for (int k = 0; k < 6 && !nearSkin; k++)
                {
                    int nx = x + (k == 0 ? -1 : k == 1 ? 1 : 0), ny = y + (k == 2 ? -1 : k == 3 ? 1 : 0), nz = z + (k == 4 ? -1 : k == 5 ? 1 : 0);
                    nearSkin = nx >= 0 && ny >= 0 && nz >= 0 && nx < X && ny < Y && nz < Z && depth[At(nx, ny, nz)] == 1;
                }
                if (nearSkin)
                    depth[i] = 2;
            }

            // The top of every column: the roof and what stands on it.
            var top = new int[X * Z];
            for (int z = 0; z < Z; z++)
            for (int x = 0; x < X; x++)
            {
                top[x + X * z] = -1;
                for (int y = Y - 1; y >= 0; y--)
                    if (src[At(x, y, z)] != 0)
                    {
                        top[x + X * z] = y;
                        break;
                    }
            }

            var outside = new bool[X * Z];
            var near = new int[X * Z];
            for (int y = 0; y < Y; y++)
            {
                bool upper = y >= LOWER;
                if (upper)
                {
                    // Outside on this level: open cells a straight line from the grid's edge reaches before any wall.
                    System.Array.Clear(outside, 0, outside.Length);
                    for (int z = 0; z < Z; z++)
                    {
                        for (int x = 0; x < X && src[At(x, y, z)] == 0; x++) outside[x + X * z] = true;
                        for (int x = X - 1; x >= 0 && src[At(x, y, z)] == 0; x--) outside[x + X * z] = true;
                    }
                    for (int x = 0; x < X; x++)
                    {
                        for (int z = 0; z < Z && src[At(x, y, z)] == 0; z++) outside[x + X * z] = true;
                        for (int z = Z - 1; z >= 0 && src[At(x, y, z)] == 0; z--) outside[x + X * z] = true;
                    }
                    // How far (cells, up to FACADE + 1) each cell is from outside on this level.
                    for (int c = 0; c < near.Length; c++)
                        near[c] = outside[c] ? 0 : FACADE + 1;
                    for (int pass = 0; pass < FACADE; pass++)
                    for (int z = 0; z < Z; z++)
                    for (int x = 0; x < X; x++)
                    {
                        int c = x + X * z;
                        int best = near[c];
                        if (x > 0) best = System.Math.Min(best, near[c - 1] + 1);
                        if (x < X - 1) best = System.Math.Min(best, near[c + 1] + 1);
                        if (z > 0) best = System.Math.Min(best, near[c - X] + 1);
                        if (z < Z - 1) best = System.Math.Min(best, near[c + X] + 1);
                        near[c] = best;
                    }
                }

                // A floor slab: a level mostly solid inside the outline. It ties the walls together: it stays whole
                // (without them a facade tube fell apart to three shells).
                bool slab = false;
                if (upper)
                {
                    int inside = 0, solid = 0;
                    for (int c = 0; c < X * Z; c++)
                    {
                        if (outside[c])
                            continue;
                        inside++;
                        if (src[At(c % X, y, c / X)] != 0)
                            solid++;
                    }
                    slab = inside > 0 && solid > inside * 0.5f;
                }

                for (int z = 0; z < Z; z++)
                for (int x = 0; x < X; x++)
                {
                    int i = At(x, y, z);
                    if (src[i] == 0)
                        continue;
                    bool keep = depth[i] <= 2;
                    if (keep && upper && !slab && near[x + X * z] > FACADE && y < top[x + X * z] - 3)
                        keep = false;
                    if (!keep)
                        g.Mat[i] = 0;
                }
            }

            g.Solid = Count(g);
        }

        /// <summary>
        /// Slabs and walls two voxels thick: a run 3 to 8 voxels long through a slab (up and down, the slab's own voxels
        /// all round it) keeps its top two; one across a wall (along X or Z, the wall's own voxels above, below and
        /// beside it) keeps the two at its outer end (the end farther from the middle). No hidden cavities.
        /// </summary>
        /// <summary>
        /// The ground storey's thin posts (a vertical run of 1.5 m or more with at most four solid cells round it on its
        /// level) a ring of voxels thicker, of their own material: a heavy block stands on them.
        /// </summary>
        private static void Thicken(Grid g)
        {
            int X = g.X, Y = g.Y, Z = g.Z;
            int At(int x, int y, int z) => x + X * (y + Y * z);
            var src = (byte[])g.Mat.Clone();
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < X && y < Y && z < Z && src[At(x, y, z)] != 0;
            int top = System.Math.Min(Y, LOWER);
            for (int z = 1; z < Z - 1; z++)
            for (int x = 1; x < X - 1; x++)
            {
                int run = 0;
                for (int y = 0; y < top; y++)
                    run = S(x, y, z) ? run + 1 : 0;
                if (run < 15)
                    continue;
                for (int y = top - run; y < top; y++)
                {
                    // A post, not a wall: few cells round it, and no two opposite ones (a wall runs through).
                    int around = 0;
                    bool line = false;
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dz != 0) && S(x + dx, y, z + dz))
                        {
                            around++;
                            line |= S(x - dx, y, z - dz);
                        }
                    if (around > 3 || line)
                        continue;
                    byte m = src[At(x, y, z)];
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (g.Mat[At(x + dx, y, z + dz)] == 0)
                            g.Mat[At(x + dx, y, z + dz)] = m;
                }
            }

            g.Solid = Count(g);
        }

        private static void Trim(Grid g, bool thin = false)
        {
            int X = g.X, Y = g.Y, Z = g.Z;
            int At(int x, int y, int z) => x + X * (y + Y * z);
            var src = (byte[])g.Mat.Clone();
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < X && y < Y && z < Z && src[At(x, y, z)] != 0;
            var cut = new bool[src.Length];

            // Slabs: vertical runs.
            for (int z = 0; z < Z; z++)
            for (int x = 0; x < X; x++)
            {
                int y = 3;
                while (y < Y)
                {
                    if (!S(x, y, z)) { y++; continue; }
                    int y0 = y;
                    while (y < Y && S(x, y, z)) y++;
                    int len = y - y0, mid = y0 + len / 2;
                    if (len >= 3 && len <= 8 && S(x - 1, mid, z) && S(x + 1, mid, z) && S(x, mid, z - 1) && S(x, mid, z + 1))
                        for (int k = y0; k < y - 2; k++)
                            cut[At(x, k, z)] = true;
                }
            }

            // Walls: runs along X, then along Z.
            for (int z = 0; z < Z; z++)
            for (int y = 3; y < Y; y++)
            {
                int x = 0;
                while (x < X)
                {
                    if (!S(x, y, z)) { x++; continue; }
                    int x0 = x;
                    while (x < X && S(x, y, z)) x++;
                    int len = x - x0, mid = x0 + len / 2;
                    int keep = thin && y >= LOWER ? 1 : 2;
                    if (len < keep + 1 || len > 8 || !S(mid, y - 1, z) || !S(mid, y + 1, z) || !S(mid, y, z - 1) || !S(mid, y, z + 1))
                        continue;
                    bool outerHigh = (x0 + x) * 0.5f > X * 0.5f;
                    for (int k = x0; k < x; k++)
                        if (outerHigh ? k < x - keep : k >= x0 + keep)
                            cut[At(k, y, z)] = true;
                }
            }

            for (int x = 0; x < X; x++)
            for (int y = 3; y < Y; y++)
            {
                int z = 0;
                while (z < Z)
                {
                    if (!S(x, y, z)) { z++; continue; }
                    int z0 = z;
                    while (z < Z && S(x, y, z)) z++;
                    int len = z - z0, mid = z0 + len / 2;
                    int keep = thin && y >= LOWER ? 1 : 2;
                    if (len < keep + 1 || len > 8 || !S(x, y - 1, mid) || !S(x, y + 1, mid) || !S(x - 1, y, mid) || !S(x + 1, y, mid))
                        continue;
                    bool outerHigh = (z0 + z) * 0.5f > Z * 0.5f;
                    for (int k = z0; k < z; k++)
                        if (outerHigh ? k < z - keep : k >= z0 + keep)
                            cut[At(x, y, k)] = true;
                }
            }

            for (int i = 0; i < cut.Length; i++)
                if (cut[i])
                    g.Mat[i] = 0;
            g.Solid = Count(g);
        }

        private static Texture2D Shrink(Texture2D t, int f)
        {
            int w = Mathf.Max(1, t.width / f), h = Mathf.Max(1, t.height / f);
            Color[] src = t.GetPixels();
            var dst = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color sum = Color.clear;
                for (int dy = 0; dy < f; dy++)
                for (int dx = 0; dx < f; dx++)
                    sum += src[Mathf.Min(t.width - 1, x * f + dx) + t.width * Mathf.Min(t.height - 1, y * f + dy)];
                dst[x + w * y] = sum / (f * f);
            }
            var o = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
            o.SetPixels(dst);
            o.Apply();
            return o;
        }

        private static Color[] Palette(out int[] candidateIds)
        {
            var holder = new GameObject("palette");
            var vs = holder.AddComponent<VoxelStructure>();
            var colors = new Color[Fields.Length];
            for (int i = 0; i < Fields.Length; i++)
            {
                FieldInfo f = typeof(VoxelStructure).GetField(Fields[i], BindingFlags.NonPublic | BindingFlags.Instance);
                colors[i] = f != null ? (Color)f.GetValue(vs) : Color.magenta;
            }
            Object.DestroyImmediate(holder);
            candidateIds = new int[Candidates.Length];
            for (int i = 0; i < Candidates.Length; i++)
                candidateIds[i] = Array.IndexOf(Fields, Candidates[i]);
            return colors;
        }

        private sealed class Grid
        {
            public int X, Y, Z, Solid;
            public byte[] Mat;     // material + 1, 0 empty; bit 7 bearing
            public float[] Best;
        }

        private static Grid Rasterise(List<Tri> tris, List<Surface> surfaces, Vector3 min, Vector3 max, float scale,
            Color[] palette, int[] candidateIds)
        {
            // Scaled about the footprint's middle and the base; the base at y 0, a voxel of margin round it.
            var pivot = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            Vector3 size = (max - min) * scale;
            var g = new Grid
            {
                X = Mathf.CeilToInt(size.x / VOXEL) + 2 * MARGIN, Y = Mathf.CeilToInt(size.y / VOXEL) + 2, Z = Mathf.CeilToInt(size.z / VOXEL) + 2 * MARGIN
            };
            g.Mat = new byte[g.X * g.Y * g.Z];
            g.Best = new float[g.Mat.Length];
            for (int i = 0; i < g.Best.Length; i++)
                g.Best[i] = float.MaxValue;
            var origin = new Vector3(-g.X * 0.5f * VOXEL, 0f, -g.Z * 0.5f * VOXEL);
            var cache = new Dictionary<int, byte>();
            int glassId = Array.IndexOf(Fields, "_glass") + 1;

            Vector3 ToGrid(Vector3 p) => ((p - pivot) * scale - origin) / VOXEL;

            foreach (Tri t in tris)
            {
                Vector3 a = ToGrid(t.A), b = ToGrid(t.B), c = ToGrid(t.C);
                Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c));
                int x0 = Mathf.Max(0, Mathf.FloorToInt(lo.x)), x1 = Mathf.Min(g.X - 1, Mathf.FloorToInt(hi.x));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(lo.y)), y1 = Mathf.Min(g.Y - 1, Mathf.FloorToInt(hi.y));
                int z0 = Mathf.Max(0, Mathf.FloorToInt(lo.z)), z1 = Mathf.Min(g.Z - 1, Mathf.FloorToInt(hi.z));
                Surface s = surfaces[t.Source];
                for (int z = z0; z <= z1; z++)
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var centre = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);
                    if (!Overlaps(centre, a, b, c))
                        continue;
                    Vector3 q = Closest(centre, a, b, c, out Vector3 bary);
                    float d = (q - centre).sqrMagnitude;
                    int i = x + g.X * (y + g.Y * z);
                    if (d >= g.Best[i])
                        continue;
                    Vector2 uv = t.UA * bary.x + t.UB * bary.y + t.UC * bary.z;
                    Color col = s.Texture != null ? s.Texture.GetPixelBilinear(uv.x, uv.y) : Color.gray;
                    col *= s.Tint;
                    if (s.Leaves && col.a < 0.45f)
                        continue;
                    byte m;
                    if (s.Glass)
                        m = (byte)glassId;
                    else
                    {
                        int key = (int)(col.r * 31f) | ((int)(col.g * 31f) << 5) | ((int)(col.b * 31f) << 10) | (s.Leaves ? 1 << 15 : 0);
                        if (!cache.TryGetValue(key, out m))
                        {
                            m = (byte)(Nearest(col, s.Leaves, palette, candidateIds) + 1);
                            cache[key] = m;
                        }
                    }
                    g.Best[i] = d;
                    g.Mat[i] = m;
                }
            }

            int solid = 0;
            foreach (byte v in g.Mat)
                if (v != 0)
                    solid++;
            g.Solid = solid;
            return g;
        }

        /// <summary>The palette material nearest a pack colour, in CIE Lab; leaves only among the greens.</summary>
        private static int Nearest(Color c, bool leaves, Color[] palette, int[] candidateIds)
        {
            // The pack's colours are brighter and stronger than our palette: their hue is matched first, toned down.
            Vector3 lab = Lab(c);
            lab.y *= 0.85f;
            lab.z *= 0.85f;
            int best = candidateIds[0];
            float bestD = float.MaxValue;
            foreach (int id in candidateIds)
            {
                string n = Fields[id];
                bool green = n is "_leaves" or "_leavesDark" or "_muddyGrass" or "_dryGrass";
                if (leaves != green)
                    continue;
                Vector3 d = Lab(palette[id]) - lab;
                // Lightness counts a bit less: our palette is darker and more muted than the pack's.
                float dist = d.x * d.x * 0.5f + d.y * d.y + d.z * d.z;
                if (dist < bestD)
                {
                    bestD = dist;
                    best = id;
                }
            }

            return best;
        }

        private static Vector3 Lab(Color c)
        {
            float Lin(float u) => u <= 0.04045f ? u / 12.92f : Mathf.Pow((u + 0.055f) / 1.055f, 2.4f);
            float r = Lin(c.r), g = Lin(c.g), b = Lin(c.b);
            float x = (r * 0.4124f + g * 0.3576f + b * 0.1805f) / 0.95047f;
            float y = r * 0.2126f + g * 0.7152f + b * 0.0722f;
            float z = (r * 0.0193f + g * 0.1192f + b * 0.9505f) / 1.08883f;
            float F(float t) => t > 0.008856f ? Mathf.Pow(t, 1f / 3f) : 7.787f * t + 16f / 116f;
            float fx = F(x), fy = F(y), fz = F(z);
            return new Vector3(116f * fy - 16f, 500f * (fx - fy), 200f * (fy - fz));
        }

        /// <summary>
        /// The skeleton: a voxel in a vertical run of at least a metre bears (walls, posts), and so does what lies
        /// within three voxels of one on the same level (slab edges, lintels).
        /// </summary>
        private static void Bearing(Grid g)
        {
            var wall = new bool[g.Mat.Length];
            for (int z = 0; z < g.Z; z++)
            for (int x = 0; x < g.X; x++)
            {
                int run = 0;
                for (int y = 0; y <= g.Y; y++)
                {
                    bool solid = y < g.Y && g.Mat[x + g.X * (y + g.Y * z)] != 0;
                    if (solid)
                    {
                        run++;
                        continue;
                    }

                    if (run >= 10)
                        for (int k = y - run; k < y; k++)
                            wall[x + g.X * (k + g.Y * z)] = true;
                    run = 0;
                }
            }

            for (int z = 0; z < g.Z; z++)
            for (int y = 0; y < g.Y; y++)
            for (int x = 0; x < g.X; x++)
            {
                int i = x + g.X * (y + g.Y * z);
                if (g.Mat[i] == 0)
                    continue;
                bool bear = wall[i];
                for (int dz = -3; dz <= 3 && !bear; dz++)
                for (int dx = -3; dx <= 3 && !bear; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx >= 0 && nz >= 0 && nx < g.X && nz < g.Z && wall[nx + g.X * (y + g.Y * nz)])
                        bear = true;
                }
                if (bear)
                    g.Mat[i] |= 0x80;
            }
        }

        /// <summary>Header (x, y, z, storey voxels as int32), then runs: a count byte (1..255) and the value.</summary>
        private static void Write(string pack, Grid g, float scale)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream);
            w.Write(g.X);
            w.Write(g.Y);
            w.Write(g.Z);
            w.Write(Mathf.Max(12, Mathf.RoundToInt(3.2f * scale / VOXEL)));
            int i = 0;
            while (i < g.Mat.Length)
            {
                byte v = g.Mat[i];
                int n = 1;
                while (i + n < g.Mat.Length && g.Mat[i + n] == v && n < 255)
                    n++;
                w.Write((byte)n);
                w.Write(v);
                i += n;
            }
            w.Flush();
            File.WriteAllBytes($"{OUT}/{pack}.bytes", stream.ToArray());
        }

        /// <summary>
        /// One pass of a mode filter over the materials: a voxel whose neighbours (of 26) mostly hold another material
        /// takes it. The atlas's colour often falls between two of ours and came out as a chequer of both.
        /// Glass and leaves keep theirs.
        /// </summary>
        private static void Smooth(Grid g)
        {
            int glass = Id("_glass"), leaves = Id("_leaves"), dark = Id("_leavesDark");
            var src = (byte[])g.Mat.Clone();
            var counts = new int[64];
            for (int z = 0; z < g.Z; z++)
            for (int y = 0; y < g.Y; y++)
            for (int x = 0; x < g.X; x++)
            {
                int i = x + g.X * (y + g.Y * z);
                int own = src[i];
                if (own == 0 || own == glass || own == leaves || own == dark)
                    continue;
                System.Array.Clear(counts, 0, counts.Length);
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, ny = y + dy, nz = z + dz;
                    if (nx < 0 || ny < 0 || nz < 0 || nx >= g.X || ny >= g.Y || nz >= g.Z)
                        continue;
                    int m = src[nx + g.X * (ny + g.Y * nz)];
                    if (m != 0 && m != glass && m < counts.Length)
                        counts[m]++;
                }
                int best = own;
                for (int m = 1; m < counts.Length; m++)
                    if (counts[m] > counts[best])
                        best = m;
                if (best != own && counts[best] >= counts[own] + 3)
                    g.Mat[i] = (byte)best;
            }
        }

        // ---------------------------------------------------------------- weather

        private static int Id(string field) => Array.IndexOf(Fields, field) + 1;

        private static int Stable(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in s)
                    h = h * 31 + c;
                return h;
            }
        }

        private static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(seed * 2654435761u);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>
        /// What the years did to it, painted into the voxels (the user: «детали типа растений, пыли и грязи тоже нужно
        /// вокселизировать»): grime at the foot of every wall, streaks down the facades, dirty patches, moss on the
        /// roofs; ivy strands with leaf clusters hanging from the roof edges, bushes and rubble piles at its foot and
        /// a few on the roofs. All in the grid: it is broken and falls with the building.
        /// </summary>
        private static void Weather(Grid g, int seed)
        {
            var dirty = new Dictionary<int, int>
            {
                { Id("_mortar"), Id("_concrete") }, { Id("_linen"), Id("_trim") }, { Id("_trim"), Id("_stucco") },
                { Id("_stucco"), Id("_stone") }, { Id("_concrete"), Id("_stone") }, { Id("_stone"), Id("_joint") },
                { Id("_brick"), Id("_brickRed") }, { Id("_brickRed"), Id("_joint") }, { Id("_brickYellow"), Id("_stone") },
                { Id("_wood"), Id("_panel") }, { Id("_floorWood"), Id("_furniture") }, { Id("_panel"), Id("_iron") },
                { Id("_slate"), Id("_joint") }, { Id("_wallpaper3"), Id("_stone") }, { Id("_wallpaper1"), Id("_joint") },
                { Id("_fabric"), Id("_carpet") }, { Id("_roof"), Id("_panel") }, { Id("_pot"), Id("_brickRed") },
                { Id("_furniture"), Id("_iron") },
                { Id("_paintLight"), Id("_stucco") }, { Id("_paintOchre"), Id("_wallpaper3") }, { Id("_paintTeal"), Id("_wallpaper1") },
                { Id("_plank"), Id("_floorWood") }, { Id("_paintRed"), Id("_fabric") }
            };
            int leaves = Id("_leaves"), dark = Id("_leavesDark"), moss = Id("_muddyGrass"), dry = Id("_dryGrass");
            int[] rubble = { Id("_joint"), Id("_stone"), Id("_concrete"), Id("_iron"), Id("_wood") };
            int X = g.X, Y = g.Y, Z = g.Z;
            int At(int x, int y, int z) => x + X * (y + Y * z);
            bool In(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < X && y < Y && z < Z;
            bool Solid(int x, int y, int z) => In(x, y, z) && g.Mat[At(x, y, z)] != 0;
            void Dirty(int i)
            {
                if (dirty.TryGetValue(g.Mat[i], out int d))
                    g.Mat[i] = (byte)d;
            }

            // The facades: a voxel with open air beside it.
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            var original = (byte[])g.Mat.Clone();
            for (int z = 0; z < Z; z++)
            for (int y = 0; y < Y; y++)
            for (int x = 0; x < X; x++)
            {
                int i = At(x, y, z);
                if (original[i] == 0)
                    continue;
                bool side = false;
                for (int k = 0; k < 4 && !side; k++)
                    side = In(x + dx[k], y, z + dz[k]) && original[At(x + dx[k], y, z + dz[k])] == 0;
                bool top = !In(x, y + 1, z) || original[At(x, y + 1, z)] == 0;
                if (side)
                {
                    // Grime at the foot, splashed up unevenly; streaks down from above; dirty patches.
                    float foot = 4f + 7f * Hash(x / 5, 0, z / 5, seed);
                    bool streak = Hash(x, 7, z, seed) < 0.05f && Hash(x, y / 9, z, seed + 1) < 0.4f;
                    bool patch = Hash(x / 7, y / 6, z / 7, seed + 2) < 0.05f;
                    if (y < foot || streak || patch)
                        Dirty(i);
                }
                else if (top && y > 6 && Hash(x / 6, y, z / 6, seed + 3) < 0.12f && Hash(x, y, z, seed + 4) < 0.8f)
                    g.Mat[i] = (byte)moss;
            }

            // Ivy: strands from the roof edges down the walls, a leaf cluster every few voxels.
            for (int z = 0; z < Z; z++)
            for (int x = 0; x < X; x++)
            {
                if (Hash(x, 11, z, seed) > 0.018f)
                    continue;
                int yTop = -1;
                for (int y = Y - 1; y >= 0 && yTop < 0; y--)
                    if (original[At(x, y, z)] != 0)
                        yTop = y;
                if (yTop < 12)
                    continue;
                for (int k = 0; k < 4; k++)
                {
                    int ox = x + dx[k], oz = z + dz[k];
                    if (!In(ox, yTop, oz) || original[At(ox, yTop, oz)] != 0)
                        continue;
                    int length = 15 + (int)(Hash(x, 13, z, seed) * 45f);
                    for (int s = 0; s < length; s++)
                    {
                        int y = yTop - s;
                        if (y < 1 || !Solid(x, y, z))
                            break;
                        if (g.Mat[At(ox, y, oz)] == 0)
                            g.Mat[At(ox, y, oz)] = (byte)dark;
                        if (s % 4 != 2)
                            continue;
                        // A cluster round the strand, against the wall.
                        for (int a = -1; a <= 1; a++)
                        for (int b = -1; b <= 1; b++)
                        {
                            int cx = ox + (dz[k] != 0 ? a : 0), cy = y + b, cz = oz + (dx[k] != 0 ? a : 0);
                            if (In(cx, cy, cz) && g.Mat[At(cx, cy, cz)] == 0 && Hash(cx, cy, cz, seed + 5) < 0.6f)
                                g.Mat[At(cx, cy, cz)] = (byte)(Hash(cx, cy, cz, seed + 6) < 0.5f ? leaves : dark);
                        }
                    }
                    break;
                }
            }

            // Bushes and rubble at the foot of the walls, a few clumps on the roofs.
            void Clump(int cx, int cy, int cz, int r, int h, bool green)
            {
                for (int z = cz - r; z <= cz + r; z++)
                for (int x = cx - r; x <= cx + r; x++)
                for (int y = cy; y < cy + h; y++)
                {
                    if (!In(x, y, z) || g.Mat[At(x, y, z)] != 0)
                        continue;
                    float d = new Vector3((x - cx) / (float)r, (y - cy) / (float)h, (z - cz) / (float)r).magnitude;
                    if (d > 0.75f + 0.35f * Hash(x, y, z, seed + 7))
                        continue;
                    if (y > cy && !Solid(x, y - 1, z))
                        continue;
                    float pick = Hash(x, y, z, seed + 8);
                    g.Mat[At(x, y, z)] = (byte)(green
                        ? (pick < 0.45f ? dark : pick < 0.8f ? leaves : pick < 0.92f ? moss : dry)
                        : rubble[(int)(pick * rubble.Length) % rubble.Length]);
                }
            }

            int placed = 0;
            for (int tries = 0; tries < 4000 && placed < 22; tries++)
            {
                int x = (int)(Hash(tries, 1, 3, seed) * X), z = (int)(Hash(tries, 2, 5, seed) * Z);
                if (original[At(x, 0, z)] != 0)
                    continue;
                bool nearWall = false;
                for (int k = 0; k < 4 && !nearWall; k++)
                for (int s = 1; s <= 3 && !nearWall; s++)
                    nearWall = In(x + dx[k] * s, 1, z + dz[k] * s) && original[At(x + dx[k] * s, 1, z + dz[k] * s)] != 0;
                if (!nearWall)
                    continue;
                bool green = placed % 3 != 2;
                Clump(x, 0, z, green ? 3 + (int)(Hash(tries, 4, 4, seed) * 3f) : 2 + (int)(Hash(tries, 5, 5, seed) * 2f),
                    green ? 4 + (int)(Hash(tries, 6, 6, seed) * 5f) : 2 + (int)(Hash(tries, 7, 7, seed) * 2f), green);
                placed++;
            }

            int onRoof = 0;
            for (int tries = 0; tries < 3000 && onRoof < 5; tries++)
            {
                int x = (int)(Hash(tries, 9, 1, seed) * X), z = (int)(Hash(tries, 10, 2, seed) * Z);
                int y = Y - 1;
                while (y > 0 && original[At(x, y, z)] == 0)
                    y--;
                if (y < 15 || y >= Y - 4)
                    continue;
                Clump(x, y + 1, z, 2 + (int)(Hash(tries, 11, 3, seed) * 2f), 2 + (int)(Hash(tries, 12, 4, seed) * 3f), onRoof % 2 == 0);
                onRoof++;
            }

            int solid = 0;
            foreach (byte v in g.Mat)
                if (v != 0)
                    solid++;
            g.Solid = solid;
        }

        // ---------------------------------------------------------------- geometry

        /// <summary>Whether the unit voxel at <paramref name="c"/> touches the triangle (separating axes).</summary>
        private static bool Overlaps(Vector3 c, Vector3 a, Vector3 b, Vector3 d)
        {
            Vector3 v0 = a - c, v1 = b - c, v2 = d - c;
            const float h = 0.5f;
            if (Mathf.Max(v0.x, Mathf.Max(v1.x, v2.x)) < -h || Mathf.Min(v0.x, Mathf.Min(v1.x, v2.x)) > h) return false;
            if (Mathf.Max(v0.y, Mathf.Max(v1.y, v2.y)) < -h || Mathf.Min(v0.y, Mathf.Min(v1.y, v2.y)) > h) return false;
            if (Mathf.Max(v0.z, Mathf.Max(v1.z, v2.z)) < -h || Mathf.Min(v0.z, Mathf.Min(v1.z, v2.z)) > h) return false;
            Vector3 e0 = v1 - v0, e1 = v2 - v1, e2 = v0 - v2;
            Vector3 n = Vector3.Cross(e0, e1);
            float r = h * (Mathf.Abs(n.x) + Mathf.Abs(n.y) + Mathf.Abs(n.z));
            if (Mathf.Abs(Vector3.Dot(n, v0)) > r) return false;
            foreach (Vector3 e in new[] { e0, e1, e2 })
            {
                foreach (Vector3 axis in new[] { new Vector3(0f, -e.z, e.y), new Vector3(e.z, 0f, -e.x), new Vector3(-e.y, e.x, 0f) })
                {
                    float p0 = Vector3.Dot(v0, axis), p1 = Vector3.Dot(v1, axis), p2 = Vector3.Dot(v2, axis);
                    float rad = h * (Mathf.Abs(axis.x) + Mathf.Abs(axis.y) + Mathf.Abs(axis.z));
                    if (Mathf.Min(p0, Mathf.Min(p1, p2)) > rad || Mathf.Max(p0, Mathf.Max(p1, p2)) < -rad)
                        return false;
                }
            }

            return true;
        }

        /// <summary>The point of triangle abc nearest p, and its barycentric weights.</summary>
        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out Vector3 bary)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { bary = new Vector3(1, 0, 0); return a; }
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { bary = new Vector3(0, 1, 0); return b; }
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) { float v = d1 / (d1 - d3); bary = new Vector3(1 - v, v, 0); return a + ab * v; }
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { bary = new Vector3(0, 0, 1); return c; }
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) { float w = d2 / (d2 - d6); bary = new Vector3(1 - w, 0, w); return a + ac * w; }
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && d4 - d3 >= 0f && d5 - d6 >= 0f)
            {
                float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                bary = new Vector3(0, 1 - w, w);
                return b + (c - b) * w;
            }
            float denom = 1f / (va + vb + vc);
            float vv = vb * denom, ww = vc * denom;
            bary = new Vector3(1 - vv - ww, vv, ww);
            return a + ab * vv + ac * ww;
        }
    }
}
