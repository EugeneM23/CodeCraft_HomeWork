# Этап 4 — ИИ врагов: план реализации

> **Для исполнителя:** обязательный под-скилл — superpowers:executing-plans (инлайн: тесты гоняются через один
> Unity-эдитор по MCP, параллельные исполнители мешали бы друг другу). Шаги — чекбоксы (`- [ ]`).

**Цель:** враг — вариант префаба игрока, перекрашенный в красный, с ИИ на машине состояний: патруль, реакция,
погоня с прыжками по платформам, выбор атаки, отход, поиск, бегство (заготовка), жетоны атаки на группу.

**Архитектура:** всё в игровой сборке `Game` (namespace `Gameplay`). Общее ядро FSM `StateMachine<TId>` — в
`Scripts/Gameplay/Core/StateMachine`. `EnemyAIController` на `Enemy/Controllers` держит машину, состояния пишут намерения в
`EnemyCommands` («виртуальный геймпад»), контроллер переводит их в те же вызовы компонентов, что
`PlayerInputController`. Сенсоры (`TargetSensorComponent`, `PathSensorComponent`), `AttackSlotsComponent`,
`SpriteFlashComponent` — обычные компоненты на `Components`. Время — только `Time.fixedDeltaTime`, рандом — свой
`System.Random` с сидом, поэтому всё детерминировано в `CharacterTestRig`.

**Стек:** Unity 6000.5.6f1, C# 9, NUnit (Unity Test Framework), EditMode + PlayMode, MCP `unity-mcp`.

Спек — [Stage4_EnemyAI.md](Stage4_EnemyAI.md). Номера задач совпадают с разделом 13 спека.

## Глобальные ограничения

- Код — `Assets/Game/Scripts/` (сборка `Game`), namespace `Gameplay`; тесты — `Assets/Game/Tests/EditMode`
  (`Game.Tests.EditMode`) и `Assets/Game/Tests/PlayMode` (`Game.Tests.PlayMode`), namespace `Gameplay.Tests`.
  Новых asmdef нет, ссылки сборок не меняются.
- Стиль: Allman, 4 пробела, `_camelCase` приватные поля, `[SerializeField] private`, `UPPER_CASE` константы.
  Комментарии, `<summary>`, имена, тултипы и сообщения — **по-английски**; правленый файл целиком на одном языке
  (переписываемый файл переводим, в чужой русский файл правим только идентификатор). Без `[Min]` (ограничения —
  `OnValidate`), без `GetInstanceID()`, без Odin.
- Префаб сущности: `*Controller` — только на `Controllers`, `*Component` — только на `Components`, на корне —
  оркестратор `Character` и встроенное Unity. Связи — `[SerializeField]`, без `GetComponent` в горячих путях.
- В ИИ нет `Time.time`, `Time.deltaTime`, `UnityEngine.Random`: время — `dt` из `FixedUpdate`, рандом —
  `EnemyAIContext` (свой `System.Random`).
- TDD: тест → падает по правильной причине → минимальный код → зелёные тесты. Имена `Класс_Ситуация_Ожидание`.
  Ожидания считаются из конфигов (`EnemyAIConfig`, `EnemyMovementConfig`), геометрия строится от их чисел.
  Чтобы тестовая сборка компилировалась, на шаге Red новый API — заглушками там, где это возможно.
- Тесты врагов меняют **копию** конфига ИИ (`Rig.EnemyAI`, `Set("_поле", значение)`) **до** `SpawnEnemy`: веса атак
  читаются при сборке выбора атаки в `Awake`.
- Коммиты — только по просьбе пользователя или при разрешённой автономной работе; перед коммитом — сводка.
  В рабочей копии чужие незакоммиченные правки: `Assets/Plugins/Sirenix/**` (обновление Odin), `Stage1_Locomotion.md`,
  `PlayerMovementConfig.asset`, `CharacterMovementConfig.cs`, `LedgeComponent.cs`, `Sandbox_Locomotion.unity`,
  `Sandbox_PixelBaker.unity`; неотслеживаемые `Art/PixelTest`, `Art/Characters/GanzSeTest`, `Animations/GanzSeTest`,
  `Configs/PixelBaker/GanzSeTest_BakeProfile.asset`, `Scenes/1.unity`, `ThirdParty/Synty`,
  `ThirdParty/Art/URP GanzSe Free Modular Character Pack`. Не трогать, в коммиты не брать: `git add` — только
  перечисленные в шаге пути, не `git add -A`. Спек и этот план (`Stage4_EnemyAI*.md`) — в коммит задачи 1.
- `.meta` создаёт Unity при импорте (после `AssetDatabase.Refresh()`). `Unity_RunCommand` не умеет удалять —
  временное не создавать. Создание и правка ассетов/префабов через `Unity_RunCommand` не откатываются Undo —
  откат только через git; перед такими шагами предупредить пользователя и убедиться, что сцены сохранены.
- Перемещение и переименование ассетов — только `AssetDatabase.MoveAsset` / `RenameAsset`.

## Как запускать тесты (через MCP)

1. Выйти из Play Mode, сохранить открытые сцены (иначе Test Runner спросит и встанет).
2. После правки файлов с диска — `Unity_RunCommand` с `AssetDatabase.Refresh()`, затем `Unity_GetConsoleLogs`:
   ошибок компиляции быть не должно.
3. `Unity_RunCommand`: `EditorApplication.ExecuteMenuItem("Tools/Game/Run EditMode Tests")`
   (или `Run PlayMode Tests` / `Run All Tests`).
4. После доменной перезагрузки прочитать `Temp/GameTestResults.txt` (сводка и тексты падений). Мост отвалился
   («Unity not detected») — повторить вызов через ~10 с.

Шаблон `Unity_RunCommand` — `internal class CommandScript : IRunCommand` (см. `Assets/AI/CLAUDE.md`). Если команда
не видит игровые типы (`Gameplay.*`) — добавить `using Gameplay;` (сборка `Game` видна командам эдитора).

## Числа, от которых считаются тесты

Капсула персонажа 1.125 × 1.95 (ноги — в позиции корня), `HalfWidth` = 0.5625. `fixedDeltaTime` = 0.02.
`EnemyMovementConfig` (копия игрока): `MaxRunSpeed` 14, `JumpHeight` 4, `TimeToApex` 0.4, `AirJumps` 1,
`FallGravityMultiplier` 3, `MaxStepHeight` 0.3, `RollSpeed` 30 × `RollDuration` 0.35 = перекат 10.5,
`DashExitSpeed` 14. Отсюда у ИИ (с запасами `EnemyAIConfig` по умолчанию): одиночный прыжок 3.6, с воздушным — 7.2,
дальность прыжка ≈ 6.2. Тесты берут эти числа из конфигов, таблица — для понимания геометрии.

## Файлы

```
Assets/Game/Scripts/
├── Core/StateMachine/IState.cs, StateMachine.cs                         (новое, задача 2)
└── Character/
    ├── Character.cs                     (было Player.cs, задача 1; + AttackSlots — задача 8)
    ├── Controllers/EnemyAI/
    │   ├── EnemyAIController.cs         (задача 3, растёт до 12)
    │   ├── EnemyAIContext.cs            (задача 3, растёт до 9)
    │   ├── EnemyCommands.cs             (задача 3)
    │   ├── EnemyState.cs                (задача 4)
    │   ├── EnemyNavigator.cs            (задачи 6–7)
    │   ├── AttackChooser.cs             (задача 8)
    │   └── States/PatrolState (4), NoticeState, ChaseState, SearchState (6; Chase растёт в 7, 9),
    │              AttackState (9–11), RetreatState (11), FleeState (12)
    └── Components/
        ├── AI/EnemyAIConfig.cs (3), PathSensorComponent.cs (4, гизмо 13), TargetSensorComponent.cs (5, гизмо 13)
        ├── Combat/AttackSlotsComponent.cs (8)
        └── Visual/SpriteFlashComponent.cs (9)
Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackComponent.cs        (задача 1: одно слово в комментарии)
Assets/Game/Configs/EnemyMovementConfig.asset, EnemyAIConfig.asset       (задача 3, через Unity)
Assets/Game/Prefabs/Characters/Enemy.prefab                               (задача 3, растёт в 4, 5, 9)
Assets/Game/Prefabs/Characters/Player.prefab                              (задача 8: + AttackSlotsComponent)
Assets/Game/Scenes/Sandbox_Enemies.unity                                  (задача 14)
ProjectSettings/Physics2DSettings.asset                                   (задача 3: матрица столкновений)
ProjectSettings/EditorBuildSettings.asset                                 (задача 14)
Assets/Game/Tests/EditMode/  CharacterPrefabTests (1, 8), StateMachineTests (2), EnemyCommandsTests,
                             EnemyAIConfigTests, EnemyAIContextTests (3), AttackChooserTests,
                             AttackSlotsTests (8)
Assets/Game/Tests/PlayMode/  CharacterTestRig (1, 3), EnemyTestBase (3, растёт), EnemyEntityTests (3),
                             PathSensorTests, PatrolTests (4), SightTests (5), ChaseTests, SearchTests (6),
                             NavigationTests (7), SpriteFlashTests, EnemyAttackTests, AttackSlotTests (9),
                             EnemyAttackKindsTests (10), RetreatTests (11), FleeTests (12)
Assets/AI/CLAUDE.md, Assets/AI/Docs/Stage4_EnemyAI.md, Assets/AI/Docs/CompositionGuide.md   (задача 15)
```

---

### Задача 0: подготовка

**Файлы:** нет.

- [ ] **Шаг 1: ветка и чужие правки.** Спросить пользователя:
  1. что делать с незакоммиченными правками рабочей копии (см. «Глобальные ограничения»): закоммитить их сам,
     оставить как есть или отложить в stash. Задача 3 копирует `PlayerMovementConfig.asset` — копия возьмёт и его
     незакоммиченный тюнинг;
  2. от какой ветки начинать `feature/enemy-ai` (по умолчанию — от текущей `feature/service-locator`).

  Затем `git switch -c feature/enemy-ai` (незакоммиченные правки остаются в рабочей копии).

- [ ] **Шаг 2: базовый прогон.** Сохранить сцены, `Run All Tests`, прочитать `Temp/GameTestResults.txt` и
  записать, что красное ещё до начала работы (в рабочей копии чужие правки `LedgeComponent` и конфига) — чтобы не
  принять чужое падение за своё.

---

### Задача 1: `Player` → `Character`

**Файлы:**
- Переименовать (через Unity): `Assets/Game/Scripts/Gameplay/Character/Player.cs` → `Character.cs`, содержимое заменить
- Изменить: `Assets/Game/Tests/PlayMode/CharacterTestRig.cs` (тип `Player` → `Character`)
- Изменить: `Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackComponent.cs:19` (слово в комментарии)
- Тест: `Assets/Game/Tests/EditMode/CharacterPrefabTests.cs`

**Интерфейсы:**
- Использует: —
- Отдаёт (всем следующим задачам): `Gameplay.Character : MonoBehaviour, IImpulseReceiver` — те же поля и свойства,
  что были у `Player`: `Rigidbody`, `MovementConfig`, `Motor`, `Run`, `Jump`, `Dash`, `Smash`, `Wall`, `SlopeSlide`,
  `Crouch`, `Ledge`, `Ladder`, `Push`, `Attack`, `AddImpulse(Vector2)`. Стенд: `Character CharacterTestRig.Player`,
  `Character SpawnPlayer(Vector2)`, `Character SpawnGrounded(Vector2)` (имена свойств и методов стенда прежние).

- [ ] **Шаг 1: тест** — `Assets/Game/Tests/EditMode/CharacterPrefabTests.cs`:

```csharp
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Gameplay.Tests
{
    public class CharacterPrefabTests
    {
        private const string PLAYER_PREFAB = "Assets/Game/Prefabs/Characters/Player.prefab";

        private static GameObject LoadPlayer()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PREFAB);
            Assert.IsNotNull(prefab, $"No prefab at {PLAYER_PREFAB}");
            return prefab;
        }

        [Test]
        public void PlayerPrefab_RootHasCharacterOrchestrator()
        {
            Assert.IsNotNull(LoadPlayer().GetComponent<Character>());
        }
    }
}
```

- [ ] **Шаг 2: Red.** `AssetDatabase.Refresh()`, `Unity_GetConsoleLogs`: ожидается ошибка компиляции CS0246
  «The type or namespace name 'Character' could not be found». Заглушки здесь нет: класс `Character` рядом с
  `Player` пришлось бы потом удалять с диска, а `Unity_RunCommand` удалять не умеет.

- [ ] **Шаг 3: новое содержимое скрипта.** Записать в `Assets/Game/Scripts/Gameplay/Character/Player.cs` (с диска, Refresh
  не делать — переименование следующим шагом сразу переимпортирует файл):

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Character orchestrator (the player and the enemies): holds component references, wires their conditions
    /// and events. No movement logic of its own — that lives in the components on Character/Components.
    /// Who drives the character is decided on Character/Controllers: PlayerInputController or EnemyAIController.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Character : MonoBehaviour, IImpulseReceiver
    {
        [Header("Unity")]
        [SerializeField] private Rigidbody2D _rigidbody;
        [SerializeField] private CapsuleCollider2D _collider;
        [SerializeField] private SpriteRenderer _spriteRenderer;

        [Header("Settings")]
        [SerializeField] private CharacterMovementConfig _movementConfig;

        [Header("Components")]
        [SerializeField] private CharacterMotorComponent _motor;
        [SerializeField] private RunComponent _run;
        [SerializeField] private JumpComponent _jump;
        [SerializeField] private DashComponent _dash;
        [SerializeField] private SmashComponent _smash;
        [SerializeField] private WallComponent _wall;
        [SerializeField] private SlopeSlideComponent _slopeSlide;
        [SerializeField] private CrouchComponent _crouch;
        [SerializeField] private LedgeComponent _ledge;
        [SerializeField] private LadderComponent _ladder;
        [SerializeField] private PushComponent _push;
        [SerializeField] private ImpulseComponent _impulse;
        [SerializeField] private AttackComponent _attack;
        [SerializeField] private CharacterAnimationComponent _animation;

        public Rigidbody2D Rigidbody => _rigidbody;
        public CharacterMovementConfig MovementConfig => _movementConfig;
        public CharacterMotorComponent Motor => _motor;
        public RunComponent Run => _run;
        public JumpComponent Jump => _jump;
        public DashComponent Dash => _dash;
        public SmashComponent Smash => _smash;
        public WallComponent Wall => _wall;
        public SlopeSlideComponent SlopeSlide => _slopeSlide;
        public CrouchComponent Crouch => _crouch;
        public LedgeComponent Ledge => _ledge;
        public LadderComponent Ladder => _ladder;
        public PushComponent Push => _push;
        public AttackComponent Attack => _attack;

        /// <summary>External push (trampoline, trap, knockback) — the contract for the world, delegates to ImpulseComponent.</summary>
        public void AddImpulse(Vector2 velocityChange) => _impulse.AddImpulse(velocityChange);

        private void Awake()
        {
            // During a dash, a smash (with its recovery) and a slope slide the run neither controls speed nor turns
            _run.AddCondition(IsNotDashing);
            _run.AddCondition(IsNotSmashActive);
            _run.AddCondition(IsNotSlopeSliding);

            // Dash and smash interrupt a slope slide
            _slopeSlide.AddCondition(IsNotDashing);
            _slopeSlide.AddCondition(IsNotSmashActive);

            // Crouch/crawl/slide controls speed itself; no dash, and a jump only with room to stand up
            _run.AddCondition(IsNotCrouching);
            _dash.AddCondition(IsNotCrouching);
            _jump.AddCondition(CanStandUp);
            _crouch.AddCondition(IsNotDashing);
            _crouch.AddCondition(IsNotSmashActive);
            _crouch.AddCondition(IsNotSlopeSliding);

            // Hanging on a ledge and climbing up: other movement waits; LedgeComponent does the ledge jump itself
            _run.AddCondition(IsNotOnLedge);
            _jump.AddCondition(IsNotOnLedge);
            _dash.AddCondition(IsNotOnLedge);
            _smash.AddCondition(IsNotOnLedge);
            _wall.AddCondition(IsNotOnLedge);
            _slopeSlide.AddCondition(IsNotOnLedge);
            _ledge.AddCondition(IsNotDashing);
            _ledge.AddCondition(IsNotSmashActive);

            // On a ladder the ladder controls movement; "down" above the ladder top climbs down instead of crouching
            _run.AddCondition(IsNotOnLadder);
            _jump.AddCondition(IsNotOnLadder);
            _dash.AddCondition(IsNotOnLadder);
            _smash.AddCondition(IsNotOnLadder);
            _wall.AddCondition(IsNotOnLadder);
            _slopeSlide.AddCondition(IsNotOnLadder);
            _ledge.AddCondition(IsNotOnLadder);
            _crouch.AddCondition(IsNotOnLadder);
            _crouch.AddCondition(IsNotOverLadderTop);
            _ladder.AddCondition(IsNotDashing);
            _ladder.AddCondition(IsNotSmashActive);
            _ladder.AddCondition(IsNotOnLedge);

            // Pushing only while running normally: not crouching, dashing, smashing, sliding, on a ladder or a ledge
            _push.AddCondition(IsNotCrouching);
            _push.AddCondition(IsNotDashing);
            _push.AddCondition(IsNotSmashActive);
            _push.AddCondition(IsNotSlopeSliding);
            _push.AddCondition(IsNotOnLadder);
            _push.AddCondition(IsNotOnLedge);

            // A smash is a commitment: no jump or dash while diving; no dash while getting up either
            _jump.AddCondition(IsNotSmashing);
            _dash.AddCondition(IsNotSmashActive);
            _smash.AddCondition(IsNotDashing);

            // At a wall the jump is a wall jump (WallComponent does it), not a regular or double one
            _jump.AddCondition(CannotWallJump);
            _wall.AddCondition(IsNotDashing);
            _wall.AddCondition(IsNotSmashActive);

            // A ground attack holds speed itself (lunge and stop); no attack during other committing mechanics
            _run.AddCondition(IsNotGroundAttacking);
            _attack.AddCondition(IsNotDashing);
            _attack.AddCondition(IsNotSmashActive);
            _attack.AddCondition(IsNotSlopeSliding);
            _attack.AddCondition(IsNotOnLedge);
            _attack.AddCondition(IsNotOnLadder);
            _attack.AddCondition(IsNotOnWall);
        }

        private bool IsNotGroundAttacking() => !_attack.IsGroundAttacking;

        private bool IsNotOnWall() => !_wall.IsOnWall;

        private bool CannotWallJump() => !_wall.CanWallJump;

        private bool IsNotDashing() => !_dash.IsDashing;

        private bool IsNotSmashing() => !_smash.IsSmashing;

        private bool IsNotSmashActive() => !_smash.IsActive;

        private bool IsNotSlopeSliding() => !_slopeSlide.IsSliding;

        private bool IsNotCrouching() => !_crouch.IsCrouching;

        private bool CanStandUp() => _crouch.CanStand;

        private bool IsNotOnLedge() => !_ledge.IsActive;

        private bool IsNotOnLadder() => !_ladder.IsClimbing;

        private bool IsNotOverLadderTop() => !_ladder.IsOverLadderTop;
    }
}
```

- [ ] **Шаг 4: переименовать файл** — `Unity_RunCommand`:

```csharp
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string SCRIPT_PATH = "Assets/Game/Scripts/Gameplay/Character/Player.cs";

    public void Execute(ExecutionResult result)
    {
        string error = AssetDatabase.RenameAsset(SCRIPT_PATH, "Character");
        if (!string.IsNullOrEmpty(error))
            throw new System.InvalidOperationException(error);

        AssetDatabase.Refresh();
        result.Log("Renamed {0} to Character.cs", SCRIPT_PATH);
    }
}
```

  Проверить: `Assets/Game/Scripts/Gameplay/Character/Character.cs` и `Character.cs.meta` на диске, GUID в `.meta` прежний
  (`984bf9ca988bc9b49aab8192d4ae2efd` — тот, на который ссылается `Player.prefab`).

- [ ] **Шаг 5: стенд.** В `Assets/Game/Tests/PlayMode/CharacterTestRig.cs`:

  Найти: `public Player Player { get; private set; }` → заменить на `public Character Player { get; private set; }`

  Найти: `public CharacterMovementConfig Config => _prefab.GetComponent<Player>().MovementConfig;` → заменить на
  `public CharacterMovementConfig Config => _prefab.GetComponent<Character>().MovementConfig;`

  Найти: `public Player SpawnPlayer(Vector2 feet)` → заменить на `public Character SpawnPlayer(Vector2 feet)`

  Найти: `Player = go.GetComponent<Player>();` → заменить на `Player = go.GetComponent<Character>();`

  Найти: `public Player SpawnGrounded(Vector2 feet)` → заменить на `public Character SpawnGrounded(Vector2 feet)`

- [ ] **Шаг 6: комментарий атаки.** В `AttackComponent.cs` (файл на русском, правим только идентификатор):
  `(бег ждёт, см. Player)` → `(бег ждёт, см. Character)`.

- [ ] **Шаг 7: компиляция и префаб.** `AssetDatabase.Refresh()`, `Unity_GetConsoleLogs` — ошибок нет. Затем
  `Unity_RunCommand`, чтобы префабы и сцены перезаписали устаревший `m_EditorClassIdentifier: Game::Gameplay.Player`:

```csharp
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string PLAYER_PATH = "Assets/Game/Prefabs/Characters/Player.prefab";

    public void Execute(ExecutionResult result)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PATH);
        if (prefab.GetComponent<Gameplay.Character>() == null)
            throw new System.InvalidOperationException("Player.prefab lost its orchestrator");

        PrefabUtility.SavePrefabAsset(prefab);
        result.Log("Player.prefab: Character on the root, prefab re-saved");
    }
}
```

  `git diff Assets/Game/Prefabs/Characters/Player.prefab` — меняется только `m_EditorClassIdentifier` на
  `Game::Gameplay.Character` (ссылки по GUID те же). Сцены (`Sandbox_Locomotion`, `Game.unity`) не пересохранять —
  в `Sandbox_Locomotion` чужие правки; идентификатор там обновится при следующем сохранении пользователем.

- [ ] **Шаг 8: все тесты.** `Run All Tests`. Ожидается: `PlayerPrefab_RootHasCharacterOrchestrator` зелёный, всё
  остальное — как в базовом прогоне задачи 0.

- [ ] **Шаг 9: коммит** (отдельный — переименование; только с разрешения пользователя, перед ним сводка):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Character.cs Assets/Game/Scripts/Gameplay/Character/Character.cs.meta Assets/Game/Scripts/Gameplay/Character/Player.cs Assets/Game/Scripts/Gameplay/Character/Player.cs.meta Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackComponent.cs Assets/Game/Prefabs/Characters/Player.prefab Assets/Game/Tests/PlayMode/CharacterTestRig.cs Assets/Game/Tests/EditMode/CharacterPrefabTests.cs Assets/Game/Tests/EditMode/CharacterPrefabTests.cs.meta Assets/AI/Docs/Stage4_EnemyAI.md Assets/AI/Docs/Stage4_EnemyAI.md.meta Assets/AI/Docs/Stage4_EnemyAI_Plan.md Assets/AI/Docs/Stage4_EnemyAI_Plan.md.meta
git commit -F - <<'EOF'
Rename Player orchestrator to Character

The orchestrator is shared by the player and the upcoming enemies, so it
is named after the entity rather than the role. The script keeps its GUID,
so prefab and scene references stay intact; comments are now in English.
Adds the enemy AI stage spec and implementation plan.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 2: ядро машины состояний

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Core/StateMachine/IState.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Core/StateMachine/StateMachine.cs`
- Тест: `Assets/Game/Tests/EditMode/StateMachineTests.cs`

**Интерфейсы:**
- Использует: —
- Отдаёт (задачам 4–12): `interface IState { void Enter(); void Tick(float dt); void Exit(); }`;
  `sealed class StateMachine<TId> : IState where TId : struct, Enum` —
  `event Action<TId, TId> OnStateChanged` (from, to); `TId Current`; `float TimeInState`; `bool IsRunning`;
  `void Add(TId id, IState state)`; `void AddTransition(TId from, TId to, Func<bool> condition)`;
  `void AddAnyTransition(TId to, Func<bool> condition)`; `void SetInitial(TId id)`; `void Enter()`;
  `void Tick(float dt)`; `void Exit()`.

- [ ] **Шаг 1: заглушки** (чтобы тесты компилировались и падали на проверках).
  `Assets/Game/Scripts/Gameplay/Core/StateMachine/IState.cs`:

```csharp
namespace Gameplay
{
    /// <summary>A state of a StateMachine: entered once, ticked every step while current, exited once.</summary>
    public interface IState
    {
        void Enter();

        void Tick(float dt);

        void Exit();
    }
}
```

  `Assets/Game/Scripts/Gameplay/Core/StateMachine/StateMachine.cs`:

```csharp
using System;

namespace Gameplay
{
    public sealed class StateMachine<TId> : IState where TId : struct, Enum
    {
        public event Action<TId, TId> OnStateChanged;

        public TId Current { get; private set; }
        public float TimeInState { get; private set; }
        public bool IsRunning { get; private set; }

        public void Add(TId id, IState state) { }

        public void AddTransition(TId from, TId to, Func<bool> condition) { }

        public void AddAnyTransition(TId to, Func<bool> condition) { }

        public void SetInitial(TId id) { }

        public void Enter() { }

        public void Tick(float dt) { }

        public void Exit() { }
    }
}
```

- [ ] **Шаг 2: тесты** — `Assets/Game/Tests/EditMode/StateMachineTests.cs`:

```csharp
using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Gameplay.Tests
{
    public class StateMachineTests
    {
        private enum Id
        {
            A,
            B,
            C
        }

        private sealed class FakeState : IState
        {
            private readonly string _name;
            private readonly List<string> _log;

            public FakeState(string name, List<string> log)
            {
                _name = name;
                _log = log;
            }

            public float Ticked { get; private set; }

            public void Enter() => _log.Add($"{_name}.Enter");

            public void Tick(float dt)
            {
                Ticked += dt;
                _log.Add($"{_name}.Tick");
            }

            public void Exit() => _log.Add($"{_name}.Exit");
        }

        private readonly List<string> _log = new();
        private StateMachine<Id> _machine;
        private FakeState _a;
        private FakeState _b;
        private FakeState _c;

        [SetUp]
        public void SetUp()
        {
            _log.Clear();
            _a = new FakeState("A", _log);
            _b = new FakeState("B", _log);
            _c = new FakeState("C", _log);

            _machine = new StateMachine<Id>();
            _machine.Add(Id.A, _a);
            _machine.Add(Id.B, _b);
            _machine.Add(Id.C, _c);
            _machine.SetInitial(Id.A);
        }

        [Test]
        public void Enter_EntersInitialState()
        {
            _machine.Enter();

            Assert.IsTrue(_machine.IsRunning);
            Assert.AreEqual(Id.A, _machine.Current);
            CollectionAssert.AreEqual(new[] { "A.Enter" }, _log);
        }

        [Test]
        public void Enter_WithoutInitial_Throws()
        {
            var machine = new StateMachine<Id>();
            machine.Add(Id.A, _a);

            Assert.Throws<InvalidOperationException>(machine.Enter);
        }

        [Test]
        public void Add_SameIdTwice_Throws()
        {
            Assert.Throws<ArgumentException>(() => _machine.Add(Id.A, _b));
        }

        [Test]
        public void Tick_NoTransition_TicksCurrentAndCountsTime()
        {
            _machine.Enter();

            _machine.Tick(0.1f);
            _machine.Tick(0.1f);

            Assert.AreEqual(0.2f, _a.Ticked, 1e-5f);
            Assert.AreEqual(0.2f, _machine.TimeInState, 1e-5f);
        }

        [Test]
        public void Tick_TransitionTrue_ExitsEntersAndTicksNewStateInSameTick()
        {
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.Enter();
            _log.Clear();

            _machine.Tick(0.1f);

            CollectionAssert.AreEqual(new[] { "A.Exit", "B.Enter", "B.Tick" }, _log);
            Assert.AreEqual(Id.B, _machine.Current);
            Assert.AreEqual(0.1f, _machine.TimeInState, 1e-5f);
        }

        [Test]
        public void Tick_FirstTrueTransitionInAddOrderWins()
        {
            _machine.AddTransition(Id.A, Id.B, () => false);
            _machine.AddTransition(Id.A, Id.C, () => true);
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.Enter();

            _machine.Tick(0.1f);

            Assert.AreEqual(Id.C, _machine.Current);
        }

        [Test]
        public void Tick_AtMostOneTransitionPerTick()
        {
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.AddTransition(Id.B, Id.C, () => true);
            _machine.Enter();

            _machine.Tick(0.1f);
            Assert.AreEqual(Id.B, _machine.Current);

            _machine.Tick(0.1f);
            Assert.AreEqual(Id.C, _machine.Current);
        }

        [Test]
        public void Tick_AnyTransitionHasPriority()
        {
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.AddAnyTransition(Id.C, () => true);
            _machine.Enter();

            _machine.Tick(0.1f);

            Assert.AreEqual(Id.C, _machine.Current);
        }

        [Test]
        public void Tick_AnyTransitionToCurrentState_Skipped()
        {
            _machine.AddAnyTransition(Id.A, () => true);
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.Enter();
            _log.Clear();

            _machine.Tick(0.1f);

            Assert.AreEqual(Id.B, _machine.Current, "Any → A is skipped while in A, A → B fires");
            CollectionAssert.DoesNotContain(_log, "A.Enter");
        }

        [Test]
        public void Tick_TransitionToMissingState_Throws()
        {
            var machine = new StateMachine<Id>();
            machine.Add(Id.A, _a);
            machine.SetInitial(Id.A);
            machine.AddTransition(Id.A, Id.B, () => true);
            machine.Enter();

            Assert.Throws<InvalidOperationException>(() => machine.Tick(0.1f));
        }

        [Test]
        public void OnStateChanged_ReportsFromAndTo()
        {
            var changes = new List<(Id, Id)>();
            _machine.OnStateChanged += (from, to) => changes.Add((from, to));
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.Enter();

            _machine.Tick(0.1f);

            CollectionAssert.AreEqual(new[] { (Id.A, Id.B) }, changes);
        }

        [Test]
        public void Exit_ExitsCurrentAndStopsTicking()
        {
            _machine.Enter();
            _machine.Exit();
            _log.Clear();

            _machine.Tick(0.1f);

            Assert.IsFalse(_machine.IsRunning);
            CollectionAssert.IsEmpty(_log);
        }

        [Test]
        public void Enter_AfterExit_RestartsFromInitial()
        {
            _machine.AddTransition(Id.A, Id.B, () => true);
            _machine.Enter();
            _machine.Tick(0.1f);
            _machine.Exit();

            _machine.Enter();

            Assert.AreEqual(Id.A, _machine.Current);
            Assert.AreEqual(0f, _machine.TimeInState);
        }

        [Test]
        public void Nested_MachineAsState_EntersTicksAndExitsInnerState()
        {
            var inner = new StateMachine<Id>();
            inner.Add(Id.A, new FakeState("X", _log));
            inner.SetInitial(Id.A);

            var outer = new StateMachine<Id>();
            outer.Add(Id.A, inner);
            outer.Add(Id.B, _b);
            outer.SetInitial(Id.A);
            bool leave = false;
            outer.AddTransition(Id.A, Id.B, () => leave);

            outer.Enter();
            outer.Tick(0.1f);
            leave = true;
            outer.Tick(0.1f);

            CollectionAssert.AreEqual(new[] { "X.Enter", "X.Tick", "X.Exit", "B.Enter", "B.Tick" }, _log);
        }
    }
}
```

- [ ] **Шаг 3: Red.** `Refresh`, консоль без ошибок компиляции, `Run EditMode Tests`. Ожидается: тесты
  `StateMachineTests` красные (заглушки ничего не делают; `Throws`-тесты — «Expected exception»), остальные как в
  базовом прогоне.

- [ ] **Шаг 4: реализация** — `Assets/Game/Scripts/Gameplay/Core/StateMachine/StateMachine.cs` целиком:

