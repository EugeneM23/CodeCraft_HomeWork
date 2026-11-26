# Этап 4 — ИИ врагов: машина состояний

**Статус:** шаги 0–15 выполнены, всё покрыто тестами; шаг 16 — тюнинг вместе с пользователем в
`Sandbox_Enemies.unity`. План — [Stage4_EnemyAI_Plan.md](Stage4_EnemyAI_Plan.md). Ветка `feature/enemy-ai`.

### Итог этапа

- **0.** Ветка `feature/enemy-ai` от `feature/service-locator`; базовый прогон: EditMode 196, PlayMode 239 (+4 inconclusive).
- **1.** `Player` → `Character` (GUID скрипта сохранён, префаб не пересохранялся — ссылки по GUID).
- **2.** `StateMachine<TId>` + `IState` в `Core/StateMachine`.
- **3.** `Enemy.prefab` (вариант, `PlayerInputController` удалён как override), `EnemyMovementConfig` (бег 14, перекат 30,
  выход из переката 14), `EnemyAIConfig`, матрица `Enemy`×`Character`/`Enemy`×`Enemy` выключена, `EnemyCommands`,
  `EnemyAIContext`, `EnemyAIController`, `SpawnEnemy` и копия конфига ИИ в стенде.
- **4.** `PathSensorComponent` + Patrol. **5.** `TargetSensorComponent`. **6.** Notice, Chase, Search, `EnemyNavigator`.
- **7.** Навигация по платформам, второй прыжок, спрыгивание, «сдаться» и `GiveUpCooldown`.
- **8.** `AttackChooser`, `AttackSlotsComponent` (в базовом `Player.prefab`). **9.** Attack: замах со вспышкой, комбо,
  пауза, кулдаун; ожидание без жетона. **10.** CrouchSlash, AirSlash, Smash. **11.** Retreat. **12.** Flee.
- **13.** Гизмо при выделении. **14.** `Sandbox_Enemies.unity` в Build Settings. **15.** Эта документация, `CLAUDE.md`, гайд.

Тесты после этапа: EditMode 250 (+54), PlayMode 334 (+95), падений нет.

**Расхождения с планом, найденные при реализации:**
- `SearchTests.Search_EndsAfterMemoryTime`: за погоню и 0.3 с поиска враг успевает пробежать дальше, чем было
  рассчитано (7.3 при цели на 8). Цель отодвинута на 12, проверяется недоход до последнего известного места, а не
  абсолютный `x`.
- Бегство (шаг 12) реализовано без отдельного красного прогона на заглушках: тесты и код записаны одним шагом.
- `EditorBuildSettings` не записались на диск сами — понадобилось *File → Save Project* (отдельный коммит).

Архитектура — по [CompositionGuide.md](CompositionGuide.md): ИИ — контроллер на `Controllers`, механики — те же
компоненты, что у игрока. Всё по TDD, тесты на реальных префабах в `CharacterTestRig`.

## 1. Цель и критерий готовности

Враг — наш персонаж, перекрашенный в красный, с ИИ вместо ввода. Машина состояний решает: патрулировать, заметить
игрока, преследовать (в том числе прыжками по платформам), выбрать атаку, отойти после серии, искать потерянного
игрока, бежать (заготовка под «мало HP»). Всё базово, но так, чтобы дальше наращивать без переписывания.

**Этап готов, когда:** в `Sandbox_Enemies.unity` группа из 3 врагов патрулирует, замечает игрока, преследует его
по площадкам и платформам, бьёт по очереди (не больше `MaxAttackers` одновременно) с читаемым замахом, отходит
после серий, теряет игрока за стеной и ищет его; все тесты зелёные.

**Решения брейншторма:**

| Вопрос | Решение |
|---|---|
| Модуль или игровой код | **Игровой код** (сборка `Game`), отдельного модуля нет; ядро FSM — в `Core/` |
| Урон и здоровье | **Не в этом этапе.** Удары «вхолостую», как сейчас у игрока; урон — отдельным этапом |
| Сущность врага | **Prefab Variant** `Enemy.prefab` от `Player.prefab`; оркестратор `Player` → **`Character`** |
| Конфиг движения | **Свой** `EnemyMovementConfig.asset` — копия игрока, стартово медленнее |
| Способности ИИ | бег, наземное комбо, **прыжок, дэш, AirSlash, CrouchSlash, смэш**; стены, край, лестницы — нет |
| Патруль | **до края/стены и обратно** |
| Преследование | **прыгает за игроком** по простым правилам, без поиска пути |
| Восприятие | **радиус + направление взгляда + луч сквозь `Ground`**, память о последнем месте |
| Выбор атаки | **условия + веса + кулдауны + антиповтор**, `System.Random` с сидом |
| Отступление | **отскок после серии** + **заготовка Flee** под «мало HP» (триггер подключим на этапе урона) |
| Несколько врагов | **жетоны атаки**: одновременно бьют не больше `MaxAttackers` |
| Столкновения тел | **сквозь**: `Enemy`×`Character` и `Enemy`×`Enemy` не сталкиваются |
| Честность | **реакция ~0.3 с + замах ~0.3 с** со вспышкой спрайта, пауза после удара |
| Сцена | **новая `Sandbox_Enemies.unity`**, в Build Settings |
| Типы врагов | **один конфиг** («мечник»); новые типы — новые ассеты конфига |
| Отладка | **гизмо при выделении** + подпись состояния (только редактор) |
| Основа FSM | **своя FSM на классах** (а не enum+switch, UnityHFSM, Unity Behavior, деревья поведения) |

