# Соответствие кода принципам Atomic

**Дата:** 2026-11-25
**Ветка:** `game/develop` (`2d7845278`), рабочая копия с незакоммиченными правками орды и боя
**Статус:** анализ, только чтение. Код и ассеты не менялись, Unity не запускался.

## 0. Коротко

- **Ядро игры сделано по Atomic, и сделано прилично.** Танк, персонажи, оружие, пули, здоровье, контексты и `AppContext` устроены как надо: данные лежат в сущности под сгенерированными ключами, логика — в Behaviours, сборка — в Installers. Строковых ключей и магических `int` нет вообще. Наследования почти нет: один `abstract class` на весь игровой код.
- **Нарушения сосредоточены в четырёх местах:**
  1. глобальная связка через `static`: «Setup»-классы с состоянием, синглтоны `s_instance`/`Active`, 31 статическое событие;
  2. прототипный слой из MonoBehaviour в обход сущностей: песочница, боссы, червь;
  3. несколько «бог-классов», в том числе внутри Atomic-поведений (`HordeBehaviour`, `TankCrushBehaviour`);
  4. *(дописано 2026-11-26)* логика живёт в поведениях, а не в UseCase, как велит upstream: только 31 из 99 поведений, контроллеров и инсталлеров зовёт хоть один UseCase. Это крупнейшее по объёму расхождение, но и самое безопасное в исправлении — см. Д7.
- **Переписывать проект не нужно.** Нужен точечный рефакторинг на 6–9 рабочих дней в сумме, разбитый на этапы. Первый этап — правило и проверка в `perf-check`, чтобы долг перестал расти. Сейчас он растёт: по отчёту `2026-11-22-perf-check-prototype.md` — со 152 до 254 нарушений правил за три дня.
- Прототипы, которые пользователь ещё не принял (паук, сороконожка, червь, песочница), до его слова не трогаем. Их приводим к Atomic на чистовой стадии, как велит `Project.md` §0.

---

## 1. Эталон: принципы и конвенции

Источники:
- `C:\!!!Work\_AtomicUpstream`: `README.md`, `Docs/BestPractices/*` (29 документов), `Docs/Entities`, `Docs/Events`;
- плагин `Assets/Plugins/Atomic`: Elements, Entities, Events, SourceGenerators;
- наш гайд `Docs/AtomicGuide` (главы 09–16, сверенные с исходниками);
- `Docs/Rules/Project.md`, `Performance.md`;
- спецификации `2026-11-06-installers-in-features.md` и `2026-11-17-game-production-plan.md`.

**Учебные проекты курса Atomic не используют**, поэтому приёмы Atomic оттуда не взять:
- `CodeCraft_HomeWork_ECS` — Unity DOTS (`Authoring`/`System`), раскладка `Entities/{Core,View,Content}`;
- `CodeCraft_HomeWork_Zenject` — Zenject: связка только через DI-инсталлеры, без статики;
- `CodeCraft_HomeWork_Multiplayer` — Photon Fusion 2, обычные MonoBehaviour.

Общее у них — две вещи, которые совпадают с Atomic: модель отделена от вида (Core/View), а зависимости передаются явно (инсталлер или DI), а не берутся из статики.

| # | Принцип | Как в эталоне | Наше решение |
|---|---|---|---|
| 1 | Данные — в сущности | Values (`IValue`, `IReactiveVariable`, `IEvent`, `IAction`, `IExpression`) и Tags на `IEntity` | так же |
| 2 | Логика — в Behaviours | `IEntityInit/Tick/FixedTick/LateTick/Dispose`. Состояние поведения — только кэш ссылок на Values, а наблюдаемое состояние — Value | так же, суффикс `…Behaviour` |
| 3 | Композиция — в Installers | Installer только добавляет Values и Behaviours, логики в нём нет. Крупную сущность собирают модульные инсталлеры (`ModularEntityInstallers.md`) и `Optional` | так же, инсталлер лежит в корне папки объекта |
| 4 | Без наследования и god-классов | композиция маленьких Behaviours. Зависимость на интерфейс контекста, а не на конкретный класс (`PreferAbstractInterfaces.md`) | так же |
| 5 | Контексты и миры | `AppContext` → `GameContext` → `PlayerContext` — сущности-контексты, сервисы в них — Values. `EntityWorld` держит и тикает сущности, `EntityFilter` выбирает их | так же; ServiceLocator отвергнут (`production-plan`, стр. 27, 52) |
| 6 | Генерация API | `[EntityExtensionsAPI] public static partial class …API` + `static readonly ValueKey<…>(nameof(…))`, вызовы только через `GetX/AddX/SetX` | своя `<Команда>API.cs` в папке команды |
| 7 | События | на сущности — `IEvent<T>` как Value. Межсистемные — `Atomic.Events`: шина `IEventBus` и `[EventExtensionsAPI]`-ключи. Подписки — `Subscription` + `DisposeComposite` | не закреплено (см. §2.3) |
| 8 | Update | сущности тикает `EntityWorld`. MonoBehaviour без нужды свой `Update` не заводит | Atomic-мир и наши MonoBehaviour тикает `IGameLoop` (пауза): `AtomicTickBridge`, `GameTicks` |
| 9 | Раскладка | `App/ Gameplay/ UI/`, сущности по `Core/View/Content` | `Features/<Объект>/<Часть>`, вид в `Animation/ Audio/ Vfx/ UI/` — осознанное отличие, утверждено 2026-11-06 |
| 10 | Data-oriented исключения | upstream сам советует оптимизированный обход и пулы | тяжёлые подсистемы (воксели, орда) — свои сборки на Burst/Jobs, для игры — одна сущность (`production-plan`, стр. 26) |