```csharp
using System;
using System.Collections.Generic;

namespace Gameplay
{
    /// <summary>
    /// Finite state machine with states keyed by an enum. Each Tick checks the transitions — any-state ones first,
    /// then those of the current state, in the order they were added — switches at most once (Exit → Enter) and
    /// ticks the current state. Time comes only from Tick(dt), so it runs the same in tests with manual steps.
    /// The machine is a state itself: it can be nested into another machine (hierarchical FSM).
    /// </summary>
    public sealed class StateMachine<TId> : IState where TId : struct, Enum
    {
        private readonly struct Transition
        {
            public readonly TId To;
            public readonly Func<bool> Condition;

            public Transition(TId to, Func<bool> condition)
            {
                To = to;
                Condition = condition;
            }
        }

        private static readonly EqualityComparer<TId> Comparer = EqualityComparer<TId>.Default;

        /// <summary>Switched from one state to another (not raised on Enter).</summary>
        public event Action<TId, TId> OnStateChanged;

        private readonly Dictionary<TId, IState> _states = new();
        private readonly Dictionary<TId, List<Transition>> _transitions = new();
        private readonly List<Transition> _anyTransitions = new();

        private TId _initial;
        private bool _hasInitial;
        private IState _current;

        public TId Current { get; private set; }
        public float TimeInState { get; private set; }
        public bool IsRunning => _current != null;

        public void Add(TId id, IState state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (_states.ContainsKey(id))
                throw new ArgumentException($"State {id} is already added", nameof(id));

            _states.Add(id, state);
        }

        public void AddTransition(TId from, TId to, Func<bool> condition)
        {
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));

            if (!_transitions.TryGetValue(from, out List<Transition> list))
            {
                list = new List<Transition>();
                _transitions.Add(from, list);
            }

            list.Add(new Transition(to, condition));
        }

        /// <summary>Transition from any state; never fires into the state that is already current.</summary>
        public void AddAnyTransition(TId to, Func<bool> condition)
        {
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));

            _anyTransitions.Add(new Transition(to, condition));
        }

        public void SetInitial(TId id)
        {
            _initial = id;
            _hasInitial = true;
        }

        public void Enter()
        {
            if (IsRunning)
                return;
            if (!_hasInitial)
                throw new InvalidOperationException("Initial state is not set");

            Current = _initial;
            TimeInState = 0f;
            _current = Get(_initial);
            _current.Enter();
        }

        public void Tick(float dt)
        {
            if (!IsRunning)
                return;

            if (TryGetTransition(out TId next))
                ChangeTo(next);

            _current.Tick(dt);
            TimeInState += dt;
        }

        public void Exit()
        {
            if (!IsRunning)
                return;

            IState current = _current;
            _current = null;
            current.Exit();
        }

        private bool TryGetTransition(out TId next)
        {
            foreach (Transition transition in _anyTransitions)
            {
                if (!Comparer.Equals(transition.To, Current) && transition.Condition())
                {
                    next = transition.To;
                    return true;
                }
            }

            if (_transitions.TryGetValue(Current, out List<Transition> list))
            {
                foreach (Transition transition in list)
                {
                    if (transition.Condition())
                    {
                        next = transition.To;
                        return true;
                    }
                }
            }

            next = default;
            return false;
        }

        private void ChangeTo(TId next)
        {
            IState state = Get(next);
            TId previous = Current;

            _current.Exit();
            Current = next;
            TimeInState = 0f;
            _current = state;
            _current.Enter();

            OnStateChanged?.Invoke(previous, next);
        }

        private IState Get(TId id) =>
            _states.TryGetValue(id, out IState state)
                ? state
                : throw new InvalidOperationException($"State {id} is not added");
    }
}
```

- [ ] **Шаг 5: Green.** `Refresh`, консоль чистая, `Run EditMode Tests` — `StateMachineTests` зелёные.

- [ ] **Шаг 6: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Core/StateMachine Assets/Game/Scripts/Gameplay/Core/StateMachine.meta Assets/Game/Tests/EditMode/StateMachineTests.cs Assets/Game/Tests/EditMode/StateMachineTests.cs.meta
git commit -F - <<'EOF'
Add generic state machine

StateMachine<TId> keys states by an enum, checks any-state transitions
first and then those of the current state in the order they were added,
switches at most once per tick and ticks the new state in the same tick.
Time comes only from Tick(dt), and the machine is a state itself, so it
can be nested later.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---
### Задача 3: враг как сущность — префаб, конфиги, команды, каркас контроллера, стенд

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Components/AI/EnemyAIConfig.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyCommands.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyAIContext.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyAIController.cs`
- Создать (через Unity): `Assets/Game/Configs/EnemyMovementConfig.asset`, `Assets/Game/Configs/EnemyAIConfig.asset`,
  `Assets/Game/Prefabs/Characters/Enemy.prefab`
- Изменить (через Unity): `ProjectSettings/Physics2DSettings.asset`
- Изменить: `Assets/Game/Tests/PlayMode/CharacterTestRig.cs`
- Создать: `Assets/Game/Tests/PlayMode/EnemyTestBase.cs`
- Тест: `Assets/Game/Tests/EditMode/EnemyCommandsTests.cs`, `EnemyAIConfigTests.cs`, `EnemyAIContextTests.cs`;
  `Assets/Game/Tests/PlayMode/EnemyEntityTests.cs`

**Интерфейсы:**
- Использует: `Character` (задача 1).
- Отдаёт:
  - `EnemyAIConfig : ScriptableObject` — свойства только на чтение (полный список — в коде шага 1), `OnValidate`.
  - `EnemyCommands`: `float Move`, `bool Crouch`, `SetMove(float)`, `SetCrouch(bool)`, `Face(int)`,
    `PressJump(float holdTime)`, `DropThrough()`, `PressAttack()`, `PressDash(int)`, `PressSmash()`, `Clear()`;
    для контроллера — `TakeFace(out int)`, `TakeJumpPress()`, `TakeDrop()`, `TakeAttackPress()`, `TakeSmashPress()`,
    `TakeDashPress(out int)`, `TickJumpRelease(float dt)`.
  - `EnemyAIContext(EnemyAIConfig config, Character self, EnemyCommands commands, Object owner, int seed)`:
    `Config`, `Self`, `Commands`, `Owner`, `Movement`, `Position`, `Facing`, `IsGrounded`, `Reseed(int)`,
    `double NextRandom()`, `bool Chance(float)`, `int Range(int min, int max)` (обе границы включительно),
    `static int Sign(float)`.
  - `EnemyAIController` (`[DefaultExecutionOrder(-50)]`): `Character Character`, `EnemyAIConfig Config`,
    `EnemyCommands Commands`, `bool IsThinking` (по умолчанию `true`), `SetSeed(int)`; поля `_config`, `_character`.
  - Стенд: `const ENEMY_PREFAB_PATH`, `EnemyAIController SpawnEnemy(Vector2 feet, int facing = 1)`,
    `IReadOnlyList<EnemyAIController> Enemies`, `EnemyAIConfig EnemyAI` (копия на тест),
    `CharacterMovementConfig EnemyMovement`, `SetEnemyAI(string field, float|int|bool value)`.
  - `EnemyTestBase : CharacterTestBase`: `AI`, `EnemyMovement`, `HalfWidth`, `SpawnEnemy`, `SpawnEnemyGrounded`,
    `X(ai)`, `Y(ai)`, `Set(field, value)`, `Calm()`, `DisableAttacks()`.

- [ ] **Шаг 1: конфиг ИИ** — `Assets/Game/Scripts/Gameplay/Character/Components/AI/EnemyAIConfig.cs`. Сначала с пустым
  `OnValidate` (тело — шаг 4):

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// All numbers of an enemy brain: sight, patrol, path probes, chase, dash, attacks, retreat, group, abilities.
    /// One asset per enemy type, editable in Play Mode. Jump limits are not here — they come from the
    /// CharacterMovementConfig of the same enemy, reduced by the margins below. Layer masks are set in the asset.
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyAIConfig", menuName = "Game/Enemy AI Config")]
    public class EnemyAIConfig : ScriptableObject
    {
        private const float MIN_PROBE_STEP = 0.05f;

        [Header("Sight")]
        [Tooltip("Sees a target in front of it this far")]
        [SerializeField] private float _sightRange = 14f;
        [Tooltip("Sees a target behind its back this far")]
        [SerializeField] private float _sightRangeBehind = 4f;
        [Tooltip("A target already seen stays visible up to this distance, whichever way the enemy faces")]
        [SerializeField] private float _loseRange = 20f;
        [Tooltip("Eye height above the feet: the line of sight starts here")]
        [SerializeField] private float _eyeHeight = 1.5f;
        [Tooltip("Layers of possible targets")]
        [SerializeField] private LayerMask _targetMask;
        [Tooltip("Layers that block the view (one-way platforms never do)")]
        [SerializeField] private LayerMask _sightBlockMask;
        [Tooltip("Reaction: stands and turns this long before chasing")]
        [SerializeField] private float _noticeTime = 0.3f;
        [Tooltip("Searches for a lost target at most this long")]
        [SerializeField] private float _memoryTime = 4f;
        [Tooltip("Looks around at the last known position this long")]
        [SerializeField] private float _searchLookTime = 1.5f;

        [Header("Patrol")]
        [Tooltip("Patrol speed as a share of the run")]
        [SerializeField, Range(0f, 1f)] private float _patrolInput = 0.4f;
        [Tooltip("Stands at an edge or a wall this long before turning around")]
        [SerializeField] private float _edgePause = 0.6f;
        [Tooltip("After a turn the next one waits this long")]
        [SerializeField] private float _turnCooldown = 0.3f;

        [Header("Path")]
        [Tooltip("The edge probe looks this far in front of the leading foot")]
        [SerializeField] private float _edgeProbeAhead = 0.6f;
        [Tooltip("A drop deeper than this in front is an edge")]
        [SerializeField] private float _edgeDropHeight = 1.2f;
        [Tooltip("A wall closer than this in front blocks the way")]
        [SerializeField] private float _wallProbeDistance = 0.3f;
        [Tooltip("Step of the probes across a gap and along the ground")]
        [SerializeField] private float _gapProbeStep = 0.5f;
        [Tooltip("Share of the real jump height the AI relies on")]
        [SerializeField, Range(0.1f, 1f)] private float _jumpHeightMargin = 0.9f;
        [Tooltip("Share of the real jump distance the AI relies on")]
        [SerializeField, Range(0.1f, 1f)] private float _jumpReachMargin = 0.7f;
        [Tooltip("Jumps up toward a higher target this close horizontally")]
        [SerializeField] private float _jumpTriggerDistance = 4f;
        [Tooltip("Drops through a one-way platform toward a lower target this close horizontally")]
        [SerializeField] private float _dropAlign = 1f;
        [Tooltip("Layers of allies (other enemies)")]
        [SerializeField] private LayerMask _allyMask;
        [Tooltip("Keeps this gap to an ally in front")]
        [SerializeField] private float _allySpacing = 1.5f;

        [Header("Chase")]
        [Tooltip("Stops this close to the target when it may attack")]
        [SerializeField] private float _chaseStopDistance = 1.8f;
        [Tooltip("A height difference up to this still counts as the same level")]
        [SerializeField] private float _sameLevelHeight = 0.6f;
        [Tooltip("No progress toward the target this long — gives up")]
        [SerializeField] private float _unreachableTimeout = 2f;
        [Tooltip("Getting closer by less than this is not progress")]
        [SerializeField] private float _progressEpsilon = 0.5f;
        [Tooltip("After giving up ignores the target this long...")]
        [SerializeField] private float _giveUpCooldown = 4f;
        [Tooltip("...unless the target comes this close")]
        [SerializeField] private float _closeAlertRange = 3f;
        [Tooltip("Losing the target switches Chase to Search only after this long in Chase")]
        [SerializeField] private float _minStateTime = 0.2f;

        [Header("Dash")]
        [Tooltip("Dashes toward a target no farther than this")]
        [SerializeField] private float _dashMaxDistance = 18f;
        [SerializeField, Range(0f, 1f)] private float _dashChance = 0.5f;
        [Tooltip("A dash is considered at most this often")]
        [SerializeField] private float _dashUseCooldown = 2f;

        [Header("Attack")]
        [Tooltip("Stands still and flashes this long before an attack from the ground")]
        [SerializeField] private float _windupTime = 0.3f;
        [Tooltip("Flash colour of the windup")]
        [SerializeField] private Color _tellColor = Color.white;
        [Tooltip("Stands still after an attack — the player's window")]
        [SerializeField] private float _recoverTime = 0.4f;
        [Tooltip("Pause between two attacks")]
        [SerializeField] private float _attackCooldown = 0.6f;
        [Tooltip("Weight multiplier for repeating the previous attack")]
        [SerializeField, Range(0f, 1f)] private float _repeatPenalty = 0.3f;

        [Header("Combo")]
        [SerializeField] private float _comboWeight = 3f;
        [SerializeField] private float _comboCooldown;
        [SerializeField] private float _comboRange = 2.5f;
        [SerializeField] private int _minComboHits = 1;
        [SerializeField] private int _maxComboHits = 3;

        [Header("Crouch Slash")]
        [SerializeField] private float _crouchSlashWeight = 2f;
        [SerializeField] private float _crouchSlashCooldown = 1f;
        [SerializeField] private float _crouchRange = 2.5f;

        [Header("Air Slash")]
        [SerializeField] private float _airSlashWeight = 2f;
        [SerializeField] private float _airSlashCooldown = 1.5f;
        [SerializeField] private float _airRange = 3f;
        [Tooltip("The target stands at least this much higher")]
        [SerializeField] private float _airMinHeight = 1.5f;
        [Tooltip("Slashes when its feet are this close to the target's feet height")]
        [SerializeField] private float _airStrikeHeight = 0.8f;

        [Header("Smash")]
        [SerializeField] private float _smashWeight = 1f;
        [SerializeField] private float _smashCooldown = 3f;
        [Tooltip("Leaps at a target on the ground this close and smashes down on it")]
        [SerializeField] private float _smashLeapRange = 6f;
        [Tooltip("Dives when horizontally this close above the target")]
        [SerializeField] private float _smashAlign = 0.8f;

        [Header("Retreat")]
        [SerializeField, Range(0f, 1f)] private float _retreatChance = 0.5f;
        [SerializeField] private float _retreatTime = 0.6f;
        [SerializeField, Range(0f, 1f)] private float _retreatRollChance = 0.3f;

        [Header("Group")]
        [Tooltip("Without a free attack slot waits this far from the target")]
        [SerializeField] private float _waitDistance = 5f;

        [Header("Abilities")]
        [SerializeField] private bool _canJump = true;
        [SerializeField] private bool _canDash = true;
        [SerializeField] private bool _canAirSlash = true;
        [SerializeField] private bool _canCrouchSlash = true;
        [SerializeField] private bool _canSmash = true;

        [Header("Random")]
        [Tooltip("0 — a new random seed on every start")]
        [SerializeField] private int _randomSeed;

        public float SightRange => _sightRange;
        public float SightRangeBehind => _sightRangeBehind;
        public float LoseRange => _loseRange;
        public float EyeHeight => _eyeHeight;
        public LayerMask TargetMask => _targetMask;
        public LayerMask SightBlockMask => _sightBlockMask;
        public float NoticeTime => _noticeTime;
        public float MemoryTime => _memoryTime;
        public float SearchLookTime => _searchLookTime;

        public float PatrolInput => _patrolInput;
        public float EdgePause => _edgePause;
        public float TurnCooldown => _turnCooldown;

        public float EdgeProbeAhead => _edgeProbeAhead;
        public float EdgeDropHeight => _edgeDropHeight;
        public float WallProbeDistance => _wallProbeDistance;
        public float GapProbeStep => _gapProbeStep;
        public float JumpHeightMargin => _jumpHeightMargin;
        public float JumpReachMargin => _jumpReachMargin;
        public float JumpTriggerDistance => _jumpTriggerDistance;
        public float DropAlign => _dropAlign;
        public LayerMask AllyMask => _allyMask;
        public float AllySpacing => _allySpacing;

        public float ChaseStopDistance => _chaseStopDistance;
        public float SameLevelHeight => _sameLevelHeight;
        public float UnreachableTimeout => _unreachableTimeout;
        public float ProgressEpsilon => _progressEpsilon;
        public float GiveUpCooldown => _giveUpCooldown;
        public float CloseAlertRange => _closeAlertRange;
        public float MinStateTime => _minStateTime;

        public float DashMaxDistance => _dashMaxDistance;
        public float DashChance => _dashChance;
        public float DashUseCooldown => _dashUseCooldown;

        public float WindupTime => _windupTime;
        public Color TellColor => _tellColor;
        public float RecoverTime => _recoverTime;
        public float AttackCooldown => _attackCooldown;
        public float RepeatPenalty => _repeatPenalty;

        public float ComboWeight => _comboWeight;
        public float ComboCooldown => _comboCooldown;
        public float ComboRange => _comboRange;
        public int MinComboHits => _minComboHits;
        public int MaxComboHits => _maxComboHits;

        public float CrouchSlashWeight => _crouchSlashWeight;
        public float CrouchSlashCooldown => _crouchSlashCooldown;
        public float CrouchRange => _crouchRange;

        public float AirSlashWeight => _airSlashWeight;
        public float AirSlashCooldown => _airSlashCooldown;
        public float AirRange => _airRange;
        public float AirMinHeight => _airMinHeight;
        public float AirStrikeHeight => _airStrikeHeight;

        public float SmashWeight => _smashWeight;
        public float SmashCooldown => _smashCooldown;
        public float SmashLeapRange => _smashLeapRange;
        public float SmashAlign => _smashAlign;

        public float RetreatChance => _retreatChance;
        public float RetreatTime => _retreatTime;
        public float RetreatRollChance => _retreatRollChance;

        public float WaitDistance => _waitDistance;

        public bool CanJump => _canJump;
        public bool CanDash => _canDash;
        public bool CanAirSlash => _canAirSlash;
        public bool CanCrouchSlash => _canCrouchSlash;
        public bool CanSmash => _canSmash;

        public int RandomSeed => _randomSeed;

        // Instead of [Min]: the old Odin in the project crashes drawing [Min] in Unity 6.5
        private void OnValidate()
        {
        }
    }
}
```

- [ ] **Шаг 2: заглушки команд и контекста** (тесты компилируются и падают на проверках).
  `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyCommands.cs`:

```csharp
namespace Gameplay
{
    public sealed class EnemyCommands
    {
        public float Move { get; private set; }
        public bool Crouch { get; private set; }

        public void SetMove(float input) { }
        public void SetCrouch(bool crouch) { }
        public void Face(int direction) { }
        public void PressJump(float holdTime) { }
        public void DropThrough() { }
        public void PressAttack() { }
        public void PressDash(int direction) { }
        public void PressSmash() { }
        public void Clear() { }

        public bool TakeFace(out int direction) { direction = 0; return false; }
        public bool TakeJumpPress() => false;
        public bool TakeDrop() => false;
        public bool TakeAttackPress() => false;
        public bool TakeSmashPress() => false;
        public bool TakeDashPress(out int direction) { direction = 0; return false; }
        public bool TickJumpRelease(float dt) => false;
    }
}
```

  `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyAIContext.cs`:

```csharp
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gameplay
{
    public sealed class EnemyAIContext
    {
        public EnemyAIContext(EnemyAIConfig config, Character self, EnemyCommands commands, Object owner, int seed) { }

        public void Reseed(int seed) { }
        public double NextRandom() => 0d;
        public bool Chance(float probability) => false;
        public int Range(int min, int max) => 0;
        public static int Sign(float value) => 0;
    }
}
```

- [ ] **Шаг 3: EditMode-тесты.** `Assets/Game/Tests/EditMode/EnemyCommandsTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class EnemyCommandsTests
    {
        private const float DT = 0.02f;

        private EnemyCommands _commands;

        [SetUp]
        public void SetUp() => _commands = new EnemyCommands();

        [Test]
        public void SetMove_ClampedToUnit()
        {
            _commands.SetMove(3f);
            Assert.AreEqual(1f, _commands.Move);

            _commands.SetMove(-3f);
            Assert.AreEqual(-1f, _commands.Move);
        }

        [Test]
        public void SetCrouch_Held()
        {
            _commands.SetCrouch(true);

            Assert.IsTrue(_commands.Crouch);
        }

        [Test]
        public void PressAttack_TakenOnce()
        {
            _commands.PressAttack();

            Assert.IsTrue(_commands.TakeAttackPress());
            Assert.IsFalse(_commands.TakeAttackPress());
        }

        [Test]
        public void PressSmash_TakenOnce()
        {
            _commands.PressSmash();

            Assert.IsTrue(_commands.TakeSmashPress());
            Assert.IsFalse(_commands.TakeSmashPress());
        }

        [Test]
        public void PressDash_TakenOnceWithDirection()
        {
            _commands.PressDash(-1);

            Assert.IsTrue(_commands.TakeDashPress(out int direction));
            Assert.AreEqual(-1, direction);
            Assert.IsFalse(_commands.TakeDashPress(out _));
        }

        [Test]
        public void Face_NormalizedToOne_ZeroIgnored()
        {
            _commands.Face(0);
            Assert.IsFalse(_commands.TakeFace(out _));

            _commands.Face(5);
            Assert.IsTrue(_commands.TakeFace(out int direction));
            Assert.AreEqual(1, direction);
            Assert.IsFalse(_commands.TakeFace(out _));
        }

        [Test]
        public void PressJump_ZeroHold_ReleasedOnFirstStep()
        {
            _commands.PressJump(0f);

            Assert.IsTrue(_commands.TakeJumpPress());
            Assert.IsTrue(_commands.TickJumpRelease(DT));
            Assert.IsFalse(_commands.TickJumpRelease(DT));
        }

        [Test]
        public void PressJump_Hold_ReleasedWhenHoldTimeRunsOut()
        {
            const float HOLD = 0.1f;
            _commands.PressJump(HOLD);

            int calls = 1;
            while (!_commands.TickJumpRelease(DT) && calls < 100)
                calls++;

            Assert.AreEqual(Mathf.RoundToInt(HOLD / DT), calls);
        }

        [Test]
        public void DropThrough_TakenOnce_JumpReleasedOnSameStep()
        {
            _commands.DropThrough();

            Assert.IsTrue(_commands.TakeDrop());
            Assert.IsFalse(_commands.TakeDrop());
            Assert.IsTrue(_commands.TickJumpRelease(DT));
        }

        [Test]
        public void Clear_ReleasesEverything()
        {
            _commands.SetMove(1f);
            _commands.SetCrouch(true);
            _commands.Face(1);
            _commands.PressAttack();
            _commands.PressJump(1f);

            _commands.Clear();

            Assert.AreEqual(0f, _commands.Move);
            Assert.IsFalse(_commands.Crouch);
            Assert.IsFalse(_commands.TakeFace(out _));
            Assert.IsFalse(_commands.TakeAttackPress());
            Assert.IsFalse(_commands.TakeJumpPress());
            Assert.IsFalse(_commands.TickJumpRelease(DT));
        }
    }
}
```

  `Assets/Game/Tests/EditMode/EnemyAIContextTests.cs`:

```csharp
using NUnit.Framework;

namespace Gameplay.Tests
{
    public class EnemyAIContextTests
    {
        private static EnemyAIContext Create(int seed) => new EnemyAIContext(null, null, new EnemyCommands(), null, seed);

        [Test]
        public void Chance_ZeroNever_OneAlways()
        {
            EnemyAIContext context = Create(7);

            for (int i = 0; i < 200; i++)
            {
                Assert.IsFalse(context.Chance(0f));
                Assert.IsTrue(context.Chance(1f));
            }
        }

        [Test]
        public void Chance_Half_AboutHalfOfDraws()
        {
            EnemyAIContext context = Create(7);
            int hits = 0;

            for (int i = 0; i < 2000; i++)
            {
                if (context.Chance(0.5f))
                    hits++;
            }

            Assert.That(hits / 2000f, Is.InRange(0.45f, 0.55f));
        }

        [Test]
        public void Range_BothBoundsInclusive()
        {
            EnemyAIContext context = Create(7);
            var seen = new bool[4];

            for (int i = 0; i < 500; i++)
            {
                int value = context.Range(1, 3);
                Assert.That(value, Is.InRange(1, 3));
                seen[value] = true;
            }

            Assert.IsTrue(seen[1] && seen[2] && seen[3], "Every value of 1..3 comes up");
            Assert.AreEqual(2, context.Range(2, 2));
            Assert.AreEqual(5, context.Range(5, 1), "Max below min — min");
        }

        [Test]
        public void Reseed_SameSeedSameSequence()
        {
            EnemyAIContext first = Create(42);
            EnemyAIContext second = Create(1);
            second.Reseed(42);

            for (int i = 0; i < 20; i++)
                Assert.AreEqual(first.NextRandom(), second.NextRandom());
        }

        [Test]
        public void Sign_MinusZeroPlus()
        {
            Assert.AreEqual(-1, EnemyAIContext.Sign(-0.5f));
            Assert.AreEqual(0, EnemyAIContext.Sign(0f));
            Assert.AreEqual(1, EnemyAIContext.Sign(2f));
        }
    }
}
```

  `Assets/Game/Tests/EditMode/EnemyAIConfigTests.cs`:

```csharp
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Gameplay.Tests
{
    public class EnemyAIConfigTests
    {
        private EnemyAIConfig _config;

        [SetUp]
        public void SetUp() => _config = ScriptableObject.CreateInstance<EnemyAIConfig>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        private void Set(string field, float value)
        {
            var serialized = new SerializedObject(_config);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void Set(string field, int value)
        {
            var serialized = new SerializedObject(_config);
            serialized.FindProperty(field).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void Validate() =>
            typeof(EnemyAIConfig).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_config, null);

        [Test]
        public void Validate_ComboHits_MinAtLeastOne_MaxNotBelowMin()
        {
            Set("_minComboHits", 0);
            Set("_maxComboHits", -2);

            Validate();

            Assert.AreEqual(1, _config.MinComboHits);
            Assert.AreEqual(1, _config.MaxComboHits);
        }

        [Test]
        public void Validate_SightRanges_BehindNotAboveFront_LoseNotBelowFront()
        {
            Set("_sightRange", 10f);
            Set("_sightRangeBehind", 15f);
            Set("_loseRange", 5f);

            Validate();

            Assert.AreEqual(10f, _config.SightRangeBehind);
            Assert.AreEqual(10f, _config.LoseRange);
        }

        [Test]
        public void Validate_StopDistanceWithinComboRange_WaitNotBelowStop()
        {
            Set("_comboRange", 2f);
            Set("_chaseStopDistance", 3f);
            Set("_waitDistance", 1f);

            Validate();

            Assert.AreEqual(2f, _config.ChaseStopDistance);
            Assert.AreEqual(2f, _config.WaitDistance);
        }

        [Test]
        public void Validate_NegativeValues_ClampedToZero()
        {
            Set("_noticeTime", -1f);
            Set("_windupTime", -1f);
            Set("_recoverTime", -1f);
            Set("_comboWeight", -1f);
            Set("_smashCooldown", -1f);

            Validate();

            Assert.AreEqual(0f, _config.NoticeTime);
            Assert.AreEqual(0f, _config.WindupTime);
            Assert.AreEqual(0f, _config.RecoverTime);
            Assert.AreEqual(0f, _config.ComboWeight);
            Assert.AreEqual(0f, _config.SmashCooldown);
        }

        [Test]
        public void Validate_ProbeStep_NeverZero()
        {
            Set("_gapProbeStep", 0f);

            Validate();

            Assert.Greater(_config.GapProbeStep, 0f, "Probe loops along the ground must advance");
        }

        [Test]
        public void Defaults_Consistent()
        {
            Assert.LessOrEqual(_config.ChaseStopDistance, _config.ComboRange);
            Assert.GreaterOrEqual(_config.WaitDistance, _config.ChaseStopDistance);
            Assert.GreaterOrEqual(_config.LoseRange, _config.SightRange);
            Assert.LessOrEqual(_config.MinComboHits, _config.MaxComboHits);
            Assert.IsTrue(_config.CanJump && _config.CanDash && _config.CanAirSlash && _config.CanCrouchSlash && _config.CanSmash);
            Assert.Greater(_config.ComboWeight, 0f);
        }
    }
}
```

- [ ] **Шаг 4: Red.** `Refresh`, консоль без ошибок компиляции, `Run EditMode Tests`. Ожидается: красные
  `EnemyCommandsTests` (кроме `Face_..._ZeroIgnored` — первая проверка проходит, вторая падает), `EnemyAIContextTests`
  и `Validate_*` у `EnemyAIConfigTests`; `Defaults_Consistent` зелёный сразу (поля с инициализаторами) — это проверка
  стартовых чисел, а не логики.

- [ ] **Шаг 5: реализация.** `EnemyAIConfig.OnValidate` — тело:

```csharp
        // Instead of [Min]: the old Odin in the project crashes drawing [Min] in Unity 6.5
        private void OnValidate()
        {
            _sightRange = Mathf.Max(0f, _sightRange);
            _sightRangeBehind = Mathf.Clamp(_sightRangeBehind, 0f, _sightRange);
            _loseRange = Mathf.Max(_loseRange, _sightRange);
            _eyeHeight = Mathf.Max(0f, _eyeHeight);
            _noticeTime = Mathf.Max(0f, _noticeTime);
            _memoryTime = Mathf.Max(0f, _memoryTime);
            _searchLookTime = Mathf.Max(0f, _searchLookTime);

            _edgePause = Mathf.Max(0f, _edgePause);
            _turnCooldown = Mathf.Max(0f, _turnCooldown);

            _edgeProbeAhead = Mathf.Max(0f, _edgeProbeAhead);
            _edgeDropHeight = Mathf.Max(0f, _edgeDropHeight);
            _wallProbeDistance = Mathf.Max(0f, _wallProbeDistance);
            _gapProbeStep = Mathf.Max(MIN_PROBE_STEP, _gapProbeStep);
            _jumpTriggerDistance = Mathf.Max(0f, _jumpTriggerDistance);
            _dropAlign = Mathf.Max(0f, _dropAlign);
            _allySpacing = Mathf.Max(0f, _allySpacing);

            _comboRange = Mathf.Max(0f, _comboRange);
            _chaseStopDistance = Mathf.Clamp(_chaseStopDistance, 0f, _comboRange);
            _waitDistance = Mathf.Max(_waitDistance, _chaseStopDistance);
            _sameLevelHeight = Mathf.Max(0f, _sameLevelHeight);
            _unreachableTimeout = Mathf.Max(0f, _unreachableTimeout);
            _progressEpsilon = Mathf.Max(0f, _progressEpsilon);
            _giveUpCooldown = Mathf.Max(0f, _giveUpCooldown);
            _closeAlertRange = Mathf.Max(0f, _closeAlertRange);
            _minStateTime = Mathf.Max(0f, _minStateTime);

            _dashMaxDistance = Mathf.Max(0f, _dashMaxDistance);
            _dashUseCooldown = Mathf.Max(0f, _dashUseCooldown);

            _windupTime = Mathf.Max(0f, _windupTime);
            _recoverTime = Mathf.Max(0f, _recoverTime);
            _attackCooldown = Mathf.Max(0f, _attackCooldown);

            _comboWeight = Mathf.Max(0f, _comboWeight);
            _comboCooldown = Mathf.Max(0f, _comboCooldown);
            _minComboHits = Mathf.Max(1, _minComboHits);
            _maxComboHits = Mathf.Max(_minComboHits, _maxComboHits);

            _crouchSlashWeight = Mathf.Max(0f, _crouchSlashWeight);
            _crouchSlashCooldown = Mathf.Max(0f, _crouchSlashCooldown);
            _crouchRange = Mathf.Max(0f, _crouchRange);

            _airSlashWeight = Mathf.Max(0f, _airSlashWeight);
            _airSlashCooldown = Mathf.Max(0f, _airSlashCooldown);
            _airRange = Mathf.Max(0f, _airRange);
            _airMinHeight = Mathf.Max(0f, _airMinHeight);
            _airStrikeHeight = Mathf.Max(0f, _airStrikeHeight);

            _smashWeight = Mathf.Max(0f, _smashWeight);
            _smashCooldown = Mathf.Max(0f, _smashCooldown);
            _smashLeapRange = Mathf.Max(0f, _smashLeapRange);
            _smashAlign = Mathf.Max(0f, _smashAlign);

            _retreatTime = Mathf.Max(0f, _retreatTime);
        }
```

  `EnemyCommands.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// "Virtual gamepad" of an enemy brain: states set the stick (Move, Crouch) and press buttons, the controller
    /// applies it all to the components every fixed step. Presses are one-shot — the controller takes each once;
    /// a pressed jump stays held for its hold time and is then released.
    /// </summary>
    public sealed class EnemyCommands
    {
        private const float HOLD_EPSILON = 1e-4f;

        private bool _jumpPressed;
        private bool _jumpHeld;
        private float _jumpHoldLeft;
        private bool _drop;
        private bool _attack;
        private bool _dash;
        private int _dashDirection;
        private bool _smash;
        private bool _hasFace;
        private int _face;

        public float Move { get; private set; }
        public bool Crouch { get; private set; }

        public void SetMove(float input) => Move = Mathf.Clamp(input, -1f, 1f);

        public void SetCrouch(bool crouch) => Crouch = crouch;

        /// <summary>Turn to a side; 0 is ignored. Applied after the move input, so it can back away facing the target.</summary>
        public void Face(int direction)
        {
            if (direction == 0)
                return;

            _face = direction > 0 ? 1 : -1;
            _hasFace = true;
        }

        /// <summary>Press jump now and keep it held holdTime seconds (TimeToApex or more — a full jump).</summary>
        public void PressJump(float holdTime)
        {
            _jumpPressed = true;
            _jumpHeld = true;
            _jumpHoldLeft = Mathf.Max(0f, holdTime);
        }

        /// <summary>Down + jump for one step: drops through the one-way platform under the feet.</summary>
        public void DropThrough()
        {
            _drop = true;
            _jumpHeld = true;
            _jumpHoldLeft = 0f;
        }

        public void PressAttack() => _attack = true;

        public void PressDash(int direction)
        {
            _dash = true;
            _dashDirection = direction;
        }

        public void PressSmash() => _smash = true;

        /// <summary>Everything released: no movement, nothing held, no pending presses.</summary>
        public void Clear()
        {
            Move = 0f;
            Crouch = false;
            _jumpPressed = false;
            _jumpHeld = false;
            _jumpHoldLeft = 0f;
            _drop = false;
            _attack = false;
            _dash = false;
            _smash = false;
            _hasFace = false;
        }

        public bool TakeFace(out int direction)
        {
            direction = _face;
            return Take(ref _hasFace);
        }

        public bool TakeJumpPress() => Take(ref _jumpPressed);

        public bool TakeDrop() => Take(ref _drop);

        public bool TakeAttackPress() => Take(ref _attack);

        public bool TakeSmashPress() => Take(ref _smash);

        public bool TakeDashPress(out int direction)
        {
            direction = _dashDirection;
            return Take(ref _dash);
        }

        /// <summary>One fixed step of the held jump: true on the step the button is released.</summary>
        public bool TickJumpRelease(float dt)
        {
            if (!_jumpHeld)
                return false;

            _jumpHoldLeft -= dt;
            if (_jumpHoldLeft > HOLD_EPSILON)
                return false;

            _jumpHeld = false;
            return true;
        }

        private static bool Take(ref bool flag)
        {
            bool value = flag;
            flag = false;
            return value;
        }
    }
}
```

  `EnemyAIContext.cs` целиком:

