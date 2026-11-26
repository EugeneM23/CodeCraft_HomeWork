using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Rebuilds the core's loading screen (App prefab → LoadingScreen) in the Interface Apocalypse HUD look: a dark background with
    /// the pack's warning stripes and vignette, a black band with the pack's loading ring, a yellow «LOADING» and the
    /// progress bar under the pack's rusty frame (a filled image the screen drives), a muted hint. Only the screen's children change; its CanvasGroup and the LoadingScreen component stay.
    /// </summary>
    public static class LoadingScreenBuilder
    {
        private const string APP_PREFAB = "Assets/Game/Prefabs/App/App.prefab";

        [MenuItem("Tools/UI/Build Loading Screen")]
        public static void Build()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(APP_PREFAB);
            try
            {
                LoadingScreen screen = root.GetComponentInChildren<LoadingScreen>(true);
                if (screen == null)
                {
                    Debug.LogError("[LoadingScreenBuilder] No LoadingScreen in " + APP_PREFAB);
                    return;
                }

                Transform t = screen.transform;
                // The screen covers the whole canvas (it was a zero-size rect: its parts sat in a corner).
                if (t is RectTransform screenRect)
                    UiFactory.Stretch(screenRect);
                for (int i = t.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(t.GetChild(i).gameObject);
                // The screen's own Image (an old black backdrop), if any, takes the background colour.
                if (screen.TryGetComponent(out Image own))
                    own.color = UiStyle.Background;

                Image background = UiFactory.Panel("Background", t, UiStyle.Background);
                UiFactory.Stretch(background.rectTransform);
                background.raycastTarget = true;

                // The pack's look: faint warning stripes, its screen vignette, a black band with the title in yellow
                UiFactory.HazardStripes("Stripes", t, new Color(1f, 1f, 1f, 0.008f),
                    new Vector2(UiStyle.REFERENCE_WIDTH, UiStyle.REFERENCE_HEIGHT), 128f);
                Image vignette = UiFactory.Frame("Vignette", t, UiPackSprites.Vignette, new Color(0f, 0f, 0f, 0.85f));
                vignette.type = Image.Type.Simple;
                vignette.raycastTarget = false;
                UiFactory.Stretch(vignette.rectTransform);

                Image band = UiFactory.Frame("Band", t, UiPackSprites.LargeTitle, new Color(0f, 0f, 0f, 0.86f));
                band.raycastTarget = false;
                UiFactory.Place(band.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(1000f, 230f));

                Image ring = UiFactory.Frame("Ring", band.transform, UiPackSprites.LoadingRing, UiStyle.Accent);
                ring.type = Image.Type.Simple;
                ring.preserveAspect = true;
                ring.raycastTarget = false;
                UiFactory.Place(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-250f, 30f), new Vector2(64f, 64f));
                TextMeshProUGUI title = UiFactory.Text("Title", band.transform, "LOADING", UiStyle.FONT_TITLE + 12f,
                    TextAlignmentOptions.Center, true, UiStyle.Accent);
                title.characterSpacing = 8f;
                UiFactory.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(30f, 30f), new Vector2(560f, 84f));

                Image fill = UiFactory.Bar("Bar", band.transform, UiStyle.Accent, new Vector2(720f, 18f), UiPackSprites.BarFrame);
                UiFactory.Place((RectTransform)fill.transform.parent, new Vector2(0.5f, 0.5f), new Vector2(0f, -44f),
                    new Vector2(720f, 18f));
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.fillAmount = 0f;

                TextMeshProUGUI hint = UiFactory.Text("Hint", t, "Preparing the battlefield…", UiStyle.FONT_BODY,
                    TextAlignmentOptions.Center, false, UiStyle.TextMuted);
                UiFactory.Place(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(760f, 40f));

                var so = new SerializedObject(screen);
                so.FindProperty("_barFill").objectReferenceValue = fill;
                so.FindProperty("_barSlider").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();

                UiPixelArt.Apply(root);
                PrefabUtility.SaveAsPrefabAsset(root, APP_PREFAB);
                Debug.Log("[LoadingScreenBuilder] Loading screen rebuilt in " + APP_PREFAB);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
