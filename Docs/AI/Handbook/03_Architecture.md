# 3. Как сделано у нас: архитектура AI Kit и адаптеров игры

> **Сверяется с учебником** [AI_Handbook.md](../Platformer/AI_Handbook.md) — главным источником знаний по ИИ
> ([README](README.md)): §0.1 пять слоёв ([стр. 74](../Platformer/AI_Handbook.md#L74)) · §12 поиск пути
> ([1674](../Platformer/AI_Handbook.md#L1674)) · §27 расписание и LOD ([3194](../Platformer/AI_Handbook.md#L3194)) · §29
> детерминизм ([3289](../Platformer/AI_Handbook.md#L3289)) · §30 профилирование ([3357](../Platformer/AI_Handbook.md#L3357)) ·
> §34–36 тесты ([3563](../Platformer/AI_Handbook.md#L3563)) · §37.3 ревью кода ИИ ([3663](../Platformer/AI_Handbook.md#L3663)).

Сверено с кодом `game/develop` (`b47add295`), 2026-11-24. Строки — `wc -l` по `.cs`, тесты — по атрибутам
`[Test]`/`[UnityTest]`/`[TestCase]` (числа прогонов — из `PORTING.md` и `AIKit_Atomic.md`).

---

## 3.1. Откуда модуль

Модуль — пакет `com.eugenem23.ai-kit` из ветки `module/AIKit` репозитория `github.com/EugeneM23/Platformer`,
закреплён в `Packages/manifest.json` на коммите `bef4b15b50f3f115b4ea7637001b97e9d976d480` (версия 0.2.0). Под Unity он
виден как `Packages/com.eugenem23.ai-kit`, на диске — в `Library/PackageCache`. Копия `Assets/Modules/AIKit` (перенесена
2026-11-17 из `Platformer-AIKit`, коммит `5b727e9d`) удалена 2026-11-26 вместе с `PORTING.md`: правки переноса и
улучшения игры теперь в самом пакете (`SceneObjects.All` вместо `FindObjectsByType` под 6000.3 и 6000.5, сборки
`AIKit.Atomic` и `AIKit.Crowd*` включаются сами при наличии Atomic и `com.unity.collections`, слои кучи тел толпы,
`[PhaseName]`). В игре нужен define `AIKIT_ATOMIC` (Player Settings, все платформы). Обновить модуль — сменить хеш в
манифесте; «Update» в Package Manager его не сдвинет.

**Слой Atomic** — сборка `AIKit.Atomic` и её тесты (`Adapters/Atomic`, `Tests/Atomic`,
`Tests/AtomicPlayMode`) — теперь часть пакета; правки в них делаются в Platformer (`feature/aikit-lab` → `module/AIKit`).

## 3.2. Сборки и зависимости

```mermaid
flowchart BT
  Core["AIKit<br/>Runtime/Core · без ссылок"]
  Atomic["AIKit.Atomic<br/>Adapters/Atomic · ns AIKit.Entities"] --> Core
  Atomic --> AE["Atomic.Entities, Atomic.Elements"]
  Nav["AIKit.NavMesh<br/>Adapters/NavMesh (прототип)"] --> Core
  Anim["AIKit.Animation<br/>Adapters/Mecanim"] --> Core
  Ed["AIKit.Editor"] --> Core
  Ed --> Nav
  Game["Game.AIKit.Adapters<br/>Assets/Game/Scripts/Features/AI"] --> Core
  Game --> Atomic
  Game --> Nav
  Game --> Horde["Game.Horde"]
  Game --> G["Game, Game.Voxels, GameLoop, …"]
```

| Сборка | Папка | Ссылки | `.cs` / строк |
|---|---|---|---|
| `AIKit` | `Runtime/Core` | нет | ~170 / 30 300 |
| `AIKit.Atomic` | `Adapters/Atomic` | `AIKit`, `Atomic.Entities`, `Atomic.Elements` | 12 / 751 |
| `AIKit.NavMesh` | `Adapters/NavMesh` | `AIKit` | 10 / 2 800 |
| `AIKit.Animation` (+ `.Editor`) | `Adapters/Mecanim` | `AIKit` | 3 / 1 100 |
| `AIKit.Editor` | `Editor` | `AIKit`, `AIKit.NavMesh` | 34 / 13 200 |
| `AIKit.Tests` | `Tests/Editor` | всё выше + TestRunner | 203 файла, ≈1670 тестов |
| `AIKit.Atomic.Tests` | `Tests/Atomic` | `AIKit.Atomic` | 5 файлов, 21 тест |
| `AIKit.Atomic.PlayModeTests` | `Tests/AtomicPlayMode` | `AIKit.Atomic` | 1 тест |
| `Game.AIKit.Adapters` | `Assets/Game/Scripts/Features/AI` | `Game`, `Game.Voxels`, `GameLoop`, `Game.Horde`, `AIKit`, `AIKit.NavMesh`, `AIKit.Atomic`, Atomic, Burst, Collections, Mathematics, InputSystem | ~70 |
| `Game.AIKit.Adapters.Tests` | `Assets/Game/Tests/AI` | | 15 файлов, 2 270 строк |

## 3.3. Ядро `AIKit` (`Runtime/Core`)

| Папка | Файлов / строк | Что внутри |
|---|---|---|
| `Agent/` | 35 / 4 300 | `AICharacter` (оркестратор, 13 partial), `AgentContext` (7 partial), `IAgentActuator` + `AgentBodyInfo`, тела `AgentBody` / `SimpleBody` / `TransformMover`, `AIWorld` + `AIWorldRunner`, `AgentScheduler` (лимит решений на шаг), `DecisionTrace`, `AgentDebugComponent`, `AxisWriteDetector`, `MovementArbiter`, `AICheats`, `AgentRandom` (SplitMix64) |
| `Graph/` | 11 + `Asset/`, `Registry/` / 2 100 | `AgentNode`, `AgentTask`, `AgentState`, `Transition`, `BehaviorGraph` + `BehaviorGraphInstance` + `NodeMemory`, `BrainGraphBuilder`; `Asset/`: `BehaviorGraphAsset`, `GraphSerializer`, `GraphValidator`, `GraphUpgrades` (+ 6 апгрейдов старых ассетов); `Registry/`: `AIKitNodeAttribute`, `AIKitNodeRegistry` |
| `Nodes/` | 42 / 6 800 | блоки (`ChaseTask`, `MoveToTask`, `AttackTask`, `UseAbilityTask`, `BranchTask`, `WaitTask`…), сенсоры (`DetectionTask`, `RadiusSensorTask`, `SensesSensorTask`, `TimeSensorTask`…), `Reasoners/` — решения (боевые, движение, жизнь, реакции, `StartReasoner`), `CombatBrainTask` (мозг) |
| `Blackboard/` | 9 / 735 | `Blackboard`, `BlackboardKey`, `TagKey`, `BlackboardValue`, `BlackboardVariable`, `VariableDeclaration` (`VariableType`) |
| `Combat/` | 16 + подпапки / 3 200 | `AbilityAsset` из частей, `AbilityDefinition`, `AbilityRunner` / `TimedAbilityRunner` / `IAbilityRunner`, `AgentAbilities`, `AgentRoster`, `AttackTokens`, `AttackRing`, `WeaponAsset`, `Striking` |
| `Perception/` | 8 / 1 200 | `AgentPerception`, `PerceptionProfile`, `TargetTrack`, пробы (`ISightProbe`, `IGroundProbe`, `ITargetScanner`, `IAimProbe`), `ListTargetScanner`, `Signals` |
| `Navigation/` | 6 / 390 | `INavigator` (`NavVerdict`, `NavStatus`), `DirectNavigator`, `IClimbingNavigator`, `IWalkProbe`, `AreaSampler` |
| `Utility/` | 5 / 525 | `ResponseCurve`, `Consideration`, `UtilityMath`, `UtilityScore`, `SelectionStrategy` |
| `Conditions/` | 5 / 680 | `Compare`, `All`/`Any`, `Is`, `AttackSlotCondition` — вопросы ноды `Branch` |
| `Squads/` | 7 / 1 800 | `AISquad`, `Squad`, `SquadBrainTask`, решения и блоки отряда, `KeepFormationTask` |
| `Objects/` | 13 / 1 700 | объекты мира для нод: `AIObject`, `PickableItem`, `ItemSource`, `Turret`, `Cover`, `Perch` |
| `Presets/` | 1 / 228 | `BehaviorPresets` (Melee Chaser, Ranged Kiter, Patrol Guard, Sentry) |

Шаг агента — `AICharacter.Step(dt)`: кулдауны → `Think` (по `ThinkInterval`, если `AgentScheduler` мира разрешил) →
`Tick` → `Apply`. Маркеры профайлера: `AIKit.Think`, `AIKit.Tick`, `AIKit.Apply`; у мира в `AIKit.Atomic` —
`AI.World` и `AI.Step`.

## 3.4. Адаптеры модуля

| Адаптер | Что | Используется в игре? |
|---|---|---|
| `AIKit.Atomic` | агент и мир на сущностях Atomic: `AIAgentAPI`, `AIAgentInstaller` + `AIAgentBehaviour`, `EntityBody` + `EntityActuator`, `EntityHitReceiver`, `AIAgentGizmos`, `EntityTargetScanner`, `AIWorldInstaller` + `AIWorldBehaviour` + `AIAgentList`, `IAIAgent` | **да, частично:** мир (`AIWorldInstaller.Install` из `LevelAIInstaller`), `AIAgentList`, `IAIAgent` (зомби-префаб). `AIAgentInstaller` — только в тесте |
| `AIKit.NavMesh` | `NavMeshBody` (тело на `NavMeshAgent`), `PhysicsEyes3D`, прыжки по ссылкам, `ArcFlight` / `ArrowLauncher` — **прототип без тестов** | сборку видят `Game.AIKit.Adapters` и `AIKit.Editor`; в игре NavMesh не используется (у нас воксельная сетка) |
| `AIKit.Animation` | компонент `AI Animator`: действия агента (`AgentContext.Actions`) → Mecanim | нет |

Подробно атомарный слой — [02_Atomic.md](02_Atomic.md), пошагово — [01_Tutorial.md §1.8](01_Tutorial.md).

## 3.5. Редактор (`Editor`, `Editor/Graph`, `Editor/Objects`)

`BehaviorGraphWindow` (*Window → AI Kit → Behavior Graph*) на `GraphView` за интерфейсом `IGraphCanvas`
(`GraphViewCanvas`); правки через `GraphDocument`; `NodeLibrary` / `NodeMenu` — меню нод из `[AIKitNode]`;
`ElementInspector`, `BlackboardPanel`, `GraphBreakpoints`; `VariablesWindow`, `AICheatsWindow`; `AICharacterEditor`
(разделы Behavior / Body / Combat / Advanced, кнопка Open Behavior Graph); визард `GameObject → AI Kit → Setup Agent`;
`Tools → AI Kit → Validate All`, `Upgrade All Graphs`, `Collapse Decision Chains Into Subgraphs`,
`Migrate Scene Objects To AI Objects`.

## 3.6. Тесты

- `AIKit.Tests` (EditMode): стенд `GraphRig` водит настоящий `AICharacter.Step`; семантика графа, доска, utility,
  умения, пресеты, редактор (`Coverage/`), «правды» (аллокации, детерминизм), дымовой перф-тест. Прогон 2026-11-17 —
  1668 из 1672 зелёных (`PORTING.md`).
- `AIKit.Atomic.Tests`: `AIAgentBehaviourTests`, `AIAgentListTests`, `AIWorldInstallerTests`, `EntityActuatorTests`,
  `EntityTargetScannerTests` — на чистых `Entity` без сцены.
- `AIKit.Atomic.PlayModeTests`: `AtomicAgentPlayModeTests` — живой агент догоняет цель и бьёт её.
- Прогон 2026-11-20 (`AIKit_Atomic.md`): 1746 тестов, 1740 зелёных, 3 Inconclusive, 3 известных падения
  (`AbilityAssetTests…`, два `CanvasUpgradeTests`).
- Игра — `Game.AIKit.Adapters.Tests` (`Assets/Game/Tests/AI`): `ArenaDirector*`, `AtomicActuator`, `EliteMotor`,
  `HordeCrushSpeed`, `HordeRiders`, `HordeTargets`, `LevelNav`, `PlayerTankScanner`, `RegaxBiteRunner`,
  `VoxelGridNavigator`, `ZombieChase`; стенд `AITestRig`, `FakeActuator`, `NoAllocation`.

## 3.7. Адаптеры игры: `Assets/Game/Scripts/Features/AI`

Одна сборка `Game.AIKit.Adapters` на всё, что про ИИ, — и на клей AI Kit, и на мозги, которые AI Kit не используют.
Колонка «AI Kit» — есть ли в файле `using AIKit…`.

| Папка | Файлы | Что | AI Kit |
|---|---|---|---|
| корень | `AIAPI.cs` | ключи сущностей ИИ игры (орда, `[LevelAI]`) | — |
| `Common/` | `LevelAIInstaller`, `LevelAI` | сущность ИИ уровня `[LevelAI]`: сетка, мир AI Kit, танк игрока, режиссёр арены; `LevelAI.Ensure()` создаёт её, если в сцене нет | **да** (`AIWorld`, `AIWorldInstaller`) |
| | `LevelNav`, `LevelNavBehaviour`, `LevelNavOptions`, `LevelPathService`, `LevelAIEarlyUpdate`, `IPathClient` | общая сетка навигации (`HordeNavGrid`) и A* по ней, перечитывание раскопанных клеток | — |
| | `PlayerTank`, `PlayerTankBehaviour` | танк игрока глазами ИИ (корпус, точка прицела), читается раз за шаг до агентов | — |
| | `PlayerTankScanner` | `ITargetScanner` + `IAimProbe`: «кто вокруг» = танк игрока. **Сейчас не подключён** (остался от элитного Regax) | **да** |
| | `AtomicActuator`, `ILeapActuator` | «геймпад» AI Kit → `MoveDirection` / `RotateDirection` ходьбы + прыжок через мотор | **да** |
| | `EliteMotor` | тело после ходьбы: не в стену сетки, не в корпус танка, на высоту сетки, развести тела, прыжок | — |
| | `RegaxBiteRunner` | укус как умение (`ITickedAbilityRunner`): стреляет оружием в руке | **да** |
| | `AtomicHitReceiver` | удар контента AI Kit → `DamageUseCase.TakeDamage`. **Сейчас не подключён** | **да** |
| `Navigation/` | `VoxelGridNavigator` | `INavigator` AI Kit по сетке уровня (A* `LevelPathService`) | **да** |
| `Zombie/` | `ZombieChaseInstaller`, `ZombieChaseBehaviour`, `ZombieRing` | мозг скелетного `Zombie.prefab` (рукописный, но шагает в мире AI Kit как `IAIAgent`) | **да** (мир, навигатор, раннер) |
| `Horde/` | `HordeInstaller`, `HordeBehaviour`, `HordeKinds`, `HordeOptions`, `HordeRiders`, `HordeSpawn`, `HordeTargets`, `GameHordeAudio`, `Sandbox/`… | мост игры к Burst-орде `Game.Horde` | нет |
| `Arena/` | `ArenaDirector`, `ArenaWaves*`, `EdgeBurrowsLayout`, `IArena*` | режиссёр волн арены | нет |
| `EnemyTank/` | `TankAIBrain`, `EnemyTankBrain`, `AllyTankBrain`, `EnemyTankSpawner` | мозги танков (`MonoBehaviour`) | нет |
| `Spider/` | `SpiderBoss`, `CentipedeBoss`, `SpiderLeg` | боссы-пауки (`MonoBehaviour`, своё тело и ноги) | нет |
| `Worm/` | `WormPrototype`, `WormShards`, `VoxelChunkMesh` | червь (корутина фаз) | нет |
| `Editor/` | `ZombieChaseBuilder` (*Tools → AI → Give Zombies Chase*), `ArenaWavesBuilder` | редакторские сборщики | — |

Что из этого реально работает в сценах и у каких монстров — [06_CurrentState.md](06_CurrentState.md); устройство
орды — [04_CrowdStack.md](04_CrowdStack.md).

## 3.8. Что устарело в README модуля

`Packages/com.eugenem23.ai-kit/README.md` скопирован из Platformer-AIKit и описывает лабораторию:

- ссылки `../../../AI/Docs/*.md` в нашем репозитории никуда не ведут — копии этих документов лежат в
  [Docs/AI/Platformer](../Platformer/README.md);
- папок `Demo/` и `Demo3D/` у нас нет (не перенесены);
- визард: в коде `GameObject → AI Kit → Setup Agent`, а не *Tools → …*;
- упоминания `AgentLoopComponent`, `AIWorldLoop`, `GameServices`, `CharacterKit`, `ReactiveNavigator` относятся к
  платформеру; у нас шаг мира — `AIWorldBehaviour` на сущности `[LevelAI]`.

Раздел README «Atomic (сборка AIKit.Atomic)» — наш и актуален.