```csharp
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gameplay
{
    /// <summary>
    /// Shared data of one enemy brain: configs, the own character, commands, random and (later) sensors and timers.
    /// The controller builds it, states read and write through it. Random is per enemy and seeded — the same seed
    /// gives the same decisions, so tests are deterministic.
    /// </summary>
    public sealed class EnemyAIContext
    {
        private System.Random _random;

        public EnemyAIContext(EnemyAIConfig config, Character self, EnemyCommands commands, Object owner, int seed)
        {
            Config = config;
            Self = self;
            Commands = commands;
            Owner = owner;
            Reseed(seed);
        }

        public EnemyAIConfig Config { get; }
        public Character Self { get; }
        public EnemyCommands Commands { get; }

        /// <summary>Who holds attack slots on the target — the controller.</summary>
        public Object Owner { get; }

        public CharacterMovementConfig Movement => Self.MovementConfig;
        public Vector2 Position => Self.Rigidbody.position;
        public int Facing => Self.Run.FacingDirection;
        public bool IsGrounded => Self.Motor.IsGrounded;

        /// <summary>0 — a new random seed.</summary>
        public void Reseed(int seed) => _random = seed == 0 ? new System.Random() : new System.Random(seed);

        /// <summary>Uniform in [0, 1).</summary>
        public double NextRandom() => _random.NextDouble();

        public bool Chance(float probability) => probability >= 1f || (probability > 0f && NextRandom() < probability);

        /// <summary>Uniform integer from min to max, both inclusive; max below min gives min.</summary>
        public int Range(int min, int max) => max <= min ? min : _random.Next(min, max + 1);

        public static int Sign(float value) => value > 0f ? 1 : value < 0f ? -1 : 0;
    }
}
```

- [ ] **Шаг 6: Green (EditMode).** `Refresh`, консоль чистая, `Run EditMode Tests` — новые тесты зелёные.

- [ ] **Шаг 7: каркас контроллера** — `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyAIController.cs`:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Enemy brain on Enemy/Controllers. States press "virtual buttons" (EnemyCommands); the controller turns them
    /// into the same component calls PlayerInputController makes. Runs after the motor probe and before the
    /// movement mechanics (DefaultExecutionOrder −50), so the commands take effect in the same fixed step.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class EnemyAIController : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private Character _character;

        private readonly EnemyCommands _commands = new();
        private EnemyAIContext _context;

        public Character Character => _character;
        public EnemyAIConfig Config => _config;
        public EnemyCommands Commands => _commands;

        /// <summary>
        /// False — the brain is paused: states are not ticked, the current commands keep being applied
        /// (cutscenes, debugging, tests that drive the commands directly).
        /// </summary>
        public bool IsThinking { get; set; } = true;

        private void Awake() => _context = new EnemyAIContext(_config, _character, _commands, this, _config.RandomSeed);

        private void OnDisable()
        {
            _commands.Clear();
            ReleaseInput();
        }

        private void FixedUpdate() => Apply(Time.fixedDeltaTime);

        /// <summary>The same seed gives the same decisions (tests); 0 — a new random seed.</summary>
        public void SetSeed(int seed) => _context.Reseed(seed);

        private void Apply(float dt)
        {
            _character.Run.SetInput(_commands.Move);
            if (_commands.TakeFace(out int face))
                _character.Run.SetFacing(face);

            _character.Crouch.SetCrouchInput(_commands.Crouch);

            bool drop = _commands.TakeDrop();
            _character.Jump.SetFastFall(drop);
            if (_commands.TakeJumpPress() || drop)
                _character.Jump.Press();
            if (_commands.TickJumpRelease(dt))
                _character.Jump.Release();

            if (_commands.TakeAttackPress())
                _character.Attack.Press();
            if (_commands.TakeDashPress(out int dashDirection))
                _character.Dash.TryDash(dashDirection);
            if (_commands.TakeSmashPress())
                _character.Smash.TrySmash();
        }

        private void ReleaseInput()
        {
            _character.Run.SetInput(0f);
            _character.Crouch.SetCrouchInput(false);
            _character.Jump.SetFastFall(false);
            _character.Jump.Release();
        }
    }
}
```

  Порядок `TakeJumpPress() || drop` важен: нажатие прыжка забирается всегда, даже когда идёт спрыгивание.

- [ ] **Шаг 8: стенд.** В `Assets/Game/Tests/PlayMode/CharacterTestRig.cs`:

  После `public const string PLAYER_PREFAB_PATH = ...;` добавить:

```csharp
        public const string ENEMY_PREFAB_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";
```

  После `private const float SPAWN_LIFT = 0.02f;` добавить:

```csharp
        private const int ENEMY_SEED = 12345;
```

  После `private readonly GameObject _prefab;` добавить:

```csharp
        private readonly GameObject _enemyPrefab;
        private readonly List<EnemyAIController> _enemies = new();
        private EnemyAIConfig _enemyAI;
```

  В конструкторе после `_prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PREFAB_PATH);` (внутри того же
  `#if UNITY_EDITOR`) добавить:

```csharp
            _enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ENEMY_PREFAB_PATH);
```

  После свойства `public float Height => ...;` добавить:

```csharp
        /// <summary>Enemies spawned by SpawnEnemy, in spawn order.</summary>
        public IReadOnlyList<EnemyAIController> Enemies => _enemies;

        /// <summary>
        /// Copy of the enemy AI config for this test: SpawnEnemy gives it to every enemy, SetEnemyAI edits it.
        /// Edit it before SpawnEnemy — attack weights are read when the brain wakes up.
        /// </summary>
        public EnemyAIConfig EnemyAI
        {
            get
            {
                if (_enemyAI == null)
                    _enemyAI = Object.Instantiate(EnemyPrefab.GetComponentInChildren<EnemyAIController>(true).Config);
                return _enemyAI;
            }
        }

        /// <summary>Movement config of the enemy prefab (read-only in tests).</summary>
        public CharacterMovementConfig EnemyMovement => EnemyPrefab.GetComponent<Character>().MovementConfig;

        private GameObject EnemyPrefab
        {
            get
            {
                Assert.IsNotNull(_enemyPrefab, $"No prefab at {ENEMY_PREFAB_PATH}");
                return _enemyPrefab;
            }
        }
```

  Перед разделом `// ---------- Steps ----------` добавить раздел:

```csharp
        // ---------- Enemies ----------

        /// <summary>
        /// Enemy prefab with its feet at feet, facing facing. Controllers stay enabled — the AI thinks in the rig
        /// steps. Gets the test copy of the AI config and a fixed seed (different for each enemy of the test).
        /// </summary>
        public EnemyAIController SpawnEnemy(Vector2 feet, int facing = 1)
        {
            EnemyAIConfig config = EnemyAI;

            // Under an inactive parent the prefab does not wake up yet: the config is swapped before Awake
            var holder = new GameObject("EnemySpawn");
            holder.SetActive(false);
            GameObject go = Object.Instantiate(EnemyPrefab, feet + Vector2.up * SPAWN_LIFT, Quaternion.identity, holder.transform);
            AssignEnemyAI(go, config);
            go.transform.SetParent(null, true);
            Object.DestroyImmediate(holder);

            var ai = go.GetComponentInChildren<EnemyAIController>();
            ai.SetSeed(ENEMY_SEED + _enemies.Count);
            ai.Character.Run.SetFacing(facing);
            _enemies.Add(ai);
            Register(go);
            return ai;
        }

        public void SetEnemyAI(string field, float value)
        {
#if UNITY_EDITOR
            var serialized = new SerializedObject(EnemyAI);
            FindEnemyAIProperty(serialized, field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
        }

        public void SetEnemyAI(string field, int value)
        {
#if UNITY_EDITOR
            var serialized = new SerializedObject(EnemyAI);
            FindEnemyAIProperty(serialized, field).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
        }

        public void SetEnemyAI(string field, bool value)
        {
#if UNITY_EDITOR
            var serialized = new SerializedObject(EnemyAI);
            FindEnemyAIProperty(serialized, field).boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
        }

#if UNITY_EDITOR
        private static SerializedProperty FindEnemyAIProperty(SerializedObject serialized, string field)
        {
            SerializedProperty property = serialized.FindProperty(field);
            Assert.IsNotNull(property, $"EnemyAIConfig has no field {field}");
            return property;
        }
#endif

        /// <summary>Every "_config" field holding an EnemyAIConfig (controller, sensors) gets the test copy.</summary>
        private static void AssignEnemyAI(GameObject enemy, EnemyAIConfig config)
        {
#if UNITY_EDITOR
            foreach (MonoBehaviour behaviour in enemy.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var serialized = new SerializedObject(behaviour);
                SerializedProperty property = serialized.FindProperty("_config");
                if (property == null || property.propertyType != SerializedPropertyType.ObjectReference
                    || !(property.objectReferenceValue is EnemyAIConfig))
                    continue;

                property.objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
#endif
        }
```

  В `Dispose()` перед `Physics2D.simulationMode = _previousMode;` добавить:

```csharp
            _enemies.Clear();
            if (_enemyAI != null)
                Object.DestroyImmediate(_enemyAI);
```

- [ ] **Шаг 9: база тестов врагов** — `Assets/Game/Tests/PlayMode/EnemyTestBase.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    /// <summary>
    /// Base for enemy tests: spawn helpers and edits of the test copy of the AI config (call Set… before SpawnEnemy).
    /// </summary>
    public abstract class EnemyTestBase : CharacterTestBase
    {
        protected EnemyAIConfig AI => Rig.EnemyAI;
        protected CharacterMovementConfig EnemyMovement => Rig.EnemyMovement;
        protected float HalfWidth => Rig.HalfWidth;

        protected EnemyAIController SpawnEnemy(Vector2 feet, int facing = 1) => Rig.SpawnEnemy(feet, facing);

        protected EnemyAIController SpawnEnemyGrounded(Vector2 feet, int facing = 1)
        {
            EnemyAIController ai = Rig.SpawnEnemy(feet, facing);
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.IsGrounded, 2f), "Enemy did not land");
            return ai;
        }

        protected static float X(EnemyAIController ai) => ai.Character.Rigidbody.position.x;

        protected static float Y(EnemyAIController ai) => ai.Character.Rigidbody.position.y;

        protected void Set(string field, float value) => Rig.SetEnemyAI(field, value);

        protected void Set(string field, int value) => Rig.SetEnemyAI(field, value);

        protected void Set(string field, bool value) => Rig.SetEnemyAI(field, value);

        /// <summary>No random dashes, retreats and retreat rolls — movement tests stay deterministic.</summary>
        protected void Calm()
        {
            Set("_dashChance", 0f);
            Set("_retreatChance", 0f);
            Set("_retreatRollChance", 0f);
        }

        /// <summary>All attack weights to zero: the enemy never attacks.</summary>
        protected void DisableAttacks()
        {
            Set("_comboWeight", 0f);
            Set("_crouchSlashWeight", 0f);
            Set("_airSlashWeight", 0f);
            Set("_smashWeight", 0f);
        }
    }
}
```

- [ ] **Шаг 10: PlayMode-тесты** — `Assets/Game/Tests/PlayMode/EnemyEntityTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class EnemyEntityTests : EnemyTestBase
    {
        private EnemyAIController SpawnIdle(Vector2 feet)
        {
            EnemyAIController ai = SpawnEnemyGrounded(feet);
            ai.IsThinking = false;
            return ai;
        }

        [Test]
        public void Enemy_HasAIController_NoPlayerInput()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);

            Assert.IsTrue(ai.isActiveAndEnabled);
            Assert.IsNull(ai.Character.GetComponentInChildren<PlayerInputController>(true));
        }

        [Test]
        public void Enemy_RootOnEnemyLayer()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.AreEqual(LayerMask.NameToLayer("Enemy"), ai.Character.gameObject.layer);
        }

        [Test]
        public void Enemy_WallLedgeLadderDisabled()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.IsFalse(ai.Character.Wall.enabled);
            Assert.IsFalse(ai.Character.Ledge.enabled);
            Assert.IsFalse(ai.Character.Ladder.enabled);
        }

        [Test]
        public void Enemy_OwnMovementConfig_SlowerThanPlayer()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.AreSame(EnemyMovement, ai.Character.MovementConfig);
            Assert.AreSame(EnemyMovement, ai.Character.Motor.Config);
            Assert.Less(EnemyMovement.MaxRunSpeed, Rig.Config.MaxRunSpeed);
            Assert.LessOrEqual(EnemyMovement.DashExitSpeed, EnemyMovement.MaxRunSpeed,
                "Leaving a roll faster than the run would coast past the target");
        }

        [Test]
        public void Enemy_SpriteTintedRed()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Color color = ai.Character.GetComponentInChildren<SpriteRenderer>().color;
            Assert.Greater(color.r, color.g + 0.3f);
            Assert.Greater(color.r, color.b + 0.3f);
        }

        [Test]
        public void Enemy_PassesThroughPlayer()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(Vector2.zero);
            float playerX = Rig.Position.x;
            EnemyAIController ai = SpawnEnemy(new Vector2(0.4f, 0f));
            ai.IsThinking = false;

            Rig.StepSeconds(0.5f);

            Assert.IsTrue(Physics2D.GetIgnoreLayerCollision(LayerMask.NameToLayer("Enemy"), LayerMask.NameToLayer("Character")));
            Assert.AreEqual(playerX, Rig.Position.x, 0.05f, "The player is not pushed");
            Assert.AreEqual(0.4f, X(ai), 0.05f, "The enemy is not pushed");
        }

        [Test]
        public void Enemies_PassThroughEachOther()
        {
            Rig.AddFloor();
            EnemyAIController first = SpawnEnemy(Vector2.zero);
            EnemyAIController second = SpawnEnemy(new Vector2(0.4f, 0f));
            first.IsThinking = false;
            second.IsThinking = false;

            Rig.StepSeconds(0.5f);

            Assert.AreEqual(0f, X(first), 0.05f);
            Assert.AreEqual(0.4f, X(second), 0.05f);
        }

        [Test]
        public void Commands_Move_SetsRunInput()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.SetMove(-1f);
            Rig.Step();

            Assert.AreEqual(-1f, ai.Character.Run.MoveInput);
            Rig.StepSeconds(0.3f);
            Assert.Less(ai.Character.Motor.Velocity.x, -1f);
        }

        [Test]
        public void Commands_Face_TurnsWhileStanding()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.Face(-1);
            Rig.Step();

            Assert.AreEqual(-1, ai.Character.Run.FacingDirection);
            Assert.AreEqual(0f, ai.Character.Run.MoveInput);
        }

        [Test]
        public void Commands_PressJump_Jumps()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.PressJump(EnemyMovement.TimeToApex);
            Rig.Step(3);

            Assert.IsFalse(ai.Character.Motor.IsGrounded);
            Assert.Greater(ai.Character.Motor.Velocity.y, 0f);
        }

        [Test]
        public void Commands_PressJumpHold_ReleasedAfterHold()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);
            const float HOLD = 0.1f;

            ai.Commands.PressJump(HOLD);
            Rig.Step(2);
            Assert.IsTrue(ai.Character.Jump.IsRising, "Rising while held");

            Rig.StepSeconds(HOLD + 0.04f);

            Assert.Greater(ai.Character.Motor.Velocity.y, 0f, "Still before the apex");
            Assert.IsFalse(ai.Character.Jump.IsRising, "Released: no longer a held rise");
        }

        [Test]
        public void Commands_PressAttack_Attacks()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.PressAttack();
            Rig.Step();

            Assert.IsTrue(ai.Character.Attack.IsAttacking);
        }

        [Test]
        public void Commands_PressDash_RollsThatWay()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.PressDash(-1);
            Rig.Step();

            Assert.IsTrue(ai.Character.Dash.IsRolling);
            Assert.AreEqual(-1, ai.Character.Run.FacingDirection);
        }

        [Test]
        public void Commands_Crouch_CrouchesAndStands()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            ai.Commands.SetCrouch(true);
            Rig.Step(2);
            Assert.IsTrue(ai.Character.Crouch.IsCrouching);

            ai.Commands.SetCrouch(false);
            Rig.Step(2);
            Assert.IsFalse(ai.Character.Crouch.IsCrouching);
        }

        [Test]
        public void Commands_DropThrough_FallsThroughOneWay()
        {
            Rig.AddFloor();
            Rig.AddOneWayPlatform(-3f, 3f, 3f);
            EnemyAIController ai = SpawnEnemy(new Vector2(0f, 3f));
            ai.IsThinking = false;
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.IsGrounded, 1f), "Stands on the platform");

            ai.Commands.DropThrough();

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.IsGrounded && Y(ai) < 0.5f, 2f), "Fell through to the floor");
        }

        [Test]
        public void Commands_PressSmash_SmashesInAir()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(new Vector2(0f, 6f));
            ai.IsThinking = false;
            Rig.Step();

            ai.Commands.PressSmash();
            Rig.Step();

            Assert.IsTrue(ai.Character.Smash.IsSmashing);
        }

        [Test]
        public void Disable_ReleasesHeldInput()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);
            ai.Commands.SetMove(1f);
            Rig.Step();

            ai.enabled = false;

            Assert.AreEqual(0f, ai.Character.Run.MoveInput);
        }
    }
}
```

- [ ] **Шаг 11: Red (PlayMode).** `Refresh`, консоль чистая, `Run PlayMode Tests`. Ожидается: все `EnemyEntityTests`
  красные с «No prefab at Assets/Game/Prefabs/Characters/Enemy.prefab»; остальное как в базовом прогоне.

- [ ] **Шаг 12: ассеты и префаб врага.** Предупредить пользователя: создание ассетов и префаба Undo не откатывает
  (откат — git); сцены сохранены. `Unity_RunCommand`:

```csharp
using Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal class CommandScript : IRunCommand
{
    private const string PLAYER_PATH = "Assets/Game/Prefabs/Characters/Player.prefab";
    private const string ENEMY_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";
    private const string PLAYER_MOVEMENT = "Assets/Game/Configs/PlayerMovementConfig.asset";
    private const string ENEMY_MOVEMENT = "Assets/Game/Configs/EnemyMovementConfig.asset";
    private const string ENEMY_AI = "Assets/Game/Configs/EnemyAIConfig.asset";
    private static readonly Color ENEMY_TINT = new Color(1f, 0.35f, 0.35f, 1f);

    public void Execute(ExecutionResult result)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ENEMY_PATH) != null)
            throw new System.InvalidOperationException($"{ENEMY_PATH} already exists");

        // 1. Movement: a copy of the player's, slower run, shorter roll, roll exit not faster than the run
        if (!AssetDatabase.CopyAsset(PLAYER_MOVEMENT, ENEMY_MOVEMENT))
            throw new System.InvalidOperationException($"Could not copy {PLAYER_MOVEMENT}");
        var movement = AssetDatabase.LoadAssetAtPath<CharacterMovementConfig>(ENEMY_MOVEMENT);
        var movementSettings = new SerializedObject(movement);
        movementSettings.FindProperty("_maxRunSpeed").floatValue = 14f;
        movementSettings.FindProperty("_rollSpeed").floatValue = 30f;
        movementSettings.FindProperty("_dashExitSpeed").floatValue = 14f;
        movementSettings.ApplyModifiedPropertiesWithoutUndo();

        // 2. AI config; layer masks cannot come from field initializers
        var ai = ScriptableObject.CreateInstance<EnemyAIConfig>();
        AssetDatabase.CreateAsset(ai, ENEMY_AI);
        var aiSettings = new SerializedObject(ai);
        aiSettings.FindProperty("_targetMask").intValue = LayerMask.GetMask("Character");
        aiSettings.FindProperty("_sightBlockMask").intValue = LayerMask.GetMask("Ground");
        aiSettings.FindProperty("_allyMask").intValue = LayerMask.GetMask("Enemy");
        aiSettings.ApplyModifiedPropertiesWithoutUndo();

        // 3. Prefab variant of the player: saving an instance of a prefab as a new prefab makes a variant
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLAYER_PATH);
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab, preview);
            root.name = "Enemy";
            root.layer = LayerMask.NameToLayer("Enemy");

            var character = root.GetComponent<Character>();
            Transform controllers = root.transform.Find("Controllers");
            Object.DestroyImmediate(controllers.GetComponent<PlayerInputController>());
            var brain = controllers.gameObject.AddComponent<EnemyAIController>();

            root.transform.Find("Visual").GetComponent<SpriteRenderer>().color = ENEMY_TINT;
            root.GetComponentInChildren<WallComponent>(true).enabled = false;
            root.GetComponentInChildren<LedgeComponent>(true).enabled = false;
            root.GetComponentInChildren<LadderComponent>(true).enabled = false;

            SetReference(character, "_movementConfig", movement);
            SetReference(root.GetComponentInChildren<CharacterMotorComponent>(true), "_config", movement);
            SetReference(root.GetComponentInChildren<CharacterEffectsComponent>(true), "_impulseSource", null);
            SetReference(brain, "_config", ai);
            SetReference(brain, "_character", character);

            PrefabUtility.SaveAsPrefabAsset(root, ENEMY_PATH, out bool success);
            if (!success)
                throw new System.InvalidOperationException($"Could not save {ENEMY_PATH}");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }

        AssetDatabase.SaveAssets();
        result.Log("Created {0}, {1}, {2}", ENEMY_PATH, ENEMY_MOVEMENT, ENEMY_AI);
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            throw new System.InvalidOperationException($"{target.GetType().Name} has no {field}");

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
```

  Если Unity не даёт удалить компонент у экземпляра префаба (`DestroyImmediate` бросает исключение) — заменить эту
  строку на `controllers.GetComponent<PlayerInputController>().enabled = false;`, а в тесте
  `Enemy_HasAIController_NoPlayerInput` проверку `IsNull` — на `Assert.IsFalse(…GetComponentInChildren<PlayerInputController>(true).enabled)`;
  отметить это в спеке (раздел 3).

  Проверить: в `Enemy.prefab` первая строка YAML-корня — `PrefabInstance` с `m_SourcePrefab` на `Player.prefab`
  (это вариант); в `Configs` два новых ассета, у `EnemyMovementConfig` `_maxRunSpeed: 14`, `_rollSpeed: 30`,
  `_dashExitSpeed: 14`; у `EnemyAIConfig` маски `m_Bits: 512` (Character), `8` (Ground), `256` (Enemy).

- [ ] **Шаг 13: матрица столкновений** — `Unity_RunCommand`:

```csharp
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        int enemy = LayerMask.NameToLayer("Enemy");
        int character = LayerMask.NameToLayer("Character");
        Physics2D.IgnoreLayerCollision(enemy, character, true);
        Physics2D.IgnoreLayerCollision(enemy, enemy, true);

        Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/Physics2DSettings.asset")[0];
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();

        result.Log("Enemy×Character ignored: {0}, Enemy×Enemy ignored: {1}",
            Physics2D.GetIgnoreLayerCollision(enemy, character), Physics2D.GetIgnoreLayerCollision(enemy, enemy));
    }
}
```

  `git diff ProjectSettings/Physics2DSettings.asset` — меняется только `m_LayerCollisionMatrix`. Если файл не
  изменился — *File → Save Project* в Unity (настройки проекта пишутся на диск при сохранении проекта).

- [ ] **Шаг 14: Green.** Сохранить сцены, `Run All Tests`. Ожидается: `EnemyEntityTests` и EditMode-тесты задачи
  зелёные, остальное — как в базовом прогоне.

- [ ] **Шаг 15: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Components/AI Assets/Game/Scripts/Gameplay/Character/Components/AI.meta Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI.meta Assets/Game/Configs/EnemyMovementConfig.asset Assets/Game/Configs/EnemyMovementConfig.asset.meta Assets/Game/Configs/EnemyAIConfig.asset Assets/Game/Configs/EnemyAIConfig.asset.meta Assets/Game/Prefabs/Characters/Enemy.prefab Assets/Game/Prefabs/Characters/Enemy.prefab.meta ProjectSettings/Physics2DSettings.asset Assets/Game/Tests/PlayMode/CharacterTestRig.cs Assets/Game/Tests/PlayMode/EnemyTestBase.cs Assets/Game/Tests/PlayMode/EnemyTestBase.cs.meta Assets/Game/Tests/PlayMode/EnemyEntityTests.cs Assets/Game/Tests/PlayMode/EnemyEntityTests.cs.meta Assets/Game/Tests/EditMode/EnemyCommandsTests.cs Assets/Game/Tests/EditMode/EnemyCommandsTests.cs.meta Assets/Game/Tests/EditMode/EnemyAIConfigTests.cs Assets/Game/Tests/EditMode/EnemyAIConfigTests.cs.meta Assets/Game/Tests/EditMode/EnemyAIContextTests.cs Assets/Game/Tests/EditMode/EnemyAIContextTests.cs.meta
git commit -F - <<'EOF'
Add enemy prefab variant, AI config and commands

Enemy.prefab is a variant of the player: red tint, Enemy layer, an AI
controller instead of the input controller, wall/ledge/ladder off, its own
slower movement config and no camera shake. Enemies pass through the
player and each other. EnemyCommands is the brain's virtual gamepad, the
controller applies it with the same calls as the player input; the test
rig spawns enemies with a per-test copy of the AI config.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---
### Задача 4: сенсор пути и патруль

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Components/AI/PathSensorComponent.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyState.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/States/PatrolState.cs`
- Изменить: `EnemyAIController.cs` (машина состояний), `EnemyAIContext.cs` (+ `Path`)
- Изменить (через Unity): `Enemy.prefab` — `PathSensorComponent` на `Components`, ссылка `_path` контроллера
- Изменить: `Assets/Game/Tests/PlayMode/EnemyTestBase.cs`, `EnemyEntityTests.cs`
- Тест: `Assets/Game/Tests/PlayMode/PathSensorTests.cs`, `PatrolTests.cs`

**Интерфейсы:**
- Использует: `StateMachine<TId>`, `IState` (задача 2); `EnemyAIContext`, `EnemyCommands`, `EnemyAIConfig`, стенд
  (задача 3); `CharacterMotorComponent.IsBlocked(int, float)`, `Config.GroundMask`, `Config.MaxStepHeight`.
- Отдаёт:
  - `PathSensorComponent` (поля `_config`, `_motor`): `bool IsEdgeAhead(int dir)`, `bool IsWallAhead(int dir)`,
    `float ObstacleHeight(int dir)`, `bool TryFindLanding(int dir, float maxDistance, float maxHeight, out float distance, out float height)`,
    `float GroundAheadLength(int dir, float maxDistance)`, `bool IsAllyAhead(int dir, float distance)`.
  - `enum EnemyState { Patrol, Notice, Chase, Attack, Retreat, Search, Flee }`.
  - `PatrolState(EnemyAIContext)`.
  - `EnemyAIContext.Path { get; set; }`.
  - `EnemyAIController`: `event Action<EnemyState, EnemyState> OnStateChanged`, `EnemyState State`; поле `_path`;
    методы `BuildMachine()` и `HandleStateChanged` (растут в следующих задачах).
  - `EnemyTestBase`: `SpawnIdle(Vector2)` (мозг выключен сразу, шаги до земли), `StepUntilState(ai, state, seconds)`,
    `RecordStates(ai)` → `List<(EnemyState State, float Time)>`.

- [ ] **Шаг 1: заглушки.** `EnemyState.cs`:

```csharp
namespace Gameplay
{
    public enum EnemyState
    {
        Patrol,
        Notice,
        Chase,
        Attack,
        Retreat,
        Search,
        Flee
    }
}
```

  `PathSensorComponent.cs` (заглушка с полями — префаб соберётся уже с ними):

```csharp
using UnityEngine;

namespace Gameplay
{
    public class PathSensorComponent : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private CharacterMotorComponent _motor;

        public bool IsEdgeAhead(int direction) => false;
        public bool IsWallAhead(int direction) => false;
        public float ObstacleHeight(int direction) => 0f;

        public bool TryFindLanding(int direction, float maxDistance, float maxHeight, out float distance, out float height)
        {
            distance = 0f;
            height = 0f;
            return false;
        }

        public float GroundAheadLength(int direction, float maxDistance) => 0f;
        public bool IsAllyAhead(int direction, float distance) => false;
    }
}
```

  `States/PatrolState.cs`:

```csharp
namespace Gameplay
{
    public sealed class PatrolState : IState
    {
        private readonly EnemyAIContext _context;

        public PatrolState(EnemyAIContext context) => _context = context;

        public void Enter() { }
        public void Tick(float dt) { }
        public void Exit() { }
    }
}
```

  `EnemyAIContext.cs` — после свойства `Owner` добавить:

```csharp
        public PathSensorComponent Path { get; set; }
```

  `EnemyAIController.cs` целиком (машина с одним состоянием Patrol):

```csharp
using System;
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Enemy brain on Enemy/Controllers. A state machine decides what to do; states press "virtual buttons"
    /// (EnemyCommands) and the controller turns them into the same component calls PlayerInputController makes.
    /// Runs after the motor probe and before the movement mechanics (DefaultExecutionOrder −50), so the
    /// commands take effect in the same fixed step.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class EnemyAIController : MonoBehaviour
    {
        public event Action<EnemyState, EnemyState> OnStateChanged;

        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private Character _character;
        [SerializeField] private PathSensorComponent _path;

        private readonly EnemyCommands _commands = new();
        private EnemyAIContext _context;
        private StateMachine<EnemyState> _machine;
        private PatrolState _patrol;

        public Character Character => _character;
        public EnemyAIConfig Config => _config;
        public EnemyCommands Commands => _commands;
        public EnemyState State => _machine.Current;

        /// <summary>
        /// False — the brain is paused: states are not ticked, the current commands keep being applied
        /// (cutscenes, debugging, tests that drive the commands directly).
        /// </summary>
        public bool IsThinking { get; set; } = true;

        private void Awake()
        {
            _context = new EnemyAIContext(_config, _character, _commands, this, _config.RandomSeed)
            {
                Path = _path
            };
            BuildMachine();
        }

        private void OnEnable()
        {
            _machine.OnStateChanged += HandleStateChanged;
            _machine.Enter();
        }

        private void OnDisable()
        {
            _machine.Exit();
            _machine.OnStateChanged -= HandleStateChanged;
            _commands.Clear();
            ReleaseInput();
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (IsThinking)
                _machine.Tick(dt);
            Apply(dt);
        }

        /// <summary>The same seed gives the same decisions (tests); 0 — a new random seed.</summary>
        public void SetSeed(int seed) => _context.Reseed(seed);

        private void BuildMachine()
        {
            _patrol = new PatrolState(_context);

            _machine = new StateMachine<EnemyState>();
            _machine.Add(EnemyState.Patrol, _patrol);
            _machine.SetInitial(EnemyState.Patrol);
        }

        private void HandleStateChanged(EnemyState from, EnemyState to) => OnStateChanged?.Invoke(from, to);

        private void Apply(float dt)
        {
            _character.Run.SetInput(_commands.Move);
            if (_commands.TakeFace(out int face))
                _character.Run.SetFacing(face);

            _character.Crouch.SetCrouchInput(_commands.Crouch);

            bool drop = _commands.TakeDrop();
            _character.Jump.SetFastFall(drop);
            if (_commands.TakeJumpPress() || drop)
                _character.Jump.Press();
            if (_commands.TickJumpRelease(dt))
                _character.Jump.Release();

            if (_commands.TakeAttackPress())
                _character.Attack.Press();
            if (_commands.TakeDashPress(out int dashDirection))
                _character.Dash.TryDash(dashDirection);
            if (_commands.TakeSmashPress())
                _character.Smash.TrySmash();
        }

        private void ReleaseInput()
        {
            _character.Run.SetInput(0f);
            _character.Crouch.SetCrouchInput(false);
            _character.Jump.SetFastFall(false);
            _character.Jump.Release();
        }
    }
}
```

- [ ] **Шаг 2: сенсор на префаб** — `Refresh`, консоль чистая, затем `Unity_RunCommand` (правка варианта, Undo не
  откатывает — откат git):

```csharp
using Gameplay;
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string ENEMY_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";

    public void Execute(ExecutionResult result)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ENEMY_PATH);
        try
        {
            GameObject components = root.transform.Find("Components").gameObject;
            var brain = root.GetComponentInChildren<EnemyAIController>(true);

            var path = components.GetComponent<PathSensorComponent>();
            if (path == null)
                path = components.AddComponent<PathSensorComponent>();

            SetReference(path, "_config", brain.Config);
            SetReference(path, "_motor", root.GetComponentInChildren<CharacterMotorComponent>(true));
            SetReference(brain, "_path", path);

            PrefabUtility.SaveAsPrefabAsset(root, ENEMY_PATH, out bool success);
            if (!success)
                throw new System.InvalidOperationException($"Could not save {ENEMY_PATH}");
            result.Log("PathSensorComponent added to {0}", ENEMY_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            throw new System.InvalidOperationException($"{target.GetType().Name} has no {field}");

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
```

- [ ] **Шаг 3: база тестов.** В `EnemyTestBase.cs` добавить `using System.Collections.Generic;` и методы:

```csharp
        /// <summary>Enemy with the brain off from the very first step, standing on the ground.</summary>
        protected EnemyAIController SpawnIdle(Vector2 feet, int facing = 1)
        {
            EnemyAIController ai = Rig.SpawnEnemy(feet, facing);
            ai.IsThinking = false;
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.IsGrounded, 2f), "Enemy did not land");
            return ai;
        }

        protected bool StepUntilState(EnemyAIController ai, EnemyState state, float seconds) =>
            Rig.StepUntil(() => ai.State == state, seconds);

        /// <summary>Every state change of the enemy with the rig time it happened at.</summary>
        protected List<(EnemyState State, float Time)> RecordStates(EnemyAIController ai)
        {
            var log = new List<(EnemyState State, float Time)>();
            ai.OnStateChanged += (from, to) => log.Add((to, Rig.Elapsed));
            return log;
        }
