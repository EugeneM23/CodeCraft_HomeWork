using System.Collections.Generic;
using System.IO;
using Game.Voxels;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Voxel icons, made offline as small pixel-art PNGs (point-filtered sprites in Assets/Game/Sprites/UI/Pixel/Icons):
    /// little cubes seen from above at three quarters, each face shaded (top, left, right), each cube a touch
    /// lighter or darker, with a dark outline. Three sources:
    /// - our own voxel models: the parts of the tank (Tank_01's VoxelizedModel.Voxelize) for the weapon and module
    ///   slots, the horde's monster meshes run through MeshVoxelizer for monster icons;
    /// - the pack's icons for the rest (skills): the icon cut to a grid of cells, each cell a column of cubes.
    /// Icons are near white, so the views tint them by state as before (UiIconSetConfig.Show). The cubes are
    /// rasterised on the CPU (no camera, no render pipeline): it runs in batch mode and gives crisp pixels.
    /// </summary>
    public static class UiVoxelIcons
    {
        public const string FOLDER = UiPixelArt.FOLDER + "/Icons";
        private const int SIZE = 64;
        private const int GRID = 15;
        private const string TANK = "Assets/Game/Prefabs/Vehicles/Tank_01.prefab";

        /// <summary>Slot and module ids drawn from a part of the tank (a path below the tank, matched by name).</summary>
        private static readonly Dictionary<string, string[]> TankParts = new()
        {
            { nameof(ModuleSlot.Gun), new[] { "Gun", "Barrel" } },
            { nameof(ModuleSlot.Armor), new[] { "Hull" } },
            { nameof(ModuleSlot.Tracks), new[] { "TrackL", "Wheel_L" } },
            { nameof(ModuleSlot.MachineGun), new[] { "MG", "MachineGun", "Machinegun" } },
            { "turret", new[] { "Turret" } }
        };

        private static readonly Dictionary<string, string> Monsters = new()
        {
            { "monster_regax", "Assets/Game/Horde/Art/SM_HordeRegax.asset" },
            { "monster_roach", "Assets/Game/Horde/Art/SM_HordeRoach.asset" },
            { "monster_zombie", "Assets/Game/Horde/Art/SM_HordeZombie.asset" }
        };

        private static Dictionary<string, List<(Vector3, Color)>> s_tankParts;

        [MenuItem("Tools/UI/Pixel Art/Rebake Voxel Icons")]
        public static void Rebake()
        {
            if (Directory.Exists(FOLDER))
                foreach (string file in Directory.GetFiles(FOLDER, "*.png"))
                    AssetDatabase.DeleteAsset(file.Replace('\\', '/'));
            s_tankParts = null;
            UiIconSetBuilder.Ensure();
            foreach (string id in Monsters.Keys)
                Monster(id);
        }

        /// <summary>
        /// The voxel icon for an id of a table (skill, slot, module): from the tank's part when one fits (seen
        /// from above at three quarters), else from the pack's icon (seen nearly from the front, so its silhouette
        /// reads).
        /// </summary>
        public static Sprite Icon(string table, string id, string packIconPath)
        {
            string path = $"{FOLDER}/{table}_{id}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
                return sprite;

            List<(Vector3, Color)> voxels = null;
            if (TankParts.TryGetValue(id, out string[] names))
                voxels = TankPart(names);
            if (voxels != null && voxels.Count > 0)
                return Save(path, Render(Coarsen(voxels, 16f), 30f, 32f));
            voxels = Extrude(UiPackSprites.Icon(packIconPath));
            if (voxels == null || voxels.Count == 0)
                return UiPixelArt.PixelIcon(UiPackSprites.Icon(packIconPath), 52f);
            return Save(path, Render(voxels, 10f, 12f));
        }

        /// <summary>A monster's portrait from its horde mesh (monster_regax, monster_roach, monster_zombie).</summary>
        public static Sprite Monster(string id)
        {
            string path = $"{FOLDER}/{id}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null || !Monsters.TryGetValue(id, out string meshPath))
                return sprite;
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
                return null;
            Bounds b = mesh.bounds;
            float voxel = Mathf.Max(b.size.x, b.size.y, b.size.z) / 22f;
            var sources = new List<MeshVoxelizer.Source>
            {
                new() { Mesh = mesh, ToSpace = Matrix4x4.identity, Color = new Color(0.86f, 0.84f, 0.8f) }
            };
            if (!MeshVoxelizer.Voxelize(sources, voxel, 0f, 1, out MeshVoxelizer.Result grid))
                return null;
            List<(Vector3, Color)> voxels = FromGrid(grid, Matrix4x4.identity, voxel);
            grid.Voxels.Dispose();
            grid.Palette.Dispose();
            return Save(path, Render(voxels, 35f, 25f));
        }

        // ---------------------------------------------------------------- sources

        private static List<(Vector3, Color)> TankPart(string[] names)
        {
            if (s_tankParts == null)
            {
                s_tankParts = new Dictionary<string, List<(Vector3, Color)>>();
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TANK);
                if (prefab == null)
                    return null;
                GameObject tank = Object.Instantiate(prefab);
                tank.hideFlags = HideFlags.HideAndDontSave;
                try
                {
                    VoxelizedModel model = tank.GetComponentInChildren<VoxelizedModel>(true);
                    if (model == null)
                        return null;
                    foreach (VoxelizedModel.Part part in model.Voxelize())
                    {
                        // Into the tank's space, one unit per voxel
                        Matrix4x4 toTank = tank.transform.worldToLocalMatrix * part.Root.localToWorldMatrix;
                        float size = VoxelSizeOf(model);
                        var list = FromGrid(part.Grid, toTank, size);
                        s_tankParts[part.Root.name] = list;
                        Debug.Log($"{nameof(UiVoxelIcons)}: tank part {part.Root.name} {list.Count} voxels");
                        part.Grid.Voxels.Dispose();
                        part.Grid.Palette.Dispose();
                    }
                }
                finally
                {
                    Object.DestroyImmediate(tank);
                }
            }

            // Every part whose name has one of the names (one side's track: its runs and its wheels)
            var union = new List<(Vector3, Color)>();
            foreach (var pair in s_tankParts)
                foreach (string name in names)
                    if (pair.Key.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        union.AddRange(pair.Value);
                        break;
                    }
            return union.Count > 0 ? Whiten(union) : null;
        }

        private static float VoxelSizeOf(VoxelizedModel model)
        {
            SerializedObject so = new(model);
            SerializedProperty size = so.FindProperty("_voxelSize");
            return size != null ? size.floatValue : 0.1f;
        }

        /// <summary>Solid voxels of a grid as cube centres (in the given space, one unit per voxel) and colours.</summary>
        private static List<(Vector3, Color)> FromGrid(MeshVoxelizer.Result grid, Matrix4x4 toSpace, float voxelSize)
        {
            var list = new List<(Vector3, Color)>();
            int sx = grid.Size.x, sy = grid.Size.y, sz = grid.Size.z;
            Vector3 origin = new(grid.Origin.x, grid.Origin.y, grid.Origin.z);
            for (int z = 0; z < sz; z++)
            for (int y = 0; y < sy; y++)
            for (int x = 0; x < sx; x++)
            {
                byte v = grid.Voxels[x + sx * (y + sy * z)];
                if (v == 0)
                    continue;
                Vector3 local = origin + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * voxelSize;
                Vector3 p = toSpace.MultiplyPoint3x4(local) / voxelSize;
                list.Add((p, grid.Palette[v]));
            }
            return list;
        }

        /// <summary>Colours toward bone white, keeping a little of the tone (the views tint icons by state).</summary>
        private static List<(Vector3, Color)> Whiten(List<(Vector3, Color)> voxels)
        {
            var list = new List<(Vector3, Color)>(voxels.Count);
            foreach ((Vector3 p, Color c) in voxels)
            {
                float l = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                float v = Mathf.Lerp(0.72f, 1f, Mathf.Clamp01(l * 1.6f));
                list.Add((p, new Color(v, v * 0.98f, v * 0.94f)));
            }
            return list;
        }

        /// <summary>A pack icon cut into GRID cells, each opaque cell a column two cubes deep (bright cells three).</summary>
        private static List<(Vector3, Color)> Extrude(Sprite icon)
        {
            if (icon == null)
                return null;
            Sprite cells = UiPixelArt.PixelSprite(icon, Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(icon.rect.width, icon.rect.height) / GRID)));
            Texture2D texture = cells.texture;
            string path = AssetDatabase.GetAssetPath(texture);
            byte[] png = File.ReadAllBytes(path);
            Texture2D readable = new(2, 2, TextureFormat.RGBA32, false);
            readable.LoadImage(png);
            var list = new List<(Vector3, Color)>();
            for (int y = 0; y < readable.height; y++)
            for (int x = 0; x < readable.width; x++)
            {
                Color c = readable.GetPixel(x, y);
                if (c.a < 0.5f)
                    continue;
                float l = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                int depth = l > 0.7f ? 3 : 2;
                float v = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(l));
                for (int z = 0; z < depth; z++)
                    list.Add((new Vector3(x, y, -z), new Color(v, v * 0.98f, v * 0.94f)));
            }
            Object.DestroyImmediate(readable);
            return list;
        }

        /// <summary>
        /// Merges voxels into cubes so the model is about `across` cubes over its largest side (a detailed part
        /// would be mush at icon size); each cube takes the mean colour of what fell in it.
        /// </summary>
        private static List<(Vector3, Color)> Coarsen(List<(Vector3 p, Color c)> voxels, float across)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var v in voxels)
            {
                min = Vector3.Min(min, v.p);
                max = Vector3.Max(max, v.p);
            }
            Vector3 extent = max - min;
            float cell = Mathf.Max(1f, Mathf.Max(extent.x, extent.y, extent.z) / across);
            var cells = new Dictionary<Vector3Int, (Color sum, int count)>();
            foreach (var v in voxels)
            {
                Vector3 q = (v.p - min) / cell;
                Vector3Int key = new(Mathf.FloorToInt(q.x), Mathf.FloorToInt(q.y), Mathf.FloorToInt(q.z));
                cells.TryGetValue(key, out var acc);
                cells[key] = (acc.sum + v.c, acc.count + 1);
            }
            // A cube only where enough of the cell was solid (thin shells would be lace otherwise: keep a quarter)
            float minCount = Mathf.Max(1f, cell * cell * 0.15f);
            var list = new List<(Vector3, Color)>(cells.Count);
            foreach (var pair in cells)
                if (pair.Value.count >= minCount)
                    list.Add(((Vector3)pair.Key, pair.Value.sum / pair.Value.count));
            return list;
        }

        // ---------------------------------------------------------------- render

        /// <summary>
        /// Cubes rasterised into a SIZE² image: the view turned by yaw and tilted by pitch, painter's order (far
        /// first), three faces per cube shaded 1 / 0.78 / 0.6, a per-cube shade, a one-pixel dark outline.
        /// </summary>
        private static Color32[] Render(List<(Vector3 p, Color c)> voxels, float yaw, float pitch)
        {
            Quaternion view = Quaternion.Euler(pitch, yaw, 0f);
            Quaternion inverse = Quaternion.Inverse(view);
            // Camera looks along +z in view space; to view space: inverse rotation.
            Vector3 centre = Vector3.zero;
            foreach (var v in voxels)
                centre += v.p;
            centre /= voxels.Count;

            Vector3[] corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);

            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            var projected = new List<(Vector3 centre, int index)>(voxels.Count);
            for (int i = 0; i < voxels.Count; i++)
            {
                Vector3 q = inverse * (voxels[i].p - centre);
                projected.Add((q, i));
                minX = Mathf.Min(minX, q.x - 0.9f); maxX = Mathf.Max(maxX, q.x + 0.9f);
                minY = Mathf.Min(minY, q.y - 0.9f); maxY = Mathf.Max(maxY, q.y + 0.9f);
            }
            float scale = (SIZE - 6) / Mathf.Max(maxX - minX, maxY - minY);
            Vector2 offset = new(SIZE * 0.5f - (minX + maxX) * 0.5f * scale, SIZE * 0.5f - (minY + maxY) * 0.5f * scale);
            projected.Sort((a, b) => b.centre.z.CompareTo(a.centre.z)); // far first

            // Faces: normal in model space, the four corner indices, the shade.
            (Vector3 n, int[] c, float s)[] faces =
            {
                (Vector3.up, new[] { 2, 3, 7, 6 }, 1f),
                (Vector3.down, new[] { 0, 1, 5, 4 }, 0.5f),
                (Vector3.left, new[] { 0, 2, 6, 4 }, 0.78f),
                (Vector3.right, new[] { 1, 3, 7, 5 }, 0.6f),
                (Vector3.forward, new[] { 4, 5, 7, 6 }, 0.6f),
                (Vector3.back, new[] { 0, 1, 3, 2 }, 0.78f)
            };

            var image = new Color32[SIZE * SIZE];
            var solid = new bool[SIZE * SIZE];
            Vector2[] quad = new Vector2[4];
            foreach ((Vector3 q, int index) in projected)
            {
                Vector3 p = voxels[index].p;
                Color c = voxels[index].c * UiCubeBar.Shade(Mathf.RoundToInt(p.x * 7 + p.z), Mathf.RoundToInt(p.y * 3 - p.z));
                foreach (var face in faces)
                {
                    Vector3 nv = inverse * face.n;
                    if (nv.z >= 0f)
                        continue; // facing away (camera looks along +z)
                    for (int k = 0; k < 4; k++)
                    {
                        Vector3 corner = inverse * corners[face.c[k]] + q;
                        quad[k] = new Vector2(corner.x * scale, corner.y * scale) + offset;
                    }
                    Color fc = c * face.s;
                    fc.a = 1f;
                    FillQuad(image, solid, quad, fc);
                }
            }

            // One-pixel dark outline round the silhouette
            var outlined = (Color32[])image.Clone();
            for (int y = 0; y < SIZE; y++)
            for (int x = 0; x < SIZE; x++)
            {
                if (solid[y * SIZE + x])
                    continue;
                bool edge = false;
                for (int dy = -1; dy <= 1 && !edge; dy++)
                for (int dx = -1; dx <= 1 && !edge; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    edge = nx >= 0 && ny >= 0 && nx < SIZE && ny < SIZE && solid[ny * SIZE + nx];
                }
                if (edge)
                    outlined[y * SIZE + x] = new Color32(10, 10, 9, 230);
            }
            return outlined;
        }

        private static void FillQuad(Color32[] image, bool[] solid, Vector2[] q, Color colour)
        {
            float minX = Mathf.Min(q[0].x, q[1].x, q[2].x, q[3].x), maxX = Mathf.Max(q[0].x, q[1].x, q[2].x, q[3].x);
            float minY = Mathf.Min(q[0].y, q[1].y, q[2].y, q[3].y), maxY = Mathf.Max(q[0].y, q[1].y, q[2].y, q[3].y);
            Color32 c32 = colour;
            for (int y = Mathf.Max(0, Mathf.FloorToInt(minY)); y <= Mathf.Min(SIZE - 1, Mathf.CeilToInt(maxY)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(minX)); x <= Mathf.Min(SIZE - 1, Mathf.CeilToInt(maxX)); x++)
            {
                Vector2 p = new(x + 0.5f, y + 0.5f);
                if (!Inside(q, p))
                    continue;
                image[y * SIZE + x] = c32;
                solid[y * SIZE + x] = true;
            }
        }

        private static bool Inside(Vector2[] q, Vector2 p)
        {
            bool pos = false, neg = false;
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = q[i], b = q[(i + 1) & 3];
                float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                if (cross > 0.0001f) pos = true;
                else if (cross < -0.0001f) neg = true;
                if (pos && neg)
                    return false;
            }
            return true;
        }

        private static Sprite Save(string path, Color32[] pixels)
        {
            UiFactory.EnsureFolder(FOLDER);
            Texture2D texture = new(SIZE, SIZE, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