**Вне этапа:** урон, хитбоксы, здоровье, смерть, оглушение (Hurt/Dead — будущие any-переходы); уклон от удара
игрока; стены/край/лестницы у ИИ; граф навигации и поиск пути; слух; дальнобойные враги; свои клипы врагов.

## 2. Размещение

Всё в сборке `Game`, namespace `Gameplay`. Новых asmdef нет.

```
Assets/Game/
├── Scripts/
│   ├── Core/StateMachine/
│   │   ├── IState.cs                    Enter / Tick(dt) / Exit
│   │   └── StateMachine.cs              StateMachine<TId>: состояния по enum-ключу, переходы, any-переходы
│   └── Character/
│       ├── Character.cs                 оркестратор игрока и врага (было Player.cs)
│       ├── Controllers/
│       │   ├── PlayerInputController.cs
│       │   └── EnemyAI/
│       │       ├── EnemyAIController.cs  на Enemy/Controllers: строит FSM, тикает, применяет команды
│       │       ├── EnemyAIContext.cs     общее для состояний: ссылки, конфиги, команды, рандом, таймеры
│       │       ├── EnemyCommands.cs      «виртуальный геймпад» ИИ
│       │       ├── EnemyState.cs         enum: Patrol, Notice, Chase, Attack, Retreat, Search, Flee
│       │       ├── EnemyNavigator.cs     правила пути к точке (раздел 8), общие для Chase и Search
│       │       ├── AttackChooser.cs      выбор атаки: условия, веса, кулдауны, антиповтор; enum EnemyAttack
│       │       └── States/               PatrolState, NoticeState, ChaseState, AttackState (исполнение и
│       │                                 условия атак), RetreatState, SearchState, FleeState
│       └── Components/
│           ├── AI/
│           │   ├── EnemyAIConfig.cs          ScriptableObject со всеми числами ИИ (как CharacterMovementConfig в Movement/)
│           │   ├── TargetSensorComponent.cs  зрение и память о цели
│           │   └── PathSensorComponent.cs    что впереди: край, стена, препятствие, яма, союзник
│           ├── Combat/AttackSlotsComponent.cs жетоны атаки на цели
│           └── Visual/SpriteFlashComponent.cs вспышка цвета спрайта
├── Configs/
│   ├── EnemyMovementConfig.asset        CharacterMovementConfig врага
│   └── EnemyAIConfig.asset              EnemyAIConfig «мечника»
├── Prefabs/Characters/Enemy.prefab      Prefab Variant от Player.prefab
├── Scenes/Sandbox_Enemies.unity
└── Tests/
    ├── EditMode/                        StateMachineTests, AttackChooserTests, EnemyAIConfigTests
    └── PlayMode/                        Enemy*Tests (по состояниям), стенд — SpawnEnemy
```

Ядро FSM лежит в `Core/`, как `AndCondition`: это общий инструмент, не механика персонажа.

## 3. Враг как сущность

**Переименование.** `Player.cs` → `Character.cs` через `AssetDatabase.RenameAsset` (GUID скрипта сохраняется,
ссылки в префабе не рвутся), класс `Player` → `Character`, тесты правятся. `Player.prefab` остаётся `Player.prefab`.
Отдельный шаг, отдельный коммит.

**`Enemy.prefab` — Prefab Variant `Player.prefab`:**

| Что | Значение у врага |
|---|---|
| Слой корня | `Enemy` (8) |
| `Visual` → `SpriteRenderer.color` | красный (стартово `(1, 0.35, 0.35)`) |
| `Controllers` | `PlayerInputController` убран, добавлен `EnemyAIController` |
| `Components` | + `TargetSensorComponent`, `PathSensorComponent`, `SpriteFlashComponent` |
| `WallComponent`, `LedgeComponent`, `LadderComponent` | выключены (`enabled = false`) — иначе враг сам хватается за край и скользит по стенам |
| Конфиг движения (`Character`, мотор) | `EnemyMovementConfig.asset` |
| `CharacterEffectsComponent` | `_impulseSource` не назначен — камеру враг не трясёт (пыль, волна, след остаются; `Shake` к пустому источнику безопасен) |