```

  В `EnemyEntityTests.cs` удалить приватный метод `SpawnIdle` (теперь он в базе и выключает мозг до первого шага).

- [ ] **Шаг 4: тесты сенсора** — `Assets/Game/Tests/PlayMode/PathSensorTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class PathSensorTests : EnemyTestBase
    {
        private static PathSensorComponent Path(EnemyAIController ai) =>
            ai.Character.GetComponentInChildren<PathSensorComponent>();

        /// <summary>Feet x at which the edge probe looks just past x = edge.</summary>
        private float JustBefore(float edge) => edge - HalfWidth - AI.EdgeProbeAhead + 0.2f;

        [Test]
        public void Edge_GroundContinues_NoEdge()
        {
            Rig.AddFloor(0f, -10f, 3f);
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            Assert.IsFalse(Path(ai).IsEdgeAhead(1));
            Assert.IsFalse(Path(ai).IsEdgeAhead(-1));
        }

        [Test]
        public void Edge_GroundEndsUnderProbe_Edge()
        {
            Rig.AddFloor(0f, -10f, 1.5f);
            EnemyAIController ai = SpawnIdle(new Vector2(JustBefore(1.5f), 0f));

            Assert.IsTrue(Path(ai).IsEdgeAhead(1));
            Assert.IsFalse(Path(ai).IsEdgeAhead(-1));
        }

        [Test]
        public void Edge_ShallowStepDown_NoEdge()
        {
            Rig.AddFloor(0f, -10f, 1f);
            Rig.AddFloor(-AI.EdgeDropHeight * 0.5f, 1f, 10f);
            EnemyAIController ai = SpawnIdle(new Vector2(JustBefore(1f), 0f));

            Assert.IsFalse(Path(ai).IsEdgeAhead(1));
        }

        [Test]
        public void Edge_DeepDrop_Edge()
        {
            Rig.AddFloor(0f, -10f, 1f);
            Rig.AddFloor(-AI.EdgeDropHeight - 0.5f, 1f, 10f);
            EnemyAIController ai = SpawnIdle(new Vector2(JustBefore(1f), 0f));

            Assert.IsTrue(Path(ai).IsEdgeAhead(1));
        }

        [Test]
        public void Wall_TallBlock_IsWallWithItsHeight()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(1f, 0f), new Vector2(3f, 2f), "Block");
            EnemyAIController ai = SpawnIdle(new Vector2(1f - HalfWidth - 0.1f, 0f));

            Assert.IsTrue(Path(ai).IsWallAhead(1));
            Assert.AreEqual(2f, Path(ai).ObstacleHeight(1), 0.05f);
            Assert.IsFalse(Path(ai).IsWallAhead(-1));
        }

        [Test]
        public void Wall_LowStep_NotAWall()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(1f, 0f), new Vector2(3f, EnemyMovement.MaxStepHeight * 0.5f), "Step");
            EnemyAIController ai = SpawnIdle(new Vector2(1f - HalfWidth - 0.1f, 0f));

            Assert.IsFalse(Path(ai).IsWallAhead(1), "The run climbs a step by itself");
        }

        [Test]
        public void Landing_AcrossNarrowGap_Found()
        {
            Rig.AddFloor(0f, -10f, 1f);
            Rig.AddFloor(0f, 3f, 10f);
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            Assert.IsTrue(Path(ai).TryFindLanding(1, 6f, 3f, out float distance, out float height));
            Assert.AreEqual(0f, height, 0.05f);
            Assert.That(distance, Is.InRange(3f, 3f + AI.GapProbeStep + 0.01f));
        }

        [Test]
        public void Landing_WideGap_NotFound()
        {
            Rig.AddFloor(0f, -10f, 1f);
            Rig.AddFloor(0f, 9f, 20f);
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            Assert.IsFalse(Path(ai).TryFindLanding(1, 6f, 3f, out _, out _));
        }

        [Test]
        public void Landing_TallWallAcross_NotFound()
        {
            Rig.AddFloor(0f, -10f, 1f);
            Rig.AddBox(new Vector2(3f, -4f), new Vector2(5f, 10f), "Tower");
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            Assert.IsFalse(Path(ai).TryFindLanding(1, 6f, 3f, out _, out _), "A wall taller than the jump is no landing");
        }

        [Test]
        public void GroundAhead_MeasuredToEdge_AndCappedAtMax()
        {
            Rig.AddFloor(0f, -10f, 5f);
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            float length = Path(ai).GroundAheadLength(1, 10f);

            Assert.That(length, Is.InRange(5f - HalfWidth - AI.GapProbeStep, 5f - HalfWidth));
            Assert.AreEqual(2f, Path(ai).GroundAheadLength(1, 2f), 1e-4f);
        }

        [Test]
        public void Ally_InFrontWithinSpacing_Detected()
        {
            Rig.AddFloor();
            EnemyAIController back = SpawnIdle(Vector2.zero);
            EnemyAIController front = SpawnIdle(new Vector2(1.5f, 0f));

            Assert.IsTrue(Path(back).IsAllyAhead(1, AI.AllySpacing));
            Assert.IsFalse(Path(back).IsAllyAhead(-1, AI.AllySpacing));
            Assert.IsFalse(Path(front).IsAllyAhead(1, AI.AllySpacing));
            Assert.IsTrue(Path(front).IsAllyAhead(-1, AI.AllySpacing));
        }

        [Test]
        public void Ally_PlayerInFront_NotAnAlly()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            EnemyAIController ai = SpawnIdle(Vector2.zero);

            Assert.IsFalse(Path(ai).IsAllyAhead(1, AI.AllySpacing));
        }
    }
}
```

- [ ] **Шаг 5: тесты патруля** — `Assets/Game/Tests/PlayMode/PatrolTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class PatrolTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpCalm()
        {
            Calm();
            DisableAttacks();
        }

        [Test]
        public void Patrol_IsStartState()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.AreEqual(EnemyState.Patrol, ai.State);
        }

        [Test]
        public void Patrol_WalksAtPatrolInput()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);

            Rig.StepSeconds(0.5f);

            Assert.AreEqual(AI.PatrolInput, ai.Character.Run.MoveInput, 1e-4f);
            Assert.AreEqual(AI.PatrolInput * EnemyMovement.MaxRunSpeed, ai.Character.Motor.Velocity.x, 0.1f);
        }

        [Test]
        public void Patrol_EdgeAhead_TurnsWithoutFalling()
        {
            Rig.AddFloor(0f, -6f, 6f);
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);
            float minY = float.MaxValue;
            bool turned = false;

            Rig.Simulate(6f, () =>
            {
                minY = Mathf.Min(minY, Y(ai));
                turned |= ai.Character.Run.FacingDirection < 0;
            });

            Assert.IsTrue(turned, "Turned around at the right edge");
            Assert.Greater(minY, -0.1f, "Never fell off");
            Assert.That(X(ai), Is.InRange(-6f, 6f));
        }

        [Test]
        public void Patrol_WallAhead_Turns()
        {
            Rig.AddFloor();
            Rig.AddWall(5f, 0f, 3f);
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Run.FacingDirection < 0, 3f), "Turned at the wall");
            Assert.Less(X(ai), 5f - HalfWidth + 0.01f);
        }

        [Test]
        public void Patrol_LowStep_WalksOnto()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(3f, 0f), new Vector2(20f, EnemyMovement.MaxStepHeight * 0.5f), "Step");
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);

            Assert.IsTrue(Rig.StepUntil(() => X(ai) > 5f, 3f), "Walked up the low step");
            Assert.AreEqual(1, ai.Character.Run.FacingDirection);
        }

        [Test]
        public void Patrol_PausesAtEdgeBeforeTurning()
        {
            Rig.AddFloor(0f, -6f, 6f);
            EnemyAIController ai = SpawnEnemyGrounded(Vector2.zero);
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.Velocity.x > 1f, 1f), "Walking");

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.Velocity.x < 0.1f, 3f), "Stopped at the edge");
            float stopped = Rig.Elapsed;
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Run.FacingDirection < 0, AI.EdgePause + 0.5f), "Turned");

            Assert.AreEqual(AI.EdgePause, Rig.Elapsed - stopped, 0.1f);
        }
    }
}
```

- [ ] **Шаг 6: Red.** `Refresh`, `Run PlayMode Tests`. Ожидается: `PathSensorTests` красные (заглушки), в
  `PatrolTests` — все, кроме `Patrol_IsStartState` (враг стоит).

- [ ] **Шаг 7: реализация.** `PathSensorComponent.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// What is on the way in front of the character: an edge, a wall and its height, ground across a gap, an ally.
    /// Queries on demand (no FixedUpdate), by rays from the feet of the root body. One-way platforms count as ground.
    /// </summary>
    public class PathSensorComponent : MonoBehaviour
    {
        private const float PROBE_SKIN = 0.05f;
        private const float SCAN_MARGIN = 1f;
        private const int MAX_ALLIES = 4;

        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private CharacterMotorComponent _motor;

        private readonly Collider2D[] _allies = new Collider2D[MAX_ALLIES];

        private Vector2 Feet => _motor.Rigidbody.position;
        private float HalfWidth => _motor.Collider.size.x * 0.5f;
        private int GroundMask => _motor.Config.GroundMask;

        // Highest top worth measuring: above every jump this character has
        private float ScanHeight => _motor.Config.JumpHeight * (1 + _motor.Config.AirJumps) + SCAN_MARGIN;

        /// <summary>No ground within EdgeDropHeight under a point EdgeProbeAhead in front of the leading foot.</summary>
        public bool IsEdgeAhead(int direction) => !HasGroundAt(direction, HalfWidth + _config.EdgeProbeAhead);

        /// <summary>A wall closer than WallProbeDistance and higher than a step the run climbs by itself.</summary>
        public bool IsWallAhead(int direction) =>
            _motor.IsBlocked(direction, _config.WallProbeDistance) && ObstacleHeight(direction) > _motor.Config.MaxStepHeight;

        /// <summary>Height of the obstacle top just in front above the feet; a wall taller than ScanHeight reads as ScanHeight.</summary>
        public float ObstacleHeight(int direction)
        {
            float scan = ScanHeight;
            Vector2 origin = Feet + new Vector2(direction * (HalfWidth + _config.WallProbeDistance + PROBE_SKIN), scan);
            RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, scan, GroundMask);
            return hit ? hit.point.y - Feet.y : 0f;
        }

        /// <summary>
        /// Nearest ground across a gap in front: probes down every GapProbeStep up to maxDistance from the body
        /// centre, accepting ground no higher than maxHeight above the feet and no deeper than EdgeDropHeight below.
        /// A wall taller than maxHeight on the way ends the search.
        /// </summary>
        public bool TryFindLanding(int direction, float maxDistance, float maxHeight, out float distance, out float height)
        {
            float depth = maxHeight + _config.EdgeDropHeight;

            for (float ahead = HalfWidth + _config.EdgeProbeAhead; ahead <= maxDistance + 0.001f; ahead += _config.GapProbeStep)
            {
                Vector2 origin = Feet + new Vector2(direction * ahead, maxHeight);
                RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, depth, GroundMask);
                if (!hit)
                    continue;

                // The probe started inside something taller than the jump
                if (hit.distance <= 0f)
                    break;

                distance = ahead;
                height = hit.point.y - Feet.y;
                return true;
            }

            distance = 0f;
            height = 0f;
            return false;
        }

        /// <summary>How far the ground goes on in front without an edge, up to maxDistance.</summary>
        public float GroundAheadLength(int direction, float maxDistance)
        {
            for (float ahead = _config.GapProbeStep; ahead <= maxDistance + 0.001f; ahead += _config.GapProbeStep)
            {
                if (!HasGroundAt(direction, HalfWidth + ahead))
                    return ahead - _config.GapProbeStep;
            }

            return maxDistance;
        }

        /// <summary>Another body on AllyMask (not this one) in front, within distance of the leading edge.</summary>
        public bool IsAllyAhead(int direction, float distance)
        {
            float height = _motor.Collider.size.y;
            Vector2 center = Feet + new Vector2(direction * (HalfWidth + distance * 0.5f), height * 0.5f);
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _config.AllyMask, useTriggers = false };
            int count = Physics2D.OverlapBox(center, new Vector2(distance, height * 0.5f), 0f, filter, _allies);

            for (int i = 0; i < count; i++)
            {
                if (_allies[i].attachedRigidbody != _motor.Rigidbody)
                    return true;
            }

            return false;
        }

        private bool HasGroundAt(int direction, float ahead)
        {
            float step = _motor.Config.MaxStepHeight;
            Vector2 origin = Feet + new Vector2(direction * ahead, step);
            return Physics2D.Raycast(origin, Vector2.down, step + _config.EdgeDropHeight, GroundMask);
        }
    }
}
```

  `States/PatrolState.cs` целиком:

```csharp
namespace Gameplay
{
    /// <summary>
    /// Patrol: walks its platform at PatrolInput; at an edge or a wall stops for EdgePause and turns around
    /// (TurnCooldown keeps it from flipping back and forth against a wall). Low steps are walked over.
    /// </summary>
    public sealed class PatrolState : IState
    {
        private readonly EnemyAIContext _context;
        private bool _paused;
        private float _pauseLeft;
        private float _turnCooldown;

        public PatrolState(EnemyAIContext context) => _context = context;

        public void Enter()
        {
            _paused = false;
            _pauseLeft = 0f;
            _turnCooldown = 0f;
        }

        public void Tick(float dt)
        {
            EnemyAIConfig config = _context.Config;
            EnemyCommands commands = _context.Commands;

            if (_turnCooldown > 0f)
                _turnCooldown -= dt;

            if (_paused)
            {
                commands.SetMove(0f);
                _pauseLeft -= dt;
                if (_pauseLeft > 0f)
                    return;

                _paused = false;
                _turnCooldown = config.TurnCooldown;
                commands.Face(-_context.Facing);
                return;
            }

            int direction = _context.Facing;
            if (_turnCooldown <= 0f && _context.IsGrounded && IsBlocked(direction))
            {
                _paused = true;
                _pauseLeft = config.EdgePause;
                commands.SetMove(0f);
                return;
            }

            commands.SetMove(direction * config.PatrolInput);
        }

        public void Exit() => _context.Commands.SetMove(0f);

        private bool IsBlocked(int direction) => _context.Path.IsEdgeAhead(direction) || _context.Path.IsWallAhead(direction);
    }
}
```

- [ ] **Шаг 8: Green.** `Refresh`, консоль чистая, `Run All Tests` — новые тесты зелёные, `EnemyEntityTests` тоже
  (мозг в них выключен сразу после спавна).

- [ ] **Шаг 9: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Components/AI/PathSensorComponent.cs Assets/Game/Scripts/Gameplay/Character/Components/AI/PathSensorComponent.cs.meta Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Prefabs/Characters/Enemy.prefab Assets/Game/Tests/PlayMode/EnemyTestBase.cs Assets/Game/Tests/PlayMode/EnemyEntityTests.cs Assets/Game/Tests/PlayMode/PathSensorTests.cs Assets/Game/Tests/PlayMode/PathSensorTests.cs.meta Assets/Game/Tests/PlayMode/PatrolTests.cs Assets/Game/Tests/PlayMode/PatrolTests.cs.meta
git commit -F - <<'EOF'
Add enemy path sensor and patrol

PathSensorComponent probes what is in front: an edge, a wall taller than
a step and its height, ground across a gap, an ally. The AI controller now
runs a state machine; its first state walks the platform at patrol speed,
pauses at edges and walls and turns around.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 5: сенсор цели

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Components/AI/TargetSensorComponent.cs`
- Изменить: `EnemyAIContext.cs` (+ `Sight`), `EnemyAIController.cs` (поле `_sight`)
- Изменить (через Unity): `Enemy.prefab` — `TargetSensorComponent` на `Components`, ссылка `_sight` контроллера
- Тест: `Assets/Game/Tests/PlayMode/SightTests.cs`

**Интерфейсы:**
- Использует: `EnemyAIConfig` (`SightRange`, `SightRangeBehind`, `LoseRange`, `EyeHeight`, `TargetMask`,
  `SightBlockMask`, `MemoryTime`), `RunComponent.FacingDirection`, `CharacterMotorComponent.IsOneWay`, `Character`.
- Отдаёт: `TargetSensorComponent` (`[DefaultExecutionOrder(-60)]`, поля `_config`, `_rigidbody`, `_run`):
  `Character Target`, `bool CanSee`, `Vector2 LastKnownPosition` (ноги цели), `float TimeSinceSeen`,
  `bool HasMemory`, `Vector2 Eye`. `EnemyAIContext.Sight { get; set; }`.

- [ ] **Шаг 1: заглушка** — `TargetSensorComponent.cs`:

```csharp
using UnityEngine;

namespace Gameplay
{
    [DefaultExecutionOrder(-60)]
    public class TargetSensorComponent : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private Rigidbody2D _rigidbody;
        [SerializeField] private RunComponent _run;

        public Character Target { get; private set; }
        public bool CanSee { get; private set; }
        public Vector2 LastKnownPosition { get; private set; }
        public float TimeSinceSeen { get; private set; } = float.PositiveInfinity;
        public bool HasMemory => false;
        public Vector2 Eye => _rigidbody.position;
    }
}
```

  `EnemyAIContext.cs` — после `Path` добавить `public TargetSensorComponent Sight { get; set; }`.
  `EnemyAIController.cs`: после `[SerializeField] private PathSensorComponent _path;` добавить
  `[SerializeField] private TargetSensorComponent _sight;`, в инициализаторе контекста в `Awake` —
  `Path = _path, Sight = _sight`.

- [ ] **Шаг 2: сенсор на префаб** — `Refresh`, консоль чистая, `Unity_RunCommand` (правка варианта, Undo не
  откатывает — откат git):

```csharp
using Gameplay;
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string ENEMY_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";

    public void Execute(ExecutionResult result)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ENEMY_PATH);
        try
        {
            GameObject components = root.transform.Find("Components").gameObject;
            var brain = root.GetComponentInChildren<EnemyAIController>(true);

            var sight = components.GetComponent<TargetSensorComponent>();
            if (sight == null)
                sight = components.AddComponent<TargetSensorComponent>();

            SetReference(sight, "_config", brain.Config);
            SetReference(sight, "_rigidbody", root.GetComponent<Rigidbody2D>());
            SetReference(sight, "_run", root.GetComponentInChildren<RunComponent>(true));
            SetReference(brain, "_sight", sight);

            PrefabUtility.SaveAsPrefabAsset(root, ENEMY_PATH, out bool success);
            if (!success)
                throw new System.InvalidOperationException($"Could not save {ENEMY_PATH}");
            result.Log("TargetSensorComponent added to {0}", ENEMY_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            throw new System.InvalidOperationException($"{target.GetType().Name} has no {field}");

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
```

- [ ] **Шаг 3: тесты** — `Assets/Game/Tests/PlayMode/SightTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class SightTests : EnemyTestBase
    {
        private static TargetSensorComponent Sight(EnemyAIController ai) =>
            ai.Character.GetComponentInChildren<TargetSensorComponent>();

        private EnemyAIController WatchFrom(Vector2 feet, float targetX)
        {
            Rig.SpawnGrounded(new Vector2(targetX, 0f));
            EnemyAIController ai = SpawnIdle(feet);
            Rig.Step();
            return ai;
        }

        [Test]
        public void Sight_TargetInFront_Sees()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, AI.SightRange - 2f);

            Assert.IsTrue(Sight(ai).CanSee);
            Assert.AreSame(Rig.Player, Sight(ai).Target);
        }

        [Test]
        public void Sight_TargetInFrontBeyondRange_NotSeen()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, AI.SightRange + 1f);

            Assert.IsFalse(Sight(ai).CanSee);
        }

        [Test]
        public void Sight_TargetBehindClose_Sees()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, -(AI.SightRangeBehind - 1f));

            Assert.IsTrue(Sight(ai).CanSee);
        }

        [Test]
        public void Sight_TargetBehindFar_NotSeen()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, -(AI.SightRangeBehind + 2f));

            Assert.IsFalse(Sight(ai).CanSee);
        }

        [Test]
        public void Sight_WallBetween_NotSeen()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(4f, 0f), new Vector2(5f, 4f), "Wall");
            EnemyAIController ai = WatchFrom(Vector2.zero, 8f);

            Assert.IsFalse(Sight(ai).CanSee);
        }

        [Test]
        public void Sight_OneWayPlatformBetween_Sees()
        {
            Rig.AddFloor();
            Rig.AddOneWayPlatform(2f, 6f, 1.3f);
            EnemyAIController ai = WatchFrom(Vector2.zero, 8f);

            Assert.IsTrue(Sight(ai).CanSee, "One-way platforms are thin and see-through");
        }

        [Test]
        public void Sight_SeenTarget_KeptUntilLoseRange()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, 10f);
            Assert.IsTrue(Sight(ai).CanSee);

            Rig.Motor.Teleport(new Vector2(AI.LoseRange - 1f, 0f));
            Rig.Step();
            Assert.IsTrue(Sight(ai).CanSee, "Beyond SightRange but within LoseRange — still tracked");

            Rig.Motor.Teleport(new Vector2(AI.LoseRange + 2f, 0f));
            Rig.Step();
            Assert.IsFalse(Sight(ai).CanSee);
        }

        [Test]
        public void Sight_SeenTarget_KeptWhenTurningAway()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, 10f);

            ai.Commands.Face(-1);
            Rig.Step(2);

            Assert.AreEqual(-1, ai.Character.Run.FacingDirection);
            Assert.IsTrue(Sight(ai).CanSee, "A tracked target is kept whichever way the enemy faces");
        }

        [Test]
        public void Sight_LostTarget_RemembersLastPosition()
        {
            Rig.AddFloor();
            EnemyAIController ai = WatchFrom(Vector2.zero, 10f);
            Vector2 seen = Rig.Position;

            Rig.Motor.Teleport(new Vector2(60f, 0f));
            Rig.StepSeconds(0.5f);

            Assert.IsFalse(Sight(ai).CanSee);
            Assert.AreEqual(seen.x, Sight(ai).LastKnownPosition.x, 0.01f);
            Assert.AreEqual(0.5f, Sight(ai).TimeSinceSeen, Rig.Dt * 2f + 0.001f);
            Assert.IsTrue(Sight(ai).HasMemory);
        }

        [Test]
        public void Sight_NothingAround_NoTargetNoMemory()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);
            Rig.Step();

            Assert.IsNull(Sight(ai).Target);
            Assert.IsFalse(Sight(ai).CanSee);
            Assert.IsFalse(Sight(ai).HasMemory);
        }
    }
}
```

- [ ] **Шаг 4: Red.** `Refresh`, `Run PlayMode Tests` — `SightTests` красные, кроме тех, где ожидается «не видит».

- [ ] **Шаг 5: реализация** — `TargetSensorComponent.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Sight of the character: the nearest Character on TargetMask is seen within SightRange in front and
    /// SightRangeBehind behind, if the line from the eyes to its centre is not blocked by SightBlockMask (one-way
    /// platforms are see-through). A target already seen is kept up to LoseRange whichever way it faces — noticing
    /// and losing are different thresholds. Remembers where the target was last seen.
    /// Senses before the AI decides (DefaultExecutionOrder −60).
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class TargetSensorComponent : MonoBehaviour
    {
        private const int MAX_CANDIDATES = 8;
        private const int MAX_HITS = 8;

        [Header("Settings")]
        [SerializeField] private EnemyAIConfig _config;

        [Header("Dependencies")]
        [SerializeField] private Rigidbody2D _rigidbody;
        [SerializeField] private RunComponent _run;

        private readonly Collider2D[] _candidates = new Collider2D[MAX_CANDIDATES];
        private readonly RaycastHit2D[] _hits = new RaycastHit2D[MAX_HITS];

        public Character Target { get; private set; }
        public bool CanSee { get; private set; }

        /// <summary>Feet of the target when it was last seen.</summary>
        public Vector2 LastKnownPosition { get; private set; }

        public float TimeSinceSeen { get; private set; } = float.PositiveInfinity;
        public bool HasMemory => TimeSinceSeen <= _config.MemoryTime;
        public Vector2 Eye => _rigidbody.position + Vector2.up * _config.EyeHeight;

        private void FixedUpdate() => Sense(Time.fixedDeltaTime);

        private void Sense(float dt)
        {
            Vector2 eye = Eye;
            Character nearest = FindNearest(eye);

            if (nearest != null && IsVisible(nearest, eye))
            {
                Target = nearest;
                CanSee = true;
                LastKnownPosition = nearest.Rigidbody.position;
                TimeSinceSeen = 0f;
                return;
            }

            CanSee = false;
            TimeSinceSeen += dt;
        }

        private bool IsVisible(Character candidate, Vector2 eye)
        {
            Vector2 center = candidate.Motor.Collider.bounds.center;
            Vector2 toTarget = center - eye;

            bool tracking = CanSee && candidate == Target;
            bool inFront = toTarget.x * _run.FacingDirection >= 0f;
            float range = tracking ? _config.LoseRange : inFront ? _config.SightRange : _config.SightRangeBehind;

            return toTarget.sqrMagnitude <= range * range && IsLineClear(eye, center);
        }

        private bool IsLineClear(Vector2 from, Vector2 to)
        {
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _config.SightBlockMask, useTriggers = false };
            int count = Physics2D.Linecast(from, to, filter, _hits);

            for (int i = 0; i < count; i++)
            {
                if (!CharacterMotorComponent.IsOneWay(_hits[i].collider))
                    return false;
            }

            return true;
        }

        private Character FindNearest(Vector2 eye)
        {
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = _config.TargetMask, useTriggers = false };
            int count = Physics2D.OverlapCircle(eye, _config.LoseRange, filter, _candidates);

            Character nearest = null;
            float best = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Rigidbody2D body = _candidates[i].attachedRigidbody;
                if (body == null || body == _rigidbody || !body.TryGetComponent(out Character character))
                    continue;

                float distance = (body.position - eye).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    nearest = character;
                }
            }

            return nearest;
        }
    }
}
```

- [ ] **Шаг 6: Green.** `Refresh`, консоль чистая, `Run PlayMode Tests` — `SightTests` зелёные.

- [ ] **Шаг 7: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Components/AI/TargetSensorComponent.cs Assets/Game/Scripts/Gameplay/Character/Components/AI/TargetSensorComponent.cs.meta Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Prefabs/Characters/Enemy.prefab Assets/Game/Tests/PlayMode/SightTests.cs Assets/Game/Tests/PlayMode/SightTests.cs.meta
git commit -F - <<'EOF'
Add enemy target sensor

TargetSensorComponent sees the nearest character within a long range in
front and a short one behind, through one-way platforms but not through
solid ground. A target already seen is kept up to a larger lose range
whichever way the enemy faces, and its last known position is remembered.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 6: реакция, погоня по ровному, поиск

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyNavigator.cs`
- Создать: `States/NoticeState.cs`, `States/ChaseState.cs`, `States/SearchState.cs`
- Изменить: `EnemyAIContext.cs` (цель и перекат), `EnemyAIController.cs` (`BuildMachine`, условия переходов)
- Тест: `Assets/Game/Tests/PlayMode/ChaseTests.cs`, `SearchTests.cs`

**Интерфейсы:**
- Использует: `PathSensorComponent.IsAllyAhead`, `GroundAheadLength` (задача 4); `TargetSensorComponent` (задача 5);
  `EnemyAIConfig.ChaseStopDistance`, `AllySpacing`, `SameLevelHeight`, `DashMaxDistance`, `DashChance`,
  `DashUseCooldown`, `CanDash`, `NoticeTime`, `MinStateTime`, `SearchLookTime`, `MemoryTime`.
- Отдаёт:
  - `enum NavStatus { Moving, Waiting, Arrived, Blocked }`; `EnemyNavigator(EnemyAIContext)`:
    `NavStatus MoveTo(Vector2 goal, float stopDistance, bool allowDash, float dt)`.
  - `NoticeState`, `ChaseState` (`NavStatus Status`), `SearchState` (`bool IsDone`, `bool HasArrived`) — все с
    конструктором `(EnemyAIContext)`.
  - `EnemyAIContext`: `Character Target`, `bool CanSee`, `Vector2 TargetPosition` (ноги цели, пока видна; иначе
    последнее известное место), `Vector2 TargetOffset`, `int DirectionToTarget` (0 → `Facing`), `float RollDistance`.
  - Переходы: Patrol → Notice (`CanNotice`), Notice → Chase (`NoticedTarget`), Notice → Patrol (`NoticedNothing`),
    Chase → Search (`LostTarget`), Search → Notice (`CanNotice`), Search → Patrol (`SearchIsOver`).

- [ ] **Шаг 1: заглушки.** `EnemyNavigator.cs`:

```csharp
using UnityEngine;

namespace Gameplay
{
    public enum NavStatus
    {
        Moving,
        Waiting,
        Arrived,
        Blocked
    }

    public sealed class EnemyNavigator
    {
        private readonly EnemyAIContext _context;

        public EnemyNavigator(EnemyAIContext context) => _context = context;

        public NavStatus MoveTo(Vector2 goal, float stopDistance, bool allowDash, float dt) => NavStatus.Blocked;
    }
}
```

  `States/NoticeState.cs`, `States/ChaseState.cs`, `States/SearchState.cs` — пустые состояния вида:

```csharp
namespace Gameplay
{
    public sealed class NoticeState : IState
    {
        private readonly EnemyAIContext _context;

        public NoticeState(EnemyAIContext context) => _context = context;

        public void Enter() { }
        public void Tick(float dt) { }
        public void Exit() { }
    }
}
```

  (то же для `ChaseState` и `SearchState`; у `ChaseState` ещё `public NavStatus Status { get; private set; }`, у
  `SearchState` — `public bool IsDone => false;` и `public bool HasArrived => false;`).

  `EnemyAIContext.cs` — после `IsGrounded` добавить:

```csharp
        public Character Target => Sight.Target;
        public bool CanSee => Sight.CanSee;

        /// <summary>Feet of the target while it is seen, otherwise where it was seen last.</summary>
        public Vector2 TargetPosition =>
            Sight.CanSee && Sight.Target != null ? Sight.Target.Rigidbody.position : Sight.LastKnownPosition;

        public Vector2 TargetOffset => TargetPosition - Position;

        /// <summary>Toward the target; straight above or below — the current facing.</summary>
        public int DirectionToTarget
        {
            get
            {
                int direction = Sign(TargetOffset.x);
                return direction != 0 ? direction : Facing;
            }
        }

        /// <summary>How far a ground dash (roll) carries the body.</summary>
        public float RollDistance => Movement.RollSpeed * Movement.RollDuration;
```

  `EnemyAIController.cs`: поля состояний после `private PatrolState _patrol;`:

```csharp
        private NoticeState _notice;
        private ChaseState _chase;
        private SearchState _search;
```

  `BuildMachine` целиком и условия переходов после него:

```csharp
        private void BuildMachine()
        {
            _patrol = new PatrolState(_context);
            _notice = new NoticeState(_context);
            _chase = new ChaseState(_context);
            _search = new SearchState(_context);

            _machine = new StateMachine<EnemyState>();
            _machine.Add(EnemyState.Patrol, _patrol);
            _machine.Add(EnemyState.Notice, _notice);
            _machine.Add(EnemyState.Chase, _chase);
            _machine.Add(EnemyState.Search, _search);
            _machine.SetInitial(EnemyState.Patrol);

            _machine.AddTransition(EnemyState.Patrol, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Chase, NoticedTarget);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Patrol, NoticedNothing);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Search, LostTarget);
            _machine.AddTransition(EnemyState.Search, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Search, EnemyState.Patrol, SearchIsOver);
        }

        private bool CanNotice() => _context.CanSee;

        private bool NoticedTarget() => _machine.TimeInState >= _config.NoticeTime && _context.CanSee;

        private bool NoticedNothing() => _machine.TimeInState >= _config.NoticeTime && !_context.CanSee;

        private bool LostTarget() => !_context.CanSee && _machine.TimeInState >= _config.MinStateTime;

        private bool SearchIsOver() => _search.IsDone;
