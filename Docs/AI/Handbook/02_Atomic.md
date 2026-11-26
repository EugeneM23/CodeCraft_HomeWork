# 2. Atomic для ИИ: как фреймворк используется у ИИ

> **Сверяется с учебником** [AI_Handbook.md](../Platformer/AI_Handbook.md) — главным источником знаний по ИИ
> ([README](README.md)): §7 шов «план → исполнитель» ([стр. 1246](../Platformer/AI_Handbook.md#L1246)) · §8 Blackboard
> ([1326](../Platformer/AI_Handbook.md#L1326)) · §22 роль — подмена мозга ([2705](../Platformer/AI_Handbook.md#L2705)) ·
> §28 аллокации и форма API ([3262](../Platformer/AI_Handbook.md#L3262)) · A.13 учебный AI-фреймворк
> ([3879](../Platformer/AI_Handbook.md#L3879)) · C.1, C.5 ИИ в Unity, данные ([3992](../Platformer/AI_Handbook.md#L3992)).

Сверено с кодом `game/develop` (`b47add295`) и учебными проектами `C:\Users\MY PC\Downloads\Extracted 2026-10-31`,
2026-11-24. Это выжимка и карта ссылок. Полный разбор — [AIKit_Atomic.md](../AIKit_Atomic.md), справочник по
фреймворку — [Docs/AtomicGuide](../../AtomicGuide/00-README.md).

---

## 2.1. Пять понятий Atomic, которые нужны ИИ

| Понятие | Что это | У ИИ | Глава гайда |
|---|---|---|---|
| **Сущность** (`IEntity`, `Entity`, `MonoEntity`) | контейнер тегов, значений и поведений | агент — **сама сущность персонажа**; отдельной «сущности мозга» нет | [09](../../AtomicGuide/09-entities-core.md) |
| **Ключи и кодогенерация** (`TagKey`, `ValueKey`, `[EntityExtensionsAPI]`) | типизированные ключи; генератор пишет `GetX()`, `AddX()`, `TryGetX()`, `HasXTag()` | `AIAgentAPI` (модуль), `AIAPI` (игра) | [15](../../AtomicGuide/15-codegen.md) |
| **Значения** (`IValue<T>`, `Const<T>`, `IReactiveVariable<T>`) | данные сущности; реактивные шлют событие на запись | входы графа (`Bind<T>`), выходы агента (`AgentDecision`, `AgentTarget`), намерения ходьбы (`AgentMove`) | [03](../../AtomicGuide/03-elements-core.md) |
| **Запросы и события** (`IRequest`, `IRequest<T>`, `IEvent<T>`) | Request — «сделай на следующем шаге» (`Invoke` → `Consume`); Event — «случилось» (`OnEvent`) | `AgentThinkRequest`, `AgentHitRequest`, `AIHitTaken` | [04](../../AtomicGuide/04-elements-actions.md), [06](../../AtomicGuide/06-elements-events.md), [16](../../AtomicGuide/16-events.md) |
| **Поведения и инсталлеры** (`IEntityInit/Tick/FixedTick/Dispose`, `MonoEntityInstaller`) | логика на сущности и её сборка | `AIAgentBehaviour`, `AIWorldBehaviour`; `AIAgentInstaller`, `AIWorldInstaller`, `LevelAIInstaller` | [10](../../AtomicGuide/10-entities-behave.md), [11](../../AtomicGuide/11-entities-install.md) |

Ещё пригодятся: миры и фильтры сущностей (`IEntityWorld`, `EntityFilter`, `EntityRegistry`) —
[13](../../AtomicGuide/13-entities-world.md); гизмо как поведение (`IEntityGizmos`) — [14](../../AtomicGuide/14-entities-systems.md);
как писать идиоматично — [02-bestpractices](../../AtomicGuide/02-bestpractices.md).

## 2.2. Как ИИ на Atomic устроен в учебных проектах курса

Курс — 10 проектов в `C:\Users\MY PC\Downloads\Extracted 2026-10-31` (только чтение):

| Проект | Что про ИИ |
|---|---|
| `UnityProject (1)`, `UnityProject.v.2`, `UnityProject (2)` | бот на Atomic: `Plugins/AI` (`UtilityAI`, `Goap`, `HTN`, `BehaviourTree`, `FSM`, `TeamAI`), инсталлеры `Bot*Installer`, `EntityAIAPI.yml` |
| `Lesson FSM.v.2`, `Конец урока (1)` | FSM как значение сущности (`Plugins/FSM`) |
| `Конец Урока (2)` | добытчик: ближайшее по тегу в мире сущностей, `EntityAIAPI.yml` |
| `Конец урока` | старый плагин `Plugns/AI`: Blackboard / BT / FSM на `MonoBehaviour` + `[SerializeReference]`, **без Atomic** |
| `Конец урока (3)` | `Modules/Goap`, GroundRTS — чистый C# с тестами |
| `UnityProject` | пространственные деревья: значение контекста + поведение/система |
| `InfluenceMap (JobSystem)` | карты влияния: `partial struct` над `NativeArray<float>`, Burst `IJobParallelFor` |

Главный вывод разбора ([AIKit_Atomic.md §1](../AIKit_Atomic.md)): **алгоритмы ИИ в курсе не атомарные** —
Utility, GOAP, HTN, BT, FSM, навигация — обычные C#-библиотеки. **Атомарен только «клей»:**

```
 персонаж (SceneEntity) ── те же инсталлеры, что у игрока
   + [AI] ── Bot*Installer ── значения ИИ по кодогенерации (EntityAIAPI.yml):
                               цели IReactiveVariable<IEntity>, дистанции IValue<float>,
                               решатель (HTNAgent) — значением сущности,
                               PlanRequest : IRequest, PlanEvent : IEvent<…>
   решатель — поведение сущности (FixedUpdate) ─► пишет запросы MoveRequest / FireRequest / LookRequest
   те же поведения ядра, что у игрока, потребляют запросы ─► тело движется
```

Отряды (Team AI) — значения контекста игры, тикаются `context.WhenFixedUpdate`. Чего у курса не повторять (строки
вместо ссылок, лямбды-поведения в инсталлерах, синглтон `GameContext.Instance`, `OverlapSphere` ×4 на бота за кадр,
LINQ в тике) — список в [AIKit_Atomic.md §1.8](../AIKit_Atomic.md).

## 2.3. Как это сделано у нас

Правило: **сущность владеет агентом, его входами и выходами; агент владеет своей памятью и решениями.**
Ядро AI Kit (граф, доска, utility, восприятие, ноды, редактор) — чистый C#, как библиотеки курса. Atomic —
только сборка `AIKit.Atomic` и адаптеры игры.

| Слой курса | У нас | Файл |
|---|---|---|
| бот = сущность персонажа + инсталлеры ИИ | `MonoEntity` персонажа + `AIAgentInstaller` после инсталлеров ходьбы | `Packages/com.eugenem23.ai-kit/Adapters/Atomic/Agent/AIAgentInstaller.cs` |
| `EntityAIAPI.yml` | `AIAgentAPI` (C# с `[EntityExtensionsAPI]`, генератор Roslyn) | `Adapters/Atomic/AIAgentAPI.cs` |
| решатель — значение сущности | `AgentCharacter : AICharacter` | там же |
| решатель тикает поведение | `AIAgentBehaviour.Step` — от мира (`AIWorldBehaviour : IEntityTick`) или от своего `FixedTick` | `Agent/AIAgentBehaviour.cs`, `World/AIWorldBehaviour.cs` |
| `PlanRequest` / `PlanEvent` | `AgentThinkRequest : IRequest`, `AgentHitRequest : IRequest<HitInfo>`, `AIHitTaken : IEvent<HitInfo>` | `AIAgentAPI.cs` |
| `TargetEnemy`, `RoleType` наружу | `AgentTarget : IReactiveVariable<Transform>`, `AgentDecision : IReactiveVariable<string>` | `AIAgentAPI.cs` |
| запросы `MoveRequest` → поведения ядра | `EntityActuator` пишет `AgentMove` / `AgentFace`; ходьба игры читает их (или они и есть `MoveDirection` / `RotateDirection`) | `Agent/EntityActuator.cs` |
| сенсор: ближайшее по тегу в мире сущностей | `EntityTargetScanner` по `IReadOnlyEntityCollection` + предикат, без физики | `Perception/EntityTargetScanner.cs` |
| Team AI на контексте | мир ИИ на сущности уровня `[LevelAI]` (`AIWorldOwner`, `WorldAgentList`) | `World/AIWorldInstaller.cs`, `Assets/Game/Scripts/Features/AI/Common/LevelAIInstaller.cs` |
| гизмо | `AIAgentGizmos : IEntityGizmos` | `Agent/AIAgentGizmos.cs` |

**Что сознательно не Atomic** (и почему): граф, ассет, редактор, ноды, utility — данные и инструмент, ~1670 тестов,
перенос между проектами; **blackboard графа** — переменные объявляет ассет во время работы (генератор их не знает),
а значения Atomic хранятся как `object` (запись `float` боксится). Вход в доску — мост `Bind<T>`
(`AIAgentBehaviour`): значение сущности копируется в переменную графа перед шагом, в котором изменилось.

**Почему пространство имён `AIKit.Entities`, а не `AIKit.Atomic`:** генератор Atomic пишет полные имена
`Atomic.Entities.IEntity`; внутри `AIKit.Atomic` они разрешаются как `AIKit.Atomic.Entities` и не компилируются.
Сборка при этом называется `AIKit.Atomic`.

## 2.4. Ключи игры для ИИ

`Assets/Game/Scripts/Features/AI/AIAPI.cs` (сборка `Game.AIKit.Adapters`):

| Ключ | Тип | Что |
|---|---|---|
| `Horde` (тег), `HordeAlive`, `HordeKills`, `HordePopulation` | `IReactiveVariable<int>` | сущность орды и её счётчики |
| `HordeMonsterKilled` | `IEvent<Vector3>` | монстр орды погиб в точке (награды, звук) |
| `HordeAudio` | `IHordeAudio` | звук орды |
| `AILevel` (тег) | — | сущность ИИ уровня `[LevelAI]` |
| `LevelNavigation` | `LevelNav` | сетка навигации уровня и сервис путей (общая для орды и агентов) |
| `PlayerVehicle` | `PlayerTank` | танк игрока глазами ИИ (трансформ, корпус) |
| `ArenaReinforcements` | `IArenaReinforcements` | дверь режиссёра арены для монстров вне волн |
| `LevelArenaDirector` (в `Horde/HordeAPI.cs`) | `ArenaDirector` | режиссёр волн арены на `[LevelAI]` |

Мир ИИ на `[LevelAI]` ставит `LevelAIInstaller.Install` через модульный `AIWorldInstaller.Install(entity, world)`
(лимит 8 решений за шаг, сид 1).

## 2.5. Идиомы, обязательные для ИИ-кода

Из гайда (глава 10, идиомы 1, 3, 4, 7) и `AIKit_Atomic.md` §4:

1. Разрешить значения один раз в `Init`, в тике — кэш (так делают `AIAgentBehaviour`, `EntityActuator.Bind`).
2. Подписки — парой в `Init`/`Dispose` (сущности уходят в пул).
3. Запросы вместо прямых вызовов: «подумай» и «удар» — `Invoke` у игры, `Consume` в шаге агента.
4. Только именованные поведения (их видно и можно снять).
5. Реактивные значения — запись только при изменении.
6. Мир — у сущности уровня, не синглтон в тике (`LevelAI.Ensure()` / `EntityRegistry` — только в `Init`).