Аудит `Docs/AtomicGuide/91-CODE-AUDIT.md` устарел: он про пути `Gameplay/…` до миграции на Atomic 3.0. На него не опираемся.

---

## 2. Что в коде

Код: 1699 файлов `.cs`, рантайм без тестов и редактора — около 155 тыс. строк, с модулями. Метрики считались `grep`/`awk` по рантайм-коду, без `Tests/` и `Editor/`.

### 2.1. Сводка по областям

`MB` — файлы с `: MonoBehaviour`, `Beh` — Atomic-поведения, `Inst` — инсталлеры, `Upd` — свои `Update/FixedUpdate/LateUpdate`, `Find` — `Find*ObjectByType`, `sEv` — `static event`.

| Область | Файлов / строк | >500 | MB | Beh | Inst | Upd | GetComp | Find | sEv | Оценка |
|---|---|---|---|---|---|---|---|---|---|---|
| `App`, `Contexts`, `Declarations`, `Adapters` | 102 / 6.5k | 2 | 8 | 0 | 5 | 6 | 1 | 0 | 0 | **хорошо** |
| `Features/Character` | 31 / 2.9k | 1 | 1 | 11 | 6 | 0 | 9 | 0 | 3 | **хорошо** |
| `Features/Health` | 15 / 0.7k | 0 | 0 | 6 | 1 | 0 | 0 | 0 | 0 | **хорошо** |
| `Features/Weapons` | 8 / 0.6k | 0 | 0 | 1 | 3 | 0 | 1 | 2 | 0 | **хорошо** |
| `Features/Controls`, `Explosions` | 11 / 0.8k | 0 | 0 | 0 | 2 | 0 | 2 | 0 | 1 | хорошо |
| `Features/Controllables` (танк) | 41 / 6.7k | 1 | 1 | 22 | 1 | 1 | 12 | 0 | 1 | **частично** |
| `Features/Bullets` | 14 / 1.9k | 0 | 4 | 3 | 1 | 3 | 7 | 0 | 0 | частично |
| `Features/Cameras` | 15 / 1.4k | 0 | 1 | 1 | 2 | 2 | 3 | 2 | 0 | частично |
| `Features/Combat` | 60 / 5.8k | 0 | 1 | 7 | 0 | 1 | 16 | 3 | 4 | **частично → плохо** (статика) |
| `Features/AI` | 83 / 15.7k | 7 | 16 | 6 | 3 | 16 | 31 | 8 | 2 | **частично**: адаптеры хорошо, боссы плохо |
| `Features/Arenas`, `Armour`, `Town`, `Mud` | 39 / 5.9k | 2 | 9 | 0 | 0 | 4 | 15 | 2 | 2 | частично (MonoBehaviour-объекты сцены) |
| `Features/Voxels` (песочница) | 27 / 6.5k | 2 | 19 | 0 | 0 | 16 | 47 | 14 | 0 | **плохо** по Atomic; прототип |
| `Features/Performance` | 6 / 0.8k | 0 | 0 | 0 | 0 | 0 | 2 | 1 | 0 | нейтрально (настройки рендера) |
| `Shared` | 21 / 2.7k | 1* | 7 | 2 | 1 | 1 | 1 | 0 | 6 | частично (`GameSignals`) |
| `UI` | 106 / 11.1k | 1 | 21 | 0 | 1 | 8 | 17 | 4 | 3 | нормально: экраны и есть MonoBehaviour |
| `Game/Voxels/Runtime` | 62 / 25.6k | 17 | 16 | — | — | 14 | 23 | 1 | 6 | **оправдано** (Burst, своя сборка) |
| `Game/Horde/Runtime` | 22 / 7.3k | 3 | 0 | — | — | 1 | 0 | 0 | 3 | **оправдано** (Jobs, 30k агентов) |
| `Game/Audio/Scripts` | 34 / 3.5k | 0 | 2 | 7 | 1 | 2 | 1 | 1 | 0 | хорошо (адаптер) |
| `Modules/*` | ~450 / ~52k | — | — | — | — | — | — | — | — | вне оценки: модули курса, не правим |

\* В `Shared` файл больше 500 строк — сгенерированный `GameControls.cs` (Input System), не в счёт.

