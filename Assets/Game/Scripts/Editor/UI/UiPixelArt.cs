using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// The voxel look of the UI, baked offline: every Synty pack sprite an Image draws is swapped for a pixelised
    /// copy whose texels are GRID screen pixels at 1080p (the size of a voxel on screen). A copy is the source
    /// downsampled by a block of texels (alpha-weighted mean, alpha in four steps), point-filtered, with its 9-slice
    /// border and pivot kept and its pixels-per-unit divided by the block, so it draws at the same size and the
    /// pack's layout and animations stay as they are. White HUD sprites (tinted by the builders) keep their grunge
    /// as four grey steps; coloured art (rusty metal, glass) is muted and mapped to the voxel palette.
    /// Copies live in Assets/Game/Sprites/UI/Pixel/ (named by sprite and block) and are made once; Tools/UI/Pixel
    /// Art/Rebake makes them again. UiFactory.SavePrefab calls Apply on every UI prefab it saves.
    /// </summary>
    public static class UiPixelArt
    {
        /// <summary>Screen pixels of one UI pixel at 1080p.</summary>
        public const float GRID = 4f;
        public const string FOLDER = "Assets/Game/Sprites/UI/Pixel";
        private const float CANVAS_PPU = 100f;
        private const int MAX_BLOCK = 64;

        /// <summary>
        /// The voxel world's muted night tones (a lit VoxelSandbox frame, median cut, desaturated to a third) and
        /// the muted accents and rust of the UI.
        /// </summary>
        private static readonly Color32[] Palette =
        {
            C(105, 107, 109), C(78, 79, 80), C(68, 67, 66), C(64, 67, 70), C(58, 56, 55), C(54, 54, 55),
            C(52, 53, 55), C(48, 51, 55), C(49, 42, 42), C(41, 40, 41), C(39, 41, 44), C(32, 31, 31),
            C(29, 31, 34), C(22, 22, 23), C(14, 14, 14), C(4, 4, 4),
            // accents: dirty ochre, dried blood, bone, moss, slate
            C(148, 128, 72), C(96, 84, 52), C(112, 42, 38), C(46, 28, 27), C(170, 164, 150), C(120, 116, 108),
            C(78, 94, 66), C(86, 102, 112),
            // rust and worn metal
            C(92, 70, 52), C(120, 92, 64), C(70, 54, 44), C(138, 128, 112), C(96, 92, 86)
        };

        private static readonly Dictionary<(string, int), Sprite> Sprites = new();
        private static readonly Dictionary<(string, int), Texture2D> Textures = new();
        private static bool s_rebake;

        [MenuItem("Tools/UI/Pixel Art/Rebake")]
        public static void Rebake()
        {
            Sprites.Clear();
            Textures.Clear();
            s_rebake = true;
            try
            {
                UiAllBuilder.Build();
            }
            finally
            {
                s_rebake = false;
            }
        }

        /// <summary>Swaps every pack sprite and texture under the root for its pixel copy (see the class summary).</summary>
        public static void Apply(GameObject root)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
                if (rect.GetComponent<LayoutGroup>() != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            var chosen = new Dictionary<Sprite, Sprite>();
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (!IsPack(image.sprite))
                    continue;
                Sprite source = image.sprite;
                image.sprite = PixelSprite(source, BlockFor(image));
                chosen.TryAdd(source, image.sprite);
            }

            foreach (RawImage raw in root.GetComponentsInChildren<RawImage>(true))
            {
                if (raw.texture is not Texture2D texture || !IsPack(texture))
                    continue;
                float width = raw.rectTransform.rect.width > 1f ? raw.rectTransform.rect.width : 96f * raw.uvRect.width;
                float screenPerTexel = width / Mathf.Max(1f, raw.uvRect.width * texture.width);
                raw.texture = PixelTexture(texture, Block(screenPerTexel));
            }

            // Sprites the views put on at run time (serialized on their components)
            foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour == null || behaviour is Graphic)
                    continue;
                SerializedObject so = new(behaviour);
                SerializedProperty property = so.GetIterator();
                bool changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference ||
                        property.objectReferenceValue is not Sprite sprite || !IsPack(sprite))
                        continue;
                    property.objectReferenceValue = chosen.TryGetValue(sprite, out Sprite pixel)
                        ? pixel
                        : PixelSprite(sprite, Mathf.Max(1, Mathf.RoundToInt(sprite.rect.width / 32f)));
                    changed = true;
                }
                if (changed)
                    so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>The pixel copy of a pack icon drawn about the given size on screen (icon sets).</summary>
        public static Sprite PixelIcon(Sprite source, float drawnSize) =>
            source == null ? null : PixelSprite(source, Block(drawnSize / Mathf.Max(1f, Mathf.Max(source.rect.width, source.rect.height))));

        private static bool IsPack(Object asset) =>
            asset != null && AssetDatabase.GetAssetPath(asset).StartsWith(UiPackSprites.ROOT);

        private static int Block(float screenPerTexel) =>
            Mathf.Clamp(Mathf.RoundToInt(GRID / Mathf.Max(0.01f, screenPerTexel)), 1, MAX_BLOCK);

        /// <summary>Texels of the source per UI pixel, from how the image draws the sprite.</summary>
        private static int BlockFor(Image image)
        {
            Sprite sprite = image.sprite;
            if (image.type is Image.Type.Sliced or Image.Type.Tiled && sprite.border != Vector4.zero)
                return Block(CANVAS_PPU / (sprite.pixelsPerUnit * image.pixelsPerUnitMultiplier));

            Vector2 size = image.rectTransform.rect.size;
            LayoutElement layout = image.GetComponent<LayoutElement>();
            if (size.x < 1f && layout != null && layout.preferredWidth > 0f)
                size = new Vector2(layout.preferredWidth, layout.preferredHeight > 0f ? layout.preferredHeight : layout.preferredWidth);
            if (size.x < 1f || size.y < 1f)
                return Block(48f / Mathf.Max(sprite.rect.width, sprite.rect.height));
            float sx = size.x / sprite.rect.width;
            float sy = size.y / sprite.rect.height;
            return Block(image.preserveAspect ? Mathf.Min(sx, sy) : 0.5f * (sx + sy));
        }

        public static Sprite PixelSprite(Sprite source, int block)
        {
            if (source == null)
                return null;
            string sourcePath = AssetDatabase.GetAssetPath(source);
            if (Sprites.TryGetValue((sourcePath, block), out Sprite cached) && cached != null)
                return cached;

            string path = $"{FOLDER}/Sprites/{Path.GetFileNameWithoutExtension(sourcePath)}_px{block}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null || s_rebake)
            {
                Rect rect = source.rect;
                Color32[] pixels = ReadPixels(source.texture, rect);
                int w = Mathf.CeilToInt(rect.width / block);
                int h = Mathf.CeilToInt(rect.height / block);
                Color32[] small = Downsample(pixels, (int)rect.width, (int)rect.height, block, w, h);
                Recolour(small);
                Write(path, small, w, h);

                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = source.pixelsPerUnit * w / rect.width;
                Vector4 border = source.border / block;
                importer.spriteBorder = new Vector4(Mathf.Round(border.x), Mathf.Round(border.y), Mathf.Round(border.z), Mathf.Round(border.w));
                TextureImporterSettings settings = new();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = new Vector2(source.pivot.x / rect.width, source.pivot.y / rect.height);
                importer.SetTextureSettings(settings);
                SetPixelImport(importer, TextureWrapMode.Clamp);
                importer.SaveAndReimport();
                sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            Sprites[(sourcePath, block)] = sprite;
            return sprite;
        }

        private static Texture2D PixelTexture(Texture2D source, int block)
        {
            string sourcePath = AssetDatabase.GetAssetPath(source);
            if (Textures.TryGetValue((sourcePath, block), out Texture2D cached) && cached != null)
                return cached;

            string path = $"{FOLDER}/Textures/{Path.GetFileNameWithoutExtension(sourcePath)}_px{block}.png";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null || s_rebake)
            {
                Color32[] pixels = ReadPixels(source, new Rect(0, 0, source.width, source.height));
                int w = Mathf.CeilToInt((float)source.width / block);
                int h = Mathf.CeilToInt((float)source.height / block);
                Color32[] small = Downsample(pixels, source.width, source.height, block, w, h);
                Recolour(small);
                Write(path, small, w, h);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                SetPixelImport(importer, TextureWrapMode.Repeat);
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            Textures[(sourcePath, block)] = texture;
            return texture;
        }

        private static void SetPixelImport(TextureImporter importer, TextureWrapMode wrap)
        {
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = wrap;
            importer.npotScale = TextureImporterNPOTScale.None;
        }

        /// <summary>The texture's pixels in the rect, read through a render texture (the pack's are not readable).</summary>
        private static Color32[] ReadPixels(Texture2D texture, Rect rect)
        {
            RenderTexture rt = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);
            Graphics.Blit(texture, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D copy = new((int)rect.width, (int)rect.height, TextureFormat.RGBA32, false);
            copy.ReadPixels(rect, 0, 0);
            copy.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] pixels = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return pixels;
        }

        /// <summary>Each block of texels to one: colour weighted by alpha, alpha in steps of a quarter.</summary>
        private static Color32[] Downsample(Color32[] pixels, int width, int height, int block, int w, int h)
        {
            var result = new Color32[w * h];
            for (int by = 0; by < h; by++)
            for (int bx = 0; bx < w; bx++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                int count = 0;
                for (int y = by * block; y < Mathf.Min(height, (by + 1) * block); y++)
                for (int x = bx * block; x < Mathf.Min(width, (bx + 1) * block); x++)
                {
                    Color32 p = pixels[y * width + x];
                    float pa = p.a / 255f;
                    r += p.r * pa;
                    g += p.g * pa;
                    b += p.b * pa;
                    a += pa;
                    count++;
                }
                float alpha = count > 0 ? a / count : 0f;
                float stepped = alpha < 0.2f ? 0f : alpha < 0.45f ? 0.33f : alpha < 0.75f ? 0.66f : 1f;
                result[by * w + bx] = a > 0f
                    ? new Color32((byte)(r / a), (byte)(g / a), (byte)(b / a), (byte)(stepped * 255f))
                    : new Color32(0, 0, 0, 0);
            }
            return result;
        }

        /// <summary>White grunge to four grey steps; coloured art muted and mapped to the palette.</summary>
        private static void Recolour(Color32[] pixels)
        {
            float saturation = 0f;
            int opaque = 0;
            foreach (Color32 p in pixels)
            {
                if (p.a == 0)
                    continue;
                Color.RGBToHSV(p, out _, out float s, out float v);
                saturation += s * v;
                opaque++;
            }
            bool coloured = opaque > 0 && saturation / opaque > 0.06f;

            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                if (p.a == 0)
                    continue;
                if (!coloured)
                {
                    float l = (0.299f * p.r + 0.587f * p.g + 0.114f * p.b) / 255f;
                    float step = l > 0.85f ? 1f : l > 0.6f ? 0.78f : l > 0.35f ? 0.55f : 0.3f;
                    byte v = (byte)(step * 255f);
                    pixels[i] = new Color32(v, v, v, p.a);
                    continue;
                }

                float grey = (p.r + p.g + p.b) / 3f;
                float mr = (grey + (p.r - grey) * 0.5f) * 0.85f;
                float mg = (grey + (p.g - grey) * 0.5f) * 0.85f;
                float mb = (grey + (p.b - grey) * 0.5f) * 0.85f;
                Color32 best = Palette[0];
                float bestD = float.MaxValue;
                foreach (Color32 c in Palette)
                {
                    float dr = c.r - mr, dg = c.g - mg, db = c.b - mb;
                    float d = dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f;
                    if (d < bestD)
                    {
                        bestD = d;
                        best = c;
                    }
                }
                pixels[i] = new Color32(best.r, best.g, best.b, p.a);
            }
        }

        private static void Write(string path, Color32[] pixels, int w, int h)
        {
            UiFactory.EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            Texture2D texture = new(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static Color32 C(byte r, byte g, byte b) => new(r, g, b, 255);
    }
}
