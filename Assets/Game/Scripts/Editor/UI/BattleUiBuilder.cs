using ScreenNavigation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the BattleUi prefab: a canvas with the HUD (tank bars, crosshair, the run's counters, skills,
    /// special, elite bar, gate pointer, crush streak), the pause with the run's skills, the skill choice, the
    /// run results, the Yes/No dialog and the settings screen, the EventSystem, and BattleFlow on the root
    /// wired to all of them. The run itself comes from AppServices.RunHud at run time. The HUD's
    /// often-changing parts sit under nested canvases of their own, so their changes do not rebuild the rest.
    /// Layout is anchored to the screen's corners and centre, so it holds from 16:9 to 21:9.
    /// </summary>
    public static class BattleUiBuilder
    {
        private const string PREFAB_NAME = "BattleUi";
        private const int SORTING_ORDER = 10;
        private const float BAR_WIDTH = 220f;
        private const float BAR_HEIGHT = 16f;
        private const float BAR_FRAME_X = 14f;
        private const float ROW_HEIGHT = 30f;
        private const float ICON_SIZE = 24f;
        private const float LABEL_WIDTH = 96f;
        private const float VALUE_WIDTH = 96f;
        private const float ROW_WIDTH = ICON_SIZE + LABEL_WIDTH + BAR_WIDTH + 2 * BAR_FRAME_X + VALUE_WIDTH + 2 * UiStyle.SPACING;
        private const float PLATE_PAD = 12f;
        private const int SKILL_PLACES = SkillOfferUseCase.MAX_WEAPONS + SkillOfferUseCase.MAX_UPGRADES;
        private const float SKILL_ICON = 54f;
        private const float SPECIAL_SIZE = 80f;

        // The icon set given to every skill icon view of this build
        private static UiIconSetConfig s_icons;

        [MenuItem("Tools/UI/Build Battle UI")]
        public static void Build()
        {
            s_icons = UiIconSetBuilder.Ensure();
            Canvas canvas = UiFactory.Canvas(PREFAB_NAME, SORTING_ORDER);
            Transform root = canvas.transform;

            HudScreen hud = CreateHud(root);
            PauseScreen pause = CreatePause(root);
            SkillChoiceScreen choice = CreateSkillChoice(root);
            RunResultsScreen results = CreateResults(root);
            SettingsScreen settings = SettingsScreenBuilder.Create(root);
            ConfirmDialog dialog = ConfirmDialogBuilder.Create(root);

            LevelCatalog catalog = UiDataBuilder.LoadLevelCatalog();
            if (catalog == null)
                Debug.LogWarning($"{nameof(BattleUiBuilder)}: no {UiDataBuilder.LEVEL_CATALOG_PATH} yet (Build UI data first); " +
                                 "BattleUi is saved without it, «Ещё раз» then reloads the open scene only through the core flow.");

            CreateEventSystem(root);

            BattleFlow flow = canvas.gameObject.AddComponent<BattleFlow>();
            UiFactory.SetField(flow, "_hud", hud);
            UiFactory.SetField(flow, "_pause", pause);
            UiFactory.SetField(flow, "_skillChoice", choice);
            UiFactory.SetField(flow, "_results", results);
            UiFactory.SetField(flow, "_confirmDialog", dialog);
            UiFactory.SetField(flow, "_settings", settings);
            UiFactory.SetField(flow, "_levelCatalog", catalog);

            GameObject prefab = UiFactory.SavePrefab(canvas.gameObject, PREFAB_NAME);
            Selection.activeObject = prefab;
            Debug.Log($"{nameof(BattleUiBuilder)}: saved {AssetDatabase.GetAssetPath(prefab)}");
        }

        // ---------- HUD ----------

        // The pack's HUD screens group their parts in six corner groups under "ScreenSpace": AC_Screen_HUD slides
        // them in from off screen with a bounce. Each group is a nested canvas of its own, so a changing number
        // rebuilds only its corner. The crosshair and the gate pointer stay still in "Center".
        private static readonly string[] Corners = { "Top Left", "Top", "Top Right", "Bottom Left", "Bottom", "Bottom Right" };

        private static HudScreen CreateHud(Transform parent)
        {
            HudScreen hud = UiFactory.Screen<HudScreen>("Hud", parent, overlay: false, canGoBack: false,
                controller: UiPackSprites.ANIM_SCREEN_HUD);
            RectTransform screen = (RectTransform)hud.transform;

            RectTransform space = UiFactory.Stretch(UiFactory.Rect("ScreenSpace", screen));
            var corner = new System.Collections.Generic.Dictionary<string, RectTransform>();
            foreach (string name in Corners)
                corner[name] = NestedCanvas(name, space);
            RectTransform center = NestedCanvas("Center", screen);

            TankHudView tank = space.gameObject.AddComponent<TankHudView>();
            RunHudView run = space.gameObject.AddComponent<RunHudView>();

            CanvasGroup hints = CreateHints(corner["Bottom Left"], out TMP_Text hintsText);
            CreateHullBars(corner["Bottom Left"], tank);
            CreateWeaponBars(corner["Bottom Right"], tank);
            CreateSpecial(corner["Bottom Right"], run);
            CreateSkillIcons(corner["Bottom"], run);
            CreateRunCounters(corner["Top Left"], run);
            CreateEliteBar(corner["Top"], run);
            CreateCrush(corner["Top"], run);
            CanvasGroup arenaHint = CreateArenaHint(corner["Top"], out TMP_Text arenaHintText);
            CreateCrosshair(center, tank);
            CreateGatePointer(center, run);
            UiFactory.SetField(run, "_arenaHintGroup", arenaHint);
            UiFactory.SetField(run, "_arenaHintText", arenaHintText);

            // Debug block (F3), hidden by default, on a canvas of its own: it changes 4 times a second.
            RectTransform debug = NestedCanvas("Debug", corner["Top Right"]);
            TMP_Text[] lines = CreateDebug(debug);
            debug.gameObject.SetActive(false);

            UiFactory.SetField(hud, "_tank", tank);
            UiFactory.SetField(hud, "_run", run);
            UiFactory.SetField(hud, "_hints", hints);
            UiFactory.SetField(hud, "_hintsText", hintsText);
            UiFactory.SetField(hud, "_debug", debug.gameObject);
            UiFactory.SetField(hud, "_fpsText", lines[0]);
            UiFactory.SetField(hud, "_voxelsText", lines[1]);
            UiFactory.SetField(hud, "_debrisText", lines[2]);
            UiFactory.SetField(hud, "_remeshText", lines[3]);
            UiFactory.SetField(hud, "_smokeText", lines[4]);
            return hud;
        }

        private static RectTransform NestedCanvas(string name, Transform parent)
        {
            RectTransform rect = UiFactory.Stretch(UiFactory.Rect(name, parent));
            rect.gameObject.AddComponent<Canvas>();
            return rect;
        }

        /// <summary>A black grungy HUD plate (the pack's event-log chip), not a raycast target.</summary>
        private static Image Plate(string name, Transform parent)
        {
            Image plate = UiFactory.Frame(name, parent, UiPackSprites.Panel, UiStyle.Panel);
            plate.raycastTarget = false;
            return plate;
        }

        /// <summary>A white pack icon (status, map) as a fixed-size layout child.</summary>
        private static Image StatusIcon(Transform parent, string iconPath, float size, Color color)
        {
            Image icon = UiFactory.Panel("Icon", parent, color);
            icon.sprite = UiPackSprites.Icon(iconPath);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UiFactory.Size(icon, size, size);
            return icon;
        }

        private static CanvasGroup CreateHints(RectTransform parent, out TMP_Text text)
        {
            Image panel = Plate("Hints", parent);
            UiFactory.Place(panel.rectTransform, Vector2.zero, new Vector2(UiStyle.PADDING, UiStyle.PADDING + 84f),
                new Vector2(360, 170));
            CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            text = UiFactory.Text("Text", panel.transform, "-", UiStyle.FONT_SMALL, color: UiStyle.TextMuted); // HudScreen writes it
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Stretch(text.rectTransform, 16, 16, 12, 12);
            return group;
        }

        private static void CreateHullBars(RectTransform parent, TankHudView tank)
        {
            Image plate = Plate("Hull", parent);
            UiFactory.Place(plate.rectTransform, Vector2.zero, new Vector2(UiStyle.PADDING, UiStyle.PADDING),
                new Vector2(ROW_WIDTH + 2 * PLATE_PAD, ROW_HEIGHT + 2 * PLATE_PAD));
            UiFactory.Vertical(plate.rectTransform, 6, (int)PLATE_PAD);

            // GDD HUD: health only, no armour stat
            Row(plate.transform, "Health", "run.hud_health", "Icons_Status/ICON_Status_Health01.png", UiStyle.Health,
                out Image healthFill, out TMP_Text healthText);

            UiFactory.SetField(tank, "_healthFill", healthFill);
            UiFactory.SetField(tank, "_healthText", healthText);
        }

        private static void CreateWeaponBars(RectTransform parent, TankHudView tank)
        {
            Image plate = Plate("Weapons", parent);
            UiFactory.Place(plate.rectTransform, new Vector2(1, 0), new Vector2(-UiStyle.PADDING, UiStyle.PADDING),
                new Vector2(ROW_WIDTH + 2 * PLATE_PAD, 3 * ROW_HEIGHT + 12 + 2 * PLATE_PAD));
            UiFactory.Vertical(plate.rectTransform, 6, (int)PLATE_PAD, TextAnchor.LowerRight);
            Transform group = plate.transform;

            RectTransform gun = Row(group, "Gun", "hud.gun", "Icons_Ammo/ICON_SM_Item_Bullet_Large_01.png", UiStyle.Accent,
                out Image gunFill, out TMP_Text gunText);
            RectTransform mg = Row(group, "MachineGun", "hud.machine_gun", "Icons_Map/ICON_Map_Ammo.png", UiStyle.Text,
                out Image mgFill, out TMP_Text mgText);

            RectTransform boost = UiFactory.Rect("Boost", group);
            UiFactory.Horizontal(boost, UiStyle.SPACING / 2, 0, TextAnchor.MiddleLeft, expandHeight: false);
            UiFactory.Size(boost, ROW_HEIGHT);
            StatusIcon(boost, "Icons_Map/ICON_Map_Lightning.png", ICON_SIZE, UiStyle.Text);
            TextMeshProUGUI boostLabel = UiFactory.LocalizedText("Label", boost, "hud.boost", UiStyle.FONT_SMALL, bold: true,
                color: UiStyle.TextMuted);
            UiFactory.Size(boostLabel, ROW_HEIGHT, LABEL_WIDTH);
            // A round lamp: TankHudView tints it yellow when the boost is on
            Image lamp = UiFactory.Frame("Lamp", boost, UiPackSprites.DialFill, UiStyle.Disabled);
            lamp.type = Image.Type.Simple;
            lamp.preserveAspect = true;
            lamp.raycastTarget = false;
            UiFactory.Size(lamp, BAR_HEIGHT + 4, BAR_HEIGHT + 4);

            UiFactory.SetField(tank, "_gunGroup", gun.gameObject);
            UiFactory.SetField(tank, "_gunFill", gunFill);
            UiFactory.SetField(tank, "_gunText", gunText);
            UiFactory.SetField(tank, "_mgGroup", mg.gameObject);
            UiFactory.SetField(tank, "_mgFill", mgFill);
            UiFactory.SetField(tank, "_mgText", mgText);
            UiFactory.SetField(tank, "_boostGroup", boost.gameObject);
            UiFactory.SetField(tank, "_boostLamp", lamp);
        }

        /// <summary>
        /// A HUD row in the pack's status-bar look: white status icon, label (by key, the row's first localized
        /// text), the bar under the pack's rusty metal frame, value. Returns the row.
        /// </summary>
        private static RectTransform Row(Transform parent, string name, string labelKey, string iconPath, Color color,
            out Image fill, out TMP_Text value)
        {
            RectTransform row = UiFactory.Rect(name, parent);
            UiFactory.Horizontal(row, UiStyle.SPACING / 2, 0, TextAnchor.MiddleLeft, expandHeight: false);
            UiFactory.Size(row, ROW_HEIGHT);

            StatusIcon(row, iconPath, ICON_SIZE, UiStyle.Text);
            TextMeshProUGUI title = UiFactory.LocalizedText("Label", row, labelKey, UiStyle.FONT_SMALL, bold: true,
                color: UiStyle.TextMuted);
            title.fontStyle = FontStyles.UpperCase;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.enableAutoSizing = true;
            title.fontSizeMin = UiStyle.FONT_SMALL - 4f;
            title.fontSizeMax = UiStyle.FONT_SMALL;
            UiFactory.Size(title, ROW_HEIGHT, LABEL_WIDTH);

            RectTransform holder = UiFactory.Rect("BarHolder", row);
            UiFactory.Size(holder, ROW_HEIGHT, BAR_WIDTH + 2 * BAR_FRAME_X);
            fill = UiFactory.Bar("Bar", holder, color, new Vector2(BAR_WIDTH, BAR_HEIGHT), UiPackSprites.BarFrame,
                crumble: name == "Health");
            UiFactory.Place((RectTransform)fill.transform.parent, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(BAR_WIDTH, BAR_HEIGHT));

            TextMeshProUGUI text = UiFactory.Text("Value", row, "0/0", UiStyle.FONT_SMALL, TextAlignmentOptions.Right, bold: true);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Size(text, ROW_HEIGHT, VALUE_WIDTH);
            value = text;
            return row;
        }

        private static void CreateCrosshair(RectTransform parent, TankHudView tank)
        {
            RectTransform cross = UiFactory.Rect("Crosshair", parent);
            UiFactory.Place(cross, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72, 72));

            // The pack's ring, filled round as the gun reloads
            Image arc = UiFactory.Frame("ReloadArc", cross, UiPackSprites.DialRing,
                new Color(UiStyle.Accent.r, UiStyle.Accent.g, UiStyle.Accent.b, 0.85f));
            UiFactory.Stretch(arc.rectTransform);
            arc.type = Image.Type.Filled;
            arc.fillMethod = Image.FillMethod.Radial360;
            arc.fillOrigin = (int)Image.Origin360.Top;
            arc.fillClockwise = true;
            arc.fillAmount = 0f;
            arc.raycastTarget = false;
            arc.enabled = false;

            const float length = 14f;
            const float thickness = 3f;
            const float gap = 6f;
            Graphic[] lines =
            {
                Line(cross, "Up", new Vector2(0, gap + length / 2), new Vector2(thickness, length)),
                Line(cross, "Down", new Vector2(0, -gap - length / 2), new Vector2(thickness, length)),
                Line(cross, "Left", new Vector2(-gap - length / 2, 0), new Vector2(length, thickness)),
                Line(cross, "Right", new Vector2(gap + length / 2, 0), new Vector2(length, thickness))
            };

            UiFactory.SetField(tank, "_reloadArc", arc);
            UiFactory.SetArray(tank, "_crosshair", lines);
        }

        private static Graphic Line(Transform parent, string name, Vector2 position, Vector2 size)
        {
            Image line = UiFactory.Panel(name, parent, UiStyle.Text);
            line.sprite = UiFactory.WhiteSprite;
            line.raycastTarget = false;
            UiFactory.Place(line.rectTransform, new Vector2(0.5f, 0.5f), position, size);
            return line;
        }

        private static TMP_Text[] CreateDebug(RectTransform parent)
        {
            Image panel = Plate("Panel", parent);
            UiFactory.Place(panel.rectTransform, Vector2.one, new Vector2(-UiStyle.PADDING, -UiStyle.PADDING),
                new Vector2(560, 5 * 24 + 32));
            UiFactory.Vertical(panel.rectTransform, 2, 16);

            string[] names = { "Fps", "Voxels", "Debris", "Remesh", "Smoke" };
            TMP_Text[] lines = new TMP_Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                TextMeshProUGUI line = UiFactory.Text(names[i], panel.transform, names[i], UiStyle.FONT_SMALL);
                line.textWrappingMode = TextWrappingModes.NoWrap;
                UiFactory.Size(line, 22);
                lines[i] = line;
            }
            return lines;
        }

        // ---------- HUD: the run ----------

        /// <summary>
        /// The arena's hints other than the keys (crush, destroy cover), top centre under the elite bar: the pack's
        /// "press to…" prompt, a yellow box with the warning sign and the text on a black plate.
        /// </summary>
        private static CanvasGroup CreateArenaHint(RectTransform parent, out TMP_Text text)
        {
            Image panel = Plate("ArenaHint", parent);
            UiFactory.Place(panel.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(760, 72));
            CanvasGroup group = panel.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            Image sign = UiFactory.Frame("Sign", panel.transform, UiPackSprites.CoinPlate, UiStyle.Accent);
            sign.raycastTarget = false;
            UiFactory.Span(sign.rectTransform, Vector2.zero, new Vector2(0f, 1f), 0f, -72f, 0f, 0f);
            Image mark = UiFactory.Panel("Mark", sign.transform, UiStyle.AccentText);
            mark.sprite = UiPackSprites.Icon("Icons_Map/ICON_Map_Quest.png");
            mark.preserveAspect = true;
            mark.raycastTarget = false;
            UiFactory.Stretch(mark.rectTransform, 14, 14, 14, 14);

            text = UiFactory.Text("Text", panel.transform, "-", UiStyle.FONT_BODY, TextAlignmentOptions.Center,
                bold: true, color: UiStyle.Text); // RunHudView writes it
            UiFactory.Stretch(text.rectTransform, 88, 16, 8, 8);
            panel.gameObject.SetActive(false);
            return group;
        }

        private static void CreateRunCounters(RectTransform parent, RunHudView run)
        {
            Image panel = Plate("Run", parent);
            UiFactory.Place(panel.rectTransform, new Vector2(0, 1), new Vector2(UiStyle.PADDING, -UiStyle.PADDING),
                new Vector2(500, 150));
            UiFactory.Vertical(panel.rectTransform, 8, 16);

            // RunHudView writes every value. The arena line in the pack's objective-header look: yellow sign, yellow title.
            RectTransform top = HudRow("Arena", panel.transform, 38);
            StatusIcon(top, "Icons_Map/ICON_Map_HUD_Objective_Sml_Grunge.png", 34, UiStyle.Accent);
            TMP_Text arena = HudText("Arena", top, UiStyle.FONT_HEADER, 250, true, UiStyle.Accent);
            arena.fontStyle = FontStyles.UpperCase;
            TMP_Text time = HudText("Time", top, UiStyle.FONT_HEADER, 120, true, UiStyle.Text);
            time.alignment = TextAlignmentOptions.Right;

            // Level on a yellow grungy plate, experience in the pack's glass vial
            RectTransform xp = HudRow("Experience", panel.transform, 30);
            Image flag = UiFactory.Frame("LevelPlate", xp, UiPackSprites.CoinPlate, UiStyle.Accent);
            flag.type = Image.Type.Sliced;
            flag.raycastTarget = false;
            UiFactory.Size(flag, 30, 84);
            TextMeshProUGUI level = UiFactory.Text("Level", flag.transform, "-", UiStyle.FONT_BODY, TextAlignmentOptions.Center,
                true, UiStyle.AccentText);
            level.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Stretch(level.rectTransform, 2, 2, 0, 4);
            RectTransform vial = UiFactory.Rect("XpHolder", xp);
            UiFactory.Size(vial, 30, 270);
            Image xpFill = UiFactory.Bar("XpBar", vial, UiStyle.Accent, new Vector2(240, 12), UiPackSprites.ProgressFrame);
            UiFactory.Place((RectTransform)xpFill.transform.parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 12));
            TMP_Text xpText = HudText("XpValue", xp, UiStyle.FONT_SMALL, 90, true, UiStyle.TextMuted);

            RectTransform currency = HudRow("Currency", panel.transform, 30);
            StatusIcon(currency, "Icons_Resources/ICON_SM_Prop_Money_Strapped_04.png", 30, Color.white);
            TMP_Text marks = HudText("Marks", currency, UiStyle.FONT_BODY, 180, true, UiStyle.Accent);
            StatusIcon(currency, "Icons_Map/ICON_Map_Biohazard.png", 26, UiStyle.Armor);
            TMP_Text samples = HudText("Samples", currency, UiStyle.FONT_BODY, 180, true, UiStyle.Armor);

            UiFactory.SetField(run, "_arenaText", arena);
            UiFactory.SetField(run, "_timeText", time);
            UiFactory.SetField(run, "_levelText", level);
            UiFactory.SetField(run, "_xpFill", xpFill);
            UiFactory.SetField(run, "_xpText", xpText);
            UiFactory.SetField(run, "_marksText", marks);
            UiFactory.SetField(run, "_samplesText", samples);
        }

        private static RectTransform HudRow(string name, Transform parent, float height)
        {
            RectTransform row = UiFactory.Rect(name, parent);
            UiFactory.Horizontal(row, UiStyle.SPACING, 0, TextAnchor.MiddleLeft, expandHeight: false);
            UiFactory.Size(row, height);
            return row;
        }

        private static TMP_Text HudText(string name, Transform parent, float size, float width, bool bold, Color color)
        {
            TextMeshProUGUI text = UiFactory.Text(name, parent, "-", size, bold: bold, color: color);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Size(text, size + 8, width);
            return text;
        }

        private static void CreateSkillIcons(RectTransform parent, RunHudView run)
        {
            // The pack's action bar: a row of rusty boxes (only the taken skills show)
            const float spacing = 6f;
            RectTransform row = UiFactory.Rect("Skills", parent);
            UiFactory.Place(row, new Vector2(0.5f, 0), new Vector2(0, UiStyle.PADDING),
                new Vector2(SKILL_PLACES * (SKILL_ICON + spacing), SKILL_ICON));
            UiFactory.Horizontal(row, spacing, 0, TextAnchor.MiddleCenter, expandHeight: false);

            var icons = new Object[SKILL_PLACES];
            for (int i = 0; i < SKILL_PLACES; i++)
            {
                Image frame = SkillIcon($"Skill{i + 1}", row, SKILL_ICON, out Image symbol, out TMP_Text glyph,
                    out TMP_Text level);
                UiFactory.Size(frame, SKILL_ICON, SKILL_ICON);
                SkillIconView icon = frame.gameObject.AddComponent<SkillIconView>();
                UiFactory.SetField(icon, "_symbol", symbol);
                UiFactory.SetField(icon, "_glyph", glyph);
                UiFactory.SetField(icon, "_level", level);
                UiFactory.SetField(icon, "_icons", s_icons);
                icons[i] = icon;
            }
            UiFactory.SetArray(run, "_skillIcons", icons);
        }

        /// <summary>
        /// A skill icon: the pack's rusty box with the icon set's sprite in it (the glyph when it has none), the
        /// level on the pack's small yellow flag in the corner.
        /// </summary>
        private static Image SkillIcon(string name, Transform parent, float size, out Image symbol, out TMP_Text glyphText,
            out TMP_Text levelText)
        {
            Image frame = UiFactory.IconFrame(name, parent, size, false, out symbol, out TextMeshProUGUI glyph);

            Image levelBack = UiFactory.Frame("Level", frame.transform, UiPackSprites.LevelPlate, UiStyle.Accent);
            levelBack.type = Image.Type.Simple;
            levelBack.raycastTarget = false;
            float plate = Mathf.Round(size * 0.42f);
            UiFactory.Place(levelBack.rectTransform, new Vector2(1, 0), new Vector2(4f, -4f), new Vector2(plate, plate));
            TextMeshProUGUI level = UiFactory.Text("Value", levelBack.transform, "1", Mathf.Round(size * 0.3f),
                TextAlignmentOptions.Center, bold: true, color: UiStyle.AccentText);
            level.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Stretch(level.rectTransform, 0, 0, 0, plate * 0.12f);

            glyphText = glyph;
            levelText = level;
            return frame;
        }

        private static void CreateSpecial(RectTransform parent, RunHudView run)
        {
            // Above the weapon bars, bottom-right: the pack's rusty round dial, a ring in it (RunHudView tints it
            // by readiness) and the charge filling it round.
            RectTransform group = UiFactory.Rect("Special", parent);
            UiFactory.Place(group, new Vector2(1, 0),
                new Vector2(-UiStyle.PADDING - 10f, UiStyle.PADDING + 3 * ROW_HEIGHT + 12 + 2 * PLATE_PAD + UiStyle.SPACING + 10f),
                new Vector2(SPECIAL_SIZE, SPECIAL_SIZE));

            Image dial = UiFactory.Frame("Dial", group, UiPackSprites.SpecialFrame, Color.white);
            dial.type = Image.Type.Simple;
            dial.preserveAspect = true;
            dial.raycastTarget = false;
            UiFactory.Stretch(dial.rectTransform, -10, -10, -10, -10);

            Image fill = UiFactory.Frame("Fill", group, UiPackSprites.DialFill, UiStyle.Accent);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.preserveAspect = true;
            fill.raycastTarget = false;
            UiFactory.Stretch(fill.rectTransform, 14, 14, 14, 14);

            Image ring = UiFactory.Frame("Ring", group, UiPackSprites.DialRing, UiStyle.Panel);
            ring.type = Image.Type.Simple;
            ring.raycastTarget = false;
            UiFactory.Stretch(ring.rectTransform, 8, 8, 8, 8);

            TextMeshProUGUI key = UiFactory.LocalizedText("Key", group, "run.hud_special_key", UiStyle.FONT_HEADER,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Text);
            UiFactory.Stretch(key.rectTransform);

            TextMeshProUGUI label = UiFactory.LocalizedText("Label", group, "run.hud_special", UiStyle.FONT_SMALL,
                TextAlignmentOptions.Right, bold: true, color: UiStyle.TextMuted);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Place(label.rectTransform, new Vector2(0, 0.5f), new Vector2(-UiStyle.SPACING - 100f, 0), new Vector2(100, 24));

            UiFactory.SetField(run, "_specialGroup", group.gameObject);
            UiFactory.SetField(run, "_specialFill", fill);
            UiFactory.SetField(run, "_specialFrame", ring);
        }

        private static void CreateEliteBar(RectTransform parent, RunHudView run)
        {
            // The pack's boss bar: the name over the rounded metal bar, red fill
            const float width = 600f;
            const float height = 22f;
            RectTransform group = UiFactory.Rect("Elite", parent);
            UiFactory.Place(group, new Vector2(0.5f, 1), new Vector2(0, -UiStyle.PADDING), new Vector2(width + 80f, 76));

            TextMeshProUGUI label = UiFactory.LocalizedText("Label", group, "run.hud_elite", UiStyle.FONT_BODY,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Text);
            label.fontStyle = FontStyles.UpperCase;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Span(label.rectTransform, new Vector2(0f, 1f), Vector2.one, 0f, 0f, 0f, -34f);
            Image fill = UiFactory.Bar("Bar", group, UiStyle.Bad, new Vector2(width, height), UiPackSprites.BossBarFrame,
                crumble: true);
            UiFactory.Place((RectTransform)fill.transform.parent, new Vector2(0.5f, 0f), new Vector2(0f, 14f),
                new Vector2(width, height));

            // The monster's voxel portrait at the bar's left end (from the horde's Regax mesh)
            Sprite portrait = UiVoxelIcons.Monster("monster_regax");
            if (portrait != null)
            {
                Image face = UiFactory.Panel("Portrait", group, UiStyle.Text);
                face.sprite = portrait;
                face.preserveAspect = true;
                face.raycastTarget = false;
                UiFactory.Place(face.rectTransform, new Vector2(0f, 0f), new Vector2(-4f, 22f), new Vector2(64f, 64f));
            }

            UiFactory.SetField(run, "_eliteGroup", group.gameObject);
            UiFactory.SetField(run, "_eliteFill", fill);
        }

        private static void CreateCrush(RectTransform parent, RunHudView run)
        {
            // The pack's big event title: yellow condensed capitals
            RectTransform group = UiFactory.Rect("Crush", parent);
            UiFactory.Place(group, new Vector2(0.5f, 1), new Vector2(0, -100), new Vector2(560, 66));
            CanvasGroup canvasGroup = group.gameObject.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            TextMeshProUGUI text = UiFactory.Text("Text", group, "-", UiStyle.FONT_TITLE + 6f, TextAlignmentOptions.Center,
                bold: true, color: UiStyle.Accent); // RunHudView writes it
            text.fontStyle = FontStyles.UpperCase;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Stretch(text.rectTransform);

            UiFactory.SetField(run, "_crushGroup", canvasGroup);
            UiFactory.SetField(run, "_crushText", text);
        }

        private static void CreateGatePointer(RectTransform parent, RunHudView run)
        {
            RectTransform pointer = UiFactory.Rect("GatePointer", parent);
            UiFactory.Place(pointer, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96, 96));

            // The pack's waypoint triangle, pointing down like the built-in arrow the pointer's rotation expects
            Image arrow = UiFactory.Frame("Arrow", pointer, UiPackSprites.GateArrow, UiStyle.Accent);
            arrow.type = Image.Type.Simple;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            UiFactory.Place(arrow.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52, 52));

            TextMeshProUGUI label = UiFactory.LocalizedText("Label", pointer, "run.hud_gate", UiStyle.FONT_BODY,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Accent);
            label.fontStyle = FontStyles.UpperCase;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Place(label.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -46), new Vector2(160, 28));
            pointer.gameObject.SetActive(false);

            UiFactory.SetField(run, "_pointerArea", parent);
            UiFactory.SetField(run, "_gatePointer", pointer);
            UiFactory.SetField(run, "_gateArrow", arrow.rectTransform);
        }

        // ---------- Pause ----------

        private static PauseScreen CreatePause(Transform parent)
        {
            PauseScreen pause = UiFactory.Screen<PauseScreen>("Pause", parent, overlay: true, canGoBack: true, dim: true);

            // Two pack windows side by side, the titles on their plates
            Image box = UiFactory.Window("Box", pause.transform);
            UiFactory.Place(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-250, 0), new Vector2(440, 320));
            UiFactory.WindowLayout(box.rectTransform, UiStyle.SPACING, true);
            UiFactory.LocalizedWindowTitle(box, "run.pause_title", 360f);

            Button resume = UiFactory.LocalizedButton("Resume", box.transform, "run.pause_resume", accent: true);
            Button settings = UiFactory.LocalizedButton("Settings", box.transform, "run.pause_settings");
            Button exit = UiFactory.LocalizedButton("Exit", box.transform, "run.pause_exit");
            resume.GetComponent<UiButtonSounds>().Click = UiSound.Back;

            // The run's skills, right of the buttons
            Image list = UiFactory.Window("Skills", pause.transform);
            UiFactory.Place(list.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(250, 0), new Vector2(440, 640));
            UiFactory.WindowLayout(list.rectTransform, 6, true);
            UiFactory.LocalizedWindowTitle(list, "run.pause_skills", 360f);

            var rows = new Object[SKILL_PLACES];
            for (int i = 0; i < SKILL_PLACES; i++)
                rows[i] = SkillRow($"Skill{i + 1}", list.transform);

            TextMeshProUGUI none = UiFactory.LocalizedText("None", list.transform, "run.pause_no_skills", UiStyle.FONT_BODY,
                TextAlignmentOptions.Center, color: UiStyle.TextMuted);
            UiFactory.Size(none, 40);

            UiFactory.SetField(pause, "_resume", resume);
            UiFactory.SetField(pause, "_settings", settings);
            UiFactory.SetField(pause, "_exit", exit);
            UiFactory.SetArray(pause, "_skillRows", rows);
            UiFactory.SetField(pause, "_noSkills", none.gameObject);
            UiFactory.SetField(pause, "_firstSelected", resume);
            return pause;
        }

        /// <summary>A pause list row: the skill's icon with its level, and its name.</summary>
        private static SkillIconView SkillRow(string name, Transform parent)
        {
            const float height = 40f;
            RectTransform row = UiFactory.Rect(name, parent);
            UiFactory.Horizontal(row, UiStyle.SPACING, 0, TextAnchor.MiddleLeft, expandHeight: false);
            UiFactory.Size(row, height);

            Image frame = SkillIcon("Icon", row, height, out Image symbol, out TMP_Text glyph, out TMP_Text level);
            UiFactory.Size(frame, height, height);

            TextMeshProUGUI skillName = UiFactory.Text("Name", row, "-", UiStyle.FONT_BODY); // SkillIconView writes it
            skillName.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Size(skillName, height, -1, 1);

            // The row is the pooled place, so hiding hides the whole row.
            SkillIconView view = row.gameObject.AddComponent<SkillIconView>();
            UiFactory.SetField(view, "_symbol", symbol);
            UiFactory.SetField(view, "_glyph", glyph);
            UiFactory.SetField(view, "_level", level);
            UiFactory.SetField(view, "_name", skillName);
            UiFactory.SetField(view, "_icons", s_icons);
            row.gameObject.SetActive(false);
            return view;
        }

        // ---------- Skill choice ----------

        /// <summary>
        /// The level-up skill choice, animated by the pack's level-up event (AC_HUD_Event_LevelUp): the dark
        /// "Background" band opens, the yellow "LevelBox" flag pops with its "LevelBox_Glow", then the "Content"
        /// (title, hint, cards) fades in.
        /// </summary>
        private static SkillChoiceScreen CreateSkillChoice(Transform parent)
        {
            const float cardWidth = 360f;
            const float cardHeight = 480f;
            const float gap = 24f;

            SkillChoiceScreen choice = UiFactory.Screen<SkillChoiceScreen>("SkillChoice", parent, overlay: true,
                canGoBack: false, controller: UiPackSprites.ANIM_LEVEL_UP);
            Transform screen = choice.transform;

            Image background = UiFactory.Panel("Background", screen, UiStyle.Dim);
            UiFactory.Stretch(background.rectTransform);
            UiFactory.HazardStripes("Stripes", background.transform, new Color(1f, 1f, 1f, 0.008f),
                new Vector2(UiStyle.REFERENCE_WIDTH, UiStyle.REFERENCE_HEIGHT), 128f);

            RectTransform content = UiFactory.Stretch(UiFactory.Rect("Content", screen));
            content.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI title = UiFactory.LocalizedText("Title", content, "run.choice_title", UiStyle.FONT_TITLE + 16f,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Text);
            title.fontStyle = FontStyles.UpperCase;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cardHeight / 2 + 104), new Vector2(1000, 90));
            UiFactory.TitleLines(title.rectTransform, 260f); // the pack's scratched lines either side of the title
            TextMeshProUGUI hint = UiFactory.LocalizedText("Hint", content, "run.choice_hint", UiStyle.FONT_BODY,
                TextAlignmentOptions.Center, color: UiStyle.TextMuted);
            UiFactory.Place(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, cardHeight / 2 + 50), new Vector2(1000, 36));

            RectTransform row = UiFactory.Rect("Cards", content);
            UiFactory.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0, -30),
                new Vector2(SkillOfferUseCase.OFFER_COUNT * cardWidth + (SkillOfferUseCase.OFFER_COUNT - 1) * gap, cardHeight));
            UiFactory.Horizontal(row, gap, 0, TextAnchor.MiddleCenter, expandHeight: false);

            var cards = new Object[SkillOfferUseCase.OFFER_COUNT];
            for (int i = 0; i < cards.Length; i++)
            {
                SkillCardView card = SkillCard($"Card{i + 1}", row);
                UiFactory.Size(card, cardHeight, cardWidth);
                cards[i] = card;
            }

            // The pack's level-up flag over the title: yellow grungy flag, a black up arrow, the glow behind it
            RectTransform levelBox = UiFactory.Rect("LevelBox", screen);
            UiFactory.Place(levelBox, new Vector2(0.5f, 0.5f), new Vector2(0, cardHeight / 2 + 216), new Vector2(116, 116));
            levelBox.pivot = new Vector2(0.5f, 0.5f);
            levelBox.gameObject.AddComponent<CanvasGroup>();
            Image glow = UiFactory.Frame("LevelBox_Glow", levelBox, UiPackSprites.Glow,
                new Color(UiStyle.Accent.r, UiStyle.Accent.g, UiStyle.Accent.b, 0.9f));
            glow.type = Image.Type.Simple;
            glow.raycastTarget = false;
            UiFactory.Stretch(glow.rectTransform, -90, -90, -90, -90);
            glow.gameObject.AddComponent<CanvasGroup>();
            Image flag = UiFactory.Frame("Flag", levelBox, UiPackSprites.LevelPlate, UiStyle.Accent);
            flag.type = Image.Type.Simple;
            flag.raycastTarget = false;
            UiFactory.Stretch(flag.rectTransform);
            Image arrow = UiFactory.Frame("Arrow", flag.transform, UiPackSprites.GateArrow, UiStyle.AccentText);
            arrow.type = Image.Type.Simple;
            arrow.preserveAspect = true;
            arrow.raycastTarget = false;
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f); // the pack's down triangle, pointing up
            UiFactory.Stretch(arrow.rectTransform, 30, 30, 26, 38);

            UiFactory.SetArray(choice, "_cards", cards);
            return choice;
        }

        /// <summary>
        /// A skill card: a large grungy plate (yellow grunge border on hover and selection); the icon in the pack's
        /// bolted rusty box is the card's "ICON" and pops with the pack's icon-button animation.
        /// </summary>
        private static SkillCardView SkillCard(string name, Transform parent)
        {
            const float iconSize = 112f;
            UiPackButton button = UiFactory.PackButton(name, parent, UiPackSprites.SkillCard, out RectTransform iconGroup);
            Image image = (Image)button.GetComponent<Image>();
            SkillCardView card = image.gameObject.AddComponent<SkillCardView>();

            // The body: texts around a gap where the "ICON" group (the icon) sits
            RectTransform body = UiFactory.Stretch(UiFactory.Rect("Body", image.transform));
            UiFactory.IgnoreLayout(body);
            VerticalLayoutGroup layout = UiFactory.Vertical(body, 8, (int)UiStyle.PADDING, TextAnchor.UpperCenter);
            layout.padding = new RectOffset(32, 32, 30, 30);

            // SkillCardView.Setup writes every text
            TextMeshProUGUI key = UiFactory.Text("Key", body, "-", UiStyle.FONT_SMALL, TextAlignmentOptions.Right,
                bold: true, color: UiStyle.Accent);
            UiFactory.Size(key, 22);
            RectTransform iconSpace = UiFactory.Rect("IconSpace", body);
            UiFactory.Size(iconSpace, iconSize);
            TextMeshProUGUI skillName = UiFactory.Text("Name", body, "-", UiStyle.FONT_HEADER,
                TextAlignmentOptions.Center, bold: true);
            skillName.fontStyle = FontStyles.UpperCase;
            UiFactory.Size(skillName, 72);
            TextMeshProUGUI kind = UiFactory.Text("Kind", body, "-", UiStyle.FONT_SMALL,
                TextAlignmentOptions.Center, color: UiStyle.TextMuted);
            UiFactory.Size(kind, 22);
            TextMeshProUGUI level = UiFactory.Text("Level", body, "-", UiStyle.FONT_HEADER,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Accent);
            UiFactory.Size(level, 36);
            TextMeshProUGUI description = UiFactory.Text("Description", body, "-", UiStyle.FONT_BODY,
                TextAlignmentOptions.Top);
            UiFactory.Size(description, 100, -1, -1, 1);

            // The "ICON" group (scaled by the pack's pop) holds the icon over the gap: 30 top + 22 key + 8 spacing
            UiFactory.Place(iconGroup, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(iconSize, iconSize));
            iconGroup.pivot = new Vector2(0.5f, 0.5f);
            iconGroup.anchoredPosition = new Vector2(0f, -60f - iconSize / 2f);
            iconGroup.SetAsLastSibling();
            Image icon = UiFactory.IconFrame("Icon", iconGroup, iconSize, true, out Image symbol, out TextMeshProUGUI glyph);
            UiFactory.Stretch(icon.rectTransform);

            UiFactory.SetField(card, "_button", button);
            UiFactory.SetField(card, "_symbol", symbol);
            UiFactory.SetField(card, "_glyph", glyph);
            UiFactory.SetField(card, "_icons", s_icons);
            UiFactory.SetField(card, "_name", skillName);
            UiFactory.SetField(card, "_kind", kind);
            UiFactory.SetField(card, "_level", level);
            UiFactory.SetField(card, "_description", description);
            UiFactory.SetField(card, "_key", key);
            return card;
        }

        // ---------- Results ----------

        private static RunResultsScreen CreateResults(Transform parent)
        {
            RunResultsScreen results = UiFactory.Screen<RunResultsScreen>("Results", parent, overlay: false,
                canGoBack: false, dim: true);

            // The pack's window; the big victory/defeat title stays inside it (the screen colours it)
            Image box = UiFactory.Window("Box", results.transform);
            UiFactory.Place(box.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760, 760));
            UiFactory.WindowLayout(box.rectTransform, 8, false);

            // RunResultsScreen.Setup writes the values; labels and buttons are static.
            TextMeshProUGUI title = UiFactory.Text("Title", box.transform, "-", UiStyle.FONT_TITLE + 12,
                TextAlignmentOptions.Center, bold: true);
            title.fontStyle = FontStyles.UpperCase;
            UiFactory.Size(title, 72);
            TextMeshProUGUI arena = UiFactory.Text("Arena", box.transform, "-", UiStyle.FONT_HEADER,
                TextAlignmentOptions.Center);
            UiFactory.Size(arena, 40);
            TextMeshProUGUI record = UiFactory.LocalizedText("Record", box.transform, "run.results_record", UiStyle.FONT_HEADER,
                TextAlignmentOptions.Center, bold: true, color: UiStyle.Accent);
            UiFactory.Size(record, 40);

            TMP_Text time = StatRow(box.transform, "Time", "run.results_time", UiStyle.Text);
            TMP_Text kills = StatRow(box.transform, "Kills", "run.results_kills", UiStyle.Text);
            TMP_Text crushes = StatRow(box.transform, "Crushes", "run.results_crushes", UiStyle.Text);
            TMP_Text elites = StatRow(box.transform, "Elites", "run.results_elites", UiStyle.Text);
            TMP_Text marks = StatRow(box.transform, "Marks", "run.results_marks", UiStyle.Accent);
            TMP_Text samples = StatRow(box.transform, "Samples", "run.results_samples", UiStyle.Armor);

            RectTransform spacer = UiFactory.Rect("Spacer", box.transform);
            UiFactory.Size(spacer, 8, -1, -1, 1);

            RectTransform row = UiFactory.Rect("Buttons", box.transform);
            UiFactory.Horizontal(row, UiStyle.SPACING, 0, TextAnchor.MiddleCenter);
            UiFactory.Size(row, UiStyle.BUTTON_HEIGHT);
            Button again = UiFactory.LocalizedButton("Again", row, "run.results_again");
            UiFactory.Size(again, UiStyle.BUTTON_HEIGHT, 240);
            Button hangar = UiFactory.LocalizedButton("Hangar", row, "run.results_to_hangar", accent: true);
            UiFactory.Size(hangar, UiStyle.BUTTON_HEIGHT, 240);

            UiFactory.SetField(results, "_title", title);
            UiFactory.SetField(results, "_arena", arena);
            UiFactory.SetField(results, "_time", time);
            UiFactory.SetField(results, "_kills", kills);
            UiFactory.SetField(results, "_crushes", crushes);
            UiFactory.SetField(results, "_elites", elites);
            UiFactory.SetField(results, "_marks", marks);
            UiFactory.SetField(results, "_samples", samples);
            UiFactory.SetField(results, "_record", record.gameObject);
            UiFactory.SetField(results, "_hangar", hangar);
            UiFactory.SetField(results, "_again", again);
            UiFactory.SetField(results, "_firstSelected", hangar);
            return results;
        }

        /// <summary>A results row: label by key on the left, the value (written by the screen) on the right.</summary>
        private static TMP_Text StatRow(Transform parent, string name, string labelKey, Color valueColor)
        {
            RectTransform row = UiFactory.Rect(name, parent);
            UiFactory.Horizontal(row, UiStyle.SPACING, 0, TextAnchor.MiddleLeft, expandHeight: false);
            UiFactory.Size(row, 34);

            TextMeshProUGUI label = UiFactory.LocalizedText("Label", row, labelKey, UiStyle.FONT_BODY, color: UiStyle.TextMuted);
            UiFactory.Size(label, 34, -1, 1);
            TextMeshProUGUI value = UiFactory.Text("Value", row, "-", UiStyle.FONT_HEADER, TextAlignmentOptions.Right,
                bold: true, color: valueColor);
            value.textWrappingMode = TextWrappingModes.NoWrap;
            UiFactory.Size(value, 34, 220);
            return value;
        }

        // ---------- EventSystem ----------

        private static void CreateEventSystem(Transform parent)
        {
            GameObject go = new("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule), typeof(UiInputModuleBinding));
            go.transform.SetParent(parent, false);
        }
    }
}