**Покрытие сущностями.** На всю игру объявлено 127 `ValueKey` и 10 `TagKey`, а Atomic-поведений и инсталлеров — 59 и 26. Логических MonoBehaviour в `Game/Scripts` вне UI — около 75. Значит, примерно половина геймплейной логики живёт вне сущностей. Почти вся она в прототипном слое: песочнице, боссах, черве, объектах городка.

### 2.2. Топ больших файлов (наш код, без модулей, генерированного и тестов)

| Строк | Файл | Что это | Вердикт |
|---|---|---|---|
| 2433 (4821 и 3583 с partial) | `Voxels/Runtime/VoxelBody.cs`, `VoxelStructure*.cs` (7 файлов) | воксельное тело и здания | оправдано; можно делить, но не по Atomic |
| 2153 | `Horde/Runtime/HordeJobs.cs` | набор Burst-задач (`<Подсистема>Jobs.cs` разрешён) | оправдано |
| 1583 | `Voxels/Runtime/Water/VoxelWater.cs` | вода | оправдано |
| **1493** | `Scripts/Features/AI/Spider/SpiderBoss.cs` | MonoBehaviour, 107 полей, свой `Update` (`:372`) и `LateUpdate` (`:641`) мимо `IGameLoop` | **долг**, прототип в работе |
| **1346** | `Scripts/Features/Voxels/SandboxAtmosphere.cs` | настроение песочницы: свет, туман, прожектор | долг, прототип |
| 1183 | `Voxels/Runtime/VoxelTrackRuts.cs` | колеи | оправдано |
| 1111 | `Horde/Runtime/HordePileJob.cs` | Burst | оправдано |
| **1108** | `Scripts/Features/AI/Horde/HordeBehaviour.cs` | Atomic-поведение, 81 поле: сетка, поток, симуляция, рендер, трупы, кровь, слизь, звук, урон, наездники | **частично**: мост к Jobs оправдан, вид внутри — долг |
| **1055** | `Scripts/Features/AI/Horde/Sandbox/SandboxHouseRoaches.cs` | MonoBehaviour песочницы | долг, прототип |
| **1018** | `Scripts/Features/AI/Horde/HordeRiders.cs` | наездники орды | долг (частично) |
| 957 | `Horde/Runtime/HordeSimulation.cs` | симуляция | оправдано |
| 722 | `Scripts/Features/Voxels/SandboxCrows.cs` | MonoBehaviour | долг, прототип |
| 712 | `Scripts/Features/Character/Common/Gibs/VoxelGibs.cs` | статический класс со статическим состоянием | частично |
| 679 | `Scripts/App/Run/RunService.cs` | сервис забега | терпимо, кандидат на разбиение |
| 664 | `Scripts/Features/Arenas/ArenaPlanner.cs` | статический алгоритм (UseCase по сути) | нормально |
| 645 | `Scripts/Features/AI/Spider/CentipedeBoss.cs` | MonoBehaviour | долг, прототип |
| 612 | `Scripts/App/Saves/MetaProgress.cs` | сохранения | терпимо |
| 571 | `Scripts/Features/Controllables/Tank/Drive/TankCrushBehaviour.cs` | Behaviour, 35 полей | частично |
| 569 | `Scripts/Features/AI/Worm/WormPrototype.cs` | MonoBehaviour | долг, прототип |

Редакторский код (`ApocalypseModelBaker` 1020, `UiFactory` 906, `BattleUiBuilder` 842) по Atomic не оцениваем.

### 2.3. Нарушения: настоящий долг

**Д1. Статические «Setup»-классы с состоянием уровня — вместо поведения контекста и Values.** Главная находка.
- `Features/Combat/Modules/TankModulesSetup.cs:17-36` — `static class` хранит `s_context`, `s_config`, `s_smokeScreen`, `s_run`, `s_tank`, `s_applier`, `s_skirts`, `s_input`, `s_smoke`, `s_barrage` (`:179`) и словарь `Launchers` (`:25`).
- `Features/Combat/Targeting/TargetingSetup.cs:16-22` — `s_entitySource`, `s_mgRig`.
- `ProgressionSetup` устроен так же.
- `Features/Combat/CombatBehaviour.cs:24` — `(GameContext)context`: каст к конкретному классу вместо `IGameContext`.
- По Atomic это одно поведение `GameContext` на каждую область, а состояние — его поля или Values контекста и танка. Сейчас состояние одно на процесс: второй танк или второй уровень в той же сессии делят его. Каждый `static` требует сброса при входе в Play.

