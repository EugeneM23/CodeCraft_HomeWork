# 1. Пошаговое руководство: ИИ-персонаж на AI Kit в нашем проекте

> **Сверяется с учебником** [AI_Handbook.md](../Platformer/AI_Handbook.md) — главным источником знаний по ИИ
> ([README](README.md)): §3 граф состояний и задач ([стр. 559](../Platformer/AI_Handbook.md#L559)) · §4 Utility
> ([671](../Platformer/AI_Handbook.md#L671)) · §8 Blackboard ([1326](../Platformer/AI_Handbook.md#L1326)) · §9 восприятие
> ([1379](../Platformer/AI_Handbook.md#L1379)) · §11 навигация ([1631](../Platformer/AI_Handbook.md#L1631)) · §15 арбитр
> движения ([2024](../Platformer/AI_Handbook.md#L2024)) · §16–17 умения ([2084](../Platformer/AI_Handbook.md#L2084)) ·
> §31–33 редактор, авторинг, отладка ([3429](../Platformer/AI_Handbook.md#L3429)) · §37.1 чеклист нового врага
> ([3636](../Platformer/AI_Handbook.md#L3636)).

Сверено с кодом `game/develop` (`b47add295`), 2026-11-24. Пути — от корня репозитория.

Это руководство — путь «от пустого префаба до персонажа, который сам думает». Сначала модель AI Kit (граф, ноды,
blackboard, сенсоры, utility, редактор), потом атомарный слой (`AIAgentInstaller`, значения сущности,
`EntityActuator`), потом разобранный пример на нашем `Zombie.prefab`.

> **Важно о сегодняшнем дне.** В игре на `game/develop` нет ни одного `AICharacter` и ни одного ассета графа
> (`BehaviorGraphAsset`) — ни в сценах, ни в префабах. Граф AI Kit сегодня водит только агента из PlayMode-теста
> `AtomicAgentPlayModeTests`. Пример ниже показывает, **как** поставить мозг-граф на зомби; сегодня зомби думает
> рукописным C# (`ZombieChaseBehaviour`), см. [06_CurrentState.md](06_CurrentState.md).

---

## 1.1. Модель за одну минуту

```
 СЕНСОРЫ ──► BLACKBOARD ──► ГРАФ (мозг → решения → цепочки блоков) ──► НАВИГАЦИЯ ──► АКТУАТОР ──► ТЕЛО
 (видят)      (переменные)    (думает раз в ThinkInterval)            (INavigator)  («геймпад»)   (код игры)
```

- **Персонаж** — компонент `AICharacter` (`Packages/com.eugenem23.ai-kit/Runtime/Core/Agent/AICharacter*.cs`, 13 partial-файлов).
  Разделы инспектора: **Behavior** (граф), **Body** (тело), **Combat** (оружие), **Advanced** (фракция, частота
  решений, сид, ручной шаг) — `Editor/AICharacterEditor.cs`. Кнопка **Open Behavior Graph** открывает граф персонажа.
- **Граф — это вся программа персонажа.** Нарисовано — делается; не нарисовано — не делается. Граф без мозга не
  работает вовсе (проблема `NoBrain`).
- **Тело не знает графа.** Граф пишет намерения в `IAgentActuator` — «виртуальный геймпад» (`Move`, `Face`, `Jump`,
  `Stop`…); тело читает геймпад и двигает персонажа своим кодом. Поэтому один граф водит и 2D-платформерщика, и
  `NavMeshAgent`, и сущность Atomic.
- **Один граф — много агентов.** Граф — описание; всё, что меняется на ходу, лежит в памяти агента
  (`NodeMemory`, `Memory<T>(context)`).

## 1.2. Граф

Состав графа (`Runtime/Core/Graph/`):

| Часть | Что это | Классы |
|---|---|---|
| **Корень** | невидимый; держит сенсоры и плоский список нод | `BehaviorGraph` |
| **Мозг** | один на граф (`Brain`; у отряда — `Squad Brain`). Раз в `ThinkInterval` выбирает решение по приоритету | `CombatBrainTask`, `SquadBrainTask` |
| **Решения** | ноды, подключённые проводом к мозгу; у каждого — приоритет и условие «держится ли» (`Holds`) | наследники `ReasonerTask` (`Nodes/Reasoners/`) |
| **Блоки** | по одной задаче в ноде; цепочка блоков исполняет решение | наследники `AgentTask` (`Nodes/`) |
| **Сенсоры** | фоновые задачи корня: только пишут переменные, ничего не решают | наследники `SensorTask` |

Стрелок всего четыре вида: провод мозга к решению; `Do` — от решения к первому блоку; выход блока по исходу
(`Done` / `Failed` / пронумерованные выходы `Random`); `On Tick` — мгновенная цепочка раз в размышление, пока блок
идёт. **Условий на стрелках нет**: развилка внутри цепочки — блок `Branch` с условием `Compare` / `AND` / `OR`.

Как идёт размышление (`AICharacter.Step(dt)`): кулдауны умений → `Think` (если пришёл срок и мир разрешил) → `Tick`
активных блоков → `Apply` (нажатия уходят в тело). Решения прореживаются, исполнение идёт каждый шаг — движение не
дёргается. Только что взятое решение держится 0,3 с; решение, не сделавшее ничего, отдыхает 0,5 с; посреди удара
мозг не переключается.

**Граф ассетом.** `BehaviorGraphAsset` (*Create → AI Kit → Behavior Graph*; новый граф начинается с мозга) — плоские
записи нод и стрелок по стабильным id `[AIKitNode]`, данные — JSON полей, объявления переменных. `asset.Compile()`
один раз собирает `BehaviorGraph`; у каждого агента свой `BehaviorGraphInstance`.

**Граф кодом.** `BrainGraphBuilder` строит ту же картину, что полотно, и ничего сверх неё:

```csharp
var g = new BrainGraphBuilder();                              // корень и мозг
g.BrainTask.Target = "Target";                                // провод: цель мозга — переменная Target
g.Variable("Target", VariableType.Transform);

AgentState claw = g.Decision(new UseAnyAbilityReasoner(clawAsset), 1, "Claw");   // приоритет 1 — важнее
g.Chain(claw, new UseAbilityTask(), new WaitTask(0.2f));      // Do → Use Ability → Wait
AgentState chase = g.Decision(new ChaseReasoner(), 2, "Chase");
g.Chain(chase, new ChaseTask { StopDistance = 1.2f });

character.SetGraph(g.Build());
```

Это дословно граф из `Packages/com.eugenem23.ai-kit/Tests/AtomicPlayMode/AtomicAgentPlayModeTests.cs` (`ChaseAndClaw`).

## 1.3. Ноды

Меню нод строится только из атрибута `[AIKitNode("Путь/В/Меню", "Категория", "стабильный.id")]` — редактор править
не нужно. Id — навсегда: по нему ассет находит класс. Полный список — `grep -r "\[AIKitNode(" Packages/com.eugenem23.ai-kit`.

| Группа меню | Примеры нод (имя в меню) |
|---|---|
| `AI/Brain` | `Brain`, `Squad Brain` |
| `AI/Decisions/Combat` | `Attack`, `Charge`, `Kite`, `Notice`, `Watch`, `Use Ability`, `Use Any Ability`, `Switch Weapon` |
| `AI/Decisions/Movement` | `Chase`, `Circle`, `Climb`, `Flank`, `Patrol` |
| `AI/Decisions/Reactions` | `Got Hit`, `Health Low`, `Target Attacks`, `Target Opens Up`, `Enters Zone` |
| `AI/Decisions/Life`, `Squad`, `Objects` | `Daily Routine`, `Sleep`; `Advance`, `Surround`, `Hold Line`…; `Search For` |
| `AI/Decisions/Start` | `Start` — линия, которая выполняется один раз |
| `AI/Actions/Movement` | `Chase`, `Move To`, `Patrol`, `Patrol Area`, `Kite`, `Flank`, `Dash`, `Climb To`, `Stand`, `Turn To Target` |
| `AI/Actions/Combat` | `Attack`, `Use Ability`, `Take Attack Slot`, `Release Attack Slot`, `Block`, `Charge`, `Call For Help` |
| `AI/Actions/Objects`, `Life`, `Squad` | `Find`, `What`, `Interact`, `Drop`; `Perform`, `Chat`, `Go Inside`; `Form Ring`, `Keep Formation`… |
| `AI/Senses` | `Detection`, `Radius`, `Radius (Line Of Sight)`, `Cone`, `Zone`, `Calls For Help`, `Hit By`, `Senses`, `Squad Sight`, `Time Of Day` |
| `Graph/Flow`, `Conditions`, `Variables`, `Data`, `Debug` | `Branch`, `Random`, `Wait`; `Compare`, `AND`, `OR`; `Set`, `Add`, `Set Flag`…; `Get`, `Is`, `Try Get Component`; `Debug Log` |

**Своя нода** — наследник `AgentTask` (блок) или `ReasonerTask` (решение) с `[Serializable]` и `[AIKitNode]`,
публичные поля — данные (`BlackboardValue<T>` для чисел, которые может дать переменная), конструктор без параметров.
Всё, что меняется на ходу, — в `Memory<T>(context)`, **не в полях**: граф общий для всех агентов.
Переименовали поле — `[FormerlySerializedAs]`.

## 1.4. Blackboard

`Runtime/Core/Blackboard/`: `Blackboard` — типизированные слоты по int-id (`Blackboard.NameToId` — общий на процесс),
ревизии и события изменения. Типы переменных графа (`VariableType`): `Bool`, `Int`, `Float`, `Double`, `String`,
`Vector3`, `Transform`. Переменную объявляет ассет графа; `Transform` ассет хранить не может — каждый персонаж
привязывает свой.

- Настройка ноды — `BlackboardValue<T>`: в инспекторе переключатель `$` — «число» или «переменная доски».
- Области (`BlackboardOf(scope)`): у агента своя доска, у мира — глобальная (`AIWorld`).
- **В нашем проекте игра не пишет в доску напрямую.** Факты игры идут через значения сущности и мост `Bind<T>`
  (раздел 1.8).

## 1.5. Сенсоры и восприятие

- Сенсор **только видит**: пишет переменную (`StoreIn`) — что с ней делать, решает мозг приоритетами.
- `Detection` и его формы (`Radius`, `Cone`, `Zone`, `Calls For Help`) — простые сенсоры по тегу.
- `Senses` — полное восприятие (`AgentPerception`, `Runtime/Core/Perception/`) с профилем-ассетом
  (*Create → AI Kit → Perception Profile*): конусы в рамке тела, внимание, лестница тревоги
  `Idle → Suspicious → Aware → Searching`, память, точки поиска.
- Откуда восприятие берёт кандидатов — проба `ITargetScanner`. Без физики: `ListTargetScanner`; на сущностях
  Atomic — `EntityTargetScanner` (раздел 1.8); у нас для танка игрока — `PlayerTankScanner`
  (`Assets/Game/Scripts/Features/AI/Common/PlayerTankScanner.cs`). Линия видимости — `ISightProbe`
  (единственный путь к физике).

## 1.6. Utility

`Runtime/Core/Utility/` и `Runtime/Core/Combat/`:

- `ResponseCurve` — кривая отклика (`Linear`, `Polynomial`, `Logistic`, `Logit`, `Normal`, `Sine`, …), график в
  инспекторе.
- `Consideration` — ось оценки (вход → кривая); ось без данных — **вето**, а не ноль.
- `UtilityMath` / `UtilityScore` — свёртка осей (произведение с компенсацией — среднее геометрическое).
- `ISelectionStrategy` — `Max`, `Random`, `RandomWeighted`, `TopRandom` (по умолчанию `TopRandomSelection(2)`:
  всегда брать максимум — делать бой предсказуемым).
- Где работает: выбор умения (`AgentAbilities.Select`) в решениях `Use Ability` / `Use Any Ability`. Умение — ассет
  `AbilityAsset` (*Create → AI Kit → Ability*) из частей: условия (`RangeCondition`, `CooldownCondition`), доставка
  (`StrikeDelivery`), эффект (`DamageEffect`), тайминг (`AbilityTiming`). Оружие — `WeaponAsset`
  (*Create → AI Kit → Weapon*).

## 1.7. Редактор

| Что | Где |
|---|---|
| Окно графа | *Window → AI Kit → Behavior Graph* (`Editor/Graph/BehaviorGraphWindow.cs`): полотно на `GraphView`, меню нод с поиском (пробел, ПКМ, протянуть провод в пустоту), панель Blackboard, вкладка *Issues*; в Play — подсветка пути, причины решений, живая доска, точки останова |
| Переменные | *Window → AI Kit → Variables* |
| Читы | *Window → AI Kit → Cheats*; в коде — `AICheats.Execute("ai.trace on")`, `"ai.freeze on"` |
| Визард персонажа | *GameObject → AI Kit → Setup Agent* (ставит `AI Character`, при отсутствии тела — `Simple Body`) |
| Проверки | *Tools → AI Kit → Validate All* (персонажи сцены и префабов), *Tools → AI Kit → Upgrade All Graphs* |
| Отладка в сцене | `AgentDebugComponent` (`ShowPerception`, `ShowCombat`, `ShowNavigation`), трасса решений `AICharacter.IsTracing` |

> README модуля местами называет визард *Tools → AI Kit → Setup Agent* — в коде пункт меню
> `GameObject/AI Kit/Setup Agent` (`Packages/com.eugenem23.ai-kit/Editor`).

## 1.8. Атомарный слой: агент = сущность

Сборка `AIKit.Atomic` (`Packages/com.eugenem23.ai-kit/Adapters/Atomic`, пространство имён `AIKit.Entities`). Подробно —
[02_Atomic.md](02_Atomic.md); здесь — то, что нужно для сборки персонажа.

```mermaid
flowchart LR
  subgraph Level["Сущность уровня [LevelAI]"]
    W["AIWorldInstaller.Install<br/>AIWorld + AIAgentList"] --> WB["AIWorldBehaviour<br/>IEntityTick"]
  end
  subgraph Agent["Сущность персонажа (MonoEntity)"]
    C["AICharacter<br/>граф, доска, Body = EntityBody"]
    I["AIAgentInstaller"] --> B["AIAgentBehaviour<br/>IAIAgent"]
    B -- "Step: PushInputs → Character.Step" --> C
    C -- "EntityActuator.Apply" --> M[("AgentMove / AgentFace")]
    M --> Walk["поведения ходьбы игры"]
    V[("значения игры")] -- "Bind&lt;T&gt;" --> B
    B --> O[("AgentDecision / AgentTarget")]
  end
  WB -- "world.BeginStep, agent.Step" --> B
```

Ключи (`AIAgentAPI.cs`, `[EntityExtensionsAPI]`, расширения генерирует Atomic):

| Ключ | Тип | Кто пишет | Кто читает |
|---|---|---|---|
| `AIAgent` (тег) | — | инсталлер | поиск агентов |
| `AgentCharacter` | `AICharacter` | инсталлер | игра, отладка |
| `AgentMove`, `AgentFace` | `IReactiveVariable<Vector3>` | `EntityActuator` (только при изменении) | ходьба игры |
| `AgentSpeed` | `IValue<float>` | игра (необязательно) | планирование пути |
| `AgentDecision` | `IReactiveVariable<string>` | `AIAgentBehaviour` при смене состояния | вид, звук, HUD |
| `AgentTarget` | `IReactiveVariable<Transform>` | `AIAgentBehaviour` после шага | вид, HUD, гизмо |
| `AgentThinkRequest` | `IRequest` | игра: «подумай сейчас» | агент, в начале шага |
| `AgentHitRequest` | `IRequest<HitInfo>` | игра: урон дошёл до агента | агент: `TakeHit` |
| `AIHitTaken` | `IEvent<HitInfo>` | `EntityHitReceiver`: удар контента AI Kit | игра → свой урон |
| `AIWorldOwner` (тег), `WorldAgentList` | `AIAgentList` | `AIWorldInstaller` | агенты при `Init` |

Порядок жизни агента (`AIAgentBehaviour`):

1. `Init`: берёт значения сущности один раз; ищет мир (поле `World` инсталлера или первая сущность с тегом
   `AIWorldOwner` в `EntityRegistry`); ставит `AICharacter.Simulation = Manual`; привязывает `EntityBody` к сущности;
   входит в `AIAgentList` мира.
2. Каждый шаг мира: `PushInputs` (переменные из `Bind<T>` — только изменившиеся; `AgentThinkRequest.Consume()` →
   `RequestThink()`; `AgentHitRequest.Consume()` → `TakeHit()`), затем `AICharacter.Step(dt)`, затем `AgentTarget`.
3. Мира нет — агента шагает фиксированный тик его сущности (`IEntityFixedTick`).
4. `Dispose` (смерть, пул): выходит из мира, обрывает умения, останавливает тело.

## 1.9. Пример: мозг-граф для `Zombie.prefab`

Что есть на префабе сегодня: `Assets/Game/Prefabs/Characters/Zombie.prefab` — вариант `Regax.prefab`. От основы:
`MonoEntity`, `EnemyCharacterCoreInstaller` (`Assets/Game/Scripts/Features/Character/EnemyCharacter/`: здоровье,
ходьба `WalkingUseCase.AddWalking` → `MoveDirection`, `RotateDirection`, `MoveSpeed`; оружие в руке),
`CharacterAnimInstaller`, `CharacterVfxInstaller`, `VoxelBloodInstaller`, `CharacterVoxelGibsInstaller`, Animator.
Вариант добавляет `ZombieChaseInstaller` (рукописный мозг) и `KnockdownInstaller`, меняет модель, контроллер
аниматора и материал. В сцены префаб не поставлен: его спавнит кнопка «Зомби ×5 перед танком» панели отладки. Уровень даёт сущность `[LevelAI]` (`LevelAIInstaller`): сетку навигации, мир AI Kit
(`AIWorldInstaller.Install`), танк игрока (`PlayerVehicle`).

Как поставить граф вместо рукописного мозга (тот же порядок, что в `AtomicAgentPlayModeTests`):

**Шаг 1. Граф.** *Create → AI Kit → Behavior Graph* → окно графа. От мозга: переменная `Target` (`Transform`) —
провод `Target` мозга; решение `Use Any Ability` (приоритет 1) → `Use Ability` → `Wait 0.2`; решение `Chase`
(приоритет 2) → блок `Chase` (`StopDistance` ≈ 1,2 м). Вкладка *Issues* — пустая.

**Шаг 2. Умение укуса.** *Create → AI Kit → Ability* «Bite»: `RangeCondition` 0–1,5 м, `CooldownCondition`,
`StrikeDelivery`, `DamageEffect`. Удар контента AI Kit попадает в `IHitReceiver` цели. На цели-сущности это
либо `EntityHitReceiver` модуля (удар → событие `AIHitTaken`, игра слушает и наносит свой урон), либо
`AtomicHitReceiver` игры (`Features/AI/Common`: удар → сразу `DamageUseCase.TakeDamage`). Альтернатива ассету —
раннер игры `RegaxBiteRunner` (`ITickedAbilityRunner`): стреляет оружием в руке, как сегодня.
`AtomicHitReceiver` и `PlayerTankScanner` остались от элитного Regax и сегодня нигде не подключены.

**Шаг 3. Персонаж на префабе** (порядок компонентов важен — инсталлер агента после инсталлеров ходьбы):

```
Zombie.prefab (MonoEntity)
├── EnemyCharacterCoreInstaller   ходьба, здоровье, оружие       — как сейчас
├── AICharacter                   Behavior: граф; Body: Entity Body (Radius 0.5, Speed = скорость префаба)
├── ZombieAgentInstaller (игра)   кладёт ходьбу под ключи агента — см. ниже
└── AIAgentInstaller (модуль)     агент, мир, входы/выходы, гизмо
```

Ходьба у зомби уже есть — её переменные кладутся **под ключи агента** (один объект под двумя ключами), и тогда
`EntityActuator` пишет прямо в `MoveDirection` / `RotateDirection`:

```csharp
// Game.AIKit.Adapters — инсталлер игры, стоит перед AIAgentInstaller
public sealed class ZombieAgentInstaller : MonoEntityInstaller
{
    public override void Install(IEntity entity)
    {
        entity.AddAgentMove(entity.GetMoveDirection());
        entity.AddAgentFace(entity.GetRotateDirection());
        entity.AddAgentSpeed(entity.GetMoveSpeed());   // IReactiveVariable<float> — это IValue<float>
    }
}
```

`AIAgentInstaller.Install` видит, что `AgentMove` / `AgentFace` уже есть, и не создаёт новые (`if (!entity.HasAgentMove())`).

**Шаг 4. Цель — через сущность.** Цель зомби — танк игрока. Игра кладёт её в значение и привязывает к переменной
графа, а не пишет в доску:

```csharp
var target = new ReactiveVariable<Transform>(level.GetPlayerVehicle().Transform);
installer.Behaviour.Bind(target, "Target");   // копируется в доску перед шагом, в котором изменилось
```

Либо сенсор `Senses` со сканером `PlayerTankScanner` — тогда цель находит граф.

**Шаг 5. Что остаётся телом.** Мотор `EliteMotor` (не ходить сквозь стены сетки и корпус танка, держать дистанцию
между телами, ставить на высоту сетки), путь по сетке `VoxelGridNavigator`, кольцо мест у корпуса `ZombieRing` —
код игры. Граф решает «гнаться / занять место / кусать», тело — «как».

**Шаг 6. Проверка.** Play (в любой сцене: `LevelAI.Ensure()` создаёт `[LevelAI]`, если его нет; но
`AIAgentBehaviour` ищет мир только в `Init`: если `[LevelAI]` ещё нет, агент шагает сам, фиксированным тиком своей
сущности, без бюджета решений мира), «Зомби ×5 перед танком»: в окне графа подсвечивается `Chase`, затем `Claw`/`Bite`;
`entity.GetAgentDecision()` меняется; гизмо `AIAgentGizmos` рисует линию к цели и направление ходьбы.
Эталон проверки — `AtomicAgentPlayModeTests.AnAtomicAgent_ChasesTheTarget_AndClawsIt`: агент догоняет цель, бьёт её,
показывает `Chase`/`Claw` в `AgentDecision`, уходит из мира при уничтожении.

> Этот перевод — шаг 5 плана [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) (**в работе**, команда `aikit-all`).
> Там же — новые актуаторы для танков и боссов (`IVehicleActuator`, `IAimActuator`, `IFireActuator`, `IGoalActuator`)
> и агент без `MonoBehaviour` (`AgentCore`). Их на `game/develop` ещё нет.

## 1.10. Правила для своего кода

Из `AIKit_Atomic.md` §4, `Docs/Rules/Performance.md` и разбора курса:

- значения сущности берутся в `Init`, не в тике; подписки снимаются в `Dispose` (пул);
- никаких лямбд-поведений в инсталлерах — только именованные поведения;
- никаких синглтонов из поведений: мир — у сущности уровня (`LevelAI.Ensure()` — только в `Init`);
- реактивные значения пишутся только при изменении (их слушает аниматор);
- шаг агента без мусора (`TruthTests.Step_TraceOff_AllocatesNothing`);
- игра не пишет в blackboard графа напрямую — только `Bind<T>`;
- агента шагает ровно один владелец: мир (`Manual`) или сам себя (`FixedUpdate`).
