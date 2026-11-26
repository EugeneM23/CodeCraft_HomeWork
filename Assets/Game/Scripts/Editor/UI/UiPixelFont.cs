using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.EditorTools
{
    /// <summary>
    /// Pixel fonts for every UI label: the pack's Saira Condensed (Latin, digits) with Roboto behind it for
    /// Cyrillic, both rasterised without smoothing (TMP bitmap glyphs, unhinted: hinting breaks the condensed
    /// letters at these sizes) at a small sampling size and drawn point-filtered at a whole multiple of it. Small
    /// labels (under 22) draw one glyph pixel per screen pixel (a 9-12 px raster of Saira is not readable), the
    /// rest two: 18 = 1×18, 24 = 2×12, 30 = 2×15, 36 = 2×18, 48 = 2×24. Snap picks the asset and the nearest
    /// size it draws crisp. Assets are dynamic (glyphs added on first use)
    /// and live in Assets/Game/Fonts/Pixel.
    /// </summary>
    public static class UiPixelFont
    {
        private const string FOLDER = "Assets/Game/Fonts/Pixel";
        private const string ROBOTO_REGULAR = "Assets/Game/Fonts/Roboto/Roboto-Bold.ttf";
        private const string ROBOTO_BOLD = "Assets/Game/Fonts/Roboto/Roboto-Black.ttf";
        private static readonly int[] Samplings = { 12, 15, 18, 24 };

        private static readonly Dictionary<(int, bool), TMP_FontAsset> Cache = new();

        /// <summary>The pixel font asset and the crisp size nearest to the wanted one.</summary>
        public static TMP_FontAsset Snap(float wanted, bool bold, out float size)
        {
            int bestSampling = Samplings[0];
            int bestScale = 1;
            float bestError = float.MaxValue;
            foreach (int sampling in Samplings)
            {
                int scale = wanted < 22f ? 1 : 2;
                // Prefer not to grow a label (it may not fit), then the smaller error.
                float error = Mathf.Abs(scale * sampling - wanted) + (scale * sampling > wanted ? 0.5f : 0f);
                if (error < bestError)
                {
                    bestError = error;
                    bestSampling = sampling;
                    bestScale = scale;
                }
            }
            size = bestSampling * bestScale;
            return Get(bestSampling, bold);
        }

        public static TMP_FontAsset Get(int sampling, bool bold)
        {
            if (Cache.TryGetValue((sampling, bold), out TMP_FontAsset cached) && cached != null)
                return cached;
            TMP_FontAsset fallback = Ensure(bold ? ROBOTO_BOLD : ROBOTO_REGULAR, $"Roboto{(bold ? "Black" : "Bold")}_Pixel{sampling}",
                sampling, null, false);
            TMP_FontAsset asset = Ensure(bold ? UiPackSprites.FONT_BOLD : UiPackSprites.FONT_REGULAR,
                $"Saira{(bold ? "ExtraBold" : "SemiBold")}_Pixel{sampling}", sampling, fallback, true);
            Cache[(sampling, bold)] = asset;
            return asset;
        }

        private static TMP_FontAsset Ensure(string ttfPath, string assetName, int sampling, TMP_FontAsset fallback, bool saira)
        {
            string path = $"{FOLDER}/{assetName}.asset";
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (asset == null)
            {
                Font font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
                if (font == null)
                    throw new System.InvalidOperationException($"{nameof(UiPixelFont)}: no font at {ttfPath}");
                UiFactory.EnsureFolder(FOLDER);
                asset = TMP_FontAsset.CreateFontAsset(font, sampling, 2, GlyphRenderMode.RASTER, 512, 512,
                    AtlasPopulationMode.Dynamic, false);
                asset.name = assetName;
                AssetDatabase.CreateAsset(asset, path);
                Texture2D atlas = asset.atlasTextures[0];
                atlas.name = assetName + " Atlas";
                atlas.filterMode = FilterMode.Point;
                AssetDatabase.AddObjectToAsset(atlas, asset);
                Shader bitmap = Shader.Find("TextMeshPro/Bitmap");
                if (bitmap != null && !asset.material.shader.name.Contains("Bitmap"))
                    asset.material.shader = bitmap;
                asset.material.name = assetName + " Material";
                AssetDatabase.AddObjectToAsset(asset.material, asset);
                // The Latin, digits, signs and the Russian alphabet up front; the rest is added on first use.
                asset.TryAddCharacters(saira
                    ? " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~·•×—–…«»№%"
                    : "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя№«»—–…", out _);
            }

            if (saira)
            {
                // Saira's line box is 1.57 em tall (room for Vietnamese marks); as for the SDF assets in UiFactory,
                // it is set to 1.11 em so single-line labels fit.
                var face = asset.faceInfo;
                float size = face.pointSize;
                face.ascentLine = size * 0.9f;
                face.descentLine = -size * 0.21f;
                face.lineHeight = size * 1.17f;
                asset.faceInfo = face;
            }
            if (asset.atlasTextures.Length > 0 && asset.atlasTextures[0] != null)
                asset.atlasTextures[0].filterMode = FilterMode.Point;
            if (fallback != null && (asset.fallbackFontAssetTable == null || !asset.fallbackFontAssetTable.Contains(fallback)))
            {
                asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                asset.fallbackFontAssetTable.Add(fallback);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return asset;
        }
    }
}