**Д2. Синглтоны и глобальное состояние вместо Values контекста.**
- `Features/Voxels/PlayerShots.cs:17-24` — «куда стрелял игрок»: восемь статических полей, ленивая подписка на пушки опросом. Это Value `LastShot` на танке или в `PlayerContext`, и его пишет поведение.
- `Features/Voxels/SandboxAlarm.cs:16-20` — статическое здоровье и сущность игрока.
- `Features/AI/Common/LevelAI.cs:13` — `s_current`.
- `Features/AI/EnemyTank/EnemyTankSpawner.cs:34` и `Features/AI/Horde/Sandbox/SandboxRoaches.cs:27` — `static Active`.
- `Features/AI/Spider/SpiderPilot.cs:30`, `Features/Town/TownPropCrusher.cs:33` — `s_instance`, `s_live`.
- Ленивые синглтоны вида: `Features/Bullets/BulletHotSpots.cs:35`, `VoxelSparks.cs:22`, `VoxelMuzzleFire.cs:35`. Ленивое `AddComponent<VoxelMuzzleFire>` на первом выстреле стоит 120 КБ GC — БЛОК в `2026-11-22-perf-check-prototype.md`, строка 90.
- `Controllables/Tank/TankInstaller.cs:315-324` — статический реестр `s_live` в инсталлере.
- Итог: 57 методов `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` только для того, чтобы обнулять статику между Play. Их забывают — см. коммит `53da9f3a7` («HideAndDontSave outlived every Play»).
- `GameContext.Instance`/`TryGetInstance` и `AppContext.Instance` вызываются 62 раза, в том числе из поведений: `Features/Bullets/BulletCollisionBehaviour.cs:50`, `:261`. Сам `MonoEntitySingleton` — допустимая идиома Atomic (гайд, гл. 13, идиома 11). Но из Behaviour это скрытая зависимость: её должен передавать инсталлер, как сделано в `DeathBehaviour(GameContext)`.

**Д3. 31 статическое C#-событие в 10 классах — второй способ связки рядом с контекстами.**
- Классы: `Shared/Events/GameSignals.cs`, `Features/Combat/CombatSignals.cs`, `Features/Explosions/ExplosionEvents.cs`, `Features/Controllables/Tank/Drive/TankPloughEvents.cs`, `Features/Armour/TankArmour.cs:21,24`, `Features/Character/EnemyCharacter/EliteStatus.cs:17-22`, `Features/AI/Arena/AIEvents.cs`, `Voxels/Runtime/VoxelSignals.cs`, `Horde/Runtime/HordeRiderEvents.cs`.
- **Дубль:** `GameSignals.XpPicked(Vector3)` и `CombatSignals.XpPicked(Vector3,int)`. `Features/Combat/Progression/XpOrbField.cs:157-158` поднимает оба.
- `Atomic.Events` (`IEventBus`, `[EventExtensionsAPI]`) в проекте не используется вовсе: 0 вхождений.
- Для `Voxels` и `Horde` статические события оправданы: у них нет зависимости от `Game`, а значит, и от сущностей. Для кода сборки `Game` это долг.

**Д4. MonoBehaviour-логика в обход сущностей и `FindObjectsByType` как связка.**
- Боссы и червь — не сущности:
  - `Features/AI/Spider/SpiderBoss.cs` — нет `Health`, тикает сам мимо паузы (`:372`, без `perf-ok`);
  - `CentipedeBoss.cs`, `Worm/WormPrototype.cs`, `WormShards.cs`.
- Песочница `Features/Voxels/*`: 19 MonoBehaviour, 0 поведений, 14 `Find*`. Она сама себя спавнит через `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` + `FindFirstObjectByType<VoxelSandboxStart>`: `MudPool.cs:49,67`, `SandboxPond.cs:34,46`, `TankDummy.cs:453,468`.
- Инсталлер как API: `FindAnyObjectByType<TankInstaller>()`:
  - `Features/Cameras/Orbit/TankOrbitCamera.cs:124`;
  - `Features/Weapons/CombatPoolPrewarm.cs:126-132` — `FindObjectsByType<RangeWeaponInstaller/TankInstaller>`;
  - у `TankInstaller` публичные `TurretCentreLocal()`, `NextPloughPreset()`, `Plough`, `MuzzleSmoke` (`TankInstaller.cs:142-197`).
  По Atomic это Values сущности (`PloughPreset`, `TurretCentre`), а инсталлер наружу не смотрит.
- Дубль: поиск `AudioMixerGroup` через `Resources.FindObjectsOfTypeAll` скопирован в четыре файла: `HouseZombies.cs:128`, `SandboxHouseSounds.cs:187`, `SandboxRoaches.cs:174`, `SandboxCrows.cs:434`.

**Д5. Большие поведения и монолитный инсталлер.**
- `HordeBehaviour.cs` (1108 строк, 81 поле): мост к симуляции оправдан. Но рендер, трупы, кровь и слизь (`:79-93`), звук и наездники — это отдельные View-поведения той же сущности.
- `TankCrushBehaviour.cs` (571, 35 полей) и `TankPloughBehaviour.cs` (380, 30) — терпимо, но на грани.
- `TankInstaller.Install` (`:199-313`) добавляет около 25 поведений в одном методе. Поведения связаны напрямую через конструкторы, а не через Values: `TankTrackView(…, wheelSpin)` (`:302`), `TankTrackMarksBehaviour(…, dirt)`, `TankMuzzleMudBehaviour(dirt)` (`:306-307`), `TankExhaustBehaviour(…, engine, …)` (`:309`). Upstream советует для такого модульные инсталлеры (`ModularEntityInstallers.md`). Наша же спека 2026-11-06 делит танк на `Drive/Gun/Suspension`, но инсталлер остался один.

