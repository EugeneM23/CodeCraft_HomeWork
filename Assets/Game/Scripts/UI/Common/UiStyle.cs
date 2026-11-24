using UnityEngine;

namespace Game
{
    /// <summary>
    /// The one look of every screen: colours and sizes. Prefab builders read it when they build the
    /// screens; screens read the state colours (good, bad, disabled) at run time. The Synty Interface Apocalypse
    /// HUD palette: near-black grungy plates, white condensed text, the pack's warning yellow as the accent, its
    /// red for danger and its green for good; rusty metal frames keep their own colours.
    /// </summary>
    public static class UiStyle
    {
        public static readonly Color Background = new(0.055f, 0.055f, 0.055f, 1f);
        /// <summary>The pack's plate: black, 78 % opaque.</summary>
        public static readonly Color Panel = new(0f, 0f, 0f, 0.78f);
        public static readonly Color PanelLight = new(0.141f, 0.141f, 0.141f, 0.92f);
        public static readonly Color Dim = new(0f, 0f, 0f, 0.7f);
        public static readonly Color Text = Color.white;
        public static readonly Color TextMuted = new(0.65f, 0.65f, 0.65f, 1f);
        /// <summary>The pack's warning yellow.</summary>
        public static readonly Color Accent = new(0.898f, 0.839f, 0.294f, 1f);
        public static readonly Color AccentText = new(0.04f, 0.04f, 0.04f, 1f);
        /// <summary>Tint of the pack's white frames and lines (grunge borders, dial rings).</summary>
        public static readonly Color FrameTint = new(0.83f, 0.83f, 0.83f, 1f);
        public static readonly Color Button = new(0f, 0f, 0f, 0.78f);
        public static readonly Color ButtonHover = new(0.2f, 0.2f, 0.2f, 0.9f);
        public static readonly Color ButtonPressed = new(0.29f, 0.26f, 0.26f, 1f);
        public static readonly Color Disabled = new(0.4f, 0.4f, 0.4f, 0.6f);
        public static readonly Color Good = new(0.71f, 0.859f, 0.482f, 1f);
        public static readonly Color Bad = new(0.957f, 0.275f, 0.337f, 1f);
        /// <summary>The pack's health red (its status bars draw health red, not green).</summary>
        public static readonly Color Health = new(0.957f, 0.275f, 0.337f, 1f);
        /// <summary>Second highlight next to the yellow accent (samples, the armour slot): the pack's chat blue.</summary>
        public static readonly Color Armor = new(0.36f, 0.72f, 0.95f, 1f);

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
