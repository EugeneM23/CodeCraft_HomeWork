# AIKit — оружие как данные: один аниматор, набор клипов, смена по таймеру (шаг 86)

Спек и план шага 86 ([AIKit_Flow](AIKit_Flow.md)). Схема согласована с пользователем 14.11.2026. Отменяет часть
шага 84 ([AIKit_Weapons](AIKit_Weapons.md)): «оружие ведёт приём», `BowWeapon` / `ArrowBow`, ноды смены оружия в
каждой цепочке, ожидание места выстрелами.

**Как сделано — отличия от схемы ниже** (14.11.2026, ветка `feature/aikit-weapons`, worktree `C:\!!!Work\Platformer-Weapons`):

- `AttackRunner` — статический исполнитель (`Begin` / `Tick` / `End`), состояние приёма — прежний `WeaponAttack` в
  памяти ноды (теперь с полем `Weapon`). Отдельного объекта на персонажа не понадобилось.
- Набор клипов: персонаж при старте ставит аниматору свой `AnimatorOverrideController` над контроллером (если у
  оружия в руке есть `Motions`), дальше меняет только клипы в нём (`CharacterAnimation.ShowMotions`). Поэтому у меча
  набор есть, хоть и пустой: иначе первая подмена контроллера пришлась бы на середину боя.
- Пускатель снаряда — `ArrowLauncher` (адаптер), его отдаёт `NavMeshBody.Launcher`; `ArrowBow.cs` переименован в
  `ArrowLauncher.cs` с новым GUID. Старый `Bow.asset` (скрипт `ArrowBow`) сборщик переводит на `WeaponAsset` на
  месте (`LabSceneTools.ToPlainWeapon`), GUID ассета и ссылки персонажей остаются.
- Граф `Fight` пользователя: `Branch` → `Strike` → `Add` (одна серия на решение). `Strike` стал `Attack 1` →
  `Strike 2` (`Attack 2`) → `Strike 3` (`Attack 3`) → `Add`; `Special Strike` (`Heavy`) не тронут.
- `Kite`-цепочка: `Keep Away` (`Kite`, 5–9 м) → `In Range` → `Shoot` (`Attack 1`) → `Done` / `Out Of Reach` → `Keep Away`.

## Задача (слова пользователя)

- Графу всё равно, какое оружие в руке: граф говорит «атакуй». **Граф — у персонажа, у оружия графа нет.**
- **Оружие только подменяет анимации и хранит параметры.** Логики в оружии нет.
- **Один анимационный граф на все оружия**: оружие задаёт набор клипов (motion set) через override controller, сам
  граф аниматора и логика одинаковые.
- **Комбо строит граф персонажа**: какой удар за каким, счётчики и логика — на полотне. У каждого оружия свои клипы
  на те же удары: лук тоже бьёт «комбо», как меч, нож, кулаки.
- Вернуть старое ожидание места: кому не хватило места атаки, ходит вокруг цели или стоит и делает вид, что готовится.
- Таймер: раз в 15–30 с персонаж переключается из мечника в лучника-кайтера и обратно.
- Удалить граф `KiterBehavior` и лучников на поле. Графы деревни остаются.
- С луком на ходу — ноги и руки мечника (ходьбы с луком в паке нет).

## Что говорит учебник

- **§20.5** — варианты, различающиеся только картинкой, выбираются таблицей «данные → клип», а не ветками графа и
  не стрелками аниматора. Набор клипов оружия — такая таблица (override: клип базового контроллера → клип оружия).
- **§20.1** — граф пишет запрос, тело исполняет, аниматор читает только состояние тела. Исполнитель удара здесь —
  персонаж (его тело), оружие — данные приёма (§16: умение как данные, исполнение — адаптер).
- **§20.2** — действие = состояние с именем действия и тегом `Action`, вход по имени; базовый контроллер один.
- **§18.3** — числа дистанций принадлежат роли: дальность приёмов и параметры выстрела — у оружия.
- **§18.2 п. 1** — у дальних атак свой пул мест: пул `Ranged` на 2 остаётся, теперь это параметр выстрела оружия.
- **§18** — «остальные танцуют вокруг»: ожидание места блоками `Random` → `Stand` / `Step` / `Dash` (шаг 82).
- **§17 п. 1 — расхождение.** Учебник: стойку «ближний ↔ дальний» решает ситуация (порог дистанции с гистерезисом
  и выдержкой), а не случай. Здесь — таймер 15–30 с по решению пользователя (стенд, показать оба режима). Порог по
  дистанции позже можно добавить настройкой того же решения.

## Схема

### 1. Оружие — данные

`WeaponAsset` (один класс, без наследников):

- `Moves` — приёмы по **слотам**: имя слота (`Attack 1`…`Attack 4`, `Heavy`), действие аниматора (= имя слота),
  `Reach`, `Damage`, `WindUp`, `Recovery`, `NeedsSight`. Имена слотов у всех оружий одни и те же — их задаёт граф.