`AttackSlotsComponent` добавляется в **базовый** `Player.prefab` — он есть у каждого `Character`, `Character`
отдаёт его свойством `AttackSlots`.

**Слои и матрица столкновений** (`Physics2D`): выключить пары `Enemy`×`Character` и `Enemy`×`Enemy`. `GroundMask`
(Ground, Interactible, Platform) персонажей не включает — стоять друг на друге никто не будет.

**`EnemyMovementConfig.asset`** — копия `PlayerMovementConfig` (`AssetDatabase.CopyAsset`), стартово:
`MaxRunSpeed` 14 вместо 20 — от врага можно уйти; `RollSpeed` 30 вместо 38 — перекат (~10.5 ед) короче дальности
зрения, иначе дэш-сближение не срабатывает; `DashExitSpeed` 14 вместо 20 — выход из переката не быстрее бега, иначе
бег уходит в накат (`CoastDecelerationTime`) и враг проезжает мимо цели. Остальное как у игрока, тюнинг — вместе.

## 4. Ядро FSM (`Core/StateMachine`)

```csharp
public interface IState
{
    void Enter();
    void Tick(float dt);
    void Exit();
}

public sealed class StateMachine<TId> : IState where TId : struct, Enum
{
    public event Action<TId, TId> OnStateChanged;          // (from, to)

    public TId Current { get; }
    public float TimeInState { get; }

    public void Add(TId id, IState state);
    public void AddTransition(TId from, TId to, Func<bool> condition);
    public void AddAnyTransition(TId to, Func<bool> condition);
    public void SetInitial(TId id);

    public void Enter();                // вход в начальное состояние
    public void Tick(float dt);
    public void Exit();                 // выход из текущего
}
```

**Правила `Tick(dt)`:**
1. Сначала any-переходы в порядке добавления (переход в текущее состояние пропускается), затем переходы из
   текущего — в порядке добавления. Срабатывает первый с `true`. **Не больше одного перехода за тик.**
2. Переход: `Exit` старого → `Current` = новое, `TimeInState` = 0 → `Enter` нового → `OnStateChanged`.
3. Затем `Tick(dt)` текущего (уже нового) состояния, `TimeInState += dt`.

Машина сама реализует `IState` — её можно положить состоянием в другую машину (HFSM), когда плоских состояний
станет больше ~8 (например, подмашина `Combat`). Время — только через `dt`, никакого `Time.time`.

## 5. Контроллер и команды

**Поток за один физический шаг** (по `DefaultExecutionOrder`):

| Порядок | Кто | Что |
|---|---|---|
| −200 | платформы | двигаются |
| −100 | `CharacterMotorComponent` | проба земли, стен, потолка |
| −60 | `TargetSensorComponent` | «вижу цель», последнее известное место |
| −50 | `EnemyAIController` | `AttackChooser.Tick`, `StateMachine.Tick` → состояние пишет намерения в `EnemyCommands` → `Apply` |
| 0…20 | механики | бег, прыжок, дэш, атака, смэш — уже с командами ИИ |

**`EnemyCommands`** — «виртуальный геймпад», ИИ «нажимает кнопки» и ничего не делает в обход компонентов:

| Команда | Применение (как в `PlayerInputController`) |
|---|---|
| `SetMove(float x)` | `Run.SetInput(x)`; держится до следующего вызова |
| `Face(int dir)` | `Run.SetFacing(dir)` — развернуться стоя (применяется после `SetInput`) |
| `SetCrouch(bool)` | `Crouch.SetCrouchInput` |
| `PressJump(float holdTime)` | `Character.PressJump()` сейчас, `Character.ReleaseJump()` через `holdTime` (переменная высота; `holdTime ≥ TimeToApex` — полный прыжок) |
| `DropThrough()` | `Jump.SetFastFall(true)` + `Character.PressJump()` + `Character.ReleaseJump()` на шаг — спрыгнуть с односторонней платформы |
| `PressAttack()` | `Attack.Press()` |
| `PressDash(int dir)` | `Dash.TryDash(dir)` |
| `PressSmash()` | `Smash.TrySmash()` |

Нажатия одноразовые — сбрасываются после `Apply`. В `OnDisable` контроллер обнуляет ввод (как
`PlayerInputController`), отдаёт жетон атаки и выходит из FSM.

