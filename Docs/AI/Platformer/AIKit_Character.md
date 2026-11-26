# AIKit — персонаж одним компонентом (спек)

13.11.2026. Схема согласована с пользователем в этот день. Работа идёт уже после финализации (шаг 77), поэтому каждая

**Сделано 13.11.2026** (задачи 1–11 плана [AIKit_Character_Plan](AIKit_Character_Plan.md), коммиты ветки `feature/aikit-lab`).
Что вышло иначе, чем в плане, — в разделе «Отличия от плана» в конце. Глазами не проверено: инспектор, бой на
островах (скелет мечом, лучник луком, граната), деревня.
правка поведения сопровождается тестом.

## 1. Зачем

Сейчас бойца стенда собирают из семи управляющих компонентов и умений-компонентов:

- `AIAgent`, `AIBehavior`;
- `NavMeshActuator`, `NavMeshNavigator`, `PhysicsProbes3D`, `NavMeshJumper` / `TransformActuator`;
- `AgentAnimator`;
- `LabStriker` / `LabArrowShooter`;
- `AgentAbility` (`LabGrenadeAbility`).

Цель такая: на персонаже **один** компонент `AI Character`, умения и оружие вкладываются в него ассетами-ScriptableObject
с настройками, а сам персонаж собирается как конструктор.

**Сверка с учебником:**

- **§32.1** — тип врага задаётся в одном месте, путь «пять минут». Здесь этим местом становится компонент, а не
  ассет-архетип. Отличие от учебника намеренное: тип врага и так переиспользуется вариантами префабов, это штатный
  способ по **C.5**.
- **§32.2** — визард *Setup Agent*. Теперь он ставит один компонент.
- **§16** — умение — это данные, исполняет его раннер. Длительность берётся из контента, а не из числа в ИИ, поэтому
  числа удара переходят из ноды в оружие.
- **C.5** — ScriptableObject общий на всех агентов, состояние в нём держать нельзя. Отсюда раннер на каждого персонажа
  (§5).

## 2. Компонент `AI Character`

Класс `AICharacter` в сборке `AIKit`, `[DisallowMultipleComponent]`, меню *AI Kit/AI Character*. Раздел инспектора =
блок полей с заголовком, сверху вниз:

| Раздел | Поля | Откуда переезжает |
|---|---|---|
| **Behavior** | граф (`BehaviorGraphAsset`), привязки объектов сцены к переменным `Transform`, кнопка *Open Behavior Graph* | `AIBehavior` |
| **Body** | одно тело из списка (`[SerializeReference] AgentBody`) со своими настройками | компоненты тела |
| **Senses** | `PerceptionProfile` | `AIAgent` |
| **Animation** | галочка «есть аниматор», имена параметров Mecanim; `Animator` ищется сам | `AgentAnimator` |
| **Combat** | `Weapon` (`WeaponAsset`), `Abilities` (список `AbilityAsset`) | `LabStriker`, `LabArrowShooter`, `AgentAbility`, `AbilityDefinition[]` у `AIAgent` |
| **Advanced** (свёрнут) | как часто думать, сид, ручной шаг (`Manual`), запись решений, сенсоры в сцене, имя ноды над головой | `AIAgent`, `AIBehavior` |

Публичный API — тот же, которым пользуются ноды, тесты и игра у `AIAgent` (`Blackboard`, `Context`, `Graph`, `State`,
`Step(dt)`, `SetTarget`, `StateChanged`, `IsThinking`…). Перечень методов выписывается в плане: переносится всё, на
что есть ссылки, и ничего сверх этого.

Ядро перестаёт искать части через `GetComponentInChildren`: актуатор, навигатор, глаза, аниматор действий
(`IActionAnimator`) и доставку удара ему отдаёт `AICharacter` из своих полей. Так каждая связь видна в одном
инспекторе.

## 3. Тело — `AgentBody`

`[Serializable] abstract class AgentBody`. Он создаёт части тела обычными C#-объектами и отдаёт их ядру:

- `IAgentActuator` — «геймпад»;
- `INavigator`;
- `ITargetScanner` / проба видимости — может отсутствовать;
- `INavigationPace`;
- `Tick(dt)`.

Методы `OnEnable` / `OnDisable` тело получает от `AICharacter`. В инспекторе тело выбирается выпадающим списком
наследников. Их ищет `TypeCache`, так что тело может жить в любой сборке.

- **`Simple Body`** (ядро) — двигает `Transform`. Сюда переходит `TransformActuator`, навигация идёт по прямой.
- **`NavMesh Body`** (сборка `AIKit.NavMesh`). Переносит логику `NavMeshActuator` и `NavMeshNavigator`, а также:
  - **Eyes** — слои стен, высота глаз (бывший `PhysicsProbes3D`);
  - галочку **Jumps over links** с её числами (бывший `NavMeshJumper`).

  Нужен штатный `NavMeshAgent`. В редакторе `AICharacter` добавляет его сам, когда выбрано это тело
  (`Reset` / `OnValidate`). Без агента тело даёт понятную ошибку в консоль и в *Validate All*.