- `Motions` — `AnimatorOverrideController` над базовым контроллером: клипы этого оружия на места базовых. Пусто —
  клипы базового контроллера.
- `Shot` (необязательно, `WeaponShot`): `Projectile` (префаб; пусто — палочка), `Speed`, `Height`, `Forward`,
  `AimHeight`, `HitRadius`, `Pool` (`Ranged`), `AskFor`. Есть `Shot` — оружие **стреляет** (`Ranged`).
- Смена: `DrawAction` / `DrawAt` / `DrawTime`, `SheatheAction` / `SheatheAt` / `SheatheTime`, рывки `Dashes` — как
  сейчас.
- Убираются: `Begin` / `Tick` / `End` / `AskForPlace` / `StartSwing` / `InReach` / `Strike` (виртуальные),
  `BowWeapon`, `ArrowBow` (адаптер).

### 2. Удар исполняет персонаж

- `AttackRunner` (ядро, одно на персонажа — как `AbilityRunner`) — логика шага 84 из `WeaponAsset` переезжает сюда
  без изменения поведения: стоп тела, дальность от точки начала замаха, поворот к цели, действие приёма по имени
  слота, удар в `WindUp`, root motion и `KeepClipOff`. Выстрел: место в пуле `Shot.Pool` (как `BowWeapon`), выпуск
  в `WindUp` через `IProjectileLauncher`.
- `IProjectileLauncher` (ядро): «выпусти снаряд с такими параметрами в цель». Реализация — 3D-адаптер
  (`AIKit.NavMesh`, `ArrowFlight` — как сейчас у `ArrowBow`), тело отдаёт его через `AgentContext`. Нет пускателя —
  выстрел попадает сразу (как `BowWeapon` в ядре сейчас).
- `AttackTask` — та же нода (id, пины `Done` / `Out Of Reach`, `Repeats`, `CommitsFor`), `Move` — выбор слота из
  приёмов оружий персонажа (`[WeaponMoveName]`). Проблема графа: граф просит слот, которого нет у какого-то оружия
  персонажа.

### 3. Один аниматор

- Базовый контроллер стенда — `GreatSwordAgent.controller` (тот же GUID). Состояния ударов — по слотам: `Attack 1`…
  `Attack 4` (каждый — замах + `… Settle`, как сейчас), `Heavy`; входят **по имени** из `AttackRunner`, триггер
  `Attack` и цепочка комбо в аниматоре убираются (комбо строит граф). Смена оружия — действия `Weapon Draw` /
  `Weapon Sheathe`. Убираются `Bow Idle`, `Shot`, `Shot Release`, `Bow Draw` / `Bow Sheathe`, `Sword Draw` /
  `Sword Sheathe` и int `Weapon`.
- Наборы: `Content/Animations/Sets/Sword.overrideController` (клипы 9CG — по сути пустой: базовые клипы и есть
  меч) и `Bow.overrideController`: боевая стойка → `BowIdle01`, удары `Attack 1…4` и `Heavy` → производный клип
  «натянул и выпустил» (`Load` + `Release` одним клипом, `Content/Characters/Human/…/Derived`), `Weapon Draw` /
  `Weapon Sheathe` → `UnsheatheBack02_L` / `SheatheBack02_L`. Ходьба, бег, повороты, рывки, спокойная половина —
  клипы мечника.
- Персонаж держит **свой** экземпляр `AnimatorOverrideController` над базовым и при смене набора меняет в нём клипы
  (`ApplyOverrides`), а не подменяет `runtimeAnimatorController` (подмена сбрасывает состояние аниматора).
  **Это проверяется первым** (задача 1).
- Когда меняется набор: `Switch Weapon` убрал старое (`Weapon Sheathe` старым набором, модель за спину) → набор
  нового (`IWeaponRack.ShowMotionsOf`) → `Weapon Draw` новым набором → в `DrawAt` модель в руку и
  `Context.Weapon` — новое.

### 4. Граф мечника (`FlankBehavior`)

Правится пунктом меню *Skeleton Graph - Weapon Sets* на ассете пользователя (места нод сохраняются; то же в
`SkeletonGraphBuilder.Build`):

- Удалить все `Switch Weapon` (`Take The Sword` ×5, `Take The Bow`), `Shoot`, `Wait For A Shot`; провода из решений
  снова ведут в их прежние цепочки.
- `Circle` → `Random` → `Stand` / `Step` / `Dash` → обратно в `Random` (как `WaitingBlocks` шага 82); `On Tick`
  отсчёта гранаты — с этих блоков.