**`EnemyAIController`** (на `Enemy/Controllers`, `[DefaultExecutionOrder(-50)]`):
- `[SerializeField]`: `EnemyAIConfig`, сенсоры, `SpriteFlashComponent`, компоненты движения и атаки своей сущности.
- В `Awake` собирает `EnemyAIContext`, состояния, переходы, `AttackChooser`.
- Наружу: `EnemyState State`, `event Action<EnemyState, EnemyState> OnStateChanged`, `SetSeed(int)`,
  `AddFleeTrigger(Func<bool>)` / `RemoveFleeTrigger`, `Character`, `Config`, `Commands`, `AttackState Attack`.
- `IsThinking` (по умолчанию `true`): `false` — мозг на паузе, состояния не тикают, текущие команды продолжают
  применяться (катсцены, отладка, тесты, которые подают команды сами).
- Рандом — свой `System.Random`: сид из конфига (`0` — случайный при старте), тесты зовут `SetSeed`.

## 6. Восприятие (`TargetSensorComponent`)

- **Цель** — ближайший `Character` на `TargetMask` (слой `Character`) в радиусе `LoseRange`; сам враг на слое `Enemy`.
- **Видит**, если: дистанция ≤ `SightRange` спереди (по `Run.FacingDirection`) или ≤ `SightRangeBehind` сзади,
  и `Physics2D.Linecast` от глаз (`EyeHeight`) до центра цели не задевает `SightBlockMask` (`Ground`).
  Односторонние платформы тонкие — сквозь них видно (попадания по ним пропускаются).
- **Гистерезис:** уже видимую цель враг держит до `LoseRange` (больше `SightRange`) независимо от взгляда, пока луч
  свободен. Заметить и потерять — разные пороги, на границе не дрожит.
- **Память:** `LastKnownPosition` и `TimeSinceSeen` обновляются, пока цель видна.
- Наружу: `Character Target`, `bool CanSee`, `Vector2 LastKnownPosition`, `float TimeSinceSeen`, `Vector2 TargetOffset`.

## 7. Путь и навигация (`PathSensorComponent`)

Запросы по требованию (без своего `FixedUpdate`), формой и лучами от корня сущности:

| Запрос | Смысл |
|---|---|
| `IsEdgeAhead(dir)` | в `EdgeProbeAhead` перед передней ногой нет земли в пределах `EdgeDropHeight` вниз |
| `IsWallAhead(dir)` | `motor.IsBlocked(dir, WallProbeDistance)` и препятствие выше `MaxStepHeight` (ступеньку бег берёт сам) |
| `ObstacleHeight(dir)` | высота верха препятствия впереди над ногами (луч сверху вниз над ним) |
| `TryFindLanding(dir, maxDistance, maxHeight, out distance, out height)` | ближайшая земля за ямой (лучи вниз шагом `GapProbeStep`) |
| `GroundAheadLength(dir, max)` | сколько земли впереди без края — хватит ли на перекат |
| `IsAllyAhead(dir, distance)` | другой враг (`AllyMask`, не сам) впереди ближе `distance` |

**Пределы прыжка** берутся из `EnemyMovementConfig`, с запасом из `EnemyAIConfig` (считает `EnemyAIContext`):
- высота: `JumpHeight · (1 + AirJumps · AirJumpHeightMultiplier) · JumpHeightMargin` (одиночный — без второго слагаемого);
- дальность: `MaxRunSpeed · (TimeToApex + √(2·JumpHeight / (Gravity·FallGravityMultiplier))) · JumpReachMargin` —
  подъём до апекса плюс падение с гравитацией падения.

## 8. Состояния и переходы

| Состояние | Что делает | Переходы |
|---|---|---|
| **Patrol** (старт) | идёт на `PatrolInput` (доля бега); у края или стены — стоп на `EdgePause`, разворот (кулдаун `TurnCooldown`) | → Notice: `CanSee` и (нет `GiveUp` или цель ближе `CloseAlertRange`) |
| **Notice** | стоп, разворот к цели, ждёт `NoticeTime` | → Chase: `TimeInState ≥ NoticeTime` и `CanSee`; → Patrol: `TimeInState ≥ NoticeTime`, а цели не видно |
| **Chase** | бег к цели по правилам навигации (ниже); без свободного жетона — держит `WaitDistance` | → Attack: есть атака (`AttackChooser`), свободен жетон, прошёл `AttackCooldown`; → Search: `!CanSee`; → Patrol: сдался (недостижимо) |
| **Attack** | замах → удар → пауза (раздел 9); прерывается только Flee | → Retreat: закончил и выпал `RetreatChance`; → Chase: закончил |
| **Retreat** | от цели `RetreatTime` (развернувшись по ходу движения), с шансом — перекатом; с края не падает, в стену не упирается | → Chase: время вышло или путь закрыт |
| **Search** | к `LastKnownPosition` (те же правила пути), там оглядывается `SearchLookTime`; всего не дольше `MemoryTime` | → Notice: `CanSee`; → Patrol: время вышло |
| **Flee** (any) | от цели до края или стены, стоит там | вход: сработал любой триггер `AddFleeTrigger`; выход: ни одного → Chase (`CanSee`) или Patrol |