- 2D-тело живёт в ветках игры (`AIKit.Platformer2D`). При переносе в игру его переводят на `AgentBody`
  (запись в `Assets/AI/CLAUDE.md`).

## 4. Оружие — `WeaponAsset`

`ScriptableObject`, меню *AI Kit/Weapon*. Оружие — это список **приёмов** (`WeaponMove`, решение пользователя от
13.11.2026; учебник §20б.4: у монстра набор приёмов, у каждого своя дистанция и свои тайминги). Поля приёма:

- `Name` (Normal, Heavy…);
- `Action` — имя действия аниматора, пусто — обычный замах;
- `Reach`;
- `Damage`;
- `Wind Up`;
- `Recovery`;
- `Needs Sight`.

Удар задаёт `virtual void Strike(in StrikeContext strike)`: кто бьёт, по какой цели, каким приёмом, с каким уроном.
По умолчанию удар сразу попадает в `IHitReceiver` цели (как нынешний `DirectStriker`). Состояния у ассета нет: всё,
что меняется за время удара, хранит память ноды `Attack`.

- **Нода `Attack`.** Теряет `Range`, `Windup`, `Recovery`, `Damage`, `NeedsSight` и получает `Move` — выбор приёма
  оружия из списка (`[WeaponMoveName]`, как `[AbilityName]`; пусто — первый приём). Бьёт оружием персонажа этим
  приёмом. Без оружия или без такого приёма нода не начинает удар, а проблемы графа пишут об этом. Особый удар
  скелета — та же нода `Attack` с приёмом `Heavy`; выбирает её по-прежнему цепочка решения (`Branch` + `Compare`,
  правило шага 69).
- **Старые графы.** Числа ноды лежат в JSON записи. Ключи удалённых полей `JsonUtility` пропускает, а `UnknownField`
  выдаётся только для ссылок, так что граф остаётся доступным для правки. Это закрепляет тест.
- **Интерфейсы.** `IStriker` и `IStrikeDelivery` уходят: их работу делает `WeaponAsset.Strike`, а замах показывает
  аниматор по `Action` приёма.
- **Стенд:**
  - `Sword.asset` — заглушка, обычный `WeaponAsset`. Приём `Normal`: досягаемость 2.2, замах 0.55, отдых 0.9, урон 1.
    Приём `Heavy`: 2.6, 1, 1.2, 3 — числа нынешнего графа скелета;
  - `LabBow : WeaponAsset` — пускает `LabArrow`, приём `Shot` с числами нынешнего лучника.

  Ассеты лежат в `Projects/AIKitLab/Assets/Content/Weapons`. Настоящее оружие — отдельная будущая работа пользователя.

## 5. Умение — `AbilityAsset`

`ScriptableObject`, меню *AI Kit/Ability*. Поля нынешней карточки `AgentAbility`:

- имя (= действие аниматора);
- `Min Range` / `Max Range`;
- `Cooldown`;
- `Needs Sight`;
- `Needs My Place`;
- `Wind Up` / `Recovery`;
- `Damage`;
- `Weight`;
- `At Once`.

Удар умения задаёт `virtual void OnStrike(in StrikeContext strike)`.

**Состояние — не в ассете** (учебник C.5). Для каждого персонажа и каждого умения `AICharacter` создаёт
`AbilityRunner` (обычный класс: пауза, фаза, цель, число применений). Раннер реализует `ITickedAbilityRunner` /
`IAbilitySource` / `IAgentNumbers` так, как сейчас это делает карточка, и при ударе вызывает `asset.OnStrike`.
Поэтому два скелета с одним `Grenade.asset` не делят ни паузу, ни цель.

Стенд: `GrenadeAbility : AbilityAsset` с полем префаба гранаты вместо `LabGrenadeAbility`, ассет — `Content/Abilities/Grenade.asset`.

## 6. Что удаляется

- **Компоненты:**
  - `AIAgent`, `AIBehavior`, `AgentAnimator`, `AgentAbility`, `TransformActuator`;
  - `NavMeshActuator`, `NavMeshNavigator`, `PhysicsProbes3D`, `NavMeshJumper`;
  - в стенде — `LabStriker`, `LabArrowShooter`, `LabGrenadeAbility`.

  Их логика переезжает в обычные классы, которыми владеет `AICharacter` или тело.
- **Архетип и пресеты:** `ArchetypeGraphProvider`, `PresetGraphProvider`, `AgentArchetype` вместе с валидатором и
  тестами. Граф задаётся одним полем, тип врага — вариантом префаба.
- `AbilityDefinition` остаётся внутренним описанием, которое раннер отдаёт выбору умений. Из инспектора оно исчезает.

**Остаются отдельно** (это не управление персонажем):

- `AttackSlotCapacity` — стоит на цели;
- `AIWorldRunner` — один на сцену;
- `AgentDebugComponent` — необязательная отладка, только в редакторе;
- штатные `NavMeshAgent` и `Animator`.

## 7. Перенос