**Д6. Мелочи.**
- `Health` (`Features/Health/Health.cs`) — класс с C#-событиями (`OnHealthEmpty`), а не `IReactiveVariable<int>`. Работает, но выпадает из `Observe`/`Subscription`.
- `CombatConfig.Load()` и `TankAmmoConfig` грузятся через `Resources.Load` из поведений (`CombatBehaviour.cs:25`), а не передаются инсталлером.
- Запрещённых суффиксов `…Manager/Helper/Utils/System` в рантайме нет.

**Д7. Логика живёт в поведениях, а не в UseCase** *(дописано 2026-11-26 по замечанию пользователя)*.

*Что говорит эталон.* Upstream выносит игровую логику в статические UseCase-классы без состояния. Примеры:
- `Tutorials/5. Interaction Between Entities.md`: `CombatUseCase.DealDamage`, `LeaderboardUseCase.AddScore`;
- `BestPractices/EntitySystem.md`: `UnitsUseCase.Spawn/Despawn`;
- `Entities/Systems/Manual.md`: `MoveUseCase.MoveTowardsDirection`, `AIUseCase.UpdateAIBehaviour`.

Поведение, система или контроллер при этом тонкие: ловят тик или событие, читают Values и зовут UseCase. Довод upstream: процедурную логику легко тестировать, переиспользовать и перегружать, не строя объектную архитектуру. Наш `Project.md` (суффиксы) закрепляет то же: `…UseCase` — «статический алгоритм без состояния», им заменяются Manager, Helper и Utils.

*Что у нас.* Замер по `Assets/Game` без тестов и редакторского кода:

| | Файлов | Строк |
|---|---|---|
| `*UseCase.cs` | 50 | ~4 000 |
| `*Behaviour/Controller/Installer.cs` | 99 | ~11 700 |
| …из них зовут хоть один UseCase | 31 | |
| …длиннее 150 строк и без единого вызова UseCase | 11 | |

Есть и образец правильного устройства: `BulletCollisionBehaviour.cs` (390 строк, 39 вызовов UseCase).

*Список (рантайм длиннее 150 строк, где логика внутри класса).* Колонка «UC» — сколько вызовов UseCase в файле.

