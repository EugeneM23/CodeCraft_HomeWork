using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Creates or updates Assets/Game/Configs/UI/UiIconSetConfig.asset: the Interface Apocalypse HUD pack's icons by skill, slot and
    /// module id (tables below; an id not listed keeps its glyph). Idempotent: the asset keeps its GUID and gets the
    /// tables again. The prefab builders call Ensure and give the asset to the icon views.
    /// </summary>
    public static class UiIconSetBuilder
    {
        public const string PATH = UiDataBuilder.FOLDER + "/UiIconSetConfig.asset";

        // Skill id (SkillIds) → icon below the pack's Sprites/ (flat white map and status icons where one fits,
        // the pack's painted item icons for the weapons)
        private static readonly string[,] Skills =
        {
            { "turret", "Icons_Map/ICON_Map_GunShop.png" },
            { "side_flamers", "Icons_Map/ICON_Map_Fire.png" },
            { "mortar", "Icons_Ammo/ICON_SM_Wep_Grenade_Ammo_01.png" },
            { "rockets", "Icons_Ammo/ICON_SM_Wep_RPG_Rocket_Seperate_01.png" },
            { "rear_mines", "Icons_Explosives/ICON_SM_Prop_Mine_01.png" },
            { "air_strike", "Icons_Map/ICON_Map_Target.png" },
            { "ricochet", "Icons_Map/ICON_Map_HUD_Objective_Sml_Clean.png" },
            { "double_shot", "Icons_Map/ICON_Map_Ammo.png" },
            { "piercing", "Icons_Ammo/ICON_SM_Item_Bullet_Large_01.png" },
            { "big_caliber", "Icons_Ammo/ICON_SM_Wep_Shotgun_Ammo_01.png" },
            { "rate_of_fire", "Icons_Ammo/ICON_SM_Chr_Attach_ShellStrip_Rifle_01.png" },
            { "shrapnel", "Icons_Explosives/ICON_SM_Wep_NailBomb_01.png" },
            { "high_explosive", "Icons_Inventory/ICON_Inventory_Explosives.png" },
            { "track_spikes", "Icons_Inventory/ICON_Inventory_Crafting.png" },
            { "armor", "Icons_Status/ICON_Status_Armor.png" },
            { "regeneration", "Icons_Status/ICON_Status_Health03.png" },
            { "magnet", "Icons_Inventory/ICON_Inventory_Backpack.png" },
            { "boost", "Icons_Map/ICON_Map_Lightning.png" },
            { "shake", "Icons_Map/ICON_Map_Quest.png" },
            { "luck", "Icons_Map/ICON_Map_Star.png" }
            // roller: no fitting icon, keeps its glyph
        };

        // Slot id (ModuleSlot name) → icon
        private static readonly string[,] Slots =
        {
            { nameof(ModuleSlot.Gun), "Icons_Ammo/ICON_SM_Item_Bullet_Large_01.png" },
            { nameof(ModuleSlot.MachineGun), "Icons_Inventory/ICON_Inventory_Weapon.png" },
            { nameof(ModuleSlot.Armor), "Icons_Inventory/ICON_Inventory_Armor.png" },
            { nameof(ModuleSlot.Engine), "Icons_Resources/ICON_SM_Veh_Attach_Engine_01.png" },
            { nameof(ModuleSlot.Tracks), "Icons_Map/ICON_Map_Vehicle.png" },
            { nameof(ModuleSlot.Special), "Icons_Map/ICON_Map_Biohazard.png" }
        };

        // Module id → icon, where the module differs from its slot's icon
        private static readonly string[,] Modules =
        {
            { "gun_howitzer", "Icons_Ammo/ICON_SM_Wep_Grenade_Ammo_01.png" },
            { "gun_88_he", "Icons_Inventory/ICON_Inventory_Explosives.png" },
            { "armor_dozer", "Icons_Resources/ICON_SM_Prop_MetalSheet_01.png" },
            { "engine_boosted", "Icons_Resources/ICON_SM_Veh_Truck_01_Engine_04.png" },
            { "special_smoke", "Icons_Explosives/ICON_SM_Wep_Grenade_Smoke_01.png" },
            { "special_repair", "Icons_Status/ICON_Status_Health02.png" },
            { "special_shockwave", "Icons_Map/ICON_Map_Radiation.png" }
        };

        [MenuItem("Tools/UI/Build Icon Set")]
        public static void Build() => Ensure();

        /// <summary>The icon set asset, created or refilled from the tables.</summary>
        public static UiIconSetConfig Ensure()
        {
            UiFactory.EnsureFolder(UiDataBuilder.FOLDER);
            UiIconSetConfig config = AssetDatabase.LoadAssetAtPath<UiIconSetConfig>(PATH);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<UiIconSetConfig>();
                AssetDatabase.CreateAsset(config, PATH);
            }

            SerializedObject so = new(config);
            Fill(so.FindProperty("_skills"), Skills, "skill");
            Fill(so.FindProperty("_slots"), Slots, "slot");
            Fill(so.FindProperty("_modules"), Modules, "module");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static void Fill(SerializedProperty list, string[,] table, string kind)
        {
            int count = table.GetLength(0);
            list.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("id").stringValue = table[i, 0];
                entry.FindPropertyRelative("sprite").objectReferenceValue = UiVoxelIcons.Icon(kind, table[i, 0], table[i, 1]);
            }
        }
    }
}