- `Fight`: `Strike (Attack 1)` → `Strike (Attack 2)` → `Strike (Attack 3)` → `Add` → `Branch` (`Attacks ≥ 3`):
  `True` → `Special Strike (Heavy)` → `Set 0`; `False` — конец цепочки. `Out Of Reach` любого удара — конец цепочки.
- Новое решение **`Change Weapon`** (`ChangeWeaponReasoner`, группа решений): принимается, когда истёк его срок —
  случайный в `Every` … `EveryMax` (15–30 с), считается, пока у мозга есть цель; настройка `Back When Calm` (да):
  без цели и не с первым оружием — принимается сразу (убрать лук после боя). Цепочка — одна нода
  `Switch Weapon (Next)`. Новый срок — после смены. Начатый удар не прерывается (`CommitsFor`).
- Новое решение **`Kite`** (`KiteReasoner`): принимается, когда у мозга есть цель и оружие в руке стреляет
  (`Weapon.Ranged`); на ноде фраза «when my weapon shoots». Цепочка: `Kite` (5–9 м) → `In Range` →
  `Shoot (Attack 1)` → `Done` / `Out Of Reach` → `Kite`.
- Приоритеты: `Notice` 0, `Climb` 1, `Change Weapon` 2, `Kite` 3, `Fight` 4, `Throw Grenade` 5, `Flank` 6, `Chase` 7,
  `Circle` 8, `Patrol` 9.
- `Switch Weapon`: у поля `Weapon` вариант `Next` — следующее в списке `Weapons` персонажа (по кругу).

### 5. Удаление

`Content/Graphs/KiterBehavior.asset`, `Content/Animations/ArcherAgent.controller`, `Content/Weapons/Archer Bow.asset`,
`ArcherSetup.cs`, лучники в `IslandsLabBuilder` (`Archers`), `LabSceneTools.ArcherBow`. В сцене `IslandsLab` лучников
убирает пункт *Islands - Remove Archers* (удалять через MCP нельзя); сцену сохраняет пользователь.

## Тесты

EditMode (`AIKit.Tests`):

- `WeaponTests` (прежние про удар) — зелёные после переезда в `AttackRunner`.
- `WeaponShotTests` (вместо `BowWeaponTests`): выстрел в `WindUp`, не раньше; без линии взгляда — `Out Of Reach`;
  пул `Ranged` — стреляют по очереди; без пускателя попадает сразу, с пускателем — пускатель получил параметры.
- `AttackTask` по слоту: тот же граф бьёт мечом и луком; слота нет у оружия — удара нет, проблема графа.
- `SwitchWeaponTests`: `Next` — следующее по кругу; набор клипов меняется до `Weapon Draw`, оружие в руке — в `DrawAt`.
- `ChangeWeaponTests`: срок в 15–30 с; без цели не принимается, кроме `Back When Calm`; не посреди удара.
- `KiteReasonerTests`: только с оружием, которое стреляет.
- `CharacterAnimationTests`: набор оружия в руке — в override персонажа.

PlayMode стенда: на настоящем контроллере смена набора посреди Play не сбрасывает состояние; у обоих наборов
есть все слоты; бой на острове — меняют оружие, кайтят, ждущие ходят вокруг.

## План

1. **Риск: смена override без сброса.** PlayMode-тест в стенде: аниматор в `Idle`/шаге, `ApplyOverrides` — состояние
   и параметры те же, клип новый. Не держит — искать другой способ до остального.
2. **Модуль: оружие — данные.** `WeaponShot`, `Motions`, `Ranged`; `AttackRunner`; `IProjectileLauncher` +
   `ArrowFlight` в адаптере (тело NavMesh отдаёт пускатель); `BowWeapon`, `ArrowBow`, `WeaponAttack` в нынешнем виде —
   удалить. Тесты `WeaponTests`, `WeaponShotTests`.
3. **Модуль: наборы клипов.** `CharacterAnimation` — свой override, `ShowMotionsOf`; `SwitchWeaponTask` — порядок
   смены и `Next`. Тесты `SwitchWeaponTests`, `CharacterAnimationTests`.
4. **Модуль: решения.** `ChangeWeaponReasoner`, `KiteReasoner`, фразы на полотне, значки, группы. Тесты.
5. **Стенд: контроллер и наборы.** `GreatSwordSetup`: слоты вместо триггера, `Weapon Draw` / `Weapon Sheathe`,
   производный клип выстрела, `Sword` / `Bow` override, оружия мечника — данные; `GreatSwordSetup.Bow.cs` упростить.
6. **Стенд: граф и чистка.** Пункт *Skeleton Graph - Weapon Sets*, `SkeletonGraphBuilder`; удаление (раздел 5).
7. **Проверка.** `compile-chain.sh`, тесты модуля и стенда на копии, Play на острове в редакторе пользователя,
   запись шага в AIKit_Flow, `CLAUDE.md`, отметки «отменено» в AIKit_Weapons.