| Группа | Файл | Строк | UC | Что делать |
|---|---|---|---|---|
| **A. Танк — принятый код, переносить первым** | `Controllables/Tank/Drive/TankCrushBehaviour.cs` | 572 | 4 | расчёт давки и выбор жертв → `TankCrushUseCase` |
| | `Controllables/Tank/Drive/TankPloughBehaviour.cs` | 381 | 1 | вспашка вокселей → `TankPloughUseCase` |
| | `Controllables/Tank/Suspension/TankSuspensionBehaviour.cs` | 310 | 0 | расчёт пружин → `SuspensionUseCase` |
| | `Combat/Targeting/TurretsBehaviour.cs` | 324 | 3 | выбор цели и наводка → `TargetingUseCase` |
| | `Controllables/Tank/Drive/TankDriveBehaviour.cs` | 200 | 1 | физика хода → `TankDriveUseCase` |
| | `Controllables/Tank/Gun/TankGunSwayBehaviour.cs` | 181 | 0 | формула качания → UseCase |
| | `Controllables/Tank/Drive/TankSquashBehaviour.cs` | 156 | 0 | — |
| | `Character/Common/Knockdown/KnockdownBehaviour.cs` | 158 | 0 | условия падения → `KnockdownUseCase` |
| | `AI/Zombie/ZombieChaseBehaviour.cs` | 394 | 0 | выбор пути и цели → `ZombieChaseUseCase` |
| | `Bullets/BulletMoveBehaviour.cs` | 250 | 3 | баллистика частично уже в UseCase; добить |
| **B. Танк — визуал и эффекты (View)** | `Tank/Drive/TankBloodBehaviour.cs` | 396 | 0 | расчёты (куда, сколько) → UseCase, отрисовку оставить |
| | `Tank/Gun/TankVoxelMuzzleSmokeBehaviour.cs` | 383 | 0 | Burst-часть оправдана; правила спавна → UseCase |
| | `Tank/Drive/TankExhaustBehaviour.cs` | 363 | 1 | то же |
| | `Tank/Drive/TankTrackMarksBehaviour.cs` | 325 | 0 | то же |
| | `Tank/Drive/TankTrackView.cs`, `TankTreadDrawer.cs`, `TankDirtBehaviour.cs` | 376/185/165 | 0 | чистый вид — можно оставить |
| **C. Монолиты с логикой и видом сразу** | `AI/Horde/HordeBehaviour.cs` | 1111 | 1 | см. Д5: делить на View-поведения, правила → UseCase |
| | `Controllables/Tank/TankInstaller.cs` | 327 | 1 | см. Д5: модульные инсталлеры |
| | `AI/EnemyTank/TankAIBrain.cs` | 353 | 0 | решения ИИ → UseCase или граф AIKit |
| | `Arenas/ArenaService.cs` | 307 | 0 | правила арены → `ArenaUseCase` |
| | `App/Run/RunBootstrap.cs` | 219 | 0 | шаги запуска забега → `RunUseCase` |
| **D. Прототипы — до приёмки не трогать** | `AI/Spider/SpiderBoss.cs` | 1494 | 0 | на чистовой: сущность + UseCase (см. Д2) |
| | `AI/Spider/CentipedeBoss.cs`, `SpiderPilot.cs` | 646/327 | 0 | то же |
| | `AI/Worm/WormPrototype.cs`, `WormShards.cs` | 570/229 | 1/0 | то же |
| | `AI/Arena/ArenaDirector.cs` | 549 | 0 | то же |
| | `Voxels/SandboxAtmosphere.cs`, `SandboxCrows.cs`, `SandboxDaylight.cs`, `SandboxPond.cs` | 1347/723/315/222 | 0 | песочница |
| | `AI/Horde/Sandbox/*` (`SandboxHouseRoaches`, `ZombiePileWall`, `SandboxRoaches`, `ShootingRange`, `SandboxHordeBehaviour`, `SandboxHouseSounds`) | 1056…194 | 0 | тестовые сцены, не игра |
| | `Voxels/TankDummy.cs`, `TankLab.cs`, `TankLamps.cs`, `TankLaserSight.cs`, `VoxelAirStrike.cs`, `VoxelSandboxOrbit.cs`, `Armour/TankArmourLab.cs` | 497…260 | 0–4 | лаборатории и песочница |
| | `Mud/MudSurface.cs`, `Voxels/MudPool.cs` | 548/395 | 0 | прототип грязи |
| **E. Оправдано, не трогаем** | `Game/Voxels/Runtime/*` (`VoxelBody` 2434, `VoxelStructure` 1896, `VoxelWater` 1584, `VoxelTrackRuts` 1184, `VoxelWorld`, `VoxelSmoke`, `VoxelRain`, `VoxelRammer`…) | | 0 | отдельная сборка на Burst без зависимости от `Game` (`Project.md` §2); внутри своя декомпозиция на Jobs |
| | `Shared/Input/GameControls.cs` | 1639 | 0 | генерированный код Input System |
| | `Assets/Modules/*` (`SaveLoadSystem`, `AIAnimator`, `AICharacter`…) | | 0 | модули Platformer со своими правилами |
| | `UI/*` (`RunHudView`, `BattleFlow`, `MenuFlow`, `DebugPanel`…), `Audio/*` (`AppAudio`, `GameAudio`) | 511…152 | 0–5 | экраны и звук — вид; правила, если найдутся, выносить по ходу |

*Порядок переноса.*
1. **Правило.** Дописать в `Project.md`: «поведение — тонкое: тик или событие → чтение Values → вызов UseCase; формулы и решения живут в UseCase». В `static_check.sh` — мягкое предупреждение на поведение длиннее 200 строк без вызова UseCase (полдня, вместе с шагом 3.5).
2. **Группа A** — по одному файлу за коммит, без изменения поведения. Страхуют готовые тесты танка и боя: на каждый новый UseCase добавить тест чистой функции (это и есть выигрыш). Около 2–3 дней, можно двумя командами: «ход и давка» (`TankCrush`, `TankPlough`, `TankDrive`, `TankSquash`, `TankSuspension`) и «бой и персонажи» (`Turrets`, `BulletMove`, `ZombieChase`, `Knockdown`, `TankGunSway`).
3. **Группа C** — вместе с этапами Д5 (разбор `HordeBehaviour` и `TankInstaller`): ещё 2–3 дня.
4. **Группа B** — по ходу, когда трогаем эффект.
5. **Группа D** — только на чистовой стадии конкретной фичи после приёмки.

*Риск.* Низкий: это механический вынос методов в статику, сигнатуры поведений и инсталлеров не меняются. Ловушка одна: не уносить в UseCase кэши и буферы (`s_hits` и т.п.). Они остаются полями поведения и передаются в UseCase параметром, иначе получим новую изменяемую статику (Д1).

### 2.4. Отходы от Atomic, которые оправданы

