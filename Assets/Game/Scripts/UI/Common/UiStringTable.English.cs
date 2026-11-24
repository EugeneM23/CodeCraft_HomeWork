using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// The English table: the same keys as Russian, the interface's default language (the Interface Apocalypse
    /// HUD pack's font has Latin only). The run and hangar screens add their keys in AddRunEnglish and
    /// AddHangarEnglish (UiStringTable.Run.cs, UiStringTable.Hangar.cs).
    /// </summary>
    public static partial class UiStringTable
    {
        public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>
        {
            // ---------- Common ----------
            ["game.title"] = "VOXEL TANKS",
            ["common.back"] = "Back",
            ["common.cancel"] = "Cancel",
            ["common.yes"] = "Yes",
            ["common.no"] = "No",
            ["common.credits_format"] = "Credits {0}", // TMP

            // ---------- Key names (KeyNameUseCase) ----------
            ["key.lmb"] = "LMB",
            ["key.rmb"] = "RMB",
            ["key.mmb"] = "MMB",

            // ---------- Tank slots and stats (hangar, shop) ----------
            ["slot.gun"] = "Gun",
            ["slot.machine_gun"] = "Machine gun",
            ["slot.hull"] = "Hull",
            ["slot.engine"] = "Engine",
            ["slot.tracks"] = "Tracks",
            ["slot.armor"] = "Armor",
            ["stat.health"] = "Durability",
            ["stat.armor"] = "Armor",
            ["stat.speed"] = "Speed",
            ["stat.damage"] = "Damage",
            ["stat.reload"] = "Reload",
            ["stat.fire_rate"] = "MG rate",
            ["stat.reload_seconds"] = "Reload (s)",
            ["stat.fire_rate_per_second"] = "MG rate (/s)",
            ["stat.unit_seconds"] = " s",
            ["stat.unit_per_second"] = "/s",

            // ---------- Level goals (level select, results) ----------
            ["goal.kill_format"] = "Goal: destroy {0} Regax", // TMP and string.Format
            ["goal.survive"] = "Goal: survive",

            // ---------- Main menu ----------
            ["main.title"] = "MAIN MENU",
            ["main.play"] = "PLAY",
            ["main.hangar"] = "Hangar",
            ["main.shop"] = "Shop",
            ["main.sandbox"] = "Sandbox",
            ["main.settings"] = "Settings",
            ["main.quit"] = "Quit",
            ["main.version_format"] = "Version {0}",
            ["main.quit_title"] = "Quit",
            ["main.quit_text"] = "Quit the game?",
            ["main.quit_yes"] = "Quit",

            // ---------- Level select ----------
            ["level.title"] = "SELECT LEVEL",
            ["level.difficulty_format"] = "Difficulty {0}/{1}",
            ["level.card_reward_format"] = "Reward: {0}", // TMP
            ["level.card_locked"] = "LOCKED",
            ["level.reward_format"] = "Reward: {0} credits", // TMP
            ["level.unlock_after_format"] = "Unlocks after winning «{0}»",
            ["level.locked"] = "Level locked",
            ["level.to_hangar"] = "To hangar",
            ["level.start"] = "START",

            // ---------- Hangar ----------
            ["hangar.title"] = "HANGAR",
            ["hangar.shop"] = "Shop",
            ["hangar.slots"] = "SLOTS",
            ["hangar.stats"] = "STATS",
            ["hangar.tank_placeholder"] = "3D tank — the URP hangar scene comes later",
            ["hangar.slot_modules_format"] = "«{0}» MODULES",
            ["hangar.slot_value_format"] = "{0}  lv. {1}",
            ["hangar.module_installed"] = "installed",
            ["hangar.module_owned_format"] = "owned, lv. {0}", // TMP
            ["hangar.module_in_shop_format"] = "in the shop — {0}", // TMP
            ["hangar.no_modules"] = "No modules",
            ["hangar.level_format"] = "lv. {0}/{1}", // TMP
            ["hangar.not_owned"] = "not owned",
            ["hangar.to_shop"] = "TO SHOP",
            ["hangar.install"] = "INSTALL",
            ["hangar.installed"] = "INSTALLED",
            ["hangar.upgrade_format"] = "UPGRADE — {0}", // TMP and string.Format

            // ---------- Shop ----------
            ["shop.title"] = "SHOP",
            ["shop.tab_gun"] = "Guns",
            ["shop.tab_machine_gun"] = "Machine guns",
            ["shop.tab_hull"] = "Hulls",
            ["shop.tab_engine"] = "Engines",
            ["shop.tab_tracks"] = "Tracks",
            ["shop.tab_armor"] = "Armor",
            ["shop.card_price_format"] = "{0} cr.", // TMP
            ["shop.card_buy"] = "Buy",
            ["shop.card_bought"] = "Owned",
            ["shop.empty"] = "Nothing for sale",
            ["shop.level_header_format"] = "Level {0}:",
            ["shop.no_bonuses"] = "No bonuses",
            ["shop.price_format"] = "Price: {0} credits", // TMP
            ["shop.buy"] = "BUY",
            ["shop.bought"] = "OWNED",
            ["shop.buy_title"] = "Purchase",
            ["shop.buy_text_format"] = "Buy «{0}» for {1}?\n{2} credits will be left.",
            ["shop.buy_yes"] = "Buy",

            // ---------- Settings ----------
            ["settings.title"] = "SETTINGS",
            ["settings.tab_graphics"] = "Graphics",
            ["settings.tab_audio"] = "Audio",
            ["settings.tab_controls"] = "Controls",
            ["settings.defaults"] = "Defaults",
            ["settings.apply"] = "Apply",
            ["settings.leave_title"] = "Apply changes?",
            ["settings.leave_text"] = "Your settings changes are not applied yet.",
            ["settings.leave_yes"] = "Apply",
            ["settings.leave_no"] = "Discard",
            ["settings.defaults_title"] = "Reset settings?",
            ["settings.defaults_text"] = "Graphics, audio and keys go back to the defaults. Then press «Apply».",
            ["settings.defaults_yes"] = "Reset",
            // Graphics
            ["settings.resolution"] = "Resolution",
            ["settings.window_mode"] = "Window mode",
            ["settings.window_fullscreen"] = "Fullscreen",
            ["settings.window_borderless"] = "Borderless window",
            ["settings.window_windowed"] = "Windowed",
            ["settings.quality"] = "Quality",
            ["settings.vsync"] = "Vertical sync",
            ["settings.vsync_on"] = "On",
            ["settings.frame_limit"] = "FPS limit",
            ["settings.frame_limit_none"] = "None",
            // Audio, in the AudioChannel order
            ["settings.volume_master"] = "Master",
            ["settings.volume_music"] = "Music",
            ["settings.volume_effects"] = "Effects",
            ["settings.volume_ui"] = "Interface",
            ["settings.volume_ambient"] = "Ambience",
            // Controls
            ["settings.mouse_sensitivity"] = "Mouse sensitivity",
            ["settings.reset_all"] = "Reset all",
            ["settings.reset_key"] = "Reset",
            ["settings.rebind_wait_format"] = "Press a key for «{0}»…\nEsc — cancel",
            ["settings.sandbox_format"] = "{0} (sandbox)",
            ["settings.action_forward"] = "Forward",
            ["settings.action_back"] = "Back",
            ["settings.action_left"] = "Left",
            ["settings.action_right"] = "Right",
            ["settings.action_boost"] = "Boost",
            ["settings.action_fire_main"] = "Gun",
            ["settings.action_fire_secondary"] = "Machine gun",
            ["settings.action_hints"] = "Hints",
            ["settings.action_air_strike"] = "Air strike",

            // ---------- Battle HUD ----------
            ["hud.health"] = "DURABILITY",
            ["hud.armor"] = "ARMOR",
            ["hud.gun"] = "GUN",
            ["hud.gun_he"] = "GUN · HE",
            ["hud.gun_ap"] = "GUN · AP",
            ["hud.machine_gun"] = "MG",
            ["hud.boost"] = "BOOST",
            ["hud.ready"] = "READY",
            ["hud.reload_seconds_format"] = "{0:1} s", // TMP
            ["hud.kills_target_format"] = "Regax: {0:0}/{1:0}", // TMP
            ["hud.kills_format"] = "Regax: {0:0}", // TMP
            ["hud.time_format"] = "Time {0:00}:{1:00}", // TMP
            ["hud.hints_format"] = "{0} — Gun\n{1} — Machine gun\n{2} — Boost\n{3} — Drive\n{4} — Pause\n{5} — hide",
            ["hud.debug_fps_format"] = "FPS {0:0}   frame {1:1} ms", // TMP
            ["hud.debug_voxels_format"] = "Voxels: {0:0} in {1:0} bodies ({2:0} pieces)", // TMP
            ["hud.debug_debris_format"] = "Debris: {0:0}", // TMP
            ["hud.debug_remesh_format"] = "Remesh: {0:0} chunks in {1:1} ms ({2:0} in flight)", // TMP
            ["hud.debug_smoke_format"] = "Smoke: {0:0} clouds, {1:0} cubes", // TMP

            // ---------- Pause and battle questions ----------
            ["pause.title"] = "PAUSE",
            ["pause.resume"] = "Resume",
            ["pause.settings"] = "Settings",
            ["pause.restart"] = "Restart",
            ["pause.menu"] = "To menu",
            ["pause.quit"] = "Quit the game",
            ["pause.progress_lost"] = "This battle's progress will be lost.",
            ["pause.restart_title"] = "Restart?",
            ["pause.restart_yes"] = "Restart",
            ["pause.menu_title"] = "Back to the menu?",
            ["pause.menu_yes"] = "To menu",
            ["pause.quit_title"] = "Quit the game?",
            ["pause.quit_yes"] = "Quit",

            // ---------- Battle results ----------
            ["results.victory"] = "VICTORY",
            ["results.defeat"] = "DEFEAT",
            ["results.goal_with_level_format"] = "{0}. {1}",
            ["results.time_format"] = "Time: {0}",
            ["results.kills_target_format"] = "Regax destroyed: {0}/{1}",
            ["results.kills_format"] = "Regax destroyed: {0}",
            ["results.reward_format"] = "+{0} credits",
            ["results.no_reward"] = "No reward",
            ["results.again"] = "Again",
            ["results.to_hangar"] = "To hangar",
            ["results.next"] = "Next level",
        };

        static partial void AddRunEnglish(Dictionary<string, string> table);
        static partial void AddHangarEnglish(Dictionary<string, string> table);
    }
}
