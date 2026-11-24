using System.Collections.Generic;

namespace Game
{
    /// <summary>
    /// Texts of the menus of milestone 1: main menu, hangar, slot assembly, upgrade, shop, chapter select, and the
    /// names of slots, modules, chapters and tanks by id (HangarLook). Keys of the level-based menus in
    /// UiStringTable.cs that these overwrite (slot.*, hangar.*) get the new texts here.
    /// </summary>
    public static partial class UiStringTable
    {
        static partial void AddHangarRussian(Dictionary<string, string> table)
        {
            // ---------- Slots (HangarLook keys by ModuleSlot) ----------
            table["slot.gun"] = "Орудие";
            table["slot.machine_gun"] = "Пулемёт";
            table["slot.armor"] = "Броня";
            table["slot.engine"] = "Двигатель";
            table["slot.tracks"] = "Ходовая";
            table["slot.special"] = "Спецмодуль";
            table["slot.gun.glyph"] = "ОР";
            table["slot.machine_gun.glyph"] = "ПЛ";
            table["slot.armor.glyph"] = "БР";
            table["slot.engine.glyph"] = "ДВ";
            table["slot.tracks.glyph"] = "ХД";
            table["slot.special.glyph"] = "E";

            // ---------- Modules (ModuleIds) ----------
            table["module.gun_88_he.name"] = "88-мм фугасная";
            table["module.gun_88_he.desc"] = "Штатное орудие «Тигра»: фугас с радиусом 5 м, оставляет воронку.";
            table["module.gun_ap.name"] = "Бронебойная пушка";
            table["module.gun_ap.desc"] = "250 урона, пробивает 3 цели, взрыв 2 м, перезарядка 1.6 с.";
            table["module.gun_howitzer.name"] = "Гаубица";
            table["module.gun_howitzer.desc"] = "Стреляет навесом: 300 урона, радиус 8 м, двойная воронка, перезарядка 3 с.";
            table["module.gun_howitzer.lock"] = "Откроется после вехи 1";
            table["module.mg_standard.name"] = "Пулемёт MG";
            table["module.mg_standard.desc"] = "Стартовое автооружие: 10 урона каждые 0.08 с по ближайшей цели.";
            table["module.mg_twin.name"] = "Спаренный пулемёт";
            table["module.mg_twin.desc"] = "Два ствола, разброс 4°: вдвое плотнее огонь.";
            table["module.mg_twin.lock"] = "Пройди элиту главы 1";
            table["module.armor_standard.name"] = "Штатная броня";
            table["module.armor_standard.desc"] = "Без прибавок. Уровни добавляют здоровье.";
            table["module.armor_skirts.name"] = "Экраны";
            table["module.armor_skirts.desc"] = "Навесные экраны: +40 % здоровья, −8 % скорости.";
            table["module.armor_dozer.name"] = "Таранный отвал";
            table["module.armor_dozer.desc"] = "Спереди −40 % урона, давка с 0.5 м/с, таран ×2.";
            table["module.armor_dozer.lock"] = "Откроется после вехи 1";
            table["module.engine_standard.name"] = "Штатный двигатель";
            table["module.engine_standard.desc"] = "Уровни добавляют скорость и форсаж.";
            table["module.engine_boosted.name"] = "Форсированный двигатель";
            table["module.engine_boosted.desc"] = "+20 % скорости и форсажа.";
            table["module.engine_boosted.lock"] = "Откроется после вехи 1";
            table["module.tracks_standard.name"] = "Штатная ходовая";
            table["module.tracks_standard.desc"] = "Уровни лучше держат грязь.";
            table["module.tracks_wide.name"] = "Широкие траки";
            table["module.tracks_wide.desc"] = "Грязь не замедляет, давка шире на 30 %.";
            table["module.tracks_wide.lock"] = "Пройди элиту главы 1";
            table["module.special_smoke.name"] = "Дымовые гранатомёты";
            table["module.special_smoke.desc"] = "Облако дыма на 12 с: Плевуны и элита теряют цель. Перезарядка 30 с.";
            table["module.special_repair.name"] = "Ремкомплект";
            table["module.special_repair.desc"] = "+30 % здоровья за 5 с. Перезарядка 60 с.";
            table["module.special_repair.lock"] = "Пройди элиту главы 1";
            table["module.special_shockwave.name"] = "Ударная волна";
            table["module.special_shockwave.desc"] = "Отброс и 60 урона в 8 м, оглушение элиты 1.5 с. Перезарядка 20 с.";
            table["module.special_shockwave.lock"] = "Откроется после вехи 1";

            // ---------- Chapters and tanks ----------
            table["chapter.outskirts.name"] = "Окраины";
            table["chapter.town.name"] = "Городок";
            table["chapter.quarry.name"] = "Карьер";
            table["tank.tiger.name"] = "Тигр";
            table["tank.hound.name"] = "Гончая";
            table["tank.fortress.name"] = "Крепость";

            // ---------- Common ----------
            table["hangar.marks_format"] = "Марки: {0}"; // TMP
            table["hangar.samples_format"] = "Образцы: {0}"; // TMP
            table["hangar.price_marks_format"] = "{0} марок"; // TMP and string.Format
            table["hangar.price_both_format"] = "{0} марок + {1} образцов"; // TMP and string.Format
            table["hangar.level_format"] = "ур. {0}/{1}"; // TMP
            table["hangar.close"] = "Закрыть";
            table["hangar.purchase.done"] = "Готово";
            table["hangar.purchase.not_enough_marks"] = "Не хватает марок";
            table["hangar.purchase.not_enough_samples"] = "Не хватает образцов";
            table["hangar.purchase.already_owned"] = "Уже куплено";
            table["hangar.purchase.not_owned"] = "Не куплено";
            table["hangar.purchase.max_level"] = "Макс. уровень";
            table["hangar.purchase.locked"] = "Закрыто";
            table["hangar.purchase.unknown"] = "Недоступно";
            table["hangar.stat.health"] = "Здоровье";
            table["hangar.stat.speed"] = "Скорость";
            table["hangar.stat.damage"] = "Урон";
            table["hangar.stat.reload"] = "Перезарядка";
            table["hangar.stat_label.health"] = "Здоровье";
            table["hangar.stat_label.speed"] = "Скорость, м/с";
            table["hangar.stat_label.damage"] = "Урон пушки";
            table["hangar.stat_label.reload"] = "Перезарядка, с";

            // ---------- Main menu ----------
            table["hangar.main.continue"] = "ПРОДОЛЖИТЬ";
            table["hangar.main.new_game"] = "Новая игра";
            table["hangar.new_game_title"] = "Новая игра";
            table["hangar.new_game_text"] = "Сохранение будет стёрто: марки, образцы, модули и главы начнутся заново.";
            table["hangar.new_game_yes"] = "Стереть и начать";

            // ---------- Hangar ----------
            table["hangar.title"] = "АНГАР";
            table["hangar.slots"] = "СЛОТЫ";
            table["hangar.slot_empty"] = "Пусто";
            table["hangar.to_shop"] = "Магазин";
            table["hangar.to_upgrade"] = "Улучшение";
            table["hangar.to_battle"] = "В БОЙ";

            // ---------- Slot assembly ----------
            table["hangar.compare"] = "БЫЛО → СТАЛО";
            table["hangar.install"] = "УСТАНОВИТЬ";
            table["hangar.installed"] = "Установлен";
            table["hangar.no_modules"] = "Нет купленных модулей";

            // ---------- Upgrade ----------
            table["hangar.upgrade_title"] = "УЛУЧШЕНИЕ МОДУЛЕЙ";
            table["hangar.upgrade"] = "Улучшить";
            table["hangar.max_level"] = "Высший уровень";

            // ---------- Shop ----------
            table["hangar.shop.title"] = "МАГАЗИН";
            table["hangar.shop.tab_guns"] = "Орудия";
            table["hangar.shop.tab_armor"] = "Броня";
            table["hangar.shop.tab_mobility"] = "Двигатель и ходовая";
            table["hangar.shop.tab_special"] = "Спецмодули";
            table["hangar.shop.tab_tanks"] = "Танки";
            table["hangar.shop.owned"] = "Куплено";
            table["hangar.shop.buy"] = "Купить";
            table["hangar.shop.no_change"] = "Не меняет сводку танка";
            table["hangar.shop.tank_owned"] = "В ангаре";
            table["hangar.shop.soon"] = "Скоро";
            table["hangar.buy_title"] = "Покупка";
            table["hangar.buy_text_format"] = "Купить «{0}» за {1}?\nОстанется {2} марок.";
            table["hangar.buy_text_both_format"] = "Купить «{0}» за {1}?\nОстанется {2} марок и {3} образцов.";

            // ---------- Chapter select ----------
            table["hangar.chapter.title"] = "ВЫБОР ГЛАВЫ";
            table["hangar.chapter.item_format"] = "{0}. {1}";
            table["hangar.chapter.open"] = "Открыта";
            table["hangar.chapter.locked"] = "Закрыта: пройди предыдущую главу";
            table["hangar.chapter.completed"] = "Пройдена";
            table["hangar.chapter.record_format"] = "Рекорд: арена {0}/{1}, время {2}";
            table["hangar.chapter.no_record"] = "Рекорда пока нет";
            table["hangar.chapter.reward_format"] = "Награда за первое прохождение: {0}";
            table["hangar.chapter.reward_taken_format"] = "Награда за первое прохождение получена: {0}";
            table["hangar.chapter.tank_format"] = "Рекомендуемый танк: {0}";
        }