| Что | Где | Почему не долг |
|---|---|---|
| Burst/Jobs, `NativeArray`, статические фасады | `Game/Voxels/Runtime` (`VoxelDamage`, `VoxelWorld`), `Game/Horde/Runtime` | правило `Project.md` §2: тяжёлая подсистема — своя сборка без зависимости от `Game`. 30k агентов как `IEntity` не потянуть |
| Орда — одна сущность | `HordeBehaviour`, `HordeInstaller` | решение `production-plan`, стр. 26 (вид внутри — см. Д5) |
| Статические буферы | `s_hits`, `RaycastHit[]`, `Collider[]`, `MaterialPropertyBlock`, `static readonly` кэши (~100 из 178 статических полей) | ноль GC в кадре, `Performance.md` |
| `GameTicks`, `AtomicTickBridge` | `App/Ticking`, `Adapters/GameLoop` | пауза через `IGameLoop` (решение плана). Риск: мост лезет рефлексией во внутренний `TickableManager` — при обновлении Atomic проверять первым |
| `Update` с `// perf-ok` | 50 из 67 файлов | ввод в паузе, рисование, отладка; агент проверил причины |
| UI на MonoBehaviour | `UI/*` | экраны — Unity-объекты; данные берут из `AppContext` (14 файлов) |
| `UseCase`-статика без состояния | `ArenaPlanner`, `*UseCase` | идиома Atomic и наш суффикс |
| Collision-ресиверы, `AtomicHitReceiver` | `Shared/Events`, `AI/Common` | Unity-колбэки физики переводятся в события сущности — это канонический мост |
| Адаптеры AIKit | `AI/Common/AtomicActuator`, `TankAIBrain` | мозг AIKit пишет в Values сущности (`TankAIBrain.cs:59` `GetDriveInput()`) — правильная граница модуля |
| Раскладка `Features/<Объект>/<Часть>` | весь `Features` | утверждено 2026-11-06 вместо upstream `Core/View/Content` |

---

## 3. Вердикт

### 3.1. Нарушаем ли и насколько

- **Ядро** (App, контексты, танк, персонажи, оружие, здоровье, звук) — по Atomic. Ключевые идиомы соблюдены:
  - генерированный API без обходов;
  - сборка в инсталлерах;
  - поведения с `IEntityInit/Dispose`;
  - контексты как сущности;
  - нет наследования.
- **Бой** (`Combat`) выглядит по Atomic: `CombatBehaviour`, `CombatModifiers` и `TankStun` — Values. Но внутри это статический модуль-синглтон. Это самое серьёзное нарушение в принятом, нечерновом коде.
- **Межсистемная связка** — статические события и синглтоны. Это второй способ связки, который план 2026-11-17 прямо отверг для сервисов (ServiceLocator).
- **Прототипный слой** (песочница, боссы, червь, городок) написан как обычный Unity-код. Это ожидаемо при «сначала прототип», но такой код уже составляет около половины геймплейной логики, и часть его живёт в `game/develop` неделями.

Итог: **нарушение частичное, умеренное, локализованное**. Это не «проект не на Atomic». Каркас здоровый, а долг лежит на границах между фичами и в прототипах.

### 3.2. Чем это реально мешает

| Проблема | Пример | Цена |
|---|---|---|
| Состояние на процесс, а не на уровень | `TankModulesSetup`, `PlayerShots`, `LevelAI.s_current` | второй уровень или танк в той же сессии, рестарт забега, тесты подряд — утечки и «чужое» состояние; 57 хуков сброса, которые легко забыть (`53da9f3a7`) |
| Скрытые зависимости | `GameContext.Instance` в поведениях, `Find*` по сцене, `Resources.Load` в Init | поведение нельзя собрать в тесте без сцены. Отсюда PlayMode-тесты сцен, которые виснут в batchmode (заметка «Batchmode test traps») |
| Две модели событий | `GameSignals` + `CombatSignals` + entity-события | дубли (`XpPicked`), неясно, куда подписываться; подписчики статики живут дольше уровня |
| Объекты вне сущностей | боссы без `Health`, свой `Update` | пушка, пулемёт, урон, XP, пауза и цели для каждого босса прикручиваются вручную; паук не стоит на паузе |
| Монолиты | `SpiderBoss` 1493, `HordeBehaviour` 1108, `TankInstaller` | параллельные команды конфликтуют в одном файле; правка вида задевает симуляцию |
| Лишний GC | ленивые синглтоны вида (`VoxelMuzzleFire`) | 120 КБ на первом выстреле — уже БЛОК perf-check |

Скорость фич пока не страдает: прототипы делаются быстро как раз потому, что обходят каркас. Цена приходит при доводке до чистовой, на рестартах, тестах и когда фичи начинают зависеть друг от друга (бой ↔ AI ↔ звук).

### 3.3. Стоит ли рефакторить

**Да, точечно и поэтапно, без заморозки разработки.** Большой переписки не нужно. Порядок: сначала остановить рост долга, потом убрать статику из принятого кода, а прототипы приводить к Atomic на их чистовой стадии.