```

- [ ] **Шаг 2: тесты.** `Assets/Game/Tests/PlayMode/ChaseTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class ChaseTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpCalm()
        {
            Calm();
            DisableAttacks();
        }

        private EnemyAIController SpawnWithTarget(float targetX)
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(targetX, 0f));
            return SpawnEnemy(Vector2.zero);
        }

        [Test]
        public void Notice_TargetInSight_ChaseStartsAfterNoticeTime()
        {
            EnemyAIController ai = SpawnWithTarget(8f);
            var states = RecordStates(ai);

            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, AI.NoticeTime + 1f), "Started the chase");

            Assert.AreEqual(EnemyState.Notice, states[0].State);
            Assert.AreEqual(EnemyState.Chase, states[1].State);
            Assert.AreEqual(AI.NoticeTime, states[1].Time - states[0].Time, Rig.Dt * 2f + 0.001f);
        }

        [Test]
        public void Notice_StandsDuringReaction()
        {
            EnemyAIController ai = SpawnWithTarget(8f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Notice, 1f));

            Rig.StepSeconds(AI.NoticeTime * 0.5f);

            Assert.AreEqual(EnemyState.Notice, ai.State);
            Assert.AreEqual(0f, ai.Character.Run.MoveInput);
            Assert.Less(Mathf.Abs(ai.Character.Motor.Velocity.x), 0.1f);
        }

        [Test]
        public void Notice_TargetBehindClose_TurnsToIt()
        {
            EnemyAIController ai = SpawnWithTarget(-(AI.SightRangeBehind - 1f));

            Assert.IsTrue(StepUntilState(ai, EnemyState.Notice, 1f));
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Run.FacingDirection < 0, AI.NoticeTime), "Turned to the target");
        }

        [Test]
        public void Chase_SameFloor_StopsAtStopDistance()
        {
            EnemyAIController ai = SpawnWithTarget(10f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f));
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.Velocity.x > 1f, 1f), "Running");

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.Velocity.x < 0.1f, 2f), "Stopped");

            float gap = Rig.Position.x - X(ai);
            Assert.That(gap, Is.InRange(AI.ChaseStopDistance - 0.6f, AI.ChaseStopDistance + 0.05f));
        }

        [Test]
        public void Chase_Far_DashesToClose()
        {
            Set("_dashChance", 1f);
            EnemyAIController ai = SpawnWithTarget(13f);
            Assert.Greater(13f, ai.Character.MovementConfig.RollSpeed * ai.Character.MovementConfig.RollDuration + AI.ChaseStopDistance,
                "Geometry: the target is farther than a roll plus the stop distance");

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Dash.IsRolling, AI.NoticeTime + 0.5f), "Rolled toward the target");
            Assert.IsTrue(Rig.StepUntil(() => !ai.Character.Dash.IsRolling && ai.Character.Motor.Velocity.x < 0.1f, 2f));

            Assert.Greater(Rig.Position.x - X(ai), 0f, "Did not roll past the target");
        }

        [Test]
        public void Chase_DashDisabled_NeverDashes()
        {
            Set("_dashChance", 1f);
            Set("_canDash", false);
            EnemyAIController ai = SpawnWithTarget(13f);
            bool rolled = false;

            Rig.Simulate(2f, () => rolled |= ai.Character.Dash.IsRolling);

            Assert.IsFalse(rolled);
        }

        [Test]
        public void Chase_AllyAhead_KeepsSpacing()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(12f, 0f));
            EnemyAIController back = SpawnEnemy(Vector2.zero);
            EnemyAIController front = SpawnEnemy(new Vector2(2f, 0f));

            Rig.StepSeconds(3f);

            float gap = X(front) - X(back);
            Assert.GreaterOrEqual(gap, HalfWidth * 2f - 0.05f, "No overlap");
            Assert.LessOrEqual(gap, HalfWidth * 2f + AI.AllySpacing + 0.6f, "Waits right behind the ally");
            Assert.Less(Mathf.Abs(back.Character.Motor.Velocity.x), 0.1f);
        }
    }
}
```

  `Assets/Game/Tests/PlayMode/SearchTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class SearchTests : EnemyTestBase
    {
        private const float FAR_AWAY = 80f;

        [SetUp]
        public void SetUpCalm()
        {
            Calm();
            DisableAttacks();
        }

        private EnemyAIController ChaseTarget(float targetX)
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(targetX, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f), "Chasing");
            return ai;
        }

        [Test]
        public void Search_TargetVanishes_GoesToLastKnownThenPatrols()
        {
            EnemyAIController ai = ChaseTarget(8f);
            Vector2 lastSeen = Rig.Position;
            Rig.Motor.Teleport(new Vector2(FAR_AWAY, 0f));

            Assert.IsTrue(StepUntilState(ai, EnemyState.Search, AI.MinStateTime + 0.2f), "Lost the target — searching");
            Assert.IsTrue(Rig.StepUntil(() => Mathf.Abs(X(ai) - lastSeen.x) <= 0.6f, 3f), "Went to the last known position");
            float arrived = Rig.Elapsed;

            Assert.IsTrue(StepUntilState(ai, EnemyState.Patrol, AI.SearchLookTime + 1f), "Back to patrol");
            Assert.GreaterOrEqual(Rig.Elapsed - arrived, AI.SearchLookTime - 0.2f, "Looked around before leaving");
        }

        [Test]
        public void Search_SeesTargetAgain_Notices()
        {
            EnemyAIController ai = ChaseTarget(8f);
            Rig.Motor.Teleport(new Vector2(FAR_AWAY, 0f));
            Assert.IsTrue(StepUntilState(ai, EnemyState.Search, AI.MinStateTime + 0.2f));

            Rig.Motor.Teleport(new Vector2(X(ai) + 5f * ai.Character.Run.FacingDirection, 0f));

            Assert.IsTrue(StepUntilState(ai, EnemyState.Notice, 0.5f));
        }

        [Test]
        public void Search_EndsAfterMemoryTime()
        {
            Set("_memoryTime", 0.3f);
            EnemyAIController ai = ChaseTarget(12f);
            Vector2 lastSeen = Rig.Position;
            Rig.Motor.Teleport(new Vector2(FAR_AWAY, 0f));
            Assert.IsTrue(StepUntilState(ai, EnemyState.Search, AI.MinStateTime + 0.2f));
            float started = Rig.Elapsed;

            Assert.IsTrue(StepUntilState(ai, EnemyState.Patrol, AI.MemoryTime + 0.2f));

            Assert.AreEqual(AI.MemoryTime, Rig.Elapsed - started, Rig.Dt * 2f + 0.001f);
            Assert.Greater(lastSeen.x - X(ai), 1f, "Gave up before reaching the spot");
        }
    }
}
```

- [ ] **Шаг 3: Red.** `Refresh`, консоль чистая, `Run PlayMode Tests`: `ChaseTests` и `SearchTests` красные
  (заглушки), остальные зелёные. Исключения, которые могут пройти уже сейчас: `Notice_TargetInSight_ChaseStartsAfterNoticeTime`
  (таблица переходов написана в шаге 1) и `Notice_StandsDuringReaction` (`PatrolState.Exit` обнуляет ход) — это
  не ошибка теста: их поведение задают таблица и выход из патруля, а не заглушки.

- [ ] **Шаг 4: реализация.** `EnemyNavigator.cs` целиком (ровная земля; препятствия, ямы и платформы — задача 7):

```csharp
using UnityEngine;

namespace Gameplay
{
    public enum NavStatus
    {
        Moving,
        Waiting,
        Arrived,
        Blocked
    }

    /// <summary>
    /// Platformer steering toward a point without pathfinding, written into EnemyCommands one fixed step at a time:
    /// runs to within the stop distance, waits behind an ally, dashes to close a long distance.
    /// </summary>
    public sealed class EnemyNavigator
    {
        private readonly EnemyAIContext _context;
        private float _dashCooldown;

        public EnemyNavigator(EnemyAIContext context) => _context = context;

        public NavStatus MoveTo(Vector2 goal, float stopDistance, bool allowDash, float dt)
        {
            if (_dashCooldown > 0f)
                _dashCooldown -= dt;

            EnemyAIConfig config = _context.Config;
            EnemyCommands commands = _context.Commands;
            Vector2 offset = goal - _context.Position;
            int direction = offset.x > 0f ? 1 : offset.x < 0f ? -1 : _context.Facing;

            if (Mathf.Abs(offset.x) <= stopDistance)
            {
                commands.SetMove(0f);
                commands.Face(direction);
                return NavStatus.Arrived;
            }

            if (_context.IsGrounded && _context.Path.IsAllyAhead(direction, config.AllySpacing))
            {
                commands.SetMove(0f);
                commands.Face(direction);
                return NavStatus.Waiting;
            }

            if (allowDash && TryDash(offset, direction, stopDistance))
                return NavStatus.Moving;

            commands.SetMove(direction);
            return NavStatus.Moving;
        }

        // A roll that cannot carry the body past the stop distance, at most once per DashUseCooldown
        private bool TryDash(Vector2 offset, int direction, float stopDistance)
        {
            EnemyAIConfig config = _context.Config;
            if (!config.CanDash || _dashCooldown > 0f || !_context.IsGrounded)
                return false;

            float distance = Mathf.Abs(offset.x);
            float roll = _context.RollDistance;
            if (Mathf.Abs(offset.y) > config.SameLevelHeight || distance < roll + stopDistance || distance > config.DashMaxDistance)
                return false;

            _dashCooldown = config.DashUseCooldown;
            if (!_context.Chance(config.DashChance) || _context.Path.GroundAheadLength(direction, roll) < roll)
                return false;

            _context.Commands.PressDash(direction);
            _context.Commands.SetMove(direction);
            return true;
        }
    }
}
```

  `States/NoticeState.cs` целиком:

```csharp
namespace Gameplay
{
    /// <summary>Reaction to a target: stands still facing it; the machine moves on after NoticeTime.</summary>
    public sealed class NoticeState : IState
    {
        private readonly EnemyAIContext _context;

        public NoticeState(EnemyAIContext context) => _context = context;

        public void Enter() => _context.Commands.SetMove(0f);

        public void Tick(float dt)
        {
            _context.Commands.SetMove(0f);
            _context.Commands.Face(_context.DirectionToTarget);
        }

        public void Exit()
        {
        }
    }
}
```

  `States/ChaseState.cs` целиком (растёт в задачах 7 и 9):

```csharp
namespace Gameplay
{
    /// <summary>Chase: steers toward the target (or where it was last seen) and stops at ChaseStopDistance.</summary>
    public sealed class ChaseState : IState
    {
        private readonly EnemyAIContext _context;
        private readonly EnemyNavigator _navigator;

        public ChaseState(EnemyAIContext context)
        {
            _context = context;
            _navigator = new EnemyNavigator(context);
        }

        public NavStatus Status { get; private set; }

        public void Enter() => Status = NavStatus.Moving;

        public void Tick(float dt) =>
            Status = _navigator.MoveTo(_context.TargetPosition, _context.Config.ChaseStopDistance, true, dt);

        public void Exit() => _context.Commands.SetMove(0f);
    }
}
```

  `States/SearchState.cs` целиком:

```csharp
namespace Gameplay
{
    /// <summary>
    /// Search for a lost target: walks to the last known position (path rules of the chase, no dash), looks around
    /// there for SearchLookTime, turning every half of it. Gives up after MemoryTime in any case.
    /// </summary>
    public sealed class SearchState : IState
    {
        private const float ARRIVE_DISTANCE = 0.5f;

        private readonly EnemyAIContext _context;
        private readonly EnemyNavigator _navigator;
        private bool _arrived;
        private float _lookTime;
        private float _turnTime;
        private float _time;

        public SearchState(EnemyAIContext context)
        {
            _context = context;
            _navigator = new EnemyNavigator(context);
        }

        public bool IsDone => (_arrived && _lookTime >= _context.Config.SearchLookTime) || _time >= _context.Config.MemoryTime;
        public bool HasArrived => _arrived;

        public void Enter()
        {
            _arrived = false;
            _lookTime = 0f;
            _turnTime = 0f;
            _time = 0f;
        }

        public void Tick(float dt)
        {
            _time += dt;
            EnemyCommands commands = _context.Commands;

            if (!_arrived)
            {
                NavStatus status = _navigator.MoveTo(_context.Sight.LastKnownPosition, ARRIVE_DISTANCE, false, dt);
                _arrived = status == NavStatus.Arrived || status == NavStatus.Blocked;
                return;
            }

            commands.SetMove(0f);
            _lookTime += dt;
            _turnTime += dt;
            if (_turnTime < _context.Config.SearchLookTime * 0.5f)
                return;

            _turnTime = 0f;
            commands.Face(-_context.Facing);
        }

        public void Exit() => _context.Commands.SetMove(0f);
    }
}
```

- [ ] **Шаг 5: Green.** `Refresh`, консоль чистая, `Run All Tests` — новые тесты зелёные, прежние тоже.

- [ ] **Шаг 6: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Tests/PlayMode/ChaseTests.cs Assets/Game/Tests/PlayMode/ChaseTests.cs.meta Assets/Game/Tests/PlayMode/SearchTests.cs Assets/Game/Tests/PlayMode/SearchTests.cs.meta
git commit -F - <<'EOF'
Add enemy notice, chase and search states

A seen target makes the enemy stop and turn to it for the notice time,
then chase it to the stop distance, rolling in when far away and waiting
behind an ally. A lost target is searched for at its last known position
before going back to patrol. EnemyNavigator holds the path rules shared
by the chase and the search.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 7: навигация по платформам и «сдаться»

**Файлы:**
- Изменить: `EnemyNavigator.cs` (целиком), `States/ChaseState.cs` (целиком), `States/SearchState.cs` (`Enter`)
- Изменить: `EnemyAIContext.cs` (пределы прыжка, `GiveUpTimer`, `CanNotice`, `Tick`), `EnemyAIController.cs`
- Тест: `Assets/Game/Tests/PlayMode/NavigationTests.cs`

**Интерфейсы:**
- Использует: `PathSensorComponent.IsWallAhead`, `ObstacleHeight`, `IsEdgeAhead`, `TryFindLanding` (задача 4);
  `CharacterMotorComponent.GroundCollider`, `IsOneWay`; `JumpComponent.AirJumpsLeft`; `CharacterMovementConfig`
  `JumpHeight`, `TimeToApex`, `AirJumps`, `AirJumpHeightMultiplier`, `Gravity`, `FallGravityMultiplier`,
  `MaxRunSpeed`, `MaxStepHeight`; `EnemyAIConfig` `JumpHeightMargin`, `JumpReachMargin`, `JumpTriggerDistance`,
  `DropAlign`, `UnreachableTimeout`, `ProgressEpsilon`, `GiveUpCooldown`, `CloseAlertRange`.
- Отдаёт:
  - `EnemyNavigator.Reset()`; полные правила `MoveTo` (раздел 8 спека).
  - `ChaseState.GaveUp`; при выходе сдавшись ставит `context.GiveUpTimer = GiveUpCooldown`.
  - `EnemyAIContext`: `float GiveUpTimer { get; set; }`, `bool CanNotice`, `float FullJumpHold`,
    `float MaxJumpHeight(bool withAirJumps)`, `float MaxJumpDistance`, `bool IsOnOneWayPlatform`, `void Tick(float dt)`.
  - Переход Chase → Patrol (`ChaseGaveUp`), `CanNotice` контроллера — через `context.CanNotice`.

- [ ] **Шаг 1: тесты** — `Assets/Game/Tests/PlayMode/NavigationTests.cs` (Red — на текущем коде навигатора: прыжков
  и края ещё нет):

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class NavigationTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpCalm()
        {
            Calm();
            DisableAttacks();
        }

        private bool Landed(EnemyAIController ai) => ai.Character.Motor.IsGrounded;

        [Test]
        public void Chase_LowObstacle_JumpsOver()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(4f, 0f), new Vector2(5f, 1f), "Obstacle");
            Rig.SpawnGrounded(new Vector2(10f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.IsTrue(Rig.StepUntil(() => X(ai) > 6f, 4f), "Got over the obstacle");
        }

        [Test]
        public void Chase_NarrowGap_JumpsAcross()
        {
            Rig.AddFloor(0f, -200f, 3f);
            Rig.AddFloor(0f, 6f, 200f);
            Rig.SpawnGrounded(new Vector2(12f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            float minY = 0f;

            bool across = Rig.StepUntil(() =>
            {
                minY = Mathf.Min(minY, Y(ai));
                return X(ai) > 7f && Landed(ai);
            }, 4f);

            Assert.IsTrue(across, "Jumped across the gap");
            Assert.Greater(minY, -0.5f, "Never fell into the gap");
        }

        [Test]
        public void Chase_WideGap_StopsAtEdgeThenGivesUp()
        {
            Rig.AddFloor(0f, -200f, 3f);
            Rig.AddFloor(0f, 11f, 200f);
            Rig.SpawnGrounded(new Vector2(13f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            float minY = 0f;

            bool gaveUp = Rig.StepUntil(() =>
            {
                minY = Mathf.Min(minY, Y(ai));
                return ai.State == EnemyState.Patrol && Rig.Elapsed > AI.NoticeTime + 0.1f;
            }, AI.NoticeTime + AI.UnreachableTimeout + 3f);

            Assert.IsTrue(gaveUp, "Gave up on a target across a gap it cannot jump");
            Assert.Greater(minY, -0.5f, "Never jumped into the gap");
            Assert.Less(X(ai), 3f);
        }

        [Test]
        public void Chase_TargetOnPlatformAbove_JumpsUp()
        {
            Rig.AddFloor();
            Rig.AddOneWayPlatform(4f, 14f, 3f);
            Rig.SpawnGrounded(new Vector2(8f, 3f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.IsTrue(Rig.StepUntil(() => Landed(ai) && Y(ai) > 2.9f, 4f), "Jumped up onto the platform");
        }

        [Test]
        public void Chase_TargetHigherThanOneJump_UsesAirJump()
        {
            Rig.AddFloor();
            float height = EnemyMovement.JumpHeight * 1.5f;
            Rig.AddOneWayPlatform(4f, 14f, height);
            Rig.SpawnGrounded(new Vector2(8f, height));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            Assert.IsTrue(Rig.StepUntil(() => Landed(ai) && Y(ai) > height - 0.1f, 5f), "Reached the platform with the air jump");
        }

        [Test]
        public void Chase_TargetTooHigh_GivesUpWithoutJumping()
        {
            Rig.AddFloor();
            float height = EnemyMovement.JumpHeight * (1 + EnemyMovement.AirJumps) + 1f;
            Rig.AddOneWayPlatform(4f, 14f, height);
            Rig.SpawnGrounded(new Vector2(8f, height));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f), "Chasing");
            float maxY = 0f;

            bool gaveUp = Rig.StepUntil(() =>
            {
                maxY = Mathf.Max(maxY, Y(ai));
                return ai.State == EnemyState.Patrol;
            }, AI.UnreachableTimeout + 2f);

            Assert.IsTrue(gaveUp, "Gave up and went back to patrol");
            Assert.Less(maxY, 0.5f, "Never tried a jump it cannot make");
        }

        [Test]
        public void Chase_TargetBelow_StepsOffLedge()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(-10f, 0f), new Vector2(4f, 3f), "Plateau");
            Rig.SpawnGrounded(new Vector2(12f, 0f));
            EnemyAIController ai = SpawnEnemy(new Vector2(0f, 3f));

            Assert.IsTrue(Rig.StepUntil(() => Landed(ai) && Y(ai) < 0.5f && X(ai) > 4f, 4f), "Stepped down to the target");
        }

        [Test]
        public void Chase_TargetRightUnderLedge_StepsOff()
        {
            Rig.AddFloor();
            Rig.AddBox(new Vector2(-10f, 0f), new Vector2(4f, 3f), "Plateau");
            Rig.SpawnGrounded(new Vector2(5f, 0f));
            EnemyAIController ai = SpawnEnemy(new Vector2(3.4f, 3f));

            Assert.IsTrue(Rig.StepUntil(() => Landed(ai) && Y(ai) < 0.5f, 3f),
                "The target is within the stop distance but below — stepped off the ledge");
        }

        [Test]
        public void Chase_TargetUnderOneWayPlatform_DropsThrough()
        {
            Rig.AddFloor();
            Rig.AddOneWayPlatform(-6f, 6f, 3f);
            Rig.SpawnGrounded(new Vector2(0.5f, 0f));
            EnemyAIController ai = SpawnEnemy(new Vector2(0f, 3f));

            Assert.IsTrue(Rig.StepUntil(() => Landed(ai) && Y(ai) < 0.5f, 3f), "Dropped through the platform");
        }

        /// <summary>Target on a see-through platform higher than any jump: the enemy chases, stalls and gives up.</summary>
        private EnemyAIController GiveUpOnHighTarget()
        {
            Rig.AddFloor();
            float height = EnemyMovement.JumpHeight * (1 + EnemyMovement.AirJumps) + 1f;
            Rig.AddOneWayPlatform(4f, 14f, height);
            Rig.SpawnGrounded(new Vector2(8f, height));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);

            // Patrol is also the start state — only a Patrol after the reaction time means "gave up"
            Assert.IsTrue(Rig.StepUntil(() => ai.State == EnemyState.Patrol && Rig.Elapsed > AI.NoticeTime,
                1f + AI.NoticeTime + AI.UnreachableTimeout + 2f), "Gave up");
            return ai;
        }

        [Test]
        public void GiveUp_IgnoresVisibleTargetDuringCooldown()
        {
            EnemyAIController ai = GiveUpOnHighTarget();
            bool noticed = false;

            Rig.Simulate(AI.GiveUpCooldown - 0.3f, () => noticed |= ai.State == EnemyState.Notice);

            Assert.IsFalse(noticed, "The target was in sight, but the enemy had given up on it");
        }

        [Test]
        public void GiveUp_TargetComesClose_NoticesDuringCooldown()
        {
            EnemyAIController ai = GiveUpOnHighTarget();

            Rig.Motor.Teleport(new Vector2(X(ai) + (AI.CloseAlertRange - 1f) * ai.Character.Run.FacingDirection, 0f));

            Assert.IsTrue(StepUntilState(ai, EnemyState.Notice, 0.5f), "A target this close is noticed anyway");
        }
    }
}
```

- [ ] **Шаг 2: Red.** `Refresh`, `Run PlayMode Tests`: падают препятствие, ямы, платформы, «сдаться»;
  `Chase_TargetBelow_StepsOffLedge` может пройти и сейчас (навигатор ещё не знает края и просто бежит) — это
  нормально, правило «цель ниже — шагнуть с края» его сохраняет.

- [ ] **Шаг 3: контекст.** В `EnemyAIContext.cs` после `RollDistance` добавить:

```csharp
        /// <summary>After giving up on a target the enemy ignores it this long (unless it comes close).</summary>
        public float GiveUpTimer { get; set; }

        public bool CanNotice =>
            CanSee && (GiveUpTimer <= 0f || TargetOffset.magnitude <= Config.CloseAlertRange);

        /// <summary>Hold time of a full jump.</summary>
        public float FullJumpHold => Movement.TimeToApex;

        /// <summary>How high the feet get with a full jump (and the air jumps), reduced by JumpHeightMargin.</summary>
        public float MaxJumpHeight(bool withAirJumps)
        {
            float jumps = 1f + (withAirJumps ? Movement.AirJumps * Movement.AirJumpHeightMultiplier : 0f);
            return Movement.JumpHeight * jumps * Config.JumpHeightMargin;
        }

        /// <summary>How far a running full jump carries the body back to the same height, reduced by JumpReachMargin.</summary>
        public float MaxJumpDistance
        {
            get
            {
                float fall = Mathf.Sqrt(2f * Movement.JumpHeight / (Movement.Gravity * Movement.FallGravityMultiplier));
                return Movement.MaxRunSpeed * (Movement.TimeToApex + fall) * Config.JumpReachMargin;
            }
        }

        public bool IsOnOneWayPlatform =>
            IsGrounded && Self.Motor.GroundCollider != null && CharacterMotorComponent.IsOneWay(Self.Motor.GroundCollider);

        /// <summary>Timers of the brain, once per fixed step.</summary>
        public void Tick(float dt)
        {
            if (GiveUpTimer > 0f)
                GiveUpTimer -= dt;
        }
```

- [ ] **Шаг 4: навигатор** — `EnemyNavigator.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    public enum NavStatus
    {
        Moving,
        Waiting,
        Arrived,
        Blocked
    }

    /// <summary>
    /// Platformer steering toward a point without pathfinding, written into EnemyCommands one fixed step at a time.
    /// On the ground, in this order: within the stop distance — stop (jump up or drop through if the point is
    /// above/below); an ally in front — wait; a point below and a one-way platform under the feet — drop through;
    /// a wall — jump it if the jump is high enough, else stop; an edge — step off toward a lower point, jump a gap
    /// with ground within reach, else stop; a higher point close by — jump up; far on the same level — dash;
    /// otherwise run. In the air: steer toward the point and use the air jump when falling short of the planned height.
    /// </summary>
    public sealed class EnemyNavigator
    {
        private const float AIR_STEER_DEADZONE = 0.2f;

        private readonly EnemyAIContext _context;
        private float _dashCooldown;
        private bool _jumping;
        private float _jumpTargetY;

        public EnemyNavigator(EnemyAIContext context) => _context = context;

        /// <summary>Forget the jump in progress (a new chase or search).</summary>
        public void Reset() => _jumping = false;

        public NavStatus MoveTo(Vector2 goal, float stopDistance, bool allowDash, float dt)
        {
            if (_dashCooldown > 0f)
                _dashCooldown -= dt;

            Vector2 offset = goal - _context.Position;
            int direction = offset.x > 0f ? 1 : offset.x < 0f ? -1 : _context.Facing;

            if (!_context.IsGrounded)
                return SteerInAir(offset, direction);

            _jumping = false;
            return MoveOnGround(goal, offset, direction, stopDistance, allowDash);
        }

        private NavStatus MoveOnGround(Vector2 goal, Vector2 offset, int direction, float stopDistance, bool allowDash)
        {
            EnemyAIConfig config = _context.Config;
            EnemyCommands commands = _context.Commands;
            PathSensorComponent path = _context.Path;
            float step = _context.Movement.MaxStepHeight;
            bool above = offset.y > step;
            bool below = offset.y < -step;

            if (Mathf.Abs(offset.x) <= stopDistance)
            {
                commands.SetMove(0f);
                commands.Face(direction);
                if (Mathf.Abs(offset.y) <= config.SameLevelHeight)
                    return NavStatus.Arrived;
                if (above && CanJumpTo(offset.y))
                {
                    Jump(goal.y);
                    return NavStatus.Moving;
                }
                if (below && TryDropThrough())
                    return NavStatus.Moving;

                // Right under a ledge: step off it toward the point
                if (below && path.IsEdgeAhead(direction))
                {
                    commands.SetMove(direction);
                    return NavStatus.Moving;
                }
                return NavStatus.Blocked;
            }

            if (path.IsAllyAhead(direction, config.AllySpacing))
                return Stop(direction, NavStatus.Waiting);

            if (below && Mathf.Abs(offset.x) <= config.DropAlign && TryDropThrough())
                return NavStatus.Moving;

            if (path.IsWallAhead(direction))
            {
                float height = path.ObstacleHeight(direction);
                if (!CanJumpTo(height))
                    return Stop(direction, NavStatus.Blocked);

                Jump(_context.Position.y + height);
                commands.SetMove(direction);
                return NavStatus.Moving;
            }

            if (path.IsEdgeAhead(direction))
            {
                // Toward a lower point — just step off
                if (below)
                {
                    commands.SetMove(direction);
                    return NavStatus.Moving;
                }

                if (!TryFindLanding(direction, out float landingHeight))
                    return Stop(direction, NavStatus.Blocked);

                Jump(_context.Position.y + landingHeight);
                commands.SetMove(direction);
                return NavStatus.Moving;
            }

            if (above && Mathf.Abs(offset.x) <= config.JumpTriggerDistance && CanJumpTo(offset.y))
            {
                Jump(goal.y);
                commands.SetMove(direction);
                return NavStatus.Moving;
            }

            if (allowDash && TryDash(offset, direction, stopDistance))
                return NavStatus.Moving;

            commands.SetMove(direction);
            return NavStatus.Moving;
        }

        private NavStatus SteerInAir(Vector2 offset, int direction)
        {
            _context.Commands.SetMove(Mathf.Abs(offset.x) > AIR_STEER_DEADZONE ? direction : 0f);

            // Falling short of the planned height — the air jump
            bool falling = _context.Self.Motor.Velocity.y <= 0f;
            if (_jumping && falling && _context.Position.y < _jumpTargetY && _context.Self.Jump.AirJumpsLeft > 0)
            {
                _context.Commands.PressJump(_context.FullJumpHold);
                _jumping = false;
            }

            return NavStatus.Moving;
        }

        private NavStatus Stop(int direction, NavStatus status)
        {
            _context.Commands.SetMove(0f);
            _context.Commands.Face(direction);
            return status;
        }

        private bool CanJumpTo(float height) => _context.Config.CanJump && height <= _context.MaxJumpHeight(true);

        private bool TryFindLanding(int direction, out float landingHeight)
        {
            landingHeight = 0f;
            return _context.Config.CanJump
                   && _context.Path.TryFindLanding(direction, _context.MaxJumpDistance, _context.MaxJumpHeight(true),
                       out _, out landingHeight);
        }

        /// <summary>Full jump; targetY — the height the feet must clear (the air jump helps if one is not enough).</summary>
        private void Jump(float targetY)
        {
            _context.Commands.PressJump(_context.FullJumpHold);
            _jumping = true;
            _jumpTargetY = targetY;
        }

        private bool TryDropThrough()
        {
            if (!_context.IsOnOneWayPlatform)
                return false;

            _context.Commands.SetMove(0f);
            _context.Commands.DropThrough();
            return true;
        }

        // A roll that cannot carry the body past the stop distance, considered at most once per DashUseCooldown
        private bool TryDash(Vector2 offset, int direction, float stopDistance)
        {
            EnemyAIConfig config = _context.Config;
            if (!config.CanDash || _dashCooldown > 0f)
                return false;

            float distance = Mathf.Abs(offset.x);
            float roll = _context.RollDistance;
            if (Mathf.Abs(offset.y) > config.SameLevelHeight || distance < roll + stopDistance || distance > config.DashMaxDistance)
                return false;

            _dashCooldown = config.DashUseCooldown;
            if (!_context.Chance(config.DashChance) || _context.Path.GroundAheadLength(direction, roll) < roll)
                return false;

            _context.Commands.PressDash(direction);
            _context.Commands.SetMove(direction);
            return true;
        }
    }
}
```

- [ ] **Шаг 5: погоня с прогрессом** — `States/ChaseState.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Chase: steers toward the target (or where it was last seen) and stops at ChaseStopDistance. With no progress
    /// for UnreachableTimeout (the target is too high, across a wide gap, or outruns the enemy) it gives up;
    /// leaving the state then makes the enemy ignore the target for GiveUpCooldown.
    /// </summary>
    public sealed class ChaseState : IState
    {
        private readonly EnemyAIContext _context;
        private readonly EnemyNavigator _navigator;
        private float _bestDistance;
        private float _stuckTime;

        public ChaseState(EnemyAIContext context)
        {
            _context = context;
            _navigator = new EnemyNavigator(context);
        }

        public NavStatus Status { get; private set; }
        public bool GaveUp => _stuckTime >= _context.Config.UnreachableTimeout;

        public void Enter()
        {
            _navigator.Reset();
            _bestDistance = float.MaxValue;
            _stuckTime = 0f;
            Status = NavStatus.Moving;
        }

        public void Tick(float dt)
        {
            Vector2 goal = _context.TargetPosition;
            Status = _navigator.MoveTo(goal, _context.Config.ChaseStopDistance, true, dt);
            TrackProgress(goal, dt);
        }

        public void Exit()
        {
            _context.Commands.SetMove(0f);
            if (GaveUp)
                _context.GiveUpTimer = _context.Config.GiveUpCooldown;
        }

        private void TrackProgress(Vector2 goal, float dt)
        {
            float distance = Vector2.Distance(goal, _context.Position);
            bool closer = distance < _bestDistance - _context.Config.ProgressEpsilon;

            if (Status == NavStatus.Arrived || Status == NavStatus.Waiting || closer)
            {
                _bestDistance = distance;
                _stuckTime = 0f;
                return;
            }

            _stuckTime += dt;
        }
    }
}
```

  В `States/SearchState.cs` первой строкой `Enter()` добавить `_navigator.Reset();`.

- [ ] **Шаг 6: контроллер.** В `EnemyAIController.cs`:

  `FixedUpdate` целиком:

```csharp
        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (IsThinking)
            {
                _context.Tick(dt);
                _machine.Tick(dt);
            }

            Apply(dt);
        }
```

  В `BuildMachine` перед `_machine.AddTransition(EnemyState.Chase, EnemyState.Search, LostTarget);` добавить:

```csharp
            _machine.AddTransition(EnemyState.Chase, EnemyState.Patrol, ChaseGaveUp);
```

  Условия: `private bool CanNotice() => _context.CanSee;` заменить на
  `private bool CanNotice() => _context.CanNotice;` и добавить `private bool ChaseGaveUp() => _chase.GaveUp;`.

- [ ] **Шаг 7: Green.** `Refresh`, консоль чистая, `Run All Tests` — `NavigationTests` зелёные, прежние тоже.
  Если падает `Chase_TargetOnPlatformAbove_JumpsUp` или `..._UsesAirJump` из-за перелёта платформы — не
  подгонять тест: проверить по шагам (`Rig.Simulate` + лог `X/Y`), где враг приземлился, и поправить правило
  руления (`AIR_STEER_DEADZONE`) или `JumpTriggerDistance`; найденное записать в спек (раздел 8).

- [ ] **Шаг 8: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Tests/PlayMode/NavigationTests.cs Assets/Game/Tests/PlayMode/NavigationTests.cs.meta
git commit -F - <<'EOF'
Add enemy platform navigation and giving up

The navigator jumps walls it can clear, jumps gaps with ground within
reach, steps off ledges and drops through one-way platforms toward a lower
target, jumps up to a higher one and uses the air jump when falling short.
Jump limits come from the enemy movement config with safety margins. A
chase without progress gives up, and the enemy then ignores the target
for a cooldown unless it comes close.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---
### Задача 8: выбор атаки и жетоны атаки

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/AttackChooser.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackSlotsComponent.cs`
- Изменить: `Assets/Game/Scripts/Gameplay/Character/Character.cs` (+ `AttackSlots`)
- Изменить (через Unity): `Player.prefab` — `AttackSlotsComponent` на `Components`, ссылка `_attackSlots` у
  `Character` (вариант `Enemy.prefab` наследует)
- Тест: `Assets/Game/Tests/EditMode/AttackChooserTests.cs`, `AttackSlotsTests.cs`, `CharacterPrefabTests.cs` (+2 теста)

**Интерфейсы:**
- Использует: —
- Отдаёт:
  - `enum EnemyAttack { Combo, CrouchSlash, AirSlash, Smash }`.
  - `AttackChooser(Func<double> random, float repeatPenalty)`: `Add(EnemyAttack id, float weight, float cooldown, Func<bool> condition)`,
    `bool HasAvailable()`, `bool TryChoose(out EnemyAttack id)`, `void MarkUsed(EnemyAttack id)`,
    `float CooldownLeft(EnemyAttack id)`, `void Tick(float dt)`.
  - `AttackSlotsComponent`: `int MaxAttackers { get; set; }` (по умолчанию 1), `int Count`, `bool IsHeldBy(object)`,
    `bool CanTake(object)`, `bool TryTake(object)`, `void Release(object)`.
  - `Character.AttackSlots`.

- [ ] **Шаг 1: заглушки.** `AttackChooser.cs`:

```csharp
using System;

namespace Gameplay
{
    public enum EnemyAttack
    {
        Combo,
        CrouchSlash,
        AirSlash,
        Smash
    }

