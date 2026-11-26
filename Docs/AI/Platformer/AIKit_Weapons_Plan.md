# AIKit — оружие: план работ (шаг 84)

Спек — [AIKit_Weapons](AIKit_Weapons.md). Пользователь попросил «делать всё до конца» (13.11.2026): план
исполняется подряд в этой сессии, без остановок между задачами.

Уточнения к спеку, принятые при чтении кода (сверено с учебником):

- **Модель оружия — привязка у персонажа, а не поля ассета.** В разделе Combat у `AICharacter` — список
  `Weapons` из записей `CharacterWeapon { Weapon, InHand, OnBack }`: два объекта сцены, видимый один (так меняет
  лук сам пак Kevin Iglesias — `bowSheathed` / `bowInHand`). Ассет оружия не знает костей конкретного тела; меч 9CG
  (`Great_Sword` под `weapon_r`) — просто `InHand`, его копия на спине — `OnBack`.
- **Место для выстрела просит лук, а не отдельная нода.** У `BowWeapon` — `Pool` (`Ranged`): лук просит жетон
  перед выстрелом и отдаёт после (учебник §18.1 — атакующий берёт слот на атаку; §18.2 п. 1 — свой пул). Нет места
  за `AskFor` секунд — `Attack` выходит в `Out Of Reach`, цепочка стоит и пробует снова. Пул лука не «ближайший»
  (`NearestHolds` не зовётся) — жетон лука не считается местом для меча (`HoldsPlace`), и `Circle` продолжает
  ждать меч.
- **`MeleeWeapon` отдельным классом не заводится:** базовый `WeaponAsset` и есть ближний бой (старые ассеты).

## Задачи

1. **Оружие ведёт приём (модуль).** `WeaponAttack` (состояние приёма на агента), у `WeaponAsset` —
   `InReach`, `Begin`, `Tick`, `End`, `AskForPlace`, `StartSwing`; логика из `AttackTask` переезжает туда без
   изменения поведения. `AttackTask` командует и ждёт. Тесты: существующие `WeaponTests` проходят.
2. **Лук (модуль).** `BowWeapon` (пул, стрела: префаб, скорость, высота, радиус попадания), `ArrowFlight`
   (стена — через `ISightProbe` стрелка, физики в ядре нет). Тесты `BowWeaponTests`.
3. **Несколько оружий, смена нодой (модуль).** `CharacterWeapon`, `IWeaponRack` (у `AgentContext.Rack`),
   `AICharacter.Weapons` / `TakeUp` / `PutAway`, параметр аниматора `Weapon`, у `WeaponAsset` — действия и моменты
   смены, нода `Switch Weapon` (`SwitchWeaponTask`, `[WeaponName]`), редактор: выбор оружия, приёмы всех оружий,
   проблемы персонажа, группа Combat и значок. Тесты `SwitchWeaponTests`.
4. **Стенд: мечник с луком.** `LabSceneTools.Bow()` — `BowWeapon`; `LabBow` / `LabArrow` удалить, `ArcherSetup` —
   на `BowWeapon`. `GreatSwordSetup`: копии клипов лука, состояния `Bow Idle`, `Shot`, `Bow Draw`, `Bow Sheathe`,
   `Sword Draw`, `Sword Sheathe` в контроллере, модели лука и меча на костях (места — из позы пака), тетива,
   список оружий бойцам. Острова: пул `Ranged` на 2 у игрока.
5. **Граф скелета.** Пункт *Skeleton Graph - Bow While Waiting* (и то же в `SkeletonGraphBuilder.Build`):
   `Circle` → `Switch Weapon (Bow)` → `Attack (Shot)`, `Out Of Reach` → `Stand` → `Attack`; `Fight`, `Chase`,
   `Flank`, `Patrol` — с `Switch Weapon (Sword)` в начале цепочки.
6. **Проверка.** Компиляция (`compile-chain.sh`), тесты модуля и стенда на копии, сцена островов в редакторе,
   картинка; запись шага в AIKit_Flow, правила в `CLAUDE.md`.