| Этап | Что | Польза | Риск | Объём | Кто и когда |
|---|---|---|---|---|---|
| **0** | Раздел «Atomic» в `Project.md` и правила в `Tools/PerfCheck/static_check.sh`: (а) `static` изменяемое поле не-буфер в `Game`; (б) `static event` в `Game`; (в) `GameContext.Instance`/`Find*`/`Resources.Load` внутри `…Behaviour`; (г) публичные методы у `…Installer`; (д) файл больше 500 строк — ВНИМАНИЕ. Считать как долг «было → стало», блок только на новых строках | долг перестаёт расти | нулевой | 0.5 дня | лид-сессия, сразу |
| **1** | Бой: `TankModulesSetup`, `TargetingSetup`, `ProgressionSetup` → три `IGameContextInit/Dispose`-поведения с состоянием в полях; танковую часть — поведением на танке. `CombatBehaviour` на `IGameContext`, конфиг передаёт `GameContextInstaller` | убирает главный глобальный модуль | средний; страхуют `CombatSandboxTests` и бенч боя | 1.5–2 дня | одна команда (бой) |
| **2** | События: `GameSignals`, `CombatSignals`, `ExplosionEvents`, `TankPloughEvents`, `AIEvents`, `EliteStatus`, `TankArmour.Hit` → `IEvent<T>` в `GameContext` (ключи в `<Команда>API.cs`) или шина `Atomic.Events`. Звук (`GameSignalAudio`) подписывается через контекст. Убрать дубль `XpPicked`. `VoxelSignals` и `HordeRiderEvents` не трогать | одна модель событий; подписки живут с уровнем | средний: много подписчиков, звук | 1.5 дня | та же команда после этапа 1 или команда звука параллельно (общий файл — `XpOrbField`) |
| **3** | Реестры вместо поиска: танки и инсталлеры → `EntityFilter`/коллекция в `GameContext`; `PlayerShots` → Value на танке; `TankInstaller` без публичного API (`PloughPreset`, `TurretCentre` → Values); ленивые синглтоны вида (`VoxelSparks`, `VoxelMuzzleFire`, `BulletHotSpots`) → `GameFactory` и прогрев | минус `Find*`, минус GC-БЛОК 120 КБ | низкий–средний | 1–1.5 дня | команда танка/оружия, параллельно с 1–2 |
| **4** | Модульные инсталлеры танка: `TankDriveInstaller`, `TankGunInstaller`, `TankSuspensionInstaller`, `TankVfxInstaller`; связи между поведениями (`dirt`, `wheelSpin`, `engine`) — через Values | меньше конфликтов, проще AI-танки | низкий | 1 день | команда танка, после 3 |
| **5** | Орда: вынести из `HordeBehaviour` вид (рендер, трупы, кровь, слизь, звук) в отдельные поведения той же сущности; симуляцию не трогать | файл 1108 → ~4 по 200–300 | низкий | 1 день | команда AI, когда не занята пауком |
| **6** | Чистовая прототипов, по одному после слова пользователя: босс → `MonoEntity` + инсталлер + поведения (`Health`, движение тела, ноги, намерение), тик через мир. Песочницу (`Features/Voxels/Sandbox*`) — в `Features/Sandbox/` и оставить MonoBehaviour-декорацией | единый урон, пауза, цели | средний: паук сейчас настраивается вручную | 2–3 дня на босса | по готовности фичи, не раньше |

Итого этапы 0–5 — 6–8 рабочих дней. Этап 6 — по мере приёмки фич. Параллельно можно вести три потока, не пересекаясь по файлам:
1. бой и события (`Features/Combat`, `Shared/Events`, `Audio/Scripts/Level`);
2. танк и оружие (`Features/Controllables`, `Bullets`, `Weapons`, `Cameras`);
3. орда (`Features/AI/Horde`).

Каждый этап — отдельная ветка `game/<команда>` и обычное влитие с `perf-check`. Это уже чистовая, а не прототип, поэтому тесты и замер нужны.

### 3.4. Что трогать не надо

- `Game/Voxels/Runtime`, `Game/Horde/Runtime`: data-oriented по правилам, статические фасады и события там на месте.
- `Modules/*` и `Plugins/*`: модули курса и сторонний код (`Project.md` §1).
- `AtomicTickBridge`, `GameTicks`, `IGameLoop`: работают, дают паузу. Только держать в уме при обновлении Atomic.
- Статические буферы и `static readonly` кэши — это ноль GC.
- UI на MonoBehaviour, `UseCase`-статика, Collision-ресиверы.
- Паук, сороконожка, червь, песочница — до приёмки пользователем. Паук сейчас в активной ручной настройке (`2d7845278`).
- Раскладка `Features/<Объект>/<Часть>` — утверждена, переводить на `Core/View/Content` смысла нет.
- `Docs/AtomicGuide/91-CODE-AUDIT.md` — исторический, обновлять не нужно. Этот отчёт его заменяет.

### 3.5. Рекомендуемый первый шаг

**Этап 0**: дописать правила Atomic в `Project.md` и `static_check.sh` и прогнать static-check на `game/develop`, чтобы получить базовые цифры долга. Сразу за ним — **этап 1** (статика боя): самый ценный и хорошо закрыт тестами боя.