Chase → Search ждёт `MinStateTime` в состоянии — против дрожи (заметить и потерять уже разведены радиусами).

**Правила Chase** (до навигации):
- атака возможна прямо сейчас — стоп лицом к цели: переход в Attack сработает на следующем тике (нужно в первый
  тик Chase, когда переходы этого тика уже проверены);
- жетона нет и цель ближе `WaitDistance − AllySpacing` (на том же уровне) — отойти (развернувшись по ходу движения), если сзади не
  край и не стена;
- иначе `EnemyNavigator.MoveTo(цель, стоп-дистанция, можно ли дэш)`: стоп — `ChaseStopDistance` со свободным
  жетоном и `WaitDistance` без него, дэш — только со свободным жетоном.

**Правила навигации `EnemyNavigator`** (в порядке приоритета, `dir` — к точке; в воздухе — только руление к `x`
точки и второй прыжок, если падает ниже запланированной высоты):
1. `|dx| ≤` стоп-дистанции: стоп лицом к точке; на том же уровне — `Arrived`; точка выше и достижима — прыжок
   вверх; ниже и под ногами односторонняя платформа — спрыгнуть сквозь неё; ниже и впереди край — шагнуть с него;
   иначе `Blocked`.
2. `IsAllyAhead(dir, AllySpacing)` — стоп (`Waiting`): союзник впереди по определению ближе к цели.
3. Стена впереди: `ObstacleHeight ≤` высоты прыжка — прыжок с нужным удержанием; выше — стоп.
4. Край впереди:
   - цель ниже (`dy < −MaxStepHeight`) — шагнуть с края;
   - за ямой земля, `GapWidth ≤` дальности прыжка — прыжок с края;
   - иначе стоп у края.
5. Цель выше (`dy > MaxStepHeight`), стоит на земле, `|dx| ≤ JumpTriggerDistance`, высота достижима — прыжок
   на полном удержании; в воздухе рулит к `x` цели; падает ниже уровня цели и есть воздушный прыжок — второй прыжок.
6. Цель ниже, враг стоит на односторонней платформе, `|dx| ≤ DropAlign` — `DropThrough()`.
7. Дэш разрешён, цель на том же уровне, `RollSpeed · RollDuration +` стоп-дистанция `≤ |dx| ≤ DashMaxDistance`
   (перекат не проносит мимо цели), впереди хватает земли на перекат, прошёл `DashUseCooldown`, выпал `DashChance`
   — дэш к цели. Бросок `DashChance` — не чаще раза в `DashUseCooldown`, иначе при шансе < 1 дэш выпадет почти сразу.
8. Иначе — бег к цели (`SetMove(dir)`).

**Недостижимо:** если `UnreachableTimeout` секунд дистанция до цели не уменьшилась больше чем на `ProgressEpsilon`
(а навигатор не `Arrived` и не `Waiting`), враг сдаётся → Patrol и на `GiveUpCooldown` игнорирует цель, пока та не
подойдёт ближе `CloseAlertRange`. Сюда же попадает цель, которая убегает быстрее врага, — он «теряет интерес».

## 9. Бой