        static partial void AddHangarEnglish(Dictionary<string, string> table)
        {
            // ---------- Slots (HangarLook keys by ModuleSlot) ----------
            table["slot.gun"] = "Gun";
            table["slot.machine_gun"] = "Machine gun";
            table["slot.armor"] = "Armor";
            table["slot.engine"] = "Engine";
            table["slot.tracks"] = "Tracks";
            table["slot.special"] = "Special";
            table["slot.gun.glyph"] = "GN";
            table["slot.machine_gun.glyph"] = "MG";
            table["slot.armor.glyph"] = "AR";
            table["slot.engine.glyph"] = "EN";
            table["slot.tracks.glyph"] = "TR";
            table["slot.special.glyph"] = "E";

            // ---------- Modules (ModuleIds) ----------
            table["module.gun_88_he.name"] = "88 mm HE";
            table["module.gun_88_he.desc"] = "The Tiger's stock gun: HE with a 5 m radius, leaves a crater.";
            table["module.gun_ap.name"] = "Armor-piercing gun";
            table["module.gun_ap.desc"] = "250 damage, pierces 3 targets, 2 m blast, 1.6 s reload.";
            table["module.gun_howitzer.name"] = "Howitzer";
            table["module.gun_howitzer.desc"] = "Lobbed fire: 300 damage, 8 m radius, double crater, 3 s reload.";
            table["module.gun_howitzer.lock"] = "Unlocks after milestone 1";
            table["module.mg_standard.name"] = "MG";
            table["module.mg_standard.desc"] = "Starting auto weapon: 10 damage every 0.08 s at the nearest target.";
            table["module.mg_twin.name"] = "Twin MG";
            table["module.mg_twin.desc"] = "Two barrels, 4° spread: twice the fire.";
            table["module.mg_twin.lock"] = "Beat the chapter 1 elite";
            table["module.armor_standard.name"] = "Stock armor";
            table["module.armor_standard.desc"] = "No bonuses. Levels add health.";
            table["module.armor_skirts.name"] = "Skirts";
            table["module.armor_skirts.desc"] = "Side skirts: +40 % health, −8 % speed.";
            table["module.armor_dozer.name"] = "Dozer blade";
            table["module.armor_dozer.desc"] = "−40 % damage from the front, crushes from 0.5 m/s, ram ×2.";
            table["module.armor_dozer.lock"] = "Unlocks after milestone 1";
            table["module.engine_standard.name"] = "Stock engine";
            table["module.engine_standard.desc"] = "Levels add speed and boost.";
            table["module.engine_boosted.name"] = "Boosted engine";
            table["module.engine_boosted.desc"] = "+20 % speed and boost.";
            table["module.engine_boosted.lock"] = "Unlocks after milestone 1";
            table["module.tracks_standard.name"] = "Stock tracks";
            table["module.tracks_standard.desc"] = "Levels handle mud better.";
            table["module.tracks_wide.name"] = "Wide tracks";
            table["module.tracks_wide.desc"] = "Mud does not slow you, crushing 30 % wider.";
            table["module.tracks_wide.lock"] = "Beat the chapter 1 elite";
            table["module.special_smoke.name"] = "Smoke launchers";
            table["module.special_smoke.desc"] = "A smoke cloud for 12 s: Spitters and the elite lose the target. 30 s cooldown.";
            table["module.special_repair.name"] = "Repair kit";
            table["module.special_repair.desc"] = "+30 % health over 5 s. 60 s cooldown.";
            table["module.special_repair.lock"] = "Beat the chapter 1 elite";
            table["module.special_shockwave.name"] = "Shockwave";
            table["module.special_shockwave.desc"] = "Knockback and 60 damage within 8 m, stuns the elite for 1.5 s. 20 s cooldown.";
            table["module.special_shockwave.lock"] = "Unlocks after milestone 1";

            // ---------- Chapters and tanks ----------
            table["chapter.outskirts.name"] = "Outskirts";
            table["chapter.town.name"] = "Town";
            table["chapter.quarry.name"] = "Quarry";
            table["tank.tiger.name"] = "Tiger";
            table["tank.hound.name"] = "Hound";
            table["tank.fortress.name"] = "Fortress";

            // ---------- Common ----------
            table["hangar.marks_format"] = "Marks: {0}"; // TMP
            table["hangar.samples_format"] = "Samples: {0}"; // TMP
            table["hangar.price_marks_format"] = "{0} marks"; // TMP and string.Format
            table["hangar.price_both_format"] = "{0} marks + {1} samples"; // TMP and string.Format
            table["hangar.level_format"] = "lv. {0}/{1}"; // TMP
            table["hangar.close"] = "Close";
            table["hangar.purchase.done"] = "Done";
            table["hangar.purchase.not_enough_marks"] = "Not enough marks";
            table["hangar.purchase.not_enough_samples"] = "Not enough samples";
            table["hangar.purchase.already_owned"] = "Already owned";
            table["hangar.purchase.not_owned"] = "Not owned";
            table["hangar.purchase.max_level"] = "Max level";
            table["hangar.purchase.locked"] = "Locked";
            table["hangar.purchase.unknown"] = "Unavailable";
            table["hangar.stat.health"] = "Health";
            table["hangar.stat.speed"] = "Speed";
            table["hangar.stat.damage"] = "Damage";
            table["hangar.stat.reload"] = "Reload";
            table["hangar.stat_label.health"] = "Health";
            table["hangar.stat_label.speed"] = "Speed, m/s";
            table["hangar.stat_label.damage"] = "Gun damage";
            table["hangar.stat_label.reload"] = "Reload, s";

            // ---------- Main menu ----------
            table["hangar.main.continue"] = "CONTINUE";
            table["hangar.main.new_game"] = "New game";
            table["hangar.new_game_title"] = "New game";
            table["hangar.new_game_text"] = "The save will be erased: marks, samples, modules and chapters start over.";
            table["hangar.new_game_yes"] = "Erase and start";

            // ---------- Hangar ----------
            table["hangar.title"] = "HANGAR";
            table["hangar.slots"] = "SLOTS";
            table["hangar.slot_empty"] = "Empty";
            table["hangar.to_shop"] = "Shop";
            table["hangar.to_upgrade"] = "Upgrade";
            table["hangar.to_battle"] = "TO BATTLE";

            // ---------- Slot assembly ----------
            table["hangar.compare"] = "BEFORE → AFTER";
            table["hangar.install"] = "INSTALL";
            table["hangar.installed"] = "Installed";
            table["hangar.no_modules"] = "No modules bought";

            // ---------- Upgrade ----------
            table["hangar.upgrade_title"] = "MODULE UPGRADES";
            table["hangar.upgrade"] = "Upgrade";
            table["hangar.max_level"] = "Max level";

            // ---------- Shop ----------
            table["hangar.shop.title"] = "SHOP";
            table["hangar.shop.tab_guns"] = "Guns";
            table["hangar.shop.tab_armor"] = "Armor";
            table["hangar.shop.tab_mobility"] = "Engine and tracks";
            table["hangar.shop.tab_special"] = "Specials";
            table["hangar.shop.tab_tanks"] = "Tanks";
            table["hangar.shop.owned"] = "Owned";
            table["hangar.shop.buy"] = "Buy";
            table["hangar.shop.no_change"] = "Does not change the tank's stats";
            table["hangar.shop.tank_owned"] = "In the hangar";
            table["hangar.shop.soon"] = "Soon";
            table["hangar.buy_title"] = "Purchase";
            table["hangar.buy_text_format"] = "Buy «{0}» for {1}?\n{2} marks will be left.";
            table["hangar.buy_text_both_format"] = "Buy «{0}» for {1}?\n{2} marks and {3} samples will be left.";

            // ---------- Chapter select ----------
            table["hangar.chapter.title"] = "SELECT CHAPTER";
            table["hangar.chapter.item_format"] = "{0}. {1}";
            table["hangar.chapter.open"] = "Open";
            table["hangar.chapter.locked"] = "Locked: beat the previous chapter";
            table["hangar.chapter.completed"] = "Completed";
            table["hangar.chapter.record_format"] = "Record: arena {0}/{1}, time {2}";
            table["hangar.chapter.no_record"] = "No record yet";
            table["hangar.chapter.reward_format"] = "First clear reward: {0}";
            table["hangar.chapter.reward_taken_format"] = "First clear reward received: {0}";
            table["hangar.chapter.tank_format"] = "Recommended tank: {0}";
        }
    }
}