- **Пункт *Tools → AI Kit → Convert to AI Character*** (сцена или выделение). На каждом объекте со старым `AIAgent` он:
  1. ставит `AICharacter`;
  2. переносит в него поля:
     - граф и привязки;
     - тело и его числа;
     - `PerceptionProfile`;
     - параметры аниматора;
     - карточки умений — каждая становится ассетом `AbilityAsset`: один на имя, если числа совпадают;
     - оружие: `Sword.asset` / `LabBow` по найденному страйкеру;
  3. удаляет старые компоненты.

  Всё это — через `Undo`. Графы и правки сцен пользователя пункт не трогает: числа старой ноды `Attack` он сообщает в
  консоль, а в граф не пишет. Поэтому в графе скелета приём `Heavy` у ноды `Special Strike` пользователь выбирает сам — одно
  поле; до этого нода бьёт первым приёмом.
- **Сборщики сцен стенда:**
  - `LabSceneTools`, `ArcherSetup`, `SkeletonSetup`, `IslandsLabBuilder`, `JumpIslandBuilder`, `VillageLabBuilder`;
  - демо: `AIKitDemoSceneBuilder`, `ArenaSpawner`;
  - `AgentSetup` (визард).

  Все они ставят `AICharacter`. Графы при этом не пересобираются.
- Сцены стенда (`Content/Scenes/IslandsLab.unity`, `VillageLab.unity`) переводятся пунктом *Convert*, а не пересборкой.

## 8. Тесты

- **`GraphRig`** строится над `AICharacter` с тестовым телом. Существующие тесты модуля (691) и стенда
  (`AIKitLab.Tests`) переводятся с `AIAgent` и остаются зелёными.
- **Новые тесты** (`Класс_Ситуация_Ожидание`):
  - `AICharacter_NavMeshBodyChosen_PartsComeFromTheBody` — ядро получает актуатор, навигатор и глаза тела;
  - `AICharacter_SimpleBody_MovesTransform`;
  - `AttackTask_MoveChosen_StrikesWithThatMovesNumbers` — досягаемость, замах и урон берутся из приёма оружия;
  - `AttackTask_NoWeaponOrNoSuchMove_DoesNotStrike`;
  - `AbilityAsset_SharedByTwoCharacters_CooldownIsPerCharacter`;
  - `AbilityAsset_Subclass_OnStrikeCalledAtLanding`;
  - `GraphSerializer_OldAttackNumbers_GraphStaysEditable`;
  - `ConvertToAICharacter_OldSkeleton_SettingsCarriedOver` — граф, привязки, тело, умения, оружие.
- Во время работы — прогоны по фильтру на копии `Platformer-AIKit-Chk`, в конце — один полный.

## 9. Порядок работ (крупно; подробно — в плане)

1. `AgentBody` и тела, `AICharacter` с разделами Behavior / Body / Senses / Advanced; `GraphRig` на нём.
2. `WeaponAsset` с приёмами, нода `Attack` с выбором приёма вместо чисел.
3. `AbilityAsset` и `AbilityRunner`, раздел Combat.
4. Раздел Animation (перенос `AgentAnimator`).
5. Пункт *Convert*, сборщики сцен, визард, демо.
6. Удаление старых компонентов, архетипа и пресетов.
7. Документы: [AIKit](AIKit.md), README модуля и стенда, `Assets/AI/CLAUDE.md`, запись шага в [AIKit_Flow](AIKit_Flow.md).

## 10. Отличия от плана

- **Персонаж «наполовину новый».** Сцену островов пользователь пересобрал сборщиком, и в ней оказались `AICharacter` с
  телом и оружием вместе со старыми `AIBehavior`, `AgentAnimator`, `LabGrenadeAbility`. Конвертер научили переводить
  такие персонажи на месте: оружие и граф остаются, недостающее дозаполняется.
- **У жителей деревни своё оружие `VillagerTool`** (по решению пользователя) со старыми таймингами замаха, а не
  `Sword`.
- **`DemoBody` и `DemoPresetGraph`.** Демо 2D получило собственное тело `DemoBody` (сборка `AIKit.Demo`) и компонент
  `DemoPresetGraph`, отдающий граф пресета; в нём пропал маршрут патруля (`_patrolPoints`). Демо 3D берёт граф из
  пресетов через `SetGraph`.
- **Конвертер удалён** в задаче 10 (задачи 9–10: пользователь перевёл обе сцены сам). Восстановить на время переноса
  игровых врагов — из коммита `123dc073` (*Convert* и `Convert Lab Scenes`).
- **Термин `RolePriority` убран** — у персонажа нет роли отдельным полем; приоритет роли остаётся данными профиля.
- **Blackboard показывает числа тела** до Play: группы *Body* и *Game* (раньше числа появлялись только в Play).
- **`ListTargetScanner`** стал обычным классом (не компонентом), им пользуется `DemoBody`.
- **`AIKitDemo.unity` не пересобрана** — после обновления нужен *Tools → AI Kit → Build Demo Scene*.
- **Известное отклонение от §20:** замах и отдых приёма — числа самого приёма (`WeaponMove`), а не читаются из клипа.