**`AttackChooser`** (чистый C#):

```csharp
public enum EnemyAttack { Combo, CrouchSlash, AirSlash, Smash }

public sealed class AttackChooser
{
    public AttackChooser(Func<double> random, float repeatPenalty);   // random — [0, 1), у врага EnemyAIContext.NextRandom
    public void Add(EnemyAttack id, float weight, float cooldown, Func<bool> condition);
    public bool HasAvailable();                 // есть хоть одна подходящая без кулдауна
    public bool TryChoose(out EnemyAttack id);   // взвешенный рандом среди подходящих
    public void MarkUsed(EnemyAttack id);        // кулдаун + запомнить для штрафа за повтор
    public void Tick(float dt);                  // кулдауны
}
```

Вес атаки, совпадающей с прошлой, умножается на `RepeatPenalty`. Выключенные в конфиге атаки не добавляются.

| Атака | Условие | Исполнение |
|---|---|---|
| **Combo** | оба на земле, `|dy| ≤ SameLevelHeight`, `|dx| ≤ ComboRange` | N нажатий, N — случайно от `MinComboHits` до `MaxComboHits` (≤ `Attack.ComboLength`); следующее нажатие — во время текущего удара (буфер `AttackComponent`) |
| **CrouchSlash** | цель присела или ползёт (`target.Crouch.IsCrouching`), `|dx| ≤ CrouchRange` | держит присед, жмёт удар, встаёт после |
| **AirSlash** | цель выше на `AirMinHeight`…высота одиночного прыжка, `|dx| ≤ AirRange` | прыжок к цели, удар, когда `|dy|` до цели ≤ `AirStrikeHeight` или на апексе |
| **Smash** | враг в воздухе над целью (`|dx| ≤ SmashAlign`), или враг на земле, а цель на земле в `SmashLeapRange` | с земли — прыжок к цели, над ней — `PressSmash()`; в воздухе — сразу `PressSmash()` |

**Ход атаки (`AttackState`):**
1. **Вход:** взять жетон у `target.AttackSlots`, выбрать атаку (`TryChoose`).
2. **Замах** — только если атака начинается с земли: `SetMove(0)`, лицом к цели,
   `SpriteFlash.Flash(TellColor, WindupTime)`, ждать `WindupTime`. Цель за время замаха может уйти — удар всё
   равно идёт (это честно).
3. **Удар** — по таблице; конец — когда `Attack`/`Smash` закончили и враг на земле.
4. **Пауза** `RecoverTime`: стоит — окно для игрока.
5. **Выход:** `MarkUsed`, общий `AttackCooldown`, отдать жетон, бросок на `RetreatChance`.

**Жетоны (`AttackSlotsComponent`, на каждом `Character`):** `MaxAttackers` (у игрока 1), `CanTake(owner)`,
`TryTake(owner)`, `Release(owner)`, `Count`. Повторный `TryTake` тем же владельцем — `true` без второго жетона.
Враг отдаёт жетон при выходе из Attack (в том числе в Flee), в `OnDisable` и при уничтожении.

**`SpriteFlashComponent`:** `Flash(Color color, float duration)` — цвет спрайта уходит в `color` и возвращается к
базовому (цвет при `Awake`, у врага — красный) за `duration`; таймер на фиксированном шаге; `IsFlashing`.
На этапе урона тот же компонент даст мигание от удара.

## 10. Конфиг `EnemyAIConfig`

Стартовые значения (персонаж ~1.1×2 юнита, бег врага 14 ед/с); тюнинг — вместе. Ограничения — в `OnValidate`
(без `[Min]`): время и дистанции не отрицательные, `1 ≤ MinComboHits ≤ MaxComboHits`, `SightRangeBehind ≤ SightRange ≤
LoseRange`, `ChaseStopDistance ≤ ComboRange`, `WaitDistance ≥ ChaseStopDistance`. Маски слоёв задаются в ассете
(в инициализаторе поля `LayerMask.GetMask` нельзя).

| Раздел | Поле | Старт |
|---|---|---|
| Зрение | `SightRange` / `SightRangeBehind` / `LoseRange` | 14 / 4 / 20 |
| | `EyeHeight`, `TargetMask`, `SightBlockMask` | 1.5, `Character`, `Ground` |
| | `NoticeTime`, `MemoryTime`, `SearchLookTime` | 0.3, 4, 1.5 |
| Патруль | `PatrolInput`, `EdgePause`, `TurnCooldown` | 0.4, 0.6, 0.3 |
| Путь | `EdgeProbeAhead`, `EdgeDropHeight`, `WallProbeDistance`, `GapProbeStep` | 0.6, 1.2, 0.3, 0.5 |
| | `JumpHeightMargin`, `JumpReachMargin`, `JumpTriggerDistance`, `DropAlign` | 0.9, 0.7, 4, 1 |
| | `AllyMask`, `AllySpacing` | `Enemy`, 1.5 |
| Погоня | `ChaseStopDistance`, `SameLevelHeight`, `MinStateTime` | 1.8, 0.6, 0.2 |
| | `UnreachableTimeout`, `ProgressEpsilon`, `GiveUpCooldown`, `CloseAlertRange` | 2, 0.5, 4, 3 |
| Дэш | `DashMaxDistance`, `DashChance`, `DashUseCooldown` | 18, 0.5, 2 |
| Атаки | `Combo`: вес, кулдаун, `ComboRange`, `MinComboHits`/`MaxComboHits` | 3, 0, 2.5, 1/3 |
| | `CrouchSlash`: вес, кулдаун, `CrouchRange` | 2, 1, 2.5 |
| | `AirSlash`: вес, кулдаун, `AirRange`, `AirMinHeight`, `AirStrikeHeight` | 2, 1.5, 3, 1.5, 0.8 |
| | `Smash`: вес, кулдаун, `SmashLeapRange`, `SmashAlign` | 1, 3, 6, 0.8 |
| | `RepeatPenalty`, `AttackCooldown` | 0.3, 0.6 |
| Замах | `WindupTime`, `TellColor`, `RecoverTime` | 0.3, белый, 0.4 |
| Отход | `RetreatChance`, `RetreatTime`, `RetreatRollChance` | 0.5, 0.6, 0.3 |
| Группа | `WaitDistance` | 5 |
| Рандом | `RandomSeed` | 0 |
| Способности | `CanJump`, `CanDash`, `CanAirSlash`, `CanCrouchSlash`, `CanSmash` | все `true` |

## 11. Отладка

Только `OnDrawGizmosSelected` под `#if UNITY_EDITOR`, видно при выделении врага в Scene view:
- `TargetSensorComponent` — дуги `SightRange`/`SightRangeBehind`, круг `LoseRange`, линия до цели (зелёная —
  видит, красная — луч перекрыт), крестик `LastKnownPosition`;
- `PathSensorComponent` — пробы края, стены, ямы;
- `EnemyAIController` — подпись текущего состояния над головой (`Handles.Label`).

## 12. Тесты

**Стенд `CharacterTestRig`:**
- `SpawnEnemy(feet)` — ставит `Enemy.prefab`, `Controllers` **не выключает** (ИИ тикает в шагах стенда по
  `DefaultExecutionOrder`); враги — список `Enemies`.
- Игрок-цель — `SpawnPlayer`/`SpawnGrounded`, как раньше: ввод подаёт тест (`Run.SetInput`, `Crouch.SetCrouchInput`…).
- `EnemyAIConfig` и `EnemyMovementConfig` доступны до спавна — геометрия строится от их чисел.
- Тест задаёт сид через `SetSeed` и, где нужен конкретный исход, ставит вероятности/веса копии конфига
  (например, `RetreatChance = 1`).

**EditMode (`Game.Tests.EditMode`):**
- `StateMachineTests` — порядок переходов, приоритет any-переходов, any в текущее не срабатывает, Enter/Exit и
  событие, `TimeInState`, один переход за тик, новое состояние тикает в том же тике, вложенная машина.
- `AttackChooserTests` — фильтр по условиям и кулдаунам, штраф за повтор, одинаковый сид → одинаковая
  последовательность, распределение близко к весам, нет подходящих → `false`.
- `EnemyAIConfigTests` — `OnValidate`-ограничения.

**PlayMode (`Game.Tests.PlayMode`)** — на реальных префабах, ожидания из конфигов. Примеры имён:

| Тема | Тесты |
|---|---|
| Сущность | `Enemy_PassesThroughPlayer`, `Enemy_HasAIControllerNotInput`, `Enemies_PassThroughEachOther` |
| Команды | `Commands_Move_SetsRunInput`, `Commands_PressJumpHold_ReleasesAfterHold`, `Commands_DropThrough_FallsThroughOneWay` |
| Патруль | `Patrol_EdgeAhead_TurnsWithoutFalling`, `Patrol_WallAhead_Turns`, `Patrol_PausesAtEdge` |
| Зрение | `Sight_TargetInFront_Notices`, `Sight_TargetBehindFar_NotNoticed`, `Sight_TargetBehindWall_NotNoticed`, `Sight_SeenTarget_KeptUntilLoseRange` |
| Реакция, поиск | `Notice_ChaseStartsAfterNoticeTime`, `Search_TargetHides_GoesToLastKnownThenPatrols` |
| Погоня | `Chase_SameFloor_StopsAtAttackRange`, `Chase_Far_DashesToClose`, `Chase_AllyAhead_KeepsSpacing` |
| Навигация | `Chase_LowObstacle_JumpsOver`, `Chase_HighWall_Stops`, `Chase_NarrowGap_JumpsAcross`, `Chase_WideGap_StopsAtEdge`, `Chase_TargetOnPlatformAbove_JumpsUp`, `Chase_TargetBelow_DropsFromLedge`, `Chase_OneWayPlatform_DropsThrough`, `Chase_Unreachable_GivesUp` |
| Атаки | `Attack_InRange_WindupThenCombo`, `Attack_Windup_FlashesSprite`, `Attack_ComboHits_WithinConfig`, `Attack_TargetCrouching_CrouchSlash`, `Attack_TargetAbove_AirSlash`, `Attack_AboveTarget_Smash`, `Attack_Recover_PausesBeforeNext` |
| Жетоны | `Slots_TwoEnemiesMaxOne_OnlyOneAttacks`, `Slots_WaitingEnemy_HoldsWaitDistance`, `Slots_ReleasedAfterAttack` |
| Отход, бегство | `Retreat_AfterSeries_BacksOffThenChases`, `Retreat_DoesNotFallOffEdge`, `Flee_TriggerOn_RunsAway`, `Flee_TriggerOff_ReturnsToChase` |

Запуск — как обычно: `Tools/Game/Run All Tests`, итог в `Temp/GameTestResults.txt`.

## 13. Пошаговый план

Каждый шаг — по TDD, в конце зелёные тесты и обновлённый этот документ. Коммиты — по команде пользователя.

| # | Шаг |
|---|---|
Подробно, с кодом и тестами, — [Stage4_EnemyAI_Plan.md](Stage4_EnemyAI_Plan.md) (номера задач совпадают).

| # | Шаг |
|---|---|
| 0 | Ветка `feature/enemy-ai`; до неё решить судьбу незакоммиченных правок (`LedgeComponent`, конфиг, Odin, сцены); базовый прогон тестов |
| 1 | `Player` → `Character` (скрипт, класс, тесты), отдельный коммит |
| 2 | Ядро FSM `Core/StateMachine` + EditMode-тесты |
| 3 | `Enemy.prefab` (вариант, красный, слой, матрица, `EnemyMovementConfig`, выключенные Wall/Ledge/Ladder, без тряски), `EnemyAIConfig`, `EnemyCommands`, каркас `EnemyAIController` и `EnemyAIContext`, `SpawnEnemy` в стенде |
| 4 | `PathSensorComponent` + Patrol (машина состояний в контроллере) |
| 5 | `TargetSensorComponent` |
| 6 | Notice, Chase по ровному (сближение, дэш, зазор с союзниками), Search; `EnemyNavigator` |
| 7 | Навигация: препятствие, яма, платформа выше/ниже, односторонняя, второй прыжок, «недостижимо» и `GiveUpCooldown` |
| 8 | `AttackChooser` и `AttackSlotsComponent` (в базовом `Player.prefab`) |
| 9 | Attack: замах (`SpriteFlashComponent`), комбо, пауза, `AttackCooldown`; жетоны в Chase — ожидание на `WaitDistance` и отход назад |
| 10 | CrouchSlash, AirSlash, Smash |
| 11 | Retreat |
| 12 | Flee (`AddFleeTrigger`) |
| 13 | Гизмо при выделении + подпись состояния |
| 14 | `Sandbox_Enemies.unity` (площадка с краями, низкое препятствие, узкая и широкая ямы, платформы выше/ниже, односторонняя платформа, стена для видимости, 3 врага), Build Settings |
| 15 | Документация: этот документ — в «итог этапа», `CLAUDE.md` (структура, архитектура, стенд) |
| 16 | Тюнинг вместе с пользователем |

## 14. Риски

- **Достижимость прыжка — эвристика.** Числа из конфига движения с запасом (`JumpHeightMargin`,
  `JumpReachMargin`); тесты строят геометрию чуть ниже и чуть выше порогов от тех же чисел.
- **Выключенные Wall/Ledge/Ladder.** Включим позже — ИИ должен будет выходить из этих режимов (подъём с края
  пригодится для погони).
- **Prefab Variant с удалённым компонентом** (`PlayerInputController`) — поддерживается Unity с 2022.2; если
  мешает, оставить компонент выключенным.
- **Звук:** шаги всех врагов идут через тот же `CharacterSoundComponent`; при шуме — приглушить отдельно.
- **Стоимость:** у каждого врага несколько лучей за шаг — для десятков врагов нормально; прореживание
  восприятия — когда понадобится.

## 15. Источники

- Game AI Pro, «Behavior Selection Algorithms» — FSM, HFSM, деревья, utility: http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf
- R. Nystrom, Game Programming Patterns — State: https://gameprogrammingpatterns.com/state.html
- Celeste, `Player.cs` (int-состояния + колбэки): https://github.com/NoelFB/Celeste/blob/master/Source/Player/Player.cs
- Team Cherry о врагах Hollow Knight на PlayMaker FSM: https://www.teamcherry.com.au/blog/inside-the-mind-of-a-bug-unity-and-playmaker
- «Cyber Demons: The AI of DOOM 2016» — HFSM и жетоны атаки: https://www.gamedeveloper.com/design/cyber-demons-the-ai-of-doom-2016-
- Battle circle / ограничение одновременных атакующих: https://code.tutsplus.com/battle-circle-ai-let-your-player-feel-like-theyre-fighting-lots-of-enemies--gamedev-13535t
- Anatomy of an enemy attack in Dark Souls 3 — фазы удара и окно наказания: https://www.gamedeveloper.com/game-platforms/anatomy-of-an-enemy-attack-in-dark-souls-3
- Memory markers — последнее известное место: https://www.gamedev.net/articles/programming/artificial-intelligence/memory-markers-r4142/
- Края платформ у патрульных: https://docs.flatredball.com/flatredball/tutorials/platformer-plugin/enemy-movement/04-detecting-platform-edges
- UnityHFSM (рассмотрена, не берём — таймеры на `Time.time`): https://github.com/Inspiaaa/UnityHFSM
- Unity: unit-тесты MonoBehaviour, Humble Object: https://unity.com/blog/technology/unit-testing-part-2-unit-testing-monobehaviours