    public sealed class AttackChooser
    {
        public AttackChooser(Func<double> random, float repeatPenalty) { }

        public void Add(EnemyAttack id, float weight, float cooldown, Func<bool> condition) { }
        public bool HasAvailable() => false;

        public bool TryChoose(out EnemyAttack id)
        {
            id = default;
            return false;
        }

        public void MarkUsed(EnemyAttack id) { }
        public float CooldownLeft(EnemyAttack id) => 0f;
        public void Tick(float dt) { }
    }
}
```

  `AttackSlotsComponent.cs`:

```csharp
using UnityEngine;

namespace Gameplay
{
    public class AttackSlotsComponent : MonoBehaviour
    {
        [Header("Settings")]
        [SerializeField] private int _maxAttackers = 1;

        public int MaxAttackers { get => _maxAttackers; set => _maxAttackers = value; }
        public int Count => 0;
        public bool IsHeldBy(object owner) => false;
        public bool CanTake(object owner) => false;
        public bool TryTake(object owner) => false;
        public void Release(object owner) { }
    }
}
```

  `Character.cs`: после `[SerializeField] private AttackComponent _attack;` добавить
  `[SerializeField] private AttackSlotsComponent _attackSlots;`, после `public AttackComponent Attack => _attack;` —

```csharp
        /// <summary>Attack tokens of this character as a target: how many enemies may attack it at once.</summary>
        public AttackSlotsComponent AttackSlots => _attackSlots;
```

- [ ] **Шаг 2: компонент на базовый префаб** — `Refresh`, консоль чистая, `Unity_RunCommand` (правка
  `Player.prefab`, Undo не откатывает):

```csharp
using Gameplay;
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string PLAYER_PATH = "Assets/Game/Prefabs/Characters/Player.prefab";

    public void Execute(ExecutionResult result)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PLAYER_PATH);
        try
        {
            GameObject components = root.transform.Find("Components").gameObject;
            var slots = components.GetComponent<AttackSlotsComponent>();
            if (slots == null)
                slots = components.AddComponent<AttackSlotsComponent>();

            var serialized = new SerializedObject(root.GetComponent<Character>());
            serialized.FindProperty("_attackSlots").objectReferenceValue = slots;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PLAYER_PATH, out bool success);
            if (!success)
                throw new System.InvalidOperationException($"Could not save {PLAYER_PATH}");
            result.Log("AttackSlotsComponent added to {0}", PLAYER_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
```

- [ ] **Шаг 3: тесты.** `Assets/Game/Tests/EditMode/AttackChooserTests.cs`:

```csharp
using System;
using NUnit.Framework;

namespace Gameplay.Tests
{
    public class AttackChooserTests
    {
        private static Func<double> Seeded(int seed) => new Random(seed).NextDouble;

        private static float ShareOf(AttackChooser chooser, EnemyAttack attack, int draws)
        {
            int hits = 0;
            for (int i = 0; i < draws; i++)
            {
                Assert.IsTrue(chooser.TryChoose(out EnemyAttack id));
                if (id == attack)
                    hits++;
            }

            return hits / (float)draws;
        }

        [Test]
        public void TryChoose_NoAttacks_False()
        {
            var chooser = new AttackChooser(Seeded(1), 1f);

            Assert.IsFalse(chooser.HasAvailable());
            Assert.IsFalse(chooser.TryChoose(out _));
        }

        [Test]
        public void TryChoose_OnlyAttackWhoseConditionHolds()
        {
            var chooser = new AttackChooser(Seeded(1), 1f);
            chooser.Add(EnemyAttack.Combo, 1f, 0f, () => false);
            chooser.Add(EnemyAttack.Smash, 1f, 0f, () => true);

            Assert.AreEqual(1f, ShareOf(chooser, EnemyAttack.Smash, 50));
        }

        [Test]
        public void TryChoose_ZeroWeight_NeverChosen()
        {
            var chooser = new AttackChooser(Seeded(1), 1f);
            chooser.Add(EnemyAttack.Combo, 0f, 0f, () => true);

            Assert.IsFalse(chooser.HasAvailable());

            chooser.Add(EnemyAttack.Smash, 1f, 0f, () => true);
            Assert.AreEqual(1f, ShareOf(chooser, EnemyAttack.Smash, 50));
        }

        [Test]
        public void Conditions_EvaluatedOnEveryCall()
        {
            bool open = false;
            var chooser = new AttackChooser(Seeded(1), 1f);
            chooser.Add(EnemyAttack.Combo, 1f, 0f, () => open);

            Assert.IsFalse(chooser.HasAvailable());
            open = true;
            Assert.IsTrue(chooser.HasAvailable());
        }

        [Test]
        public void MarkUsed_StartsCooldown_TickEndsIt()
        {
            var chooser = new AttackChooser(Seeded(1), 1f);
            chooser.Add(EnemyAttack.Combo, 1f, 1f, () => true);

            chooser.MarkUsed(EnemyAttack.Combo);
            Assert.IsFalse(chooser.HasAvailable());

            chooser.Tick(0.6f);
            Assert.IsFalse(chooser.HasAvailable());
            Assert.AreEqual(0.4f, chooser.CooldownLeft(EnemyAttack.Combo), 1e-5f);

            chooser.Tick(0.6f);
            Assert.IsTrue(chooser.HasAvailable());
            Assert.AreEqual(0f, chooser.CooldownLeft(EnemyAttack.Combo));
        }

        [Test]
        public void Distribution_FollowsWeights()
        {
            var chooser = new AttackChooser(Seeded(3), 1f);
            chooser.Add(EnemyAttack.Combo, 3f, 0f, () => true);
            chooser.Add(EnemyAttack.Smash, 1f, 0f, () => true);

            Assert.AreEqual(0.75f, ShareOf(chooser, EnemyAttack.Combo, 4000), 0.03f);
        }

        [Test]
        public void RepeatPenalty_LowersShareOfPreviousAttack()
        {
            const float PENALTY = 0.25f;
            var chooser = new AttackChooser(Seeded(5), PENALTY);
            chooser.Add(EnemyAttack.Combo, 1f, 0f, () => true);
            chooser.Add(EnemyAttack.Smash, 1f, 0f, () => true);

            chooser.MarkUsed(EnemyAttack.Combo);

            Assert.AreEqual(PENALTY / (1f + PENALTY), ShareOf(chooser, EnemyAttack.Combo, 4000), 0.03f);
        }

        [Test]
        public void SameSeed_SameSequence()
        {
            AttackChooser Create()
            {
                var chooser = new AttackChooser(Seeded(9), 0.5f);
                chooser.Add(EnemyAttack.Combo, 3f, 0f, () => true);
                chooser.Add(EnemyAttack.AirSlash, 2f, 0f, () => true);
                chooser.Add(EnemyAttack.Smash, 1f, 0f, () => true);
                return chooser;
            }

            AttackChooser first = Create();
            AttackChooser second = Create();

            for (int i = 0; i < 50; i++)
            {
                first.TryChoose(out EnemyAttack a);
                second.TryChoose(out EnemyAttack b);
                Assert.AreEqual(a, b);
                first.MarkUsed(a);
                second.MarkUsed(b);
            }
        }

        [Test]
        public void Add_SameAttackTwice_Throws()
        {
            var chooser = new AttackChooser(Seeded(1), 1f);
            chooser.Add(EnemyAttack.Combo, 1f, 0f, () => true);

            Assert.Throws<ArgumentException>(() => chooser.Add(EnemyAttack.Combo, 1f, 0f, () => true));
        }
    }
}
```

  `Assets/Game/Tests/EditMode/AttackSlotsTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class AttackSlotsTests
    {
        private readonly object _first = new();
        private readonly object _second = new();
        private GameObject _target;
        private AttackSlotsComponent _slots;

        [SetUp]
        public void SetUp()
        {
            _target = new GameObject("Target");
            _slots = _target.AddComponent<AttackSlotsComponent>();
            _slots.MaxAttackers = 1;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_target);

        [Test]
        public void TryTake_UpToMax_ThenRefused()
        {
            Assert.IsTrue(_slots.TryTake(_first));
            Assert.IsFalse(_slots.TryTake(_second));
            Assert.AreEqual(1, _slots.Count);
        }

        [Test]
        public void TryTake_SameOwnerTwice_HoldsOneSlot()
        {
            Assert.IsTrue(_slots.TryTake(_first));
            Assert.IsTrue(_slots.TryTake(_first));

            Assert.AreEqual(1, _slots.Count);
            Assert.IsTrue(_slots.IsHeldBy(_first));
        }

        [Test]
        public void Release_FreesTheSlot()
        {
            _slots.TryTake(_first);

            _slots.Release(_first);

            Assert.AreEqual(0, _slots.Count);
            Assert.IsTrue(_slots.TryTake(_second));
        }

        [Test]
        public void CanTake_HolderAlways_OthersNotWhenFull()
        {
            _slots.TryTake(_first);

            Assert.IsTrue(_slots.CanTake(_first));
            Assert.IsFalse(_slots.CanTake(_second));
        }

        [Test]
        public void MaxAttackersTwo_AllowsTwo()
        {
            _slots.MaxAttackers = 2;

            Assert.IsTrue(_slots.TryTake(_first));
            Assert.IsTrue(_slots.TryTake(_second));
            Assert.AreEqual(2, _slots.Count);
        }

        [Test]
        public void DestroyedOwner_SlotFreed()
        {
            var owner = new GameObject("Owner");
            Assert.IsTrue(_slots.TryTake(owner));

            Object.DestroyImmediate(owner);

            Assert.IsTrue(_slots.CanTake(_second));
            Assert.AreEqual(0, _slots.Count);
        }

        [Test]
        public void TryTake_NullOwner_Refused()
        {
            Assert.IsFalse(_slots.TryTake(null));
            Assert.AreEqual(0, _slots.Count);
        }
    }
}
```

  В `CharacterPrefabTests.cs` добавить константу `private const string ENEMY_PREFAB = "Assets/Game/Prefabs/Characters/Enemy.prefab";`
  и тесты:

```csharp
        [Test]
        public void PlayerPrefab_HasAttackSlotsOnComponents()
        {
            var character = LoadPlayer().GetComponent<Character>();

            Assert.IsNotNull(character.AttackSlots);
            Assert.AreEqual("Components", character.AttackSlots.gameObject.name);
            Assert.AreEqual(1, character.AttackSlots.MaxAttackers);
        }

        [Test]
        public void EnemyPrefab_InheritsAttackSlots()
        {
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>(ENEMY_PREFAB);

            Assert.IsNotNull(enemy, $"No prefab at {ENEMY_PREFAB}");
            Assert.IsNotNull(enemy.GetComponent<Character>().AttackSlots);
        }
```

- [ ] **Шаг 4: Red.** `Refresh`, `Run EditMode Tests`: `AttackChooserTests` и `AttackSlotsTests` красные (кроме
  `TryChoose_NoAttacks_False`, `TryTake_NullOwner_Refused` — заглушки и так отказывают); тесты префаба зелёные
  (компонент добавлен в шаге 2).

- [ ] **Шаг 5: реализация.** `AttackChooser.cs` целиком:

```csharp
using System;
using System.Collections.Generic;

namespace Gameplay
{
    public enum EnemyAttack
    {
        Combo,
        CrouchSlash,
        AirSlash,
        Smash
    }

    /// <summary>
    /// Chooses an attack: among the attacks whose condition holds and whose cooldown is over — a weighted random
    /// pick; repeating the previous attack weighs RepeatPenalty times less. Pure C#: the random source is injected
    /// (an enemy passes its seeded EnemyAIContext.NextRandom), conditions are asked on every call.
    /// </summary>
    public sealed class AttackChooser
    {
        private sealed class Option
        {
            public EnemyAttack Id;
            public float Weight;
            public float Cooldown;
            public Func<bool> Condition;
            public float CooldownLeft;
        }

        private readonly List<Option> _options = new();
        private readonly Func<double> _random;
        private readonly float _repeatPenalty;
        private bool _hasLast;
        private EnemyAttack _last;

        /// <summary>random — uniform in [0, 1).</summary>
        public AttackChooser(Func<double> random, float repeatPenalty)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _repeatPenalty = repeatPenalty;
        }

        public void Add(EnemyAttack id, float weight, float cooldown, Func<bool> condition)
        {
            if (condition == null)
                throw new ArgumentNullException(nameof(condition));
            if (Find(id) != null)
                throw new ArgumentException($"Attack {id} is already added", nameof(id));

            _options.Add(new Option { Id = id, Weight = weight, Cooldown = cooldown, Condition = condition });
        }

        /// <summary>At least one attack fits right now.</summary>
        public bool HasAvailable()
        {
            foreach (Option option in _options)
            {
                if (IsAvailable(option))
                    return true;
            }

            return false;
        }

        public bool TryChoose(out EnemyAttack id)
        {
            id = default;
            float total = 0f;
            foreach (Option option in _options)
            {
                if (IsAvailable(option))
                    total += WeightOf(option);
            }

            if (total <= 0f)
                return false;

            double roll = _random() * total;
            Option chosen = null;
            foreach (Option option in _options)
            {
                if (!IsAvailable(option))
                    continue;

                chosen = option;
                roll -= WeightOf(option);
                if (roll < 0d)
                    break;
            }

            id = chosen.Id;
            return true;
        }

        /// <summary>The attack was performed: its cooldown starts and it becomes the previous one.</summary>
        public void MarkUsed(EnemyAttack id)
        {
            Option option = Find(id);
            if (option != null)
                option.CooldownLeft = option.Cooldown;

            _last = id;
            _hasLast = true;
        }

        public float CooldownLeft(EnemyAttack id) => Find(id)?.CooldownLeft ?? 0f;

        public void Tick(float dt)
        {
            foreach (Option option in _options)
            {
                if (option.CooldownLeft > 0f)
                    option.CooldownLeft = Math.Max(0f, option.CooldownLeft - dt);
            }
        }

        private bool IsAvailable(Option option) => option.Weight > 0f && option.CooldownLeft <= 0f && option.Condition();

        private float WeightOf(Option option) =>
            _hasLast && option.Id == _last ? option.Weight * _repeatPenalty : option.Weight;

        private Option Find(EnemyAttack id)
        {
            foreach (Option option in _options)
            {
                if (option.Id == id)
                    return option;
            }

            return null;
        }
    }
}
```

  `AttackSlotsComponent.cs` целиком:

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Gameplay
{
    /// <summary>
    /// "Attack tokens" of a target: at most MaxAttackers attackers hold a slot at a time; an attacker takes one
    /// before an attack and gives it back after. A slot of a destroyed owner is freed by itself.
    /// </summary>
    public class AttackSlotsComponent : MonoBehaviour
    {
        private static readonly Predicate<object> IsDestroyed = holder => holder is Object unityObject && unityObject == null;

        [Header("Settings")]
        [Tooltip("How many attackers may attack this target at the same time")]
        [SerializeField] private int _maxAttackers = 1;

        private readonly List<object> _holders = new();

        public int MaxAttackers
        {
            get => _maxAttackers;
            set => _maxAttackers = Mathf.Max(0, value);
        }

        public int Count
        {
            get
            {
                _holders.RemoveAll(IsDestroyed);
                return _holders.Count;
            }
        }

        public bool IsHeldBy(object owner) => owner != null && _holders.Contains(owner);

        public bool CanTake(object owner)
        {
            if (owner == null)
                return false;

            _holders.RemoveAll(IsDestroyed);
            return IsHeldBy(owner) || _holders.Count < _maxAttackers;
        }

        public bool TryTake(object owner)
        {
            if (!CanTake(owner))
                return false;

            if (!IsHeldBy(owner))
                _holders.Add(owner);
            return true;
        }

        public void Release(object owner) => _holders.Remove(owner);

        // Instead of [Min]: the old Odin in the project crashes drawing [Min] in Unity 6.5
        private void OnValidate() => _maxAttackers = Mathf.Max(0, _maxAttackers);
    }
}
```

- [ ] **Шаг 6: Green.** `Refresh`, консоль чистая, `Run All Tests` — новые тесты зелёные, прежние тоже.

- [ ] **Шаг 7: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/AttackChooser.cs Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/AttackChooser.cs.meta Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackSlotsComponent.cs Assets/Game/Scripts/Gameplay/Character/Components/Combat/AttackSlotsComponent.cs.meta Assets/Game/Scripts/Gameplay/Character/Character.cs Assets/Game/Prefabs/Characters/Player.prefab Assets/Game/Tests/EditMode/AttackChooserTests.cs Assets/Game/Tests/EditMode/AttackChooserTests.cs.meta Assets/Game/Tests/EditMode/AttackSlotsTests.cs Assets/Game/Tests/EditMode/AttackSlotsTests.cs.meta Assets/Game/Tests/EditMode/CharacterPrefabTests.cs
git commit -F - <<'EOF'
Add attack chooser and attack slots

AttackChooser picks a weighted random attack among those whose condition
holds and whose cooldown is over, with a penalty for repeating the last
one; its random source is injected so a seed fixes the sequence.
AttackSlotsComponent on every character limits how many attackers may
attack it at once; slots of destroyed owners free themselves.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 9: атака — замах, комбо, пауза; жетоны в погоне

**Файлы:**
- Создать: `Assets/Game/Scripts/Gameplay/Character/Components/Visual/SpriteFlashComponent.cs`
- Создать: `Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/States/AttackState.cs`
- Изменить: `States/ChaseState.cs` (целиком), `EnemyAIContext.cs`, `EnemyAIController.cs`
- Изменить (через Unity): `Enemy.prefab` — `SpriteFlashComponent` на `Components`, ссылка `_flash` контроллера
- Изменить: `Assets/Game/Tests/PlayMode/EnemyTestBase.cs` (+ `OnlyAttack`)
- Тест: `Assets/Game/Tests/PlayMode/SpriteFlashTests.cs`, `EnemyAttackTests.cs`, `AttackSlotTests.cs`

**Интерфейсы:**
- Использует: `AttackChooser`, `EnemyAttack`, `AttackSlotsComponent`, `Character.AttackSlots` (задача 8);
  `AttackComponent.Press()`, `IsAttacking`, `ComboIndex`, `ComboLength`, `OnAttack`; `EnemyAIConfig` `WindupTime`,
  `TellColor`, `RecoverTime`, `AttackCooldown`, `RepeatPenalty`, `Combo*`, `MinComboHits`, `MaxComboHits`,
  `WaitDistance`, `AllySpacing`.
- Отдаёт:
  - `SpriteFlashComponent` (поле `_renderer`): `void Flash(Color color, float duration)`, `bool IsFlashing`, `Color BaseColor`.
  - `AttackState(EnemyAIContext)`: `IsDone`, `IsWindingUp`, `HasAttack`, `Current`, `PlannedHits`, `bool CanCombo()`.
  - `ChaseState(EnemyAIContext context, Func<bool> canAttack)` — сигнатура конструктора меняется.
  - `EnemyAIContext`: `SpriteFlashComponent Flash { get; set; }`, `AttackChooser Attacks { get; set; }`,
    `float AttackCooldownLeft { get; set; }`, `bool CanTakeSlot`, `bool TryTakeSlot()`, `void ReleaseSlot()`.
  - `EnemyAIController`: `AttackState Attack`; поле `_flash`; `BuildAttacks()`; переходы Chase → Attack (`CanAttack`,
    первым из Chase) и Attack → Chase (`AttackIsDone`).
  - `EnemyTestBase.OnlyAttack(EnemyAttack)`.

- [ ] **Шаг 1: заглушки и проводка.** `SpriteFlashComponent.cs`:

```csharp
using UnityEngine;

namespace Gameplay
{
    public class SpriteFlashComponent : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private SpriteRenderer _renderer;

        public bool IsFlashing => false;
        public Color BaseColor => _renderer.color;

        public void Flash(Color color, float duration) { }
    }
}
```

  `States/AttackState.cs`:

```csharp
namespace Gameplay
{
    public sealed class AttackState : IState
    {
        private readonly EnemyAIContext _context;

        public AttackState(EnemyAIContext context) => _context = context;

        public bool IsDone => true;
        public bool IsWindingUp => false;
        public bool HasAttack => false;
        public EnemyAttack Current => EnemyAttack.Combo;
        public int PlannedHits => 0;

        public bool CanCombo() => false;

        public void Enter() { }
        public void Tick(float dt) { }
        public void Exit() { }
    }
}
```

  `EnemyAIContext.cs` — после `Sight` добавить свойства и поле, `Tick` дополнить:

```csharp
        public SpriteFlashComponent Flash { get; set; }
        public AttackChooser Attacks { get; set; }

        /// <summary>Pause left before the next attack may start.</summary>
        public float AttackCooldownLeft { get; set; }
```

```csharp
        private Character _slotTarget;

        public bool CanTakeSlot => Target != null && Target.AttackSlots.CanTake(Owner);

        public bool TryTakeSlot()
        {
            if (Target == null || !Target.AttackSlots.TryTake(Owner))
                return false;

            _slotTarget = Target;
            return true;
        }

        /// <summary>Gives the slot back to the target it was taken from (safe to call without a slot).</summary>
        public void ReleaseSlot()
        {
            if (_slotTarget != null)
                _slotTarget.AttackSlots.Release(Owner);
            _slotTarget = null;
        }
```

  (поле `_slotTarget` — рядом с `_random` в начале класса), `Tick` целиком:

```csharp
        /// <summary>Timers of the brain, once per fixed step.</summary>
        public void Tick(float dt)
        {
            if (GiveUpTimer > 0f)
                GiveUpTimer -= dt;
            if (AttackCooldownLeft > 0f)
                AttackCooldownLeft -= dt;
        }
```

  `EnemyAIController.cs`:
  - после `[SerializeField] private TargetSensorComponent _sight;` — `[SerializeField] private SpriteFlashComponent _flash;`;
  - инициализатор контекста в `Awake`: `Path = _path, Sight = _sight, Flash = _flash`;
  - поле `private AttackState _attack;` рядом с другими состояниями, свойство `public AttackState Attack => _attack;`;
  - `OnDisable`: сразу после `_machine.Exit();` — `_context.ReleaseSlot();`;
  - `FixedUpdate` внутри `if (IsThinking)`: между `_context.Tick(dt);` и `_machine.Tick(dt);` — `_context.Attacks.Tick(dt);`;
  - `BuildMachine` целиком, `BuildAttacks` и новые условия:

```csharp
        private void BuildMachine()
        {
            _patrol = new PatrolState(_context);
            _notice = new NoticeState(_context);
            _attack = new AttackState(_context);
            _chase = new ChaseState(_context, CanAttack);
            _search = new SearchState(_context);

            _machine = new StateMachine<EnemyState>();
            _machine.Add(EnemyState.Patrol, _patrol);
            _machine.Add(EnemyState.Notice, _notice);
            _machine.Add(EnemyState.Chase, _chase);
            _machine.Add(EnemyState.Attack, _attack);
            _machine.Add(EnemyState.Search, _search);
            _machine.SetInitial(EnemyState.Patrol);

            _machine.AddTransition(EnemyState.Patrol, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Chase, NoticedTarget);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Patrol, NoticedNothing);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Attack, CanAttack);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Patrol, ChaseGaveUp);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Search, LostTarget);
            _machine.AddTransition(EnemyState.Attack, EnemyState.Chase, AttackIsDone);
            _machine.AddTransition(EnemyState.Search, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Search, EnemyState.Patrol, SearchIsOver);

            BuildAttacks();
        }

        private void BuildAttacks()
        {
            var attacks = new AttackChooser(_context.NextRandom, _config.RepeatPenalty);
            attacks.Add(EnemyAttack.Combo, _config.ComboWeight, _config.ComboCooldown, _attack.CanCombo);
            _context.Attacks = attacks;
        }

        // The chooser goes last: attack conditions read the target, which exists only while it is seen
        private bool CanAttack() =>
            _context.CanSee && _context.AttackCooldownLeft <= 0f && _context.CanTakeSlot && _context.Attacks.HasAvailable();

        private bool AttackIsDone() => _attack.IsDone;
```

  В `ChaseState.cs` (заглушка до шага 5): конструктор `public ChaseState(EnemyAIContext context, Func<bool> canAttack)`
  (`using System;`), параметр пока не используется.

- [ ] **Шаг 2: вспышка на префаб** — `Refresh`, консоль чистая, `Unity_RunCommand` (правка варианта, Undo не
  откатывает — откат git):

```csharp
using Gameplay;
using UnityEditor;
using UnityEngine;

internal class CommandScript : IRunCommand
{
    private const string ENEMY_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";

    public void Execute(ExecutionResult result)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(ENEMY_PATH);
        try
        {
            GameObject components = root.transform.Find("Components").gameObject;
            var brain = root.GetComponentInChildren<EnemyAIController>(true);

            var flash = components.GetComponent<SpriteFlashComponent>();
            if (flash == null)
                flash = components.AddComponent<SpriteFlashComponent>();

            SetReference(flash, "_renderer", root.transform.Find("Visual").GetComponent<SpriteRenderer>());
            SetReference(brain, "_flash", flash);

            PrefabUtility.SaveAsPrefabAsset(root, ENEMY_PATH, out bool success);
            if (!success)
                throw new System.InvalidOperationException($"Could not save {ENEMY_PATH}");
            result.Log("SpriteFlashComponent added to {0}", ENEMY_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetReference(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(field);
        if (property == null)
            throw new System.InvalidOperationException($"{target.GetType().Name} has no {field}");

        property.objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
```

- [ ] **Шаг 3: база тестов** — в `EnemyTestBase.cs` добавить:

```csharp
        /// <summary>Only this attack can be chosen (the other weights are zero).</summary>
        protected void OnlyAttack(EnemyAttack attack)
        {
            DisableAttacks();
            Set(attack switch
            {
                EnemyAttack.Combo => "_comboWeight",
                EnemyAttack.CrouchSlash => "_crouchSlashWeight",
                EnemyAttack.AirSlash => "_airSlashWeight",
                _ => "_smashWeight"
            }, 1f);
        }
```

- [ ] **Шаг 4: тесты.** `Assets/Game/Tests/PlayMode/SpriteFlashTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class SpriteFlashTests : EnemyTestBase
    {
        private const float DURATION = 0.2f;

        [Test]
        public void Flash_TintsThenReturnsToBase()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);
            var flash = ai.Character.GetComponentInChildren<SpriteFlashComponent>();
            var renderer = ai.Character.GetComponentInChildren<SpriteRenderer>();
            Color baseColor = renderer.color;

            flash.Flash(Color.white, DURATION);
            Rig.StepSeconds(DURATION * 0.5f);

            Assert.IsTrue(flash.IsFlashing);
            Assert.Greater(renderer.color.g, baseColor.g + 0.2f, "Brighter toward the flash colour");

            Rig.StepSeconds(DURATION * 0.5f + 0.04f);

            Assert.IsFalse(flash.IsFlashing);
            Assert.AreEqual(baseColor, renderer.color);
        }

        [Test]
        public void Flash_Disabled_RestoresBase()
        {
            Rig.AddFloor();
            EnemyAIController ai = SpawnIdle(Vector2.zero);
            var flash = ai.Character.GetComponentInChildren<SpriteFlashComponent>();
            var renderer = ai.Character.GetComponentInChildren<SpriteRenderer>();
            Color baseColor = renderer.color;
            flash.Flash(Color.white, DURATION);
            Rig.StepSeconds(DURATION * 0.5f);

            flash.enabled = false;

            Assert.IsFalse(flash.IsFlashing);
            Assert.AreEqual(baseColor, renderer.color);
        }
    }
}
```

  `Assets/Game/Tests/PlayMode/EnemyAttackTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class EnemyAttackTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpCombo()
        {
            Calm();
            OnlyAttack(EnemyAttack.Combo);
        }

        private EnemyAIController Duel(float targetX = 1.5f)
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(targetX, 0f));
            return SpawnEnemy(Vector2.zero);
        }

        private void Hits(int hits)
        {
            Set("_minComboHits", hits);
            Set("_maxComboHits", hits);
        }

        [Test]
        public void Attack_InRange_WindupThenStrike()
        {
            EnemyAIController ai = Duel();
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f), "Attacking");
            float started = Rig.Elapsed;
            Assert.IsFalse(ai.Character.Attack.IsAttacking, "No strike during the windup");

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Attack.IsAttacking, AI.WindupTime + 0.2f), "Struck");

            Assert.AreEqual(AI.WindupTime, Rig.Elapsed - started, Rig.Dt * 2f + 0.001f);
        }

        [Test]
        public void Attack_Windup_StandsAndFlashes()
        {
            EnemyAIController ai = Duel();
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f));
            Rig.Step(3);

            Assert.IsTrue(ai.Attack.IsWindingUp);
            Assert.IsTrue(ai.Character.GetComponentInChildren<SpriteFlashComponent>().IsFlashing);
            Assert.Less(Mathf.Abs(ai.Character.Motor.Velocity.x), 0.1f, "Stands still");
        }

        [TestCase(1)]
        [TestCase(3)]
        public void Attack_Combo_StrikesPlannedHits(int hits)
        {
            Hits(hits);
            EnemyAIController ai = Duel();
            int strikes = 0;
            ai.Character.Attack.OnAttack += (kind, index) => strikes++;
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f));

            Assert.IsTrue(Rig.StepUntil(() => ai.State != EnemyState.Attack, 5f), "The attack ended");

            Assert.AreEqual(hits, ai.Attack.PlannedHits);
            Assert.AreEqual(hits, strikes);
        }

        [Test]
        public void Attack_Recover_StandsRecoverTimeAfterLastHit()
        {
            Hits(1);
            EnemyAIController ai = Duel();
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f));
            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Attack.IsAttacking, AI.WindupTime + 0.2f));
            Assert.IsTrue(Rig.StepUntil(() => !ai.Character.Attack.IsAttacking, 2f), "The hit ended");
            float hitEnded = Rig.Elapsed;

            Assert.IsTrue(Rig.StepUntil(() => ai.State != EnemyState.Attack, AI.RecoverTime + 0.2f));

            Assert.AreEqual(AI.RecoverTime, Rig.Elapsed - hitEnded, Rig.Dt * 3f + 0.001f);
        }

        [Test]
        public void Attack_Cooldown_NextAttackNotBeforeAttackCooldown()
        {
            Hits(1);
            EnemyAIController ai = Duel();
            var states = RecordStates(ai);

            Rig.StepSeconds(AI.NoticeTime + AI.WindupTime + AI.RecoverTime + AI.AttackCooldown + 3f);

            var attacks = states.FindAll(s => s.State == EnemyState.Attack);
            Assert.GreaterOrEqual(attacks.Count, 2, "Attacked again");
            float firstEnded = states.Find(s => s.State == EnemyState.Chase && s.Time > attacks[0].Time).Time;
            Assert.GreaterOrEqual(attacks[1].Time - firstEnded, AI.AttackCooldown - Rig.Dt);
        }

        [Test]
        public void Attack_Loop_PatrolNoticeChaseAttack()
        {
            EnemyAIController ai = Duel(6f);
            var states = RecordStates(ai);

            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, 3f));

            CollectionAssert.AreEqual(new[] { EnemyState.Notice, EnemyState.Chase, EnemyState.Attack },
                states.ConvertAll(s => s.State));
        }
    }
}
```

  `Assets/Game/Tests/PlayMode/AttackSlotTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class AttackSlotTests : EnemyTestBase
    {
        private AttackSlotsComponent Slots => Rig.Player.AttackSlots;

        [SetUp]
        public void SetUpCombo()
        {
            Calm();
            OnlyAttack(EnemyAttack.Combo);
            Set("_minComboHits", 1);
            Set("_maxComboHits", 1);
        }

        /// <summary>Someone else holds the only slot of the player.</summary>
        private void OccupySlot()
        {
            GameObject holder = Rig.Register(new GameObject("SlotHolder"));
            Assert.IsTrue(Slots.TryTake(holder));
        }

        [Test]
        public void Slots_TwoEnemiesMaxOne_TakeTurns()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(Vector2.zero);
            EnemyAIController left = SpawnEnemy(new Vector2(-1.5f, 0f), 1);
            EnemyAIController right = SpawnEnemy(new Vector2(1.5f, 0f), -1);
            var leftStates = RecordStates(left);
            var rightStates = RecordStates(right);
            bool together = false;
            int maxSlots = 0;

            Rig.Simulate(5f, () =>
            {
                together |= left.State == EnemyState.Attack && right.State == EnemyState.Attack;
                maxSlots = Mathf.Max(maxSlots, Slots.Count);
            });

            Assert.IsFalse(together, "Never both at once");
            Assert.LessOrEqual(maxSlots, 1);
            Assert.IsTrue(leftStates.Exists(s => s.State == EnemyState.Attack), "The left one got its turn");
            Assert.IsTrue(rightStates.Exists(s => s.State == EnemyState.Attack), "The right one got its turn");
        }

        [Test]
        public void Slots_NoFreeSlot_WaitsAtWaitDistance()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(10f, 0f));
            OccupySlot();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            bool attacked = false;

            Rig.Simulate(4f, () => attacked |= ai.State == EnemyState.Attack);

            Assert.IsFalse(attacked);
            Assert.That(Rig.Position.x - X(ai), Is.InRange(AI.WaitDistance - 0.6f, AI.WaitDistance + 0.05f));
        }

        [Test]
        public void Slots_NoFreeSlotTooClose_BacksAwayFacingTarget()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(2f, 0f));
            OccupySlot();
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f));

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Motor.Velocity.x < -1f, 1f), "Backing away");
            Assert.AreEqual(1, ai.Character.Run.FacingDirection, "Faces the target while backing away");

            Rig.StepSeconds(2f);
            Assert.GreaterOrEqual(Rig.Position.x - X(ai), AI.WaitDistance - AI.AllySpacing - 0.1f);
        }

        [Test]
        public void Slots_HeldDuringAttack_ReleasedAfter()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f));
            Assert.IsTrue(Slots.IsHeldBy(ai));

            Assert.IsTrue(Rig.StepUntil(() => ai.State != EnemyState.Attack, 3f));

            Assert.AreEqual(0, Slots.Count);
        }

        [Test]
        public void Slots_ReleasedWhenEnemyDisabled()
        {
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, AI.NoticeTime + 0.5f));

            ai.enabled = false;

            Assert.AreEqual(0, Slots.Count);
        }
    }
}
```

