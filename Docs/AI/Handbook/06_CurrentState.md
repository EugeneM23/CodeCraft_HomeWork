# 6. Текущая реализация в проекте: что работает сегодня

> **Сверяется с учебником** [AI_Handbook.md](../Platformer/AI_Handbook.md) — главным источником знаний по ИИ
> ([README](README.md)): §0.2 выбор модели решений ([стр. 115](../Platformer/AI_Handbook.md#L115)) · §26 толпа
> ([3073](../Platformer/AI_Handbook.md#L3073)) · §26а.1 транспорт — танки ([3142](../Platformer/AI_Handbook.md#L3142)) ·
> §20б боссы ([2541](../Platformer/AI_Handbook.md#L2541)) · §25а энкаунтеры ([2968](../Platformer/AI_Handbook.md#L2968)).

Снимок `game/develop` на `b47add295`, 2026-11-24. Каждый пункт сверен с кодом, префабами и сценами: GUID всех
264 рантайм-скриптов AI Kit искали во всех `.prefab`, `.unity` и `.asset` под `Assets/`.

> **Переход в работе.** План [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) — перевести всех монстров на AI Kit
> (агент, группа, толпа; правила толпы в Burst; запекание VAT в плагине). Его ведёт команда `aikit-all`
> (ветка `claude/aikit-all`); на `game/develop` из него ещё ничего не влито. Этот документ — состояние **до** перехода.

---

## 6.1. Коротко

- **Графа AI Kit в игре нет нигде.** Ни одного `AICharacter`, `AIAgentInstaller`, `BehaviorGraphAsset`,
  `AbilityAsset`, `WeaponAsset`, `PerceptionProfile` в сценах, префабах и ассетах. Последние ассеты графа
  (`Regax_Elite_Brain/Bite/Senses`) удалены вместе с элитным Regax 2026-11-20 (`00fbe92a0`).
- **AI Kit работает как каркас** в двух местах:
  1. **Мир ИИ уровня** — `[LevelAI]` на `Chapter1_Arena` (и созданный кодом `LevelAI.Ensure()` в других сценах):
     `AIWorld` + `AIWorldInstaller.Install` (лимит 8 решений за шаг), шаг агентов `AIWorldBehaviour`.
  2. **Скелетный зомби** `Zombie.prefab` (кнопка «Зомби ×5 перед танком»): мозг рукописный
     (`ZombieChaseBehaviour`), но это `IAIAgent` в мире AI Kit, ходит через `INavigator` (`VoxelGridNavigator`) и
     `IAgentActuator` (`AtomicActuator`), кусает через `ITickedAbilityRunner` (`RegaxBiteRunner`).
- **Всё остальное — без AI Kit:** орда (зомби, тараканы), танки, паук, сколопендра, червь.

```mermaid
flowchart TB
  subgraph AIK["AI Kit используется"]
    LA["[LevelAI]: AIWorld + AIAgentList<br/>Chapter1_Arena / LevelAI.Ensure()"]
    Z["Zombie.prefab ×5<br/>ZombieChaseBehaviour : IAIAgent"]
    LA -- "AIWorldBehaviour.Tick → Step" --> Z
  end
  subgraph NO["AI Kit не используется"]
    H["Орда: Game.Horde (Burst + VAT)<br/>зомби-ползуны, плевуны, громилы"]
    R["Тараканы: вторая орда"]
    T["Танки: TankAIBrain → Enemy/Ally"]
    S["Паук, сколопендра: MonoBehaviour"]
    W["Червь: корутина"]
  end
  H -. "общая сетка LevelNav" .- LA
  R -. "общая сетка" .- LA
```

## 6.2. Где AI Kit используется

### Мир ИИ на `Chapter1_Arena`

| | |
|---|---|
| Сцена | `Assets/Game/Scenes/Levels/Chapter1/Chapter1_Arena.unity`, объект `[LevelAI]` |
| Компоненты | `MonoEntity` + `LevelAIInstaller` (`Features/AI/Common/LevelAIInstaller.cs`) |
| Настройки в сцене | карта −40…40 м, лучи с 20 м на 30 м; сид 1; волны — `Assets/Game/Configs/AI/Arenas/ArenaWavesTable.asset` (`Arena_01..05_Waves`) |
| Что ставит | тег `AILevel`; `LevelNavigation` (`LevelNav` — сетка и A*); `PlayerVehicle` (`PlayerTank`); `LevelNavBehaviour`, `PlayerTankBehaviour`; **`AIWorldInstaller.Install(entity, new AIWorld(1))`** → тег `AIWorldOwner`, `WorldAgentList`, `AIWorldBehaviour`; `ArenaDirector` |
| AI Kit | `AIWorld`, `AgentScheduler` (`MaxDecisionsPerStep = 8`), `AIKit.Atomic`: `AIWorldInstaller`, `AIAgentList`, `AIWorldBehaviour` |
| Сколько агентов | **0 по умолчанию** — единственный `IAIAgent` в игре — зомби-префаб, его на арене нет, пока не нажать «Зомби ×5» |

В сцене нет ни одного GUID скриптов AI Kit: мир ставится кодом из `LevelAIInstaller`. В песочнице и деревне такой же
`[LevelAI]` создаёт `LevelAI.Ensure()` (его зовут `HordeBehaviour` и `ZombieChaseBehaviour`).

### Скелетный зомби `Zombie.prefab`

| | |
|---|---|
| Мозг | `ZombieChaseBehaviour` (`Features/AI/Zombie/ZombieChaseBehaviour.cs`): рукописный C#, `IEntityInit/Tick/Dispose` + `IAIAgent` (`Character => null` — графа нет). Шаг — от мира AI Kit (`AIAgentList.Step`). Решения по дистанции до корпуса танка: укус идёт / можно начать → кусать; корпус ближе 4 м (`NEAR`) → к своему месту на кольце `ZombieRing` (иначе ждать на ряд дальше); иначе → путь A* по сетке (перепланирование раз в 1 с, первые планы разнесены по секунде) или прямо на танк. Сверху — мягкое разведение от других зомби |
| Тело | ходьба сущности (`WalkingUseCase`: `MoveDirection`, `MoveSpeed`; `TransformMoveBehaviour`, `TransformRotateBehaviour`) + `EliteMotor` после ходьбы (стены сетки, корпус танка, высота земли, жёсткое разведение тел); `Rigidbody` кинематический; Animator; укус — выстрел оружия в руке (`FireAction`), урон — по событию анимации |
| AI Kit-детали | `IAIAgent`, `AIAgentList` (`AIKit.Entities`); `INavigator` → `VoxelGridNavigator`; `IAgentActuator` → `AtomicActuator` (+ внутренний `Stick`); `ITickedAbilityRunner` → `RegaxBiteRunner` |
| Файлы | `Features/AI/Zombie/{ZombieChaseInstaller, ZombieChaseBehaviour, ZombieRing}.cs`, `Common/{AtomicActuator, EliteMotor, RegaxBiteRunner}.cs`, `Navigation/VoxelGridNavigator.cs`; редактор — `Editor/ZombieChaseBuilder.cs` (*Tools → AI → Give Zombies Chase*) |
| Префаб | `Assets/Game/Prefabs/Characters/Zombie.prefab` — вариант `Regax.prefab` + `ZombieChaseInstaller`, `KnockdownInstaller` |
| Где появляется | ни в одной сцене. Кнопка «Зомби ×5 перед танком» (вкладка «Враги» панели отладки, `Scripts/UI/DebugPanel/Commands/WorldDebugCommands.cs`) ставит 5 штук в 14 м перед танком через 2,5 м и добавляет в мир сущностей уровня; префаб — поле `_zombiePrefab` в `Prefabs/UI/Resources/UI/DebugPanel.prefab`. Работает на любом уровне; не работает при «Все спавны выкл.» |
| Устаревшая строка | рядом с кнопкой: «Зомби песочницы стоят без AI.» — они уже бегут к танку |

Подробно о погоне, местах у корпуса и толкотне — [Docs/Game/ZombieChase.md](../../Game/ZombieChase.md).

## 6.3. Где AI Kit не используется

### Орда: зомби

| | |
|---|---|
| Мозг | Burst-задачи `Game.Horde` (`HordeSteerJob` — цепочка решений, `HordeContactJob` — атака, давка, смерть), поле потока к танку |
| Тело | строка в массивах `HordeSimulation`; отрисовка VAT (`HordeRenderer`, `Graphics.RenderMeshIndirect`), трупы `HordeCorpses`; всадники `HordeRiders` (выключены) |
| Виды | ползун, плевун, громила (`HordeKinds`) |
| Файлы | `Assets/Game/Horde/**`, `Features/AI/Horde/**` |
| Сцена | `Chapter1_Arena` — объект `[Horde]` (`HordeInstaller`, арт Zombie, ёмкость 8192), волны — `ArenaDirector`; `VoxelSandbox`, `VoxelSandbox_Level`, `VillageBlockout` — `[SandboxHorde]` создаётся кодом (`SandboxHorde.cs`), группы по H; зомби из домов — `HouseZombies` |
| AI Kit | нет (сборка `Game.Horde` его не видит); общее с AI Kit — только сетка `LevelNav` |

Устройство — [04_CrowdStack.md](04_CrowdStack.md).

### Орда: тараканы

| | |
|---|---|
| Мозг | та же симуляция `Game.Horde`, **вторая орда** со своим рядом ползуна (лазание `ClimbSpeed` 4,5, Overrun 0,85, змейка 0,4) |
| Тело | VAT-арт таракана (`RoachHordeArtConfig`, палитра); декоративные тараканы на стенах домов — `SandboxHouseRoaches` (`MonoBehaviour`) |
| Файлы | `Features/AI/Horde/Sandbox/SandboxRoaches.cs`, `SandboxHouseRoaches.cs`, `HouseZombies.cs` (комнаты с тараканами) |
| Сцена | `VoxelSandbox`, `VoxelSandbox_Level`, `VillageBlockout` (кодом); стая — клавиша Y |
| AI Kit | нет |

### Танки (`TankAIBrain`)

| | Вражеский танк | Союзный танк |
|---|---|---|
| Мозг | `EnemyTankBrain : TankAIBrain` — `MonoBehaviour.Update` → `Think()`: ближе — если далеко, закрыт или вне экрана; отход — если слишком близко; иначе держит фронт; огонь бронебойными только на экране | `AllyTankBrain : TankAIBrain` — едет сзади-сбоку от игрока, бьёт фугасами по ближайшему врагу (орда через `IEnemyTargets` и `EnemyTankBrain.All`), давит зомби |
| Общее тело (`TankAIBrain.cs`) | копия танка игрока, мозг пишет те же входы (`DriveInput`, `DriveBoost`, `RotateDirection`, `FireAction`); `DriveTo` — руление по углу к цели, выход из застревания (< 0,6 м/с 1,5 с → назад 1,6 с); `AimAt`, `TryFire` (башня в пределах 4°), `Line()` — луч линии огня. Поиска пути нет | то же |
| Префаб | `Assets/Game/Prefabs/Vehicles/Tank_01.prefab` + `AddComponent<…Brain>()` | то же |
| Спавн | `EnemyTankSpawner` (`Features/AI/EnemyTank/`), клавиша **J** | клавиша **K** |
| Сцена | `VoxelSandbox`, `VoxelSandbox_Level`, `VillageBlockout` — во время игры | то же |
| AI Kit | нет | нет |

### Паук, сколопендра, червь

| | Паук (`SpiderBoss`) | Сколопендра (`CentipedeBoss`) | Червь (`WormPrototype`) |
|---|---|---|---|
| Мозг | `MonoBehaviour`: бродит к случайной точке карты (новая — по приходу или через 7 с застревания), отдыхает на домах 3–6 с; погоня есть, но выключена (`CHASE_SHARE = 0f`) | `MonoBehaviour` (`IUpdateListener`): бродит к случайной точке | корутина: трещина бежит к игроку → выход из земли → стоит → ныряет → уничтожение |
| Тело | следование поверхности лучами (лазает по домам), 8 ног с двухзвенным IK (`SpiderLeg`) на часах походки | голова ходит по поверхностям как паук, сегменты идут по её следу, волна ног | разлом с воксельными плитами земли (`VoxelChunkMesh`, `WormShards`); сам монстр пока куб |
| Бой | нет | нет | нет |
| Файлы | `Features/AI/Spider/SpiderBoss.cs`, `SpiderLeg.cs` | `Features/AI/Spider/CentipedeBoss.cs` | `Features/AI/Worm/*` |
| Префаб | нет: `new GameObject` + `AddComponent` | нет | нет |
| Спавн | `EnemyTankSpawner`, клавиша **P** | клавиша **I** | клавиша **U** |
| Сцена | песочница и деревня, во время игры | то же | то же |
| AI Kit | нет | нет | нет |

### Прочее, похожее на ИИ (без AI Kit)

Автотурели игрока (`Features/Combat/Targeting/TurretsBehaviour.cs`), авиаудар (`Features/Voxels/VoxelAirStrike.cs` —
таймер), вороны (`Features/Voxels/SandboxCrows.cs`). Простой враг на одном `EnemyCharacterCoreInstaller` стоит
на месте. NPC деревни, вертолётов и `NavMeshAgent` в игре нет.

## 6.4. Сводная таблица

| Кто | Мозг | Тело | Файлы | Сцена | AI Kit |
|---|---|---|---|---|---|
| Мир ИИ уровня | `LevelAIInstaller` + `ArenaDirector` | — (сетка `LevelNav`) | `Features/AI/Common/LevelAI*.cs`, `Arena/*` | `Chapter1_Arena`; в других — `LevelAI.Ensure()` | **да**: `AIWorld`, `AIWorldInstaller` |
| Зомби-префаб | `ZombieChaseBehaviour` (C#) | ходьба Atomic + `EliteMotor` | `Features/AI/Zombie/*` | нигде; «Зомби ×5» | **частично**: мир, `IAIAgent`, навигатор, актуатор, раннер; без графа |
| Орда-зомби | Burst `Game.Horde` | VAT, слоты | `Assets/Game/Horde/**`, `Features/AI/Horde/**` | `Chapter1_Arena`, песочница, деревня | нет |
| Тараканы | Burst `Game.Horde` (2-я орда) | VAT | `Horde/Sandbox/SandboxRoaches.cs` | песочница, деревня | нет |
| Вражеский танк | `EnemyTankBrain` (`MonoBehaviour`) | `Tank_01.prefab` | `Features/AI/EnemyTank/*` | песочница, деревня (J) | нет |
| Союзный танк | `AllyTankBrain` (`MonoBehaviour`) | `Tank_01.prefab` | `Features/AI/EnemyTank/*` | песочница, деревня (K) | нет |
| Паук | `SpiderBoss` (`MonoBehaviour`) | лучи + IK ног | `Features/AI/Spider/SpiderBoss.cs`, `SpiderLeg.cs` | песочница, деревня (P) | нет |
| Сколопендра | `CentipedeBoss` (`MonoBehaviour`) | голова по поверхности, сегменты | `Features/AI/Spider/CentipedeBoss.cs` | песочница, деревня (I) | нет |
| Червь | `WormPrototype` (корутина) | разлом, воксельные плиты | `Features/AI/Worm/*` | песочница, деревня (U) | нет |
| *(удалён)* элитный Regax | граф `Regax_Elite_Brain` | `Regax_Elite.prefab` | удалено в `00fbe92a0` | — | был, удалён 2026-11-20 |

Песочница и деревня: `Assets/Game/Voxels/Scenes/VoxelSandbox.unity`,
`Assets/Game/Scenes/Levels/VoxelSandbox/VoxelSandbox_Level.unity`, `Assets/Game/Scenes/Levels/Village/VillageBlockout.unity`.
Клавиши J, K, P, I, U — `EnemyTankSpawner`, который `SandboxHorde` вешает на `[SandboxHorde]` только в этих сценах.

## 6.5. Хвосты, которые видно при сверке

- `PlayerTankScanner` (`ITargetScanner`, `IAimProbe`) и `AtomicHitReceiver` (`IHitReceiver`) остались от элитного
  Regax: нигде не подключены, кроме тестов.
- Комментарий `RegaxBiteRunner` называет укус «Code Runner ability of its graph» — графа давно нет.
- `AtomicActuator` (игра, с мотором и прыжком) и `EntityActuator` (модуль, без мотора) живут рядом; зомби — на
  игровом.
- Строка панели отладки «Зомби песочницы стоят без AI.» устарела.
- В `Game.AIKit.Adapters` лежат и клей AI Kit, и мозги без AI Kit (танки, боссы, орда): поиск по слову «AIKit»
  находит всё из-за пространства имён — проверять по `using AIKit`.

## 6.6. История

| Дата | Коммит | Что |
|---|---|---|
| 2026-11-17 | `bbafd7395` | AI Kit 0.1.0 перенесён из Platformer-AIKit |
| 2026-11-17 | `5bd92a0af` | орда — одна Atomic-сущность (`HordeInstaller`, `HordeBehaviour`, `AIAPI`) |
| 2026-11-17 | `6c7b708a5` | элитный Regax на AI Kit (сетка уровня, тело, навигатор, укус, граф) |
| 2026-11-18 | — | решение пользователя: «умных AI» не делать, делать рой (`2026-11-18-ai-milestone-1.md` §0) |
| 2026-11-20 | `00fbe92a0` | элитный Regax удалён вместе с ассетами графа |
| 2026-11-20 | `42206c117` | зомби-префаб гонится за танком, занимает места у корпуса, кусает |
| 2026-11-20 | `80e573cd8`, `2de852e38`, `d165307d3` | `AIKit.Atomic`, шаги 1–6 |
| 2026-11-21 | `f562da988`, `64e3bf62c`, `500fe052d` | союзный танк, паук, червь |
| 2026-11-22 | `cbc9cbf9c` | тараканы, сколопендра, вороны в песочнице |
| 2026-11-24 | `cad9c60d9` | план «AI Kit для всех монстров» (фаза 1) — [AIKit_AllMonsters.md](../AIKit_AllMonsters.md), **в работе** |
