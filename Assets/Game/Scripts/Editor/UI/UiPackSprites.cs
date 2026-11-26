using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The Synty Interface Apocalypse HUD pieces the screen builders use, by asset path in one place: sprites,
    /// fonts and the Animator Controllers of its animations. Only assets are taken from the pack, never its sample
    /// scripts. Two kinds of sprite: the rusty metal art keeps its own colours (drawn white), the HUD's white
    /// grunge plates, borders and rings are tinted (black plates, yellow accents). A skin is a sprite with the
    /// pixels-per-unit multiplier it is drawn with (the pack's sprites are large: a bigger multiplier draws the
    /// 9-slice borders smaller). The pack lives in the main checkout only (not in git): prefabs refer to it by GUID.
    /// </summary>
    public static class UiPackSprites
    {
        public const string ROOT = "Assets/3rdParty/Synty/InterfaceApocalypseHUD/";
        private const string SPRITES = ROOT + "Sprites/";
        private const string APOC = SPRITES + "Apocalypse/SPR_Apocalypse_";
        private const string HUD = SPRITES + "HUD/SPR_";
        private const string FX = SPRITES + "FX/SPR_UI_FX_";
        // The game's own copies (Assets/Game): prefabs never refer to the pack itself, which is an editor-time
        // source for the pixelised sprites only (UiPixelArt) and may live outside git.
        private const string CONTROLLERS = "Assets/Game/Animations/UI/";

        // Fonts (the game's copies of the pack's Saira Condensed, OFL): Latin only; Roboto behind it for Cyrillic.
        public const string FONT_REGULAR = "Assets/Game/Fonts/SairaCondensed/SairaCondensed-SemiBold.ttf";
        public const string FONT_BOLD = "Assets/Game/Fonts/SairaCondensed/SairaCondensed-ExtraBold.ttf";

        // ---------- Animations (the pack's controllers, used as they are) ----------

        /// <summary>Generic event: In fades the "Content" child's CanvasGroup up in 0.33 s, Out fades it away.</summary>
        public const string ANIM_EVENT = CONTROLLERS + "AC_HUD_Event_Generic.controller";
        /// <summary>Level-up event: "Background" stretches, "Content" fades, "LevelBox" pops with "LevelBox/LevelBox_Glow".</summary>
        public const string ANIM_LEVEL_UP = CONTROLLERS + "AC_HUD_Event_LevelUp.controller";
        /// <summary>HUD: the six "ScreenSpace/…" corner groups slide in from off screen with a bounce, and out.</summary>
        public const string ANIM_SCREEN_HUD = CONTROLLERS + "AC_Screen_HUD.controller";
        /// <summary>Icon button: the "ICON" child pops on hover and on press.</summary>
        public const string ANIM_BUTTON = CONTROLLERS + "AC_Button_Icon_Generic.controller";
        /// <summary>Fade to black ("VIGNETTE" child alpha).</summary>
        public const string ANIM_FADE_BLACK = CONTROLLERS + "AC_Overlay_FadeToBlack_Fast.controller";

        // ---------- Plates and frames ----------

        /// <summary>Translucent grungy plate (tint UiStyle.Panel): HUD blocks, side panels over the 3D hangar.</summary>
        public static readonly Skin Panel = new(HUD + "Background_Square_Tile_Grunge_Med_01.png", 3f);
        /// <summary>Opaque plate with a large grunge edge: overlays that cover what is under them.</summary>
        public static readonly Skin PanelSolid = new(HUD + "Background_Square_Tile_Grunge_Lrg_01.png", 5f);
        /// <summary>Card in a grid (shop modules, tanks).</summary>
        public static readonly Skin Card = new(HUD + "Background_Square_Tile_Grunge_Med_01.png", 3.5f);
        /// <summary>Plain row (rebind rows, lists).</summary>
        public static readonly Skin Row = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f);
        /// <summary>The rusty frame of a modal window (settings, pause, results, the Yes/No dialog), drawn over its plate.</summary>
        public static readonly Skin Window = new(APOC + "Box_Rusty01.png", 3f);
        /// <summary>The window's dark backing plate under the frame.</summary>
        public static readonly Skin WindowBack = new(APOC + "Box_Background_Shadowed.png", 1.5f);
        /// <summary>Grungy horizontal plate behind a window's title.</summary>
        public static readonly Skin WindowTitle = new(HUD + "Background_Square_Tile_Grunge_Horizontal.png", 1f);
        public const float WINDOW_TITLE_HEIGHT = 54f;
        /// <summary>The menus' top strip under the currency and the title.</summary>
        public static readonly Skin TopBar = new(HUD + "Background_Square_Tile_Grunge_Horizontal.png", 1f);
        /// <summary>Plate under a currency value.</summary>
        public static readonly Skin CoinPlate = new(HUD + "Background_Square_Tile_Grunge_Sml_01.png", 2f);
        /// <summary>Diagonal warning stripes (tiled): the main menu's title band, the quarantine-zone look.</summary>
        public static readonly Skin HazardStripes = new(HUD + "Background_HazardStripes.png", 2f);
        /// <summary>Grungy band the title stripes sit on.</summary>
        public static readonly Skin LargeTitle = new(HUD + "Background_Square_Tile_Grunge_Lrg_TopBottom.png", 3f);
        /// <summary>The pack's thin scratched line (title underlines, separators).</summary>
        public static readonly Skin TitleLine = new(HUD + "HUD_Line.png", 1f);
        public static readonly Skin TitleLineLeft = TitleLine;
        public static readonly Skin TitleLineRight = TitleLine;
        /// <summary>Grunge border: a button's highlight, a selected tab, a hovered card.</summary>
        public static readonly Skin Highlight = new(HUD + "HUD_Frame_Border_Grunge_Edge.png", 2.5f);
        /// <summary>Thin border (selected list rows).</summary>
        public static readonly Skin ThinFrame = new(HUD + "HUD_Frame_Edge_Thin.png", 1f);
        /// <summary>Soft glow behind a pop (level-up box).</summary>
        public static readonly Skin Glow = new(FX + "Glow.png", 1f);
        /// <summary>Screen-edge vignette (loading screen, results).</summary>
        public static readonly Skin Vignette = new(FX + "Background_Vignette.png", 1f);
        /// <summary>The pack's loading ring.</summary>
        public static readonly Skin LoadingRing = new(HUD + "HUD_LoadingRing.png", 1f);

        // ---------- Buttons (plate, grunge border on highlight) ----------

        public static readonly ButtonSkin ButtonAccent = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f, true);
        public static readonly ButtonSkin ButtonSecondary = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f, false);
        /// <summary>The main menu's long buttons, label on the left.</summary>
        public static readonly ButtonSkin ButtonMenu = new(HUD + "Background_Square_Tile_Grunge_Sml_LeftRight.png", 2f, false);
        /// <summary>Tabs and list rows (hangar slots, modules, chapters); the selected look is TabSelected over it.</summary>
        public static readonly ButtonSkin Tab = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f, false);
        /// <summary>A selected tab or row: the pack's yellow grunge border.</summary>
        public static readonly Skin TabSelected = Highlight;
        /// <summary>Skill choice card: a large grungy plate, the border on hover.</summary>
        public static readonly ButtonSkin SkillCard = new(HUD + "Background_Square_Tile_Grunge_Lrg_01.png", 4f, false);

        // ---------- Icons ----------

        /// <summary>Frame of a large icon (skill card, shop card): the rusty bolted box, drawn whole.</summary>
        public static readonly Skin IconFrameLarge = new(APOC + "Box_RustyBolts01.png", 1f);
        /// <summary>Frame of a small icon (HUD skills, list rows): the action bar's rusty box, drawn whole.</summary>
        public static readonly Skin IconFrame = new(APOC + "Box_Rusty02.png", 1f);
        /// <summary>Dark backing under an icon inside its frame.</summary>
        public static readonly Skin IconBack = new(APOC + "Box_Background_Shadowed.png", 1f);
        /// <summary>The pack's yellow level flag (skill level in the icon's corner, the player level).</summary>
        public static readonly Skin LevelPlate = new(HUD + "HUD_Flag_Grunge.png", 1f);
        /// <summary>Round rusty dial of the special module (HUD).</summary>
        public static readonly Skin SpecialFrame = new(APOC + "Dial_Rusty01.png", 1f);
        /// <summary>Ring inside a dial, tinted by state (special ready).</summary>
        public static readonly Skin DialRing = new(HUD + "HUD_DialRing_Sml.png", 1f);
        /// <summary>Solid octagon filled radially (special charge, reload).</summary>
        public static readonly Skin DialFill = new(HUD + "HUD_Map_Circle_Sml.png", 1f);
        public static readonly Skin GateArrow = new(HUD + "HUD_Arrow_Simple.png", 1f);

        // ---------- Bars and controls ----------

        /// <summary>A bar's dark backing and its fill (white, tinted by state).</summary>
        public static readonly Skin BarBack = new(HUD + "Square_White.png", 1f);
        public static readonly Skin BarFill = new(HUD + "Square_White.png", 1f);
        /// <summary>Rusty metal frame over a HUD bar (health, gun, machine gun).</summary>
        public static readonly Skin BarFrame = new(APOC + "Bar_MetalRusty01.png", 1f);
        /// <summary>Clean metal frame over a thin bar.</summary>
        public static readonly Skin BarFrameThin = new(APOC + "Bar_Metal02.png", 1f);
        /// <summary>The pack's boss bar frame (elite).</summary>
        public static readonly Skin BossBarFrame = new(APOC + "Bar_MetalRounded01.png", 1f);
        /// <summary>The pack's glass-vial XP bar frame.</summary>
        public static readonly Skin ProgressFrame = new(APOC + "Bar_GlassVial01.png", 1f);
        public static readonly Skin ProgressBack = BarBack;
        public static readonly Skin ProgressFill = BarFill;
        public static readonly Skin SliderBack = new(HUD + "Background_Square_Tile_Grunge_Sml_LeftRight.png", 3f);
        public static readonly Skin SliderFill = new(HUD + "Square_White.png", 1f);
        public static readonly Skin SliderHandle = new(APOC + "Box_Metal04.png", 1f);
        public static readonly Skin CheckOff = new(HUD + "HUD_Frame_Edge_Simple.png", 3f);
        public static readonly Skin CheckOn = new(HUD + "HUD_Objective_Active.png", 1f);
        public static readonly Skin Field = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f);
        public static readonly Skin FieldSelected = new(HUD + "Background_Square_Tile_Grunge_Sml_02.png", 2f);
        public static readonly Skin DropdownArrow = new(HUD + "HUD_Arrow_Simple.png", 1f);

        private static readonly Dictionary<string, Sprite> Cache = new();

        // The pack's coloured art (rusty metal, glass): drawn white, keeping its colours.
        private static readonly HashSet<string> ColouredPaths = new()
        {
            Window.Path, WindowBack.Path, IconFrameLarge.Path, IconFrame.Path, IconBack.Path, SpecialFrame.Path,
            BarFrame.Path, BarFrameThin.Path, BossBarFrame.Path, ProgressFrame.Path, SliderHandle.Path
        };

        // White HUD sprites drawn yellow unless the caller tints them.
        private static readonly HashSet<string> AccentPaths = new()
        {
            LevelPlate.Path, GateArrow.Path, CheckOn.Path, TitleLine.Path, LoadingRing.Path, DialFill.Path
        };

        /// <summary>
        /// The colour a pack sprite is drawn with when the caller gives none: white for the coloured metal art,
        /// yellow for the accents, the black plate colour for the rest.
        /// </summary>
        public static Color DefaultTint(string path) =>
            path != null && ColouredPaths.Contains(path) ? Color.white
            : path != null && AccentPaths.Contains(path) ? UiStyle.Accent
            : UiStyle.Panel;

        /// <summary>The sprite at the path (cached); null with a warning when the pack is not there.</summary>
        public static Sprite Get(string path)
        {
            if (string.IsNullOrEmpty(path))
                return null;
            if (Cache.TryGetValue(path, out Sprite sprite) && sprite != null)
                return sprite;

            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                Debug.LogWarning($"{nameof(UiPackSprites)}: no sprite at {path}");
            Cache[path] = sprite;
            return sprite;
        }

        /// <summary>An icon of the pack by its path below Sprites/ (e.g. "Icons_Status/ICON_Status_Armor.png").</summary>
        public static Sprite Icon(string relativePath) => Get(SPRITES + relativePath);

        /// <summary>One of the pack's Animator Controllers (ANIM_… paths above).</summary>
        public static RuntimeAnimatorController Controller(string path)
        {
            RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (controller == null)
                Debug.LogWarning($"{nameof(UiPackSprites)}: no animator controller at {path}");
            return controller;
        }

        public readonly struct Skin
        {
            public readonly string Path;
            /// <summary>Image.pixelsPerUnitMultiplier: larger draws the 9-slice borders smaller.</summary>
            public readonly float Ppu;

            public Skin(string path, float ppu)
            {
                Path = path;
                Ppu = ppu;
            }

            public Sprite Sprite => Get(Path);
        }

        /// <summary>A button: its plate (black, or yellow for the accent) and the yellow grunge border shown on highlight.</summary>
        public readonly struct ButtonSkin
        {
            public readonly string Plate;
            public readonly float Ppu;
            public readonly bool Accent;

            public ButtonSkin(string plate, float ppu, bool accent)
            {
                Plate = plate;
                Ppu = ppu;
                Accent = accent;
            }

            public Skin AsSkin => new(Plate, Ppu);
        }
    }
}