- [ ] **Шаг 5: Red.** `Refresh`, `Run PlayMode Tests`: `SpriteFlashTests`, `EnemyAttackTests`, `AttackSlotTests` красные
  (атаки нет: `AttackState` — заглушка, `CanCombo` всегда `false`).

- [ ] **Шаг 6: реализация.** `SpriteFlashComponent.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Flash of the sprite colour: over the duration the colour goes from the base one to the flash colour and
    /// back (a tell before an attack now, a hit blink later). The base colour is the renderer's colour on Awake.
    /// The timer runs on the fixed step — deterministic in tests.
    /// </summary>
    public class SpriteFlashComponent : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private SpriteRenderer _renderer;

        private Color _baseColor;
        private Color _flashColor;
        private float _duration;
        private float _timeLeft;

        public bool IsFlashing => _timeLeft > 0f;
        public Color BaseColor => _baseColor;

        private void Awake() => _baseColor = _renderer.color;

        private void OnDisable()
        {
            _timeLeft = 0f;
            _renderer.color = _baseColor;
        }

        private void FixedUpdate()
        {
            if (_timeLeft <= 0f)
                return;

            _timeLeft -= Time.fixedDeltaTime;
            ApplyColor();
        }

        public void Flash(Color color, float duration)
        {
            if (duration <= 0f)
                return;

            _flashColor = color;
            _duration = duration;
            _timeLeft = duration;
            ApplyColor();
        }

        // Strength 0 → 1 → 0 over the flash
        private void ApplyColor()
        {
            if (_timeLeft <= 0f)
            {
                _renderer.color = _baseColor;
                return;
            }

            float progress = 1f - _timeLeft / _duration;
            float strength = 1f - Mathf.Abs(2f * progress - 1f);
            _renderer.color = Color.Lerp(_baseColor, _flashColor, strength);
        }
    }
}
```

  `States/AttackState.cs` целиком (пока только комбо; остальные атаки — задача 10):

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// One attack from the choice to the end: takes an attack slot on the target and picks an attack
    /// (AttackChooser); from the ground — a windup first: stands still facing the target and flashes TellColor for
    /// WindupTime; then the strike; then RecoverTime standing still — the player's window. Also holds the
    /// conditions telling when each attack fits. Leaving gives the slot back and starts the cooldowns.
    /// </summary>
    public sealed class AttackState : IState
    {
        private const float STRIKE_TIMEOUT = 3f;

        private enum Phase
        {
            Windup,
            Strike,
            Recover,
            Done
        }

        private readonly EnemyAIContext _context;
        private Phase _phase;
        private EnemyAttack _attack;
        private float _timer;
        private int _hits;
        private int _presses;
        private int _hitIndex;

        public AttackState(EnemyAIContext context) => _context = context;

        public bool IsDone => _phase == Phase.Done;
        public bool IsWindingUp => _phase == Phase.Windup;
        public bool HasAttack { get; private set; }
        public EnemyAttack Current => _attack;
        public int PlannedHits => _hits;

        /// <summary>Both on the ground at about the same height, within ComboRange.</summary>
        public bool CanCombo()
        {
            Vector2 offset = _context.TargetOffset;
            return _context.IsGrounded && _context.Target.Motor.IsGrounded
                   && Mathf.Abs(offset.y) <= _context.Config.SameLevelHeight
                   && Mathf.Abs(offset.x) <= _context.Config.ComboRange;
        }

        public void Enter()
        {
            _presses = 0;
            _hitIndex = -1;
            _timer = 0f;

            HasAttack = _context.TryTakeSlot() && _context.Attacks.TryChoose(out _attack);
            if (!HasAttack)
            {
                _phase = Phase.Done;
                return;
            }

            EnemyAIConfig config = _context.Config;
            _hits = _attack == EnemyAttack.Combo
                ? _context.Range(config.MinComboHits, Mathf.Min(config.MaxComboHits, _context.Self.Attack.ComboLength))
                : 1;

            if (!_context.IsGrounded)
            {
                _phase = Phase.Strike;
                return;
            }

            _phase = Phase.Windup;
            _timer = config.WindupTime;
            _context.Flash.Flash(config.TellColor, config.WindupTime);
            Stand();
        }

        public void Tick(float dt)
        {
            switch (_phase)
            {
                case Phase.Windup:
                    Stand();
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Strike;
                        _timer = 0f;
                    }
                    break;

                case Phase.Strike:
                    _timer += dt;
                    if (TickStrike() || _timer >= STRIKE_TIMEOUT)
                        BeginRecover();
                    break;

                case Phase.Recover:
                    _context.Commands.SetMove(0f);
                    _timer -= dt;
                    if (_timer <= 0f)
                        Finish();
                    break;
            }
        }

        public void Exit()
        {
            _context.Commands.SetMove(0f);
            _context.Commands.SetCrouch(false);
            if (HasAttack)
                _context.Attacks.MarkUsed(_attack);
            _context.ReleaseSlot();
            _context.AttackCooldownLeft = _context.Config.AttackCooldown;
        }

        /// <summary>One step of the strike; true when it is over.</summary>
        private bool TickStrike() => TickCombo();

        // Each hit after the first is pressed while the previous one plays — AttackComponent buffers it
        private bool TickCombo()
        {
            AttackComponent attack = _context.Self.Attack;
            _context.Commands.SetMove(0f);

            if (_presses == 0)
            {
                _context.Commands.PressAttack();
                _presses = 1;
                return false;
            }

            if (!attack.IsAttacking)
                return true;

            if (attack.ComboIndex != _hitIndex)
            {
                _hitIndex = attack.ComboIndex;
                if (_presses < _hits)
                {
                    _context.Commands.PressAttack();
                    _presses++;
                }
            }

            return false;
        }

        private void BeginRecover()
        {
            _phase = Phase.Recover;
            _timer = _context.Config.RecoverTime;
            _context.Commands.SetMove(0f);
            _context.Commands.SetCrouch(false);
        }

        private void Finish() => _phase = Phase.Done;

        private void Stand()
        {
            _context.Commands.SetMove(0f);
            _context.Commands.Face(_context.DirectionToTarget);
        }
    }
}
```

  `States/ChaseState.cs` целиком:

```csharp
using System;
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// Chase: steers toward the target (or where it was last seen). With a free attack slot it stops at
    /// ChaseStopDistance and may dash; without one it waits at WaitDistance and backs away facing the target when
    /// closer than WaitDistance − AllySpacing. When an attack is possible right now it stands still — the machine
    /// switches to Attack on the next tick (matters on the first tick of the chase). With no progress for
    /// UnreachableTimeout it gives up; leaving the state then makes the enemy ignore the target for GiveUpCooldown.
    /// </summary>
    public sealed class ChaseState : IState
    {
        private readonly EnemyAIContext _context;
        private readonly EnemyNavigator _navigator;
        private readonly Func<bool> _canAttack;
        private float _bestDistance;
        private float _stuckTime;

        public ChaseState(EnemyAIContext context, Func<bool> canAttack)
        {
            _context = context;
            _navigator = new EnemyNavigator(context);
            _canAttack = canAttack;
        }

        public NavStatus Status { get; private set; }
        public bool GaveUp => _stuckTime >= _context.Config.UnreachableTimeout;

        public void Enter()
        {
            _navigator.Reset();
            _bestDistance = float.MaxValue;
            _stuckTime = 0f;
            Status = NavStatus.Moving;
        }

        public void Tick(float dt)
        {
            EnemyAIConfig config = _context.Config;

            if (_canAttack())
            {
                _context.Commands.SetMove(0f);
                _context.Commands.Face(_context.DirectionToTarget);
                Hold(NavStatus.Arrived);
                return;
            }

            bool hasSlot = _context.CanTakeSlot;
            if (!hasSlot && TryBackOff())
            {
                Hold(NavStatus.Waiting);
                return;
            }

            Vector2 goal = _context.TargetPosition;
            float stop = hasSlot ? config.ChaseStopDistance : config.WaitDistance;
            Status = _navigator.MoveTo(goal, stop, hasSlot, dt);
            TrackProgress(goal, dt);
        }

        public void Exit()
        {
            _context.Commands.SetMove(0f);
            if (GaveUp)
                _context.GiveUpTimer = _context.Config.GiveUpCooldown;
        }

        // Without a free slot and too close: back away facing the target, unless an edge or a wall is behind
        private bool TryBackOff()
        {
            EnemyAIConfig config = _context.Config;
            Vector2 offset = _context.TargetOffset;
            if (!_context.IsGrounded || Mathf.Abs(offset.y) > config.SameLevelHeight
                || Mathf.Abs(offset.x) >= config.WaitDistance - config.AllySpacing)
                return false;

            int away = -_context.DirectionToTarget;
            if (_context.Path.IsEdgeAhead(away) || _context.Path.IsWallAhead(away))
                return false;

            _context.Commands.SetMove(away);
            _context.Commands.Face(-away);
            return true;
        }

        private void Hold(NavStatus status)
        {
            Status = status;
            _bestDistance = Vector2.Distance(_context.TargetPosition, _context.Position);
            _stuckTime = 0f;
        }

        private void TrackProgress(Vector2 goal, float dt)
        {
            float distance = Vector2.Distance(goal, _context.Position);
            bool closer = distance < _bestDistance - _context.Config.ProgressEpsilon;

            if (Status == NavStatus.Arrived || Status == NavStatus.Waiting || closer)
            {
                _bestDistance = distance;
                _stuckTime = 0f;
                return;
            }

            _stuckTime += dt;
        }
    }
}
```

- [ ] **Шаг 7: Green.** `Refresh`, консоль чистая, `Run All Tests` — новые тесты зелёные, прежние тоже (в тестах
  навигации и погони атаки выключены `DisableAttacks`). Если `Attack_Combo_StrikesPlannedHits(3)` даёт меньше
  ударов — проверить, что выпад удара не уносит врага за `ComboRange` и что `ComboWindow` не мешает: нажатие идёт
  во время удара, его держит буфер `AttackComponent`, окно после удара тут не участвует.

- [ ] **Шаг 8: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Components/Visual/SpriteFlashComponent.cs Assets/Game/Scripts/Gameplay/Character/Components/Visual/SpriteFlashComponent.cs.meta Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Prefabs/Characters/Enemy.prefab Assets/Game/Tests/PlayMode/EnemyTestBase.cs Assets/Game/Tests/PlayMode/SpriteFlashTests.cs Assets/Game/Tests/PlayMode/SpriteFlashTests.cs.meta Assets/Game/Tests/PlayMode/EnemyAttackTests.cs Assets/Game/Tests/PlayMode/EnemyAttackTests.cs.meta Assets/Game/Tests/PlayMode/AttackSlotTests.cs Assets/Game/Tests/PlayMode/AttackSlotTests.cs.meta
git commit -F - <<'EOF'
Add enemy attack with windup and combo

An attack takes a slot on the target, winds up standing still with a
sprite flash, strikes a combo of a random planned length through the
attack buffer, then recovers standing still before the attack cooldown.
Without a free slot the chase waits at a distance and backs away facing
the target when too close. SpriteFlashComponent tints the sprite toward a
colour and back.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 10: удар в приседе, в воздухе и смэш

**Файлы:**
- Изменить: `States/AttackState.cs` (целиком), `EnemyAIController.cs` (`BuildAttacks`)
- Тест: `Assets/Game/Tests/PlayMode/EnemyAttackKindsTests.cs`

**Интерфейсы:**
- Использует: `CrouchComponent.IsCrouching`, `AttackKind`, `AttackComponent.OnAttack(AttackKind, int)`,
  `SmashComponent.IsActive`, `IsSmashing`, `OnSmashImpact`; `EnemyAIContext.MaxJumpHeight(false)`, `FullJumpHold`;
  `EnemyAIConfig` `CrouchRange`, `AirRange`, `AirMinHeight`, `AirStrikeHeight`, `SmashLeapRange`, `SmashAlign`,
  `CanCrouchSlash`, `CanAirSlash`, `CanSmash`, `CanJump`, веса и кулдауны атак.
- Отдаёт: `AttackState.CanCrouchSlash()`, `CanAirSlash()`, `CanSmash()`; все четыре атаки в выборе.

- [ ] **Шаг 1: тесты** — `Assets/Game/Tests/PlayMode/EnemyAttackKindsTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class EnemyAttackKindsTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpCalm() => Calm();

        private static List<AttackKind> RecordStrikes(EnemyAIController ai)
        {
            var kinds = new List<AttackKind>();
            ai.Character.Attack.OnAttack += (kind, index) => kinds.Add(kind);
            return kinds;
        }

        [Test]
        public void Attack_TargetCrouching_CrouchSlash()
        {
            OnlyAttack(EnemyAttack.CrouchSlash);
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            Rig.Player.Crouch.SetCrouchInput(true);
            Rig.Step(2);
            Assert.IsTrue(Rig.Player.Crouch.IsCrouching, "The target crouches");
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            List<AttackKind> strikes = RecordStrikes(ai);
            bool crouched = false;

            bool struck = Rig.StepUntil(() =>
            {
                crouched |= ai.Character.Crouch.IsCrouching;
                return strikes.Count > 0;
            }, 2f);

            Assert.IsTrue(struck, "Struck");
            Assert.AreEqual(AttackKind.Crouch, strikes[0]);
            Assert.IsTrue(crouched);
        }

        [Test]
        public void Attack_TargetStanding_NoCrouchSlash()
        {
            OnlyAttack(EnemyAttack.CrouchSlash);
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            List<AttackKind> strikes = RecordStrikes(ai);

            Rig.StepSeconds(2f);

            CollectionAssert.IsEmpty(strikes);
        }

        [Test]
        public void Attack_TargetAbove_AirSlash()
        {
            OnlyAttack(EnemyAttack.AirSlash);
            Rig.AddFloor();
            Rig.AddBox(new Vector2(1f, 0f), new Vector2(4f, 2f), "Ledge");
            Rig.SpawnGrounded(new Vector2(2.5f, 2f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            List<AttackKind> strikes = RecordStrikes(ai);

            Assert.IsTrue(Rig.StepUntil(() => strikes.Count > 0, 3f), "Struck");

            Assert.AreEqual(AttackKind.Air, strikes[0]);
        }

        [Test]
        public void Attack_LeapSmash_ComesDownNextToTarget()
        {
            OnlyAttack(EnemyAttack.Smash);
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(4f, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            bool smashed = false;
            ai.Character.Smash.OnSmashImpact += (point, height) => smashed = true;

            Assert.IsTrue(Rig.StepUntil(() => smashed, 3f), "Smashed");

            Assert.LessOrEqual(Mathf.Abs(Rig.Position.x - X(ai)), AI.SmashAlign + 0.6f, "Came down next to the target");
        }

        [Test]
        public void Attack_FallingAboveTarget_SmashesWithoutWindup()
        {
            OnlyAttack(EnemyAttack.Smash);
            Set("_noticeTime", 0f);
            Rig.AddFloor();
            Rig.SpawnGrounded(new Vector2(0.3f, 0f));
            EnemyAIController ai = SpawnEnemy(new Vector2(0f, 12f));
            var flash = ai.Character.GetComponentInChildren<SpriteFlashComponent>();
            bool flashed = false;

            bool smashing = Rig.StepUntil(() =>
            {
                flashed |= flash.IsFlashing;
                return ai.Character.Smash.IsSmashing;
            }, 1f);

            Assert.IsTrue(smashing, "Smashed from the air");
            Assert.Greater(Y(ai), 2f, "Started high above the target");
            Assert.IsFalse(flashed, "No windup in the air");
        }
    }
}
```

- [ ] **Шаг 2: Red.** `Refresh`, `Run PlayMode Tests`: падают все, кроме `Attack_TargetStanding_NoCrouchSlash`
  (присед ещё не выбирается вовсе).

- [ ] **Шаг 3: реализация.** `States/AttackState.cs` целиком:

```csharp
using UnityEngine;

namespace Gameplay
{
    /// <summary>
    /// One attack from the choice to the end: takes an attack slot on the target and picks an attack
    /// (AttackChooser); from the ground — a windup first: stands still facing the target and flashes TellColor for
    /// WindupTime; then the strike (combo, crouch slash, air slash or smash); then RecoverTime standing still —
    /// the player's window. Also holds the conditions telling when each attack fits. Leaving gives the slot back
    /// and starts the cooldowns.
    /// </summary>
    public sealed class AttackState : IState
    {
        private const float START_TIMEOUT = 0.3f;
        private const float STRIKE_TIMEOUT = 3f;
        private const float AIR_STEER_DEADZONE = 0.2f;

        private enum Phase
        {
            Windup,
            Strike,
            Recover,
            Done
        }

        private readonly EnemyAIContext _context;
        private Phase _phase;
        private EnemyAttack _attack;
        private float _timer;
        private int _hits;
        private int _presses;
        private int _hitIndex;
        private bool _jumped;
        private bool _airborne;

        public AttackState(EnemyAIContext context) => _context = context;

        public bool IsDone => _phase == Phase.Done;
        public bool IsWindingUp => _phase == Phase.Windup;
        public bool HasAttack { get; private set; }
        public EnemyAttack Current => _attack;
        public int PlannedHits => _hits;

        /// <summary>Both on the ground at about the same height, within ComboRange.</summary>
        public bool CanCombo()
        {
            Vector2 offset = _context.TargetOffset;
            return _context.IsGrounded && _context.Target.Motor.IsGrounded
                   && Mathf.Abs(offset.y) <= _context.Config.SameLevelHeight
                   && Mathf.Abs(offset.x) <= _context.Config.ComboRange;
        }

        /// <summary>The target crouches or crawls at about the same height, within CrouchRange.</summary>
        public bool CanCrouchSlash()
        {
            Vector2 offset = _context.TargetOffset;
            return _context.IsGrounded && _context.Target.Crouch.IsCrouching
                   && Mathf.Abs(offset.y) <= _context.Config.SameLevelHeight
                   && Mathf.Abs(offset.x) <= _context.Config.CrouchRange;
        }

        /// <summary>The target stands higher, but within one jump, and within AirRange.</summary>
        public bool CanAirSlash()
        {
            EnemyAIConfig config = _context.Config;
            Vector2 offset = _context.TargetOffset;
            return config.CanJump && _context.IsGrounded
                   && offset.y >= config.AirMinHeight && offset.y <= _context.MaxJumpHeight(false)
                   && Mathf.Abs(offset.x) <= config.AirRange;
        }

        /// <summary>In the air right above the target, or on the ground with the target close enough to leap at.</summary>
        public bool CanSmash()
        {
            EnemyAIConfig config = _context.Config;
            Vector2 offset = _context.TargetOffset;

            if (!_context.IsGrounded)
                return offset.y < -_context.Movement.MaxStepHeight && Mathf.Abs(offset.x) <= config.SmashAlign;

            return config.CanJump && _context.Target.Motor.IsGrounded
                   && Mathf.Abs(offset.y) <= config.SameLevelHeight
                   && Mathf.Abs(offset.x) <= config.SmashLeapRange;
        }

        public void Enter()
        {
            _presses = 0;
            _hitIndex = -1;
            _timer = 0f;
            _jumped = false;
            _airborne = false;

            HasAttack = _context.TryTakeSlot() && _context.Attacks.TryChoose(out _attack);
            if (!HasAttack)
            {
                _phase = Phase.Done;
                return;
            }

            EnemyAIConfig config = _context.Config;
            _hits = _attack == EnemyAttack.Combo
                ? _context.Range(config.MinComboHits, Mathf.Min(config.MaxComboHits, _context.Self.Attack.ComboLength))
                : 1;

            if (!_context.IsGrounded)
            {
                _phase = Phase.Strike;
                return;
            }

            _phase = Phase.Windup;
            _timer = config.WindupTime;
            _context.Flash.Flash(config.TellColor, config.WindupTime);
            Stand();
        }

        public void Tick(float dt)
        {
            switch (_phase)
            {
                case Phase.Windup:
                    Stand();
                    _timer -= dt;
                    if (_timer <= 0f)
                    {
                        _phase = Phase.Strike;
                        _timer = 0f;
                    }
                    break;

                case Phase.Strike:
                    _timer += dt;
                    if (TickStrike() || _timer >= STRIKE_TIMEOUT)
                        BeginRecover();
                    break;

                case Phase.Recover:
                    _context.Commands.SetMove(0f);
                    _timer -= dt;
                    if (_timer <= 0f)
                        Finish();
                    break;
            }
        }

        public void Exit()
        {
            _context.Commands.SetMove(0f);
            _context.Commands.SetCrouch(false);
            if (HasAttack)
                _context.Attacks.MarkUsed(_attack);
            _context.ReleaseSlot();
            _context.AttackCooldownLeft = _context.Config.AttackCooldown;
        }

        /// <summary>One step of the strike; true when it is over.</summary>
        private bool TickStrike()
        {
            switch (_attack)
            {
                case EnemyAttack.Combo:
                    return TickCombo();
                case EnemyAttack.CrouchSlash:
                    return TickCrouchSlash();
                case EnemyAttack.AirSlash:
                    return TickAirSlash();
                default:
                    return TickSmash();
            }
        }

        // Each hit after the first is pressed while the previous one plays — AttackComponent buffers it
        private bool TickCombo()
        {
            AttackComponent attack = _context.Self.Attack;
            _context.Commands.SetMove(0f);

            if (_presses == 0)
            {
                _context.Commands.PressAttack();
                _presses = 1;
                return false;
            }

            if (!attack.IsAttacking)
                return true;

            if (attack.ComboIndex != _hitIndex)
            {
                _hitIndex = attack.ComboIndex;
                if (_presses < _hits)
                {
                    _context.Commands.PressAttack();
                    _presses++;
                }
            }

            return false;
        }

        // Crouch first, slash once crouched (AttackComponent picks the crouch slash), stand up after
        private bool TickCrouchSlash()
        {
            EnemyCommands commands = _context.Commands;
            commands.SetMove(0f);
            commands.SetCrouch(true);

            if (_presses == 0)
            {
                if (!_context.Self.Crouch.IsCrouching)
                    return _timer >= START_TIMEOUT;

                commands.PressAttack();
                _presses = 1;
                return false;
            }

            if (_context.Self.Attack.IsAttacking)
                return false;

            commands.SetCrouch(false);
            return true;
        }

        // Jump toward the target, slash when level with it (or at the apex), done once landed and the slash is over
        private bool TickAirSlash()
        {
            EnemyCommands commands = _context.Commands;
            Vector2 offset = _context.TargetOffset;
            commands.SetMove(Mathf.Abs(offset.x) > AIR_STEER_DEADZONE ? EnemyAIContext.Sign(offset.x) : 0f);

            if (!_jumped)
            {
                commands.PressJump(_context.FullJumpHold);
                _jumped = true;
                return false;
            }

            if (_context.IsGrounded)
            {
                if (!_airborne)
                    return _timer >= START_TIMEOUT;
                return !_context.Self.Attack.IsAttacking;
            }

            _airborne = true;
            bool level = offset.y <= _context.Config.AirStrikeHeight;
            bool apex = _context.Self.Motor.Velocity.y <= 0f;
            if (_presses == 0 && (level || apex))
            {
                commands.PressAttack();
                _presses = 1;
            }

            return false;
        }

        // From the ground: leap toward the target; in the air: dive once right above it (or when falling);
        // done once landed and the smash recovery is over
        private bool TickSmash()
        {
            EnemyCommands commands = _context.Commands;
            Vector2 offset = _context.TargetOffset;
            bool aligned = Mathf.Abs(offset.x) <= _context.Config.SmashAlign;

            if (_presses > 0)
            {
                commands.SetMove(0f);
                return _context.IsGrounded && !_context.Self.Smash.IsActive;
            }

            if (_context.IsGrounded)
            {
                if (_airborne)
                    return true;
                if (_jumped)
                    return _timer >= START_TIMEOUT;

                commands.PressJump(_context.FullJumpHold);
                commands.SetMove(EnemyAIContext.Sign(offset.x));
                _jumped = true;
                return false;
            }

            _airborne = true;
            commands.SetMove(aligned ? 0f : EnemyAIContext.Sign(offset.x));
            if (aligned || _context.Self.Motor.Velocity.y <= 0f)
            {
                commands.PressSmash();
                _presses = 1;
            }

            return false;
        }

        private void BeginRecover()
        {
            _phase = Phase.Recover;
            _timer = _context.Config.RecoverTime;
            _context.Commands.SetMove(0f);
            _context.Commands.SetCrouch(false);
        }

        private void Finish() => _phase = Phase.Done;

        private void Stand()
        {
            _context.Commands.SetMove(0f);
            _context.Commands.Face(_context.DirectionToTarget);
        }
    }
}
```

  `EnemyAIController.BuildAttacks` целиком:

```csharp
        private void BuildAttacks()
        {
            var attacks = new AttackChooser(_context.NextRandom, _config.RepeatPenalty);
            attacks.Add(EnemyAttack.Combo, _config.ComboWeight, _config.ComboCooldown, _attack.CanCombo);
            if (_config.CanCrouchSlash)
                attacks.Add(EnemyAttack.CrouchSlash, _config.CrouchSlashWeight, _config.CrouchSlashCooldown, _attack.CanCrouchSlash);
            if (_config.CanAirSlash)
                attacks.Add(EnemyAttack.AirSlash, _config.AirSlashWeight, _config.AirSlashCooldown, _attack.CanAirSlash);
            if (_config.CanSmash)
                attacks.Add(EnemyAttack.Smash, _config.SmashWeight, _config.SmashCooldown, _attack.CanSmash);
            _context.Attacks = attacks;
        }
```

- [ ] **Шаг 4: Green.** `Refresh`, консоль чистая, `Run All Tests` — все зелёные. Если
  `Attack_LeapSmash_ComesDownNextToTarget` промахивается дальше `SmashAlign + 0.6` — посмотреть по шагам, на какой
  высоте враг совместился с целью; при перелёте нажимать смэш раньше (не ждать спуска) или уменьшить `SmashLeapRange`
  в конфиге, а не допуск теста.

- [ ] **Шаг 5: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Tests/PlayMode/EnemyAttackKindsTests.cs Assets/Game/Tests/PlayMode/EnemyAttackKindsTests.cs.meta
git commit -F - <<'EOF'
Add enemy crouch slash, air slash and smash

A crouching target gets a crouch slash, a target standing higher within a
jump gets a jump and an air slash when level with it, a target on the
ground within leap range gets a leap and a smash right above it; an enemy
already falling above the target smashes at once without a windup. Each
attack can be switched off in the AI config.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 11: отход после атаки

**Файлы:**
- Создать: `States/RetreatState.cs`
- Изменить: `States/AttackState.cs` (`WantsRetreat`), `EnemyAIController.cs` (`BuildMachine`)
- Тест: `Assets/Game/Tests/PlayMode/RetreatTests.cs`

**Интерфейсы:**
- Использует: `EnemyAIConfig.RetreatChance`, `RetreatTime`, `RetreatRollChance`, `CanDash`;
  `PathSensorComponent.IsEdgeAhead`, `IsWallAhead`, `GroundAheadLength`; `EnemyAIContext.RollDistance`, `Chance`.
- Отдаёт: `RetreatState(EnemyAIContext)`: `bool IsDone`; `AttackState.WantsRetreat`; переходы Attack → Retreat
  (`AttackWantsRetreat`, раньше Attack → Chase) и Retreat → Chase (`RetreatIsDone`).

- [ ] **Шаг 1: тесты** — `Assets/Game/Tests/PlayMode/RetreatTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class RetreatTests : EnemyTestBase
    {
        [SetUp]
        public void SetUpRetreat()
        {
            Calm();
            OnlyAttack(EnemyAttack.Combo);
            Set("_minComboHits", 1);
            Set("_maxComboHits", 1);
            Set("_retreatChance", 1f);
        }

        private EnemyAIController Duel(float minX = -200f, float maxX = 200f)
        {
            Rig.AddFloor(0f, minX, maxX);
            Rig.SpawnGrounded(new Vector2(1.5f, 0f));
            return SpawnEnemy(Vector2.zero);
        }

        [Test]
        public void Retreat_AfterAttack_BacksAwayFacingTargetThenChases()
        {
            EnemyAIController ai = Duel();
            Assert.IsTrue(StepUntilState(ai, EnemyState.Retreat, 3f), "Retreated after the attack");
            int away = X(ai) < Rig.Position.x ? -1 : 1;
            float start = X(ai);

            Rig.StepSeconds(AI.RetreatTime * 0.5f);

            Assert.Greater((X(ai) - start) * away, 0.5f, "Moving away from the target");
            Assert.AreEqual(-away, ai.Character.Run.FacingDirection, "Faces the target");
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, AI.RetreatTime), "Back to the chase");
        }

        [Test]
        public void Retreat_EdgeBehind_StopsAtEdge()
        {
            EnemyAIController ai = Duel(-2.5f, 4.5f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Retreat, 3f));
            float minY = 0f;

            bool done = Rig.StepUntil(() =>
            {
                minY = Mathf.Min(minY, Y(ai));
                return ai.State != EnemyState.Retreat;
            }, AI.RetreatTime + 0.2f);

            Assert.IsTrue(done);
            Assert.Greater(minY, -0.1f, "Did not back off the edge");
        }

        [Test]
        public void Retreat_RollChanceOne_RollsAway()
        {
            Set("_retreatRollChance", 1f);
            EnemyAIController ai = Duel();

            Assert.IsTrue(StepUntilState(ai, EnemyState.Retreat, 3f));

            Assert.IsTrue(Rig.StepUntil(() => ai.Character.Dash.IsRolling, 0.1f), "Rolled away");
        }

        [Test]
        public void Retreat_ChanceZero_StraightBackToChase()
        {
            Set("_retreatChance", 0f);
            EnemyAIController ai = Duel();
            var states = RecordStates(ai);

            Rig.StepSeconds(3f);

            Assert.IsTrue(states.Exists(s => s.State == EnemyState.Attack));
            Assert.IsFalse(states.Exists(s => s.State == EnemyState.Retreat));
        }
    }
}
```

- [ ] **Шаг 2: Red.** `Refresh`, `Run PlayMode Tests`: падают первые три (состояния `Retreat` ещё нет в машине —
  враг в него никогда не попадает); `Retreat_ChanceZero_StraightBackToChase` зелёный.

- [ ] **Шаг 3: реализация.** `States/RetreatState.cs`:

```csharp
namespace Gameplay
{
    /// <summary>
    /// Backing off after an attack: moves away from the target facing it for RetreatTime, with RetreatRollChance
    /// starting with a roll (only if there is ground for the whole roll). Never steps off an edge or into a wall —
    /// stops there and the retreat is over.
    /// </summary>
    public sealed class RetreatState : IState
    {
        private readonly EnemyAIContext _context;
        private int _direction;
        private bool _blocked;
        private float _time;

        public RetreatState(EnemyAIContext context) => _context = context;

        public bool IsDone => _blocked || _time >= _context.Config.RetreatTime;

        public void Enter()
        {
            EnemyAIConfig config = _context.Config;
            _direction = -_context.DirectionToTarget;
            _blocked = false;
            _time = 0f;

            float roll = _context.RollDistance;
            if (config.CanDash && _context.IsGrounded && _context.Chance(config.RetreatRollChance)
                && _context.Path.GroundAheadLength(_direction, roll) >= roll)
                _context.Commands.PressDash(_direction);
        }

        public void Tick(float dt)
        {
            _time += dt;
            EnemyCommands commands = _context.Commands;

            if (_context.IsGrounded && (_context.Path.IsEdgeAhead(_direction) || _context.Path.IsWallAhead(_direction)))
            {
                _blocked = true;
                commands.SetMove(0f);
                commands.Face(-_direction);
                return;
            }

            commands.SetMove(_direction);

            // A roll faces its own way; otherwise back away facing the target
            if (!_context.Self.Dash.IsDashing)
                commands.Face(-_direction);
        }

        public void Exit() => _context.Commands.SetMove(0f);
    }
}
```

  `States/AttackState.cs`: после `public int PlannedHits => _hits;` добавить

```csharp
        /// <summary>Decided when the attack ends: back off (RetreatChance) or go on chasing.</summary>
        public bool WantsRetreat { get; private set; }
```

  в начало `Enter()` — `WantsRetreat = false;`, метод `Finish` заменить на:

```csharp
        private void Finish()
        {
            _phase = Phase.Done;
            WantsRetreat = _context.Chance(_context.Config.RetreatChance);
        }
```

  `EnemyAIController.cs`: поле `private RetreatState _retreat;`; `BuildMachine` целиком и условия:

```csharp
        private void BuildMachine()
        {
            _patrol = new PatrolState(_context);
            _notice = new NoticeState(_context);
            _attack = new AttackState(_context);
            _chase = new ChaseState(_context, CanAttack);
            _retreat = new RetreatState(_context);
            _search = new SearchState(_context);

            _machine = new StateMachine<EnemyState>();
            _machine.Add(EnemyState.Patrol, _patrol);
            _machine.Add(EnemyState.Notice, _notice);
            _machine.Add(EnemyState.Chase, _chase);
            _machine.Add(EnemyState.Attack, _attack);
            _machine.Add(EnemyState.Retreat, _retreat);
            _machine.Add(EnemyState.Search, _search);
            _machine.SetInitial(EnemyState.Patrol);

            _machine.AddTransition(EnemyState.Patrol, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Chase, NoticedTarget);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Patrol, NoticedNothing);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Attack, CanAttack);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Patrol, ChaseGaveUp);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Search, LostTarget);
            _machine.AddTransition(EnemyState.Attack, EnemyState.Retreat, AttackWantsRetreat);
            _machine.AddTransition(EnemyState.Attack, EnemyState.Chase, AttackIsDone);
            _machine.AddTransition(EnemyState.Retreat, EnemyState.Chase, RetreatIsDone);
            _machine.AddTransition(EnemyState.Search, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Search, EnemyState.Patrol, SearchIsOver);

            BuildAttacks();
        }

        private bool AttackWantsRetreat() => _attack.IsDone && _attack.WantsRetreat;

        private bool RetreatIsDone() => _retreat.IsDone;
