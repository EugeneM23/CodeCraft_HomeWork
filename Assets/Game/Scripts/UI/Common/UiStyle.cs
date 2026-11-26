using UnityEngine;

namespace Game
{
    /// <summary>
    /// The one look of every screen: colours and sizes. Prefab builders read it when they build the
    /// screens; screens read the state colours (good, bad, disabled) at run time. The voxel look over the Synty
    /// Interface Apocalypse HUD pack: the world's muted night tones, not the pack's bright cartoon ones —
    /// near-black plates, bone-coloured text, dirty ochre as the accent, dried blood for danger and health, moss
    /// for good, slate for samples. The pack's sprites are pixelised to the same palette (UiPixelArt).
    /// </summary>
    public static class UiStyle
    {
        public static readonly Color Background = new(0.05f, 0.053f, 0.05f, 1f);
        /// <summary>The plate: near black, 86 % opaque.</summary>
        public static readonly Color Panel = new(0.11f, 0.118f, 0.11f, 0.86f);
        public static readonly Color PanelLight = new(0.165f, 0.176f, 0.165f, 0.92f);
        public static readonly Color Dim = new(0f, 0f, 0f, 0.7f);
        public static readonly Color Text = new(0.667f, 0.643f, 0.588f, 1f); // bone
        public static readonly Color TextMuted = new(0.47f, 0.455f, 0.424f, 1f);
        /// <summary>Dirty ochre (the pack's warning yellow, muted).</summary>
        public static readonly Color Accent = new(0.58f, 0.502f, 0.282f, 1f);
        public static readonly Color AccentText = new(0.06f, 0.055f, 0.04f, 1f);
        /// <summary>Tint of the pack's white frames and lines (grunge borders, dial rings).</summary>
        public static readonly Color FrameTint = new(0.47f, 0.455f, 0.424f, 1f);
        public static readonly Color Button = new(0.11f, 0.118f, 0.11f, 0.86f);
        public static readonly Color ButtonHover = new(0.2f, 0.2f, 0.19f, 0.92f);
        public static readonly Color ButtonPressed = new(0.27f, 0.25f, 0.22f, 1f);
        public static readonly Color Disabled = new(0.3f, 0.3f, 0.29f, 0.6f);
        public static readonly Color Good = new(0.43f, 0.5f, 0.345f, 1f); // moss
        public static readonly Color Bad = new(0.5f, 0.19f, 0.17f, 1f); // dried blood
        /// <summary>Health: dried blood (red, as the pack's status bars, not green).</summary>
        public static readonly Color Health = new(0.44f, 0.165f, 0.15f, 1f);
        /// <summary>Second highlight next to the accent (samples, the armour slot): slate.</summary>
        public static readonly Color Armor = new(0.4f, 0.47f, 0.51f, 1f);

        public const float REFERENCE_WIDTH = 1920f;
        public const float REFERENCE_HEIGHT = 1080f;
        public const float BUTTON_HEIGHT = 52f;
        public const float PADDING = 24f;
        public const float SPACING = 12f;
        public const float FONT_TITLE = 48f;
        public const float FONT_HEADER = 30f;
        public const float FONT_BODY = 23f;
        public const float FONT_SMALL = 18f;
    }
}