```

- [ ] **Шаг 4: Green.** `Refresh`, консоль чистая, `Run All Tests` — все зелёные (в прежних тестах атак
  `Calm()` обнуляет `RetreatChance`).

- [ ] **Шаг 5: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Tests/PlayMode/RetreatTests.cs Assets/Game/Tests/PlayMode/RetreatTests.cs.meta
git commit -F - <<'EOF'
Add enemy retreat after attacks

After an attack the enemy backs off with the configured chance: it moves
away facing the target for the retreat time, sometimes starting with a
roll, and stops at an edge or a wall instead of falling or pushing.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 12: бегство (заготовка под «мало HP»)

**Файлы:**
- Создать: `States/FleeState.cs`
- Изменить: `EnemyAIController.cs` (триггеры, any-переход, `BuildMachine`)
- Тест: `Assets/Game/Tests/PlayMode/FleeTests.cs`

**Интерфейсы:**
- Использует: `StateMachine.AddAnyTransition`; `TargetSensorComponent.HasMemory`; `PathSensorComponent`.
- Отдаёт: `FleeState(EnemyAIContext)`; `EnemyAIController.AddFleeTrigger(Func<bool>)`,
  `RemoveFleeTrigger(Func<bool>)`; any → Flee (`ShouldFlee`), Flee → Chase (`CalmedDownSeeingTarget`),
  Flee → Patrol (`CalmedDown`). Для этапа урона: оркестратор добавит `AddFleeTrigger(IsLowHealth)`.

- [ ] **Шаг 1: тесты** — `Assets/Game/Tests/PlayMode/FleeTests.cs`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace Gameplay.Tests
{
    public class FleeTests : EnemyTestBase
    {
        private bool _flee;

        [SetUp]
        public void SetUpCalm()
        {
            Calm();
            OnlyAttack(EnemyAttack.Combo);
            _flee = false;
        }

        private bool Flee() => _flee;

        private EnemyAIController ChaseWithTrigger(float targetX, float minX = -200f)
        {
            Rig.AddFloor(0f, minX, 200f);
            Rig.SpawnGrounded(new Vector2(targetX, 0f));
            EnemyAIController ai = SpawnEnemy(Vector2.zero);
            ai.AddFleeTrigger(Flee);
            return ai;
        }

        [Test]
        public void Flee_TriggerOff_NeverFlees()
        {
            EnemyAIController ai = ChaseWithTrigger(5f);
            bool fled = false;

            Rig.Simulate(3f, () => fled |= ai.State == EnemyState.Flee);

            Assert.IsFalse(fled);
        }

        [Test]
        public void Flee_TriggerOn_RunsAwayFromTarget()
        {
            EnemyAIController ai = ChaseWithTrigger(8f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f));

            _flee = true;
            Assert.IsTrue(StepUntilState(ai, EnemyState.Flee, 0.1f));
            float start = X(ai);
            Rig.StepSeconds(0.5f);

            Assert.Less(X(ai), start - 2f, "Runs away from the target");
        }

        [Test]
        public void Flee_InterruptsAttack_FreesSlot()
        {
            EnemyAIController ai = ChaseWithTrigger(1.5f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Attack, 1f));

            _flee = true;
            Rig.Step();

            Assert.AreEqual(EnemyState.Flee, ai.State);
            Assert.AreEqual(0, Rig.Player.AttackSlots.Count);
        }

        [Test]
        public void Flee_EdgeAhead_StopsFacingThreat()
        {
            EnemyAIController ai = ChaseWithTrigger(3f, -6f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f));
            _flee = true;
            float minY = 0f;

            Rig.Simulate(2f, () => minY = Mathf.Min(minY, Y(ai)));

            Assert.Greater(minY, -0.1f, "Did not run off the edge");
            Assert.Less(Mathf.Abs(ai.Character.Motor.Velocity.x), 0.1f, "Stopped at the edge");
            Assert.AreEqual(1, ai.Character.Run.FacingDirection, "Cornered, faces the threat");
        }

        [Test]
        public void Flee_TriggerOff_BackToChase()
        {
            EnemyAIController ai = ChaseWithTrigger(8f);
            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 1f));
            _flee = true;
            Assert.IsTrue(StepUntilState(ai, EnemyState.Flee, 0.1f));
            Rig.StepSeconds(0.3f);

            _flee = false;

            Assert.IsTrue(StepUntilState(ai, EnemyState.Chase, 0.1f));
        }

        [Test]
        public void Flee_RemovedTrigger_Ignored()
        {
            EnemyAIController ai = ChaseWithTrigger(8f);
            ai.RemoveFleeTrigger(Flee);
            _flee = true;
            bool fled = false;

            Rig.Simulate(2f, () => fled |= ai.State == EnemyState.Flee);

            Assert.IsFalse(fled);
        }
    }
}
```

- [ ] **Шаг 2: Red.** Добавить в `EnemyAIController` заглушки
  `public void AddFleeTrigger(Func<bool> trigger) { }` и `public void RemoveFleeTrigger(Func<bool> trigger) { }`,
  `Refresh`, `Run PlayMode Tests`: падают тесты, где ждут `Flee`; `..._NeverFlees` и `..._RemovedTrigger_Ignored`
  зелёные.

- [ ] **Шаг 3: реализация.** `States/FleeState.cs`:

```csharp
namespace Gameplay
{
    /// <summary>
    /// Flight from the target (or from where it was last seen): runs away at full speed and stops, facing the
    /// threat, at an edge or a wall. Entered from any state by an external trigger (low health on the damage stage).
    /// </summary>
    public sealed class FleeState : IState
    {
        private readonly EnemyAIContext _context;
        private int _direction;

        public FleeState(EnemyAIContext context) => _context = context;

        public void Enter()
        {
            bool knowsThreat = _context.CanSee || _context.Sight.HasMemory;
            _direction = knowsThreat ? -_context.DirectionToTarget : -_context.Facing;
        }

        public void Tick(float dt)
        {
            EnemyCommands commands = _context.Commands;

            if (_context.IsGrounded && (_context.Path.IsEdgeAhead(_direction) || _context.Path.IsWallAhead(_direction)))
            {
                commands.SetMove(0f);
                commands.Face(-_direction);
                return;
            }

            commands.SetMove(_direction);
        }

        public void Exit() => _context.Commands.SetMove(0f);
    }
}
```

  `EnemyAIController.cs`: `using System.Collections.Generic;`; поля

```csharp
        private readonly List<Func<bool>> _fleeTriggers = new();
        private FleeState _flee;
```

  методы вместо заглушек (публичные — рядом с `SetSeed`):

```csharp
        /// <summary>Flee from any state while any trigger is true (the damage stage adds "low health").</summary>
        public void AddFleeTrigger(Func<bool> trigger)
        {
            if (trigger != null)
                _fleeTriggers.Add(trigger);
        }

        public void RemoveFleeTrigger(Func<bool> trigger) => _fleeTriggers.Remove(trigger);
```

  `BuildMachine` целиком и условия:

```csharp
        private void BuildMachine()
        {
            _patrol = new PatrolState(_context);
            _notice = new NoticeState(_context);
            _attack = new AttackState(_context);
            _chase = new ChaseState(_context, CanAttack);
            _retreat = new RetreatState(_context);
            _search = new SearchState(_context);
            _flee = new FleeState(_context);

            _machine = new StateMachine<EnemyState>();
            _machine.Add(EnemyState.Patrol, _patrol);
            _machine.Add(EnemyState.Notice, _notice);
            _machine.Add(EnemyState.Chase, _chase);
            _machine.Add(EnemyState.Attack, _attack);
            _machine.Add(EnemyState.Retreat, _retreat);
            _machine.Add(EnemyState.Search, _search);
            _machine.Add(EnemyState.Flee, _flee);
            _machine.SetInitial(EnemyState.Patrol);

            _machine.AddAnyTransition(EnemyState.Flee, ShouldFlee);

            _machine.AddTransition(EnemyState.Patrol, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Chase, NoticedTarget);
            _machine.AddTransition(EnemyState.Notice, EnemyState.Patrol, NoticedNothing);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Attack, CanAttack);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Patrol, ChaseGaveUp);
            _machine.AddTransition(EnemyState.Chase, EnemyState.Search, LostTarget);
            _machine.AddTransition(EnemyState.Attack, EnemyState.Retreat, AttackWantsRetreat);
            _machine.AddTransition(EnemyState.Attack, EnemyState.Chase, AttackIsDone);
            _machine.AddTransition(EnemyState.Retreat, EnemyState.Chase, RetreatIsDone);
            _machine.AddTransition(EnemyState.Search, EnemyState.Notice, CanNotice);
            _machine.AddTransition(EnemyState.Search, EnemyState.Patrol, SearchIsOver);
            _machine.AddTransition(EnemyState.Flee, EnemyState.Chase, CalmedDownSeeingTarget);
            _machine.AddTransition(EnemyState.Flee, EnemyState.Patrol, CalmedDown);

            BuildAttacks();
        }

        private bool ShouldFlee()
        {
            for (int i = 0; i < _fleeTriggers.Count; i++)
            {
                if (_fleeTriggers[i]())
                    return true;
            }

            return false;
        }

        private bool CalmedDownSeeingTarget() => !ShouldFlee() && _context.CanSee;

        private bool CalmedDown() => !ShouldFlee();
```

- [ ] **Шаг 4: Green.** `Refresh`, консоль чистая, `Run All Tests` — все зелёные.

- [ ] **Шаг 5: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI Assets/Game/Tests/PlayMode/FleeTests.cs Assets/Game/Tests/PlayMode/FleeTests.cs.meta
git commit -F - <<'EOF'
Add enemy flee state with external triggers

Any state switches to Flee while one of the flee triggers is true: the
enemy runs away from the target and stops facing it at an edge or a wall;
an interrupted attack gives its slot back. Triggers are added from
outside, so the damage stage can plug in low health without touching the
brain.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---
### Задача 13: гизмо при выделении

**Файлы:**
- Изменить: `TargetSensorComponent.cs`, `PathSensorComponent.cs`, `EnemyAIController.cs`

**Интерфейсы:**
- Использует: всё, что уже есть у сенсоров и контроллера.
- Отдаёт: только отрисовку в Scene view (`OnDrawGizmosSelected` под `#if UNITY_EDITOR`), без рантайм-оверлеев.

Тестов у этой задачи нет: код только рисует гизмо в редакторе (как у мотора). Проверка — компиляция и глазами в
сцене задачи 14.

- [ ] **Шаг 1: зрение.** В конец класса `TargetSensorComponent` добавить:

```csharp
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_config == null || _rigidbody == null || _run == null)
                return;

            Vector2 eye = (Vector2)_rigidbody.transform.position + Vector2.up * _config.EyeHeight;
            int facing = _run.FacingDirection;

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            DrawHalfCircle(eye, _config.SightRange, facing);
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.8f);
            DrawHalfCircle(eye, _config.SightRangeBehind, -facing);
            Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
            DrawHalfCircle(eye, _config.LoseRange, facing);
            DrawHalfCircle(eye, _config.LoseRange, -facing);

            if (!Application.isPlaying)
                return;

            if (Target != null)
            {
                Gizmos.color = CanSee ? Color.green : Color.red;
                Gizmos.DrawLine(eye, Target.Motor.Collider.bounds.center);
            }

            if (HasMemory)
            {
                Gizmos.color = Color.magenta;
                Vector3 point = LastKnownPosition;
                Gizmos.DrawLine(point + new Vector3(-0.3f, -0.3f), point + new Vector3(0.3f, 0.3f));
                Gizmos.DrawLine(point + new Vector3(-0.3f, 0.3f), point + new Vector3(0.3f, -0.3f));
            }
        }

        // Half of a circle on the side the enemy faces (side = 1 — right)
        private static void DrawHalfCircle(Vector2 center, float radius, int side)
        {
            const int SEGMENTS = 24;
            Vector3 previous = center + Vector2.up * radius;

            for (int i = 1; i <= SEGMENTS; i++)
            {
                float angle = Mathf.PI * i / SEGMENTS;
                Vector3 point = center + new Vector2(Mathf.Sin(angle) * side, Mathf.Cos(angle)) * radius;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
        }
#endif
```

- [ ] **Шаг 2: путь.** В конец класса `PathSensorComponent` добавить:

```csharp
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (_config == null || _motor == null || _motor.Config == null || !Application.isPlaying)
                return;

            DrawProbes(1);
            DrawProbes(-1);
        }

        // Edge probe: green — ground under it, red — an edge; wall probe: red — a wall in the way
        private void DrawProbes(int direction)
        {
            float step = _motor.Config.MaxStepHeight;
            float ahead = HalfWidth + _config.EdgeProbeAhead;
            Vector2 origin = Feet + new Vector2(direction * ahead, step);
            Gizmos.color = HasGroundAt(direction, ahead) ? Color.green : Color.red;
            Gizmos.DrawLine(origin, origin + Vector2.down * (step + _config.EdgeDropHeight));

            Vector2 chest = Feet + new Vector2(direction * HalfWidth, _motor.Collider.size.y * 0.5f);
            Gizmos.color = IsWallAhead(direction) ? Color.red : Color.cyan;
            Gizmos.DrawLine(chest, chest + Vector2.right * (direction * _config.WallProbeDistance));
        }
#endif
```

- [ ] **Шаг 3: подпись состояния.** В `EnemyAIController.cs`: в начало файла

```csharp
#if UNITY_EDITOR
using UnityEditor;
#endif
```

  константу `private const float LABEL_HEIGHT = 2.6f;` перед событием `OnStateChanged`, в конец класса:

```csharp
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || _machine == null || _character == null)
                return;

            Vector3 head = (Vector3)_character.Rigidbody.position + Vector3.up * LABEL_HEIGHT;
            Handles.Label(head, _machine.Current.ToString());
        }
#endif
```

- [ ] **Шаг 4: проверка.** `Refresh`, `Unity_GetConsoleLogs` — ошибок нет; `Run All Tests` — всё зелёное (гизмо
  ничего не меняет в поведении).

- [ ] **Шаг 5: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scripts/Gameplay/Character/Components/AI/TargetSensorComponent.cs Assets/Game/Scripts/Gameplay/Character/Components/AI/PathSensorComponent.cs Assets/Game/Scripts/Gameplay/Character/Controllers/EnemyAI/EnemyAIController.cs
git commit -F - <<'EOF'
Draw enemy AI gizmos

A selected enemy shows its sight ranges, the line to the target (green
when seen, red when blocked), the last known position, the edge and wall
probes and the current state above its head. Editor only.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 14: сцена `Sandbox_Enemies`

**Файлы:**
- Создать (через Unity): `Assets/Game/Scenes/Sandbox_Enemies.unity`
- Изменить (через Unity): `ProjectSettings/EditorBuildSettings.asset`

**Интерфейсы:**
- Использует: `Player.prefab`, `Enemy.prefab`, `Services.prefab`, `Art/Level/Square.png`, `Materials/Graybox.mat`;
  камеру `Main Camera` + `CM Player` из `Sandbox_Locomotion.unity` (копируется, исходная сцена не сохраняется).
- Отдаёт: сцену для ручной проверки и тюнинга (задача 16).

Секции слева направо: арена с низким препятствием (два врага), узкая яма 3 ед, поле с односторонними платформами на
высоте 3 и 6, широкая яма 10 ед с дном, плато высотой 3 с врагом, стена-заслон высотой 6, недостижимая полка на 9.

- [ ] **Шаг 1: сцена** — предупредить пользователя (новая сцена и Build Settings через Undo не откатываются),
  сохранить открытые сцены, `Unity_RunCommand`:

```csharp
using System.Collections.Generic;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal class CommandScript : IRunCommand
{
    private const string SCENE_PATH = "Assets/Game/Scenes/Sandbox_Enemies.unity";
    private const string CAMERA_SOURCE = "Assets/Game/Scenes/Sandbox_Locomotion.unity";
    private const string PLAYER_PATH = "Assets/Game/Prefabs/Characters/Player.prefab";
    private const string ENEMY_PATH = "Assets/Game/Prefabs/Characters/Enemy.prefab";
    private const string SERVICES_PATH = "Assets/Game/Prefabs/Services.prefab";
    private const string SQUARE_PATH = "Assets/Game/Art/Level/Square.png";
    private const string GRAYBOX_PATH = "Assets/Game/Materials/Graybox.mat";

    private static readonly Color GROUND = new Color(0.45f, 0.45f, 0.5f);
    private static readonly Color ONE_WAY = new Color(0.55f, 0.6f, 0.75f);

    public void Execute(ExecutionResult result)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            if (open.isDirty)
                throw new System.InvalidOperationException($"Save or discard changes in {open.path} first");
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SCENE_PATH) != null)
            throw new System.InvalidOperationException($"{SCENE_PATH} already exists");

        string previous = SceneManager.GetActiveScene().path;

        // The camera rig is copied from the locomotion sandbox: the same Cinemachine settings without re-typing them
        Scene source = EditorSceneManager.OpenScene(CAMERA_SOURCE, OpenSceneMode.Single);
        GameObject mainCamera = GameObject.Find("Main Camera");
        GameObject playerCamera = GameObject.Find("CM Player");
        if (mainCamera == null || playerCamera == null)
            throw new System.InvalidOperationException($"No Main Camera / CM Player in {CAMERA_SOURCE}");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject cameraCopy = Object.Instantiate(mainCamera);
        GameObject followCopy = Object.Instantiate(playerCamera);
        cameraCopy.name = "Main Camera";
        followCopy.name = "CM Player";
        SceneManager.MoveGameObjectToScene(cameraCopy, scene);
        SceneManager.MoveGameObjectToScene(followCopy, scene);
        EditorSceneManager.CloseScene(source, true);
        SceneManager.SetActiveScene(scene);

        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SQUARE_PATH);
        var material = AssetDatabase.LoadAssetAtPath<Material>(GRAYBOX_PATH);
        var level = new GameObject("Level");

        // 1. Arena with a low obstacle: patrol, notice, chase, attacks, two enemies sharing the player
        Block(level, "Wall_Start", new Vector2(-32f, -4f), new Vector2(-30f, 12f), sprite, material);
        Block(level, "Floor_Arena", new Vector2(-30f, -4f), new Vector2(25f, 0f), sprite, material);
        Block(level, "Obstacle_Low", new Vector2(8f, 0f), new Vector2(9f, 1f), sprite, material);

        // 2. Narrow gap (25..28), then one-way platforms at one and at two jumps
        Block(level, "Floor_AfterNarrowGap", new Vector2(28f, -4f), new Vector2(55f, 0f), sprite, material);
        Block(level, "OneWay_Low", new Vector2(33f, 2.7f), new Vector2(40f, 3f), sprite, material, true);
        Block(level, "OneWay_High", new Vector2(42f, 5.7f), new Vector2(48f, 6f), sprite, material, true);

        // 3. Wide gap (55..65) with a pit floor
        Block(level, "Pit", new Vector2(55f, -12f), new Vector2(65f, -8f), sprite, material);
        Block(level, "Floor_AfterWideGap", new Vector2(65f, -4f), new Vector2(120f, 0f), sprite, material);

        // 4. A plateau to step down from, a wall that blocks the view, a shelf no jump reaches
        Block(level, "Plateau", new Vector2(75f, 0f), new Vector2(85f, 3f), sprite, material);
        Block(level, "Wall_Sight", new Vector2(95f, 0f), new Vector2(96f, 6f), sprite, material);
        Block(level, "OneWay_Unreachable", new Vector2(104f, 8.7f), new Vector2(112f, 9f), sprite, material, true);
        Block(level, "Wall_End", new Vector2(120f, -4f), new Vector2(122f, 12f), sprite, material);

        GameObject player = Spawn(PLAYER_PATH, scene, new Vector2(-20f, 0f), "Player");
        followCopy.GetComponent<CinemachineCamera>().Follow = player.transform;
        Spawn(SERVICES_PATH, scene, Vector2.zero, "[Services]");

        Spawn(ENEMY_PATH, scene, new Vector2(2f, 0f), "Enemy_Arena_1");
        Spawn(ENEMY_PATH, scene, new Vector2(14f, 0f), "Enemy_Arena_2");
        Spawn(ENEMY_PATH, scene, new Vector2(80f, 3f), "Enemy_Plateau");

        EditorSceneManager.SaveScene(scene, SCENE_PATH);

        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == SCENE_PATH))
        {
            scenes.Add(new EditorBuildSettingsScene(SCENE_PATH, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        result.Log("Created {0} and added it to Build Settings", SCENE_PATH);

        if (!string.IsNullOrEmpty(previous) && previous != SCENE_PATH)
            EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
    }

    private static GameObject Spawn(string path, Scene scene, Vector2 position, string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.transform.position = position;
        instance.name = name;
        return instance;
    }

    private static void Block(GameObject parent, string name, Vector2 min, Vector2 max, Sprite sprite, Material material,
        bool oneWay = false)
    {
        var go = new GameObject(name) { layer = LayerMask.NameToLayer("Ground") };
        go.transform.SetParent(parent.transform, false);
        go.transform.position = (min + max) * 0.5f;

        Vector2 size = max - min;
        Vector2 spriteSize = sprite.bounds.size;
        go.transform.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = material;
        renderer.color = oneWay ? ONE_WAY : GROUND;

        var box = go.AddComponent<BoxCollider2D>();
        box.size = spriteSize;
        if (!oneWay)
            return;

        box.usedByEffector = true;
        var effector = go.AddComponent<PlatformEffector2D>();
        effector.useOneWay = true;
        effector.surfaceArc = 160f;
    }
}
```

  Если команда не видит `Unity.Cinemachine` — заменить строку с `Follow` на
  `followCopy.GetComponent("CinemachineCamera")` + `SerializedObject` с полем `Target.TrackingTarget`.

- [ ] **Шаг 2: проверка сцены.** Открыть `Sandbox_Enemies.unity`, `Unity_SceneView_Capture2DScene` — геометрия на
  месте, три красных врага, игрок слева. `git diff ProjectSettings/EditorBuildSettings.asset` — добавлена одна сцена.

- [ ] **Шаг 3: ручная проверка с пользователем** (Play Mode в `Sandbox_Enemies`, по секциям):
  1. Арена: враги патрулируют; заметив игрока, замирают на ~0.3 с, бегут, перепрыгивают низкое препятствие; бьют
     по очереди (второй ждёт в стороне); перед ударом — вспышка; после серии иногда отходят.
  2. Узкая яма — враг перепрыгивает; широкая — стоит у края и через пару секунд «теряет интерес».
  3. Платформы: игрок на нижней — враг запрыгивает; на верхней — с двойным прыжком; спрыгнуть вниз — враг
     спрыгивает сквозь одностороннюю платформу.
  4. Плато: враг на плато спускается к игроку внизу. Стена-заслон: за ней враг теряет игрока и идёт искать.
  5. Полка на 9: враг не прыгает, сдаётся.
  6. Выделить врага: гизмо зрения и проб, подпись состояния над головой.

  Замечания пользователя записать в спек (раздел 14 «Риски» или новые пункты тюнинга) — числа правим в задаче 16.

- [ ] **Шаг 4: коммит** (с разрешения пользователя):

```bash
git add Assets/Game/Scenes/Sandbox_Enemies.unity Assets/Game/Scenes/Sandbox_Enemies.unity.meta ProjectSettings/EditorBuildSettings.asset
git commit -F - <<'EOF'
Add Sandbox_Enemies scene

A graybox for trying enemies out: an arena with a low obstacle and two
enemies, a narrow and a wide gap, one-way platforms at one and two jumps,
a plateau, a sight-blocking wall and a shelf no jump reaches. The camera
rig is copied from the locomotion sandbox. Added to Build Settings.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Задача 15: документация

**Файлы:**
- Изменить: `Assets/AI/Docs/Stage4_EnemyAI.md`, `Assets/AI/CLAUDE.md`, `Assets/AI/Docs/CompositionGuide.md`

**Интерфейсы:** —

- [ ] **Шаг 1: спек — итог этапа.** В `Stage4_EnemyAI.md` строку «**Статус:** дизайн согласован…» заменить на
  «**Статус:** шаги 0–15 выполнены, всё покрыто тестами; шаг 16 — тюнинг вместе с пользователем в
  `Sandbox_Enemies.unity`. План — [Stage4_EnemyAI_Plan.md](Stage4_EnemyAI_Plan.md).» и сразу под ней добавить раздел
  «### Итог этапа»: что сделано (по задачам, одной строкой каждая), сколько тестов добавлено (по
  `Temp/GameTestResults.txt` до и после этапа), чем реализация разошлась со спеком (всё, что правилось на шагах
  «Green», — с причиной). Разделы спека, которые изменились по ходу (числа конфига, правила навигации), привести к
  тому, что в коде.

- [ ] **Шаг 2: `Assets/AI/CLAUDE.md`.**

  После абзаца «**Этап 3 — …**» (кончается `описание модуля — Assets/Game/Scripts/Modules/PixelBaker/README.md.`) добавить:

```
**Этап 4 — [Docs/Stage4_EnemyAI.md](Docs/Stage4_EnemyAI.md):** враги — Prefab Variant игрока (`Enemy.prefab`: красный,
слой `Enemy`, ИИ вместо ввода) с мозгом на машине состояний (`StateMachine<TId>` в `Core/StateMachine`): патруль,
реакция, погоня с прыжками по платформам, атаки по весам с замахом, жетоны атаки, отход, поиск, бегство (заготовка под
урон). Ветка `feature/enemy-ai`. Демо — `Sandbox_Enemies.unity`.
```

  Найти `Build Settings: \`Game.unity\`, \`Sandbox_Locomotion.unity\`.` → заменить на
  ``Build Settings: `Game.unity`, `Sandbox_Locomotion.unity`, `Sandbox_Enemies.unity`.``

  В блоке «Структура Assets/Game»:

  Найти:
```
├── Configs/         — PlayerMovementConfig.asset (CharacterMovementConfig), PixelBaker/ (профили запекания)
```
  Заменить на:
```
├── Configs/         — PlayerMovementConfig.asset, EnemyMovementConfig.asset (CharacterMovementConfig),
│                      EnemyAIConfig.asset (EnemyAIConfig), PixelBaker/ (профили запекания)
```

  Найти:
```
├── Prefabs/         — Services ([Services]: GameServices + AudioSystem), Characters/Player (Visual / Controllers /
│                      Components), Level/ (доска, земля, лава,
│                      MovingPlatform, пила, батут), VFX/ (JumpDust, RollDust, Shockwave, Afterimage)
```
  Заменить на:
```
├── Prefabs/         — Services ([Services]: GameServices + AudioSystem), Characters/Player (Visual / Controllers /
│                      Components), Characters/Enemy (вариант Player: красный, слой Enemy, ИИ), Level/ (доска,
│                      земля, лава, MovingPlatform, пила, батут), VFX/ (JumpDust, RollDust, Shockwave, Afterimage)
```

  Найти:
```
│                      Sandbox_PixelBaker.unity (демо PixelBaker: запечённый PixelTest + огни; не в Build Settings)
```
  Заменить на:
```
│                      Sandbox_PixelBaker.unity (демо PixelBaker: запечённый PixelTest + огни; не в Build Settings),
│                      Sandbox_Enemies.unity (обкатка врагов: арена, ямы, платформы, плато, 3 врага)
```

  Найти:
```
│   ├── Core/        — общее: AndCondition, IImpulseReceiver, FadeAndDestroy, ShockwaveEffect, DestroyAfterTime
│   ├── Character/   — персонажи (игрок; враги — сюда же)
│   │   ├── Player.cs          — оркестратор игрока
│   │   ├── Controllers/       — *Controller: PlayerInputController (AI врагов — сюда)
│   │   └── Components/        — *Component: Movement/ (механики движения, CharacterMovementConfig),
│   │                            Visual/ (выбор клипа, AnimationID, AnimationEvents, squash & stretch, эффекты),
│   │                            Combat/ (AttackComponent — удары мечом),
│   │                            Audio/ (звуки персонажа)
```
  Заменить на:
```
│   ├── Core/        — общее: AndCondition, IImpulseReceiver, FadeAndDestroy, ShockwaveEffect, DestroyAfterTime,
│   │                  StateMachine/ (IState, StateMachine<TId> — FSM по enum-ключу)
│   ├── Character/   — персонажи: игрок и враги
│   │   ├── Character.cs       — оркестратор персонажа, общий для игрока и врагов (было Player.cs)
│   │   ├── Controllers/       — *Controller: PlayerInputController; EnemyAI/ (EnemyAIController, контекст, команды,
│   │   │                        навигатор, выбор атаки, States/ — состояния FSM врага)
│   │   └── Components/        — *Component: Movement/ (механики движения, CharacterMovementConfig),
│   │                            Visual/ (выбор клипа, AnimationID, AnimationEvents, squash & stretch, эффекты,
│   │                            вспышка спрайта), Combat/ (AttackComponent — удары мечом, AttackSlotsComponent —
│   │                            жетоны атаки), AI/ (EnemyAIConfig, сенсоры цели и пути), Audio/ (звуки персонажа)
```

  Найти `PlayMode/ (Game.Tests.PlayMode, CharacterTestRig)` → заменить на
  `PlayMode/ (Game.Tests.PlayMode, CharacterTestRig, EnemyTestBase)`.

  В «Архитектура» после абзаца «**Атака.** …» (кончается `Урона и хитбоксов пока нет.`) добавить:

```
**Враги.** `Enemy.prefab` — Prefab Variant игрока: тот же `Character` и компоненты, на `Controllers` вместо ввода —
`EnemyAIController`, `Wall`/`Ledge`/`Ladder` выключены, свой `EnemyMovementConfig`, слой `Enemy` (не сталкивается ни
с `Character`, ни сам с собой). Мозг — `StateMachine<EnemyState>` (Patrol, Notice, Chase, Attack, Retreat, Search,
Flee); состояния пишут намерения в `EnemyCommands` («виртуальный геймпад»), контроллер применяет их теми же вызовами,
что `PlayerInputController`. Зрение — `TargetSensorComponent`, путь — `PathSensorComponent`, все числа — `EnemyAIConfig`;
выбор атаки — `AttackChooser` (условия, веса, кулдауны, антиповтор), жетоны атаки — `AttackSlotsComponent` на цели. Время —
только `dt`, рандом — свой `System.Random` с сидом. Бегство включается извне — `AddFleeTrigger` (этап урона подключит
«мало HP»). Новые враги — новый ассет `EnemyAIConfig` (и при нужде свой конфиг движения), не новый код.
```

  В «Тестирование (TDD)» после абзаца «**Стенд `CharacterTestRig` (PlayMode):** …» (кончается
  `секунды игры за миллисекунды.`) добавить:

```
Враги — `SpawnEnemy(feet, facing)`: у врага `Controllers` не выключаются, ИИ тикает в шагах стенда, сид фиксирован.
Конфиг ИИ — копия на тест (`Rig.EnemyAI`), правится `SetEnemyAI("_поле", значение)` **до** спавна. Хелперы —
`EnemyTestBase` (`SpawnIdle` — мозг выключен, `StepUntilState`, `RecordStates`, `Calm`, `DisableAttacks`, `OnlyAttack`).
```

- [ ] **Шаг 3: гайд.** В `CompositionGuide.md`, раздел «Паттерн: AI vs Player Controller», после строки
  «В исходном гайде AI был встроен в `Tower.Update` — у нас так не делаем: AI — это контроллер, его место на `Controllers`.»
  добавить:

```
В проекте так устроен `EnemyAIController` (этап 4, [Stage4_EnemyAI.md](Stage4_EnemyAI.md)): машина состояний решает,
состояния «нажимают кнопки» `EnemyCommands`, контроллер переводит их в те же вызовы компонентов, что ввод игрока.
Сенсоры (`TargetSensorComponent`, `PathSensorComponent`) — обычные компоненты на `Components`.
```

  В таблицу «История изменений» добавить строку `| 3.2 | <дата задачи> | AI vs Player Controller: пример проекта —
  EnemyAIController |`, где дата — день выполнения задачи в формате `YYYY-MM-DD`.

- [ ] **Шаг 4: проверка ссылок.** Все добавленные ссылки на файлы открываются (пути от папки документа).

- [ ] **Шаг 5: коммит** (с разрешения пользователя):

```bash
git add Assets/AI/CLAUDE.md Assets/AI/Docs/Stage4_EnemyAI.md Assets/AI/Docs/CompositionGuide.md
git commit -F - <<'EOF'
Document enemy AI stage

CLAUDE.md describes the enemy prefab, the brain, its config, the new
folders and scene and how tests spawn enemies; the stage spec gets its
results and the deviations found while implementing; the composition
guide points at EnemyAIController as the project's AI controller.

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
EOF
```

---

### Итог

- [ ] Все тесты зелёные (`Run All Tests`), консоль без новых ошибок.
- [ ] Ручная проверка с пользователем в `Sandbox_Enemies.unity` (задача 14, шаг 3) пройдена, замечания записаны.
- [ ] Шаг 16 спека — тюнинг чисел `EnemyAIConfig` и `EnemyMovementConfig` вместе с пользователем: правятся только
  ассеты, тесты считают ожидания из конфигов и не должны ломаться; сломался — значит, тест зашил число, чинить тест.
- [ ] Сводка изменений пользователю; коммиты — только по его просьбе (без чужих правок рабочей копии). Пуш и
  слияние ветки — отдельным решением пользователя (skill superpowers:finishing-a-development-branch).
