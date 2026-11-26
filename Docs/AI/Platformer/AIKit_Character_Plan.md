# AIKit — персонаж одним компонентом: план работ

> **Для исполнителя:** обязательный под-навык — superpowers:subagent-driven-development (рекомендуется) или
> superpowers:executing-plans; задачи — по порядку, шаги отмечаются чекбоксами (`- [ ]`).

**Цель:** вместо семи управляющих компонентов и карточек умений на персонаже один `AICharacter`; тело выбирается в
нём, оружие с приёмами и умения — ассеты-ScriptableObject.

**Архитектура:** `AIAgent` переименовывается в `AICharacter` **с сохранением GUID скрипта** (тот же `.meta`), поэтому
уже стоящие в сценах агенты сами становятся новым компонентом. Части (тело, анимация, раннеры умений) превращаются в
обычные C#-классы, которыми владеет `AICharacter`. Старые компоненты на время перехода остаются тонкими обёртками над
новыми классами, чтобы каждая задача заканчивалась зелёными тестами. Удаляются они последними, после того как сцены
переведены пунктом *Convert*.

**Стек:** Unity 6000.5.6f1, C#, NUnit (EditMode — `AIKit.Tests`, PlayMode — `AIKitLab.Tests`), UI IMGUI-инспектор.

**Спек:** [AIKit_Character](AIKit_Character.md). Правила проекта — `Assets/AI/CLAUDE.md`.

## Общие ограничения

- **Стиль.** Allman-скобки, 4 пробела, `_camelCase` у приватных полей, `UPPER_CASE` у констант.
  - Комментарии, имена и сообщения — **на английском**.
  - Данные-настройки — сериализуемые классы с публичными полями; компоненты — на `[SerializeField] private`.
- **Модуль ничего не знает об игре и стенде.** Время — только `dt`, рандом — агента с сидом. Одежда стенда (`Lab*`)
  живёт в `Projects/AIKitLab/Assets/Scripts`.
- **ScriptableObject без состояния** (учебник C.5). Всё, что меняется в игре, — в раннере или в памяти ноды.
- **Никаких неявных переменных** в графе (правило пользователя). Поле `Move` у `Attack` — выбор из списка, а не имя
  переменной.
- **Тесты обязательны.** Имена — `Класс_Ситуация_Ожидание`; ожидания считаются из настроек.
  - Во время работы: компиляция — `bash "/c/!!!Work/Platformer-AIKit-Chk/compile-chain.sh"` (печатает `ALL OK`),
    тесты по фильтру — `powershell -File "C:\!!!Work\Platformer-AIKit-Chk\run.ps1" -Filter <Имя> -Name <метка>`.
  - Полный прогон (EditMode `AIKit.Tests` и PlayMode `AIKitLab.Tests`) — один раз, в задаче 11.
- **Git.** Не коммитить без явного слова пользователя. «Контрольная точка» в конце задачи означает: показать сводку
  изменений и предложить коммит; `git add` — по конкретным путям.
- **Редактор пользователя.** Не делать `AssetDatabase.Refresh`, пока он в Play. У него выключен Auto Refresh: после
  правок говорить «Ctrl+R».
- **Графы пользователя не пересобирать** (`SkeletonGraphBuilder` и другие сборщики графов не запускать). Править их
  код можно.
- Модуль: `M = Assets/Game/Scripts/Modules/AIKit`, стенд: `L = Projects/AIKitLab/Assets`.

---

### Задача 1: `AIAgent` → `AICharacter` (переименование с сохранением GUID)

**Файлы:**
- Переименовать: `M/Runtime/Core/Agent/AIAgent.cs` → `AICharacter.cs`, `AIAgent.cs.meta` → `AICharacter.cs.meta`
  (`git mv`, GUID внутри `.meta` не трогать).
- Изменить: все `.cs` в `M` и `L/Scripts`, где встречается слово `AIAgent` (51 файл, 216 мест).
- Тест: `M/Tests/Editor/AgentComponentTests.cs`.

**Интерфейсы:**
- Даёт: `public sealed class AICharacter : MonoBehaviour, ISignalListener` с тем же API, что был у `AIAgent`
  (`Blackboard`, `Context`, `Abilities`, `Graph`, `State`, `EntityRoot`, `World`, `Step`, `SetParts`, `Initialize`,
  `SetGraph`, `SetTarget`, `SetWorld`…); вложенный enum `AICharacter.SimulationMode`.
  `AgentContext.Agent` теперь типа `AICharacter`.

- [ ] **Шаг 1. Падающий тест.** Добавить в `AgentComponentTests`:

```csharp
[Test]
public void AICharacter_AddedFromMenuPath_IsTheAgentThatRunsTheGraph()
{
    var go = new GameObject("Character") { hideFlags = HideFlags.HideAndDontSave };
    try
    {
        go.AddComponent<TransformActuator>();
        AICharacter character = go.AddComponent<AICharacter>();
        character.Initialize();
        Assert.That(character.Context.Agent, Is.SameAs(character));
        var menu = (AddComponentMenu)System.Attribute.GetCustomAttribute(typeof(AICharacter), typeof(AddComponentMenu));
        Assert.That(menu.componentMenu, Is.EqualTo("AI Kit/AI Character"));
    }
    finally
    {
        Object.DestroyImmediate(go);
    }
}
```

- [ ] **Шаг 2.** Запустить `compile-chain.sh`. Ожидается: `AIKit.Tests FAILED`, «The type or namespace name
  'AICharacter' could not be found».
- [ ] **Шаг 3. Переименование.**

```bash
cd "/c/!!!Work/Platformer-AIKit"
M=Assets/Game/Scripts/Modules/AIKit
git mv $M/Runtime/Core/Agent/AIAgent.cs $M/Runtime/Core/Agent/AICharacter.cs
git mv $M/Runtime/Core/Agent/AIAgent.cs.meta $M/Runtime/Core/Agent/AICharacter.cs.meta
grep -rlw AIAgent --include=*.cs $M Projects/AIKitLab/Assets/Scripts | xargs sed -i 's/\bAIAgent\b/AICharacter/g'
sed -i 's#\[AddComponentMenu("AI Kit/AI Agent")\]#[AddComponentMenu("AI Kit/AI Character")]#' $M/Runtime/Core/Agent/AICharacter.cs
grep -rn "AIAgent" --include=*.cs $M Projects/AIKitLab/Assets/Scripts   # ожидается пусто (кроме текста в комментариях — поправить руками)
```

  Тексты сообщений вида `"AIAgent found no …"` тоже читают `AICharacter`.
- [ ] **Шаг 4.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter AgentComponentTests -Name t1` → всё зелёное.
- [ ] **Шаг 5.** `run.ps1 -Filter "GraphSemanticsTests|BrainDecisionTests" -Name t1b` — зелёное (проверка, что
  переименование не сломало шаг агента).
- [ ] **Контрольная точка.**

---

### Задача 2: раздел Behavior — граф и привязки в `AICharacter`

**Файлы:**
- Создать: `M/Runtime/Core/Agent/AICharacter.Behavior.cs` (partial: граф, привязки, отрисовка сенсоров и имени
  ноды) и его `.meta` (новый GUID — `uuidgen`-подобный 32-hex; или дать Unity создать при Ctrl+R).
- Изменить: `AICharacter.cs` — `public sealed partial class`; в `Initialize` граф из своего поля.
- Изменить: `AIBehavior.cs` — без изменений поведения (удаляется в задаче 10).
- Изменить: окно графа и инспекторы — всё, что ищет `AIBehavior` как «персонажа» окна
  (`grep -rlw AIBehavior M/Editor`): `ElementInspector.Character`, `BehaviorGraphWindow`, `BlackboardPanel`,
  `GraphDocument` и др. Они принимают `AICharacter`; пока на сцене остался старый `AIBehavior`, они берут его
  соседний `AICharacter`.
- Тест: создать `M/Tests/Editor/CharacterComponentTests.cs`.

**Интерфейсы:**
- Даёт (в `AICharacter`): `BehaviorGraphAsset GraphAsset { get; set; }`,
  `IReadOnlyList<ObjectBinding> Bindings`, `Transform BoundTo(string variable)`,
  `void Bind(string variable, Transform target)`.
- Порядок поиска графа в `Initialize`: `GraphAsset` (своё поле) → иначе прежний `IBehaviorGraphProvider` сущности
  (пока он есть).

- [ ] **Шаг 1. Падающие тесты** в `CharacterComponentTests`:

```csharp
using NUnit.Framework;
using UnityEngine;

namespace AIKit.Tests
{
    public sealed class CharacterComponentTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        private AICharacter Make()
        {
            _go = new GameObject("Character") { hideFlags = HideFlags.HideAndDontSave };
            _go.SetActive(false);
            _go.AddComponent<TransformActuator>();
            return _go.AddComponent<AICharacter>();
        }

        [Test]
        public void AICharacter_GraphAssetSet_RunsThatGraph()
        {
            AICharacter character = Make();
            var asset = ScriptableObject.CreateInstance<BehaviorGraphAsset>();
            var graph = new BehaviorGraph("Test");
            graph.Root.AddChild(new AgentState("Idle").AddTask(new WaitTask { Seconds = 10f }));
            asset.Write(graph);
            character.GraphAsset = asset;

            character.Initialize();

            Assert.That(character.Graph, Is.Not.Null);
            character.Step(0.1f);
            Assert.That(character.State.DisplayName, Is.EqualTo("Idle"));
            Object.DestroyImmediate(asset);
        }

        [Test]
        public void AICharacter_ObjectBound_ReachesTheBlackboard()
        {
            AICharacter character = Make();
            var target = new GameObject("Target") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                character.Bind("Target", target.transform);
                character.Initialize();
                Assert.That(character.Blackboard.Get<Transform>("Target"), Is.SameAs(target.transform));
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }
    }
}
```

  Перед запуском сверить с кодом, как в тестах модуля строится граф и пишется ассет (`BehaviorGraphAsset.Write`,
  `AgentState.AddTask`, `WaitTask.Seconds`; образец — `GraphAssetTests`), и взять те же вызовы.
- [ ] **Шаг 2.** `compile-chain.sh`. Ожидается: `AIKit.Tests FAILED`, нет `GraphAsset` / `Bind`.
- [ ] **Шаг 3. Реализация.** Перенести из `AIBehavior` в `AICharacter.Behavior.cs`:
  - поля `_graph`, `_bindings`, `_drawSensors`, `_showState`, `_stateHeight`, `_showName` с их `[Tooltip]`, у `_graph`
    — `[Header("Behavior")]`;
  - методы `BoundTo`, `Bind`, `ApplyBindings`, `OnValidate` → `ApplyBindings`;
  - `OnDrawGizmos` / `DrawState` / `ObjectOf`. Вместо `_stateAgent` — `this`, вместо `_context` — `Context`.

  В `Initialize` заменить блок провайдера:

```csharp
            if (_graph != null)
            {
                ApplyBindings();
                SetGraph(_graph.Compile());
            }
            else
            {
                IBehaviorGraphProvider provider = EntityRoot.GetComponentInChildren<IBehaviorGraphProvider>(true);
                if (provider != null)
                    SetGraph(provider.CreateGraph(Context));
            }
```

  Свойство назвать `GraphAsset`: имя `Graph` уже занято экземпляром. У `ApplyBindings` проверка — `Context == null`.
- [ ] **Шаг 4. Редактор.** Каждое место, где редактор находит «персонажа» через `AIBehavior`, получает тип
  `AICharacter`. Кнопку *Open Behavior Graph* из редактора `AIBehavior` (найти:
  `grep -rn "Open Behavior Graph" M/Editor`) повесить и на `AICharacter`. Где окно читает `AIBehavior.Graph`, теперь
  читается `AICharacter.GraphAsset`. Временно, пока у объекта есть старый `AIBehavior`, а у `AICharacter` пустой
  `GraphAsset`, окно берёт граф у `AIBehavior`: одна вспомогательная функция `CharacterGraph.Of(AICharacter)` в
  `M/Editor/Graph/` (удаляется в задаче 10).
- [ ] **Шаг 5.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter "CharacterComponentTests|GraphEditorTests|GraphDocumentTests" -Name t2` → зелёное.
- [ ] **Контрольная точка.**

---

### Задача 3: тело — `AgentBody` и `Simple Body`

**Файлы:**
- Создать: `M/Runtime/Core/Agent/Body/AgentBody.cs`, `SimpleBody.cs`, `TransformMover.cs` (+ `.meta` у папки и
  файлов).
- Изменить: `M/Runtime/Core/Agent/TransformActuator.cs` — обёртка над `TransformMover`.
- Изменить: `AICharacter.cs` — поле тела, части из тела.
- Тест: `CharacterComponentTests.cs`.

**Интерфейсы:**
- Даёт:

```csharp
namespace AIKit
{
    /// <summary>
    /// The body of a character, picked in its inspector: makes the parts the brain drives (the "gamepad", the
    /// navigator, the eyes) as plain objects and hands them over. A body kind lives in any assembly (NavMesh, 2D).
    /// </summary>
    [System.Serializable]
    public abstract class AgentBody
    {
        /// <summary>Unity components this body needs on the character (added by the inspector).</summary>
        public virtual System.Type[] RequiredComponents => System.Type.EmptyTypes;

        /// <summary>Called once, before the brain asks for any part.</summary>
        public abstract void Attach(Transform owner);

        public abstract IAgentActuator Actuator { get; }

        public virtual INavigator Navigator => null;

        public virtual ISightProbe Sight => null;

        public virtual IGroundProbe Ground => null;

        public virtual ITargetScanner Scanner => null;

        public virtual IAllyProbe Allies => null;

        /// <summary>The body's numbers for the blackboard ("Speed", "Turn Speed"…).</summary>
        public virtual void CollectNumbers(System.Collections.Generic.List<IAgentNumbers> owners)
        {
        }

        /// <summary>Once per rendered frame (Update), for what follows the frame and not the brain's step.</summary>
        public virtual void FrameTick(float dt)
        {
        }
    }
}
```

  `SimpleBody : AgentBody` с публичными полями `Speed = 4f`, `PlanarXY`, `Radius = 0.3f`, `Height = 1.6f`.
  `TransformMover : IAgentActuator` — `new TransformMover(Transform owner, SimpleBody settings)`.
  В `AICharacter`: `public AgentBody Body { get; set; }` (до `Initialize`).

- [ ] **Шаг 1. Падающий тест.**

```csharp
[Test]
public void AICharacter_SimpleBody_MovesTransform()
{
    _go = new GameObject("Character") { hideFlags = HideFlags.HideAndDontSave };
    _go.SetActive(false);
    AICharacter character = _go.AddComponent<AICharacter>();
    var body = new SimpleBody { Speed = 2f };
    character.Body = body;
    character.Initialize();

    character.Context.Actuator.Move(Vector3.forward);
    character.Context.Actuator.Apply(0.5f);

    Assert.That(_go.transform.position.z, Is.EqualTo(body.Speed * 0.5f).Within(1e-4f));
    Assert.That(character.Context.Actuator, Is.InstanceOf<TransformMover>());
}
```

- [ ] **Шаг 2.** `compile-chain.sh` → ошибка: нет `SimpleBody`.
- [ ] **Шаг 3. Реализация.**
  - Код `TransformActuator` (тело класса, кроме полей-сериализации) переезжает в `TransformMover`: поля `_speed` и т.д.
    читаются из `SimpleBody`, `transform` → `_owner`. У `AxisWriteDetector.Write(axis, this)` хозяином остаётся
    `this` — мувер.
  - `TransformActuator` хранит свои `[SerializeField]`, в `Awake` строит
    `_mover = new TransformMover(transform, new SimpleBody { Speed = _speed, PlanarXY = _planarXY, Radius = _radius, Height = _height })`
    и делегирует все методы `IAgentActuator` в `_mover`. Каждое `Ensure`-место, где мувер нужен до `Awake`, ленивое:
    `private TransformMover Mover => _mover ??= …`.

  В `AICharacter`:

```csharp
        [Header("Body")]
        [Tooltip("What moves the character and what it sees with")]
        [SerializeReference] private AgentBody _body;

        public AgentBody Body
        {
            get => _body;
            set
            {
                if (_initialized)
                    throw new InvalidOperationException($"{name}: the body is set before Initialize");
                _body = value;
            }
        }

        private void Update() => _body?.FrameTick(Time.deltaTime);
```

  В `Initialize` до поиска актуатора:

```csharp
            _body?.Attach(transform);
            IAgentActuator actuator = _actuatorOverride ?? _body?.Actuator ?? _actuator as IAgentActuator ?? FindActuator();
```

  Ниже: `Context.Sight = _body?.Sight ?? …GetComponentInChildren…` — так же для `Ground`, `Allies`, `Scanner`, а
  навигатор: `_navigatorOverride ?? _body?.Navigator ?? _navigator as INavigator ?? …`. В `PublishNumbers` к
  `GetComponentsInChildren<IAgentNumbers>` добавить `_body?.CollectNumbers(list)`.
- [ ] **Шаг 4.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter "CharacterComponentTests|AgentGapTests|AgentComponentTests" -Name t3` → зелёное.
- [ ] **Контрольная точка.**

---

### Задача 4: `NavMesh Body`

**Файлы:**
- Создать в `M/Adapters/NavMesh/`: `NavMeshBody.cs`, `NavMeshMover.cs`, `NavMeshPathing.cs`, `PhysicsEyes3D.cs`,
  `NavMeshLinkJumper.cs` (+ `.meta`).
- Изменить: `NavMeshActuator.cs`, `NavMeshNavigator.cs`, `PhysicsProbes3D.cs`, `NavMeshJumper.cs` — обёртки над
  новыми классами.
- Тест: создать `M/Tests/Editor/NavMeshBodyTests.cs`; сборке `AIKit.Tests` добавить ссылку на `AIKit.NavMesh`
  (`AIKit.Tests.asmdef`, `references`), если её нет.

**Интерфейсы:**
- Даёт: `AIKit.NavMeshNavigation.NavMeshBody : AgentBody`, `RequiredComponents => new[] { typeof(NavMeshAgent) }`.
  Публичные поля:
  - `TurnSpeed = 720f`, `SampleRadius = 3f`, `RepathDistance = 0.75f`;
  - `[Header("Eyes")] SightBlockers = 1`, `GroundLayers = 1`, `AllyLayers`, `TargetLayers` (`LayerMask`);
  - `[Header("Jumps")] JumpsOverLinks`, `ArcHeight = 1.2f`, `JumpSpeed = 7f`, `MinJumpDuration = 0.4f`.

  Свойства частей: `NavMeshMover Mover`, `NavMeshPathing Pathing`, `PhysicsEyes3D Eyes`, `NavMeshLinkJumper Jumper`
  (null без прыжков).

- [ ] **Шаг 1. Падающие тесты.**

```csharp
using AIKit.NavMeshNavigation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

namespace AIKit.Tests
{
    public sealed class NavMeshBodyTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        private AICharacter Make(NavMeshBody body)
        {
            _go = new GameObject("Character") { hideFlags = HideFlags.HideAndDontSave };
            _go.SetActive(false);
            _go.AddComponent<NavMeshAgent>();
            AICharacter character = _go.AddComponent<AICharacter>();
            character.Body = body;
            character.Initialize();
            return character;
        }

        [Test]
        public void AICharacter_NavMeshBodyChosen_PartsComeFromTheBody()
        {
            var body = new NavMeshBody();
            AICharacter character = Make(body);

            Assert.That(character.Context.Actuator, Is.SameAs(body.Mover));
            Assert.That(character.Context.Navigation, Is.SameAs(body.Pathing));
            Assert.That(character.Context.Sight, Is.SameAs(body.Eyes));
            Assert.That(character.Context.Perception, Is.Not.Null, "the eyes scan for targets");
        }

        [Test]
        public void NavMeshBody_NoJumps_JumpAreaIsLeftOut()
        {
            var body = new NavMeshBody { JumpsOverLinks = false };
            Make(body);
            Assert.That(_go.GetComponent<NavMeshAgent>().areaMask & (1 << NavMeshLinkJumper.JUMP_AREA), Is.Zero);
            Assert.That(body.Jumper, Is.Null);
        }

        [Test]
        public void NavMeshBody_Jumps_JumpAreaIsWalkable()
        {
            var body = new NavMeshBody { JumpsOverLinks = true };
            Make(body);
            Assert.That(_go.GetComponent<NavMeshAgent>().areaMask & (1 << NavMeshLinkJumper.JUMP_AREA), Is.Not.Zero);
            Assert.That(body.Jumper, Is.Not.Null);
        }

        [Test]
        public void NavMeshBody_TurnSpeedNumber_GoesToTheBlackboard()
        {
            var body = new NavMeshBody { TurnSpeed = 300f };
            AICharacter character = Make(body);
            Assert.That(character.Blackboard.Get(NavMeshMover.TURN_SPEED, 0f), Is.EqualTo(300f));
        }
    }
}
```

  Если `NavMeshAgent` без NavMesh ругается в консоль при `AddComponent` — пометить тесты `LogAssert.ignoreFailingMessages = true` в `SetUp`.
- [ ] **Шаг 2.** `compile-chain.sh` → ошибка: нет `NavMeshBody`.
- [ ] **Шаг 3. Реализация.** Правило переноса — одинаковое для всех четырёх:
  - класс-компонент → `public sealed class X` без `MonoBehaviour`, конструктор `(Transform owner, NavMeshAgent agent, NavMeshBody settings)`;
  - `transform` → `_owner`, `GetComponent<NavMeshAgent>()` → `agent`, сериализованные числа → поля `settings`;
  - `Awake` → конструктор, `Update` → `FrameTick(float dt)` (вместо `Time.deltaTime` — `dt`).

  Перенос по классам:
  - `NavMeshActuator` → `NavMeshMover` (`IAgentActuator`, `IAgentNumbers`, константы `TURN_SPEED`, `ACCELERATION`);
  - `NavMeshNavigator` → `NavMeshPathing` (`INavigator`, `INavigationPace`, `IAgentNumbers`, `SPEED`);
  - `PhysicsProbes3D` → `PhysicsEyes3D`: `_root` — `owner`;
  - `NavMeshJumper` → `NavMeshLinkJumper` (`JUMP_AREA`).

  Из `NavMeshActuator.Awake` в `NavMeshBody.Attach` переезжают: `updateRotation = false`, `updateUpAxis = false` и
  маска прыжков. Автодобавление `PhysicsProbes3D` больше не нужно: глаза у тела есть всегда.

```csharp
        public override void Attach(Transform owner)
        {
            NavMeshAgent agent = owner.GetComponent<NavMeshAgent>();
            if (agent == null)
            {
                Debug.LogError($"{owner.name}: NavMesh Body needs a NavMeshAgent on the character.", owner);
                return;
            }

            agent.updateRotation = false;
            agent.updateUpAxis = false;
            Mover = new NavMeshMover(owner, agent, this);
            Pathing = new NavMeshPathing(owner, agent, this);
            Eyes = new PhysicsEyes3D(owner, this);
            if (JumpsOverLinks)
            {
                Jumper = new NavMeshLinkJumper(owner, agent, this);     // takes the flight over and opens the jump area
            }
            else
            {
                agent.areaMask &= ~(1 << NavMeshLinkJumper.JUMP_AREA);
            }
        }

        public override IAgentActuator Actuator => Mover;
        public override INavigator Navigator => Pathing;
        public override ISightProbe Sight => Eyes;
        public override IGroundProbe Ground => Eyes;
        public override ITargetScanner Scanner => Eyes;
        public override IAllyProbe Allies => Eyes;

        public override void CollectNumbers(List<IAgentNumbers> owners)
        {
            if (Mover != null) owners.Add(Mover);
            if (Pathing != null) owners.Add(Pathing);
        }

        public override void FrameTick(float dt) => Jumper?.FrameTick(dt);
```

  `Mover` и т.д. — `public X Mover { get; private set; }`. Старые компоненты в своём `Awake` строят новый класс из
  своих полей и делегируют в него. У `NavMeshActuator.Awake` остаются прежние действия: автодобавление
  `PhysicsProbes3D` и маска по наличию `NavMeshJumper`. `PhysicsEyes3D` реализует `IAimProbe`, как и
  `PhysicsProbes3D`; если ядро ищет `IAimProbe` компонентом (`grep -rn IAimProbe M/Runtime`), добавить
  `public virtual IAimProbe Aim => null` в `AgentBody` и брать его в `Initialize` так же, как `Sight`.
- [ ] **Шаг 4.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter "NavMeshBodyTests|NavigationContractTests" -Name t4` → зелёное.
- [ ] **Шаг 5.** PlayMode-тесты стенда, которые ходят по NavMesh:
  `run.ps1 -Platform PlayMode -Assembly AIKitLab.Tests -Name t4p` — зелёное (обёртки не изменили поведения).
- [ ] **Контрольная точка.**

---

### Задача 5: оружие — `WeaponAsset` с приёмами, нода `Attack` бьёт приёмом

**Файлы:**
- Создать: `M/Runtime/Core/Combat/WeaponAsset.cs` (`WeaponAsset`, `WeaponMove`, `StrikeContext`).
- Изменить:
  - `M/Runtime/Core/Graph/Registry/PickAttributes.cs` — `WeaponMoveNameAttribute`;
  - `M/Runtime/Core/Agent/IActionAnimator.cs` — `void Swing() { }` по умолчанию;
  - `M/Runtime/Core/Nodes/AttackTask.cs`;
  - `M/Runtime/Core/Agent/AgentContext.cs` — `public WeaponAsset Weapon { get; set; }`;
  - `AICharacter.cs` — поле `_weapon` в разделе Combat;
  - `M/Editor/Graph/ElementInspector.cs` — список приёмов;
  - `M/Editor/Graph/NodeIcons.cs` — значок прицела берётся у приёма.
- Изменить тесты, где `new AttackTask { Range = …, Windup = …, Recovery = …, Damage = … }`:
  `BrainDecisionTests`, `BrainGraphAssetTests`, `GroupNodeTests`, `BlackboardUsageTests` (там привязка поля
  `AttackTask.Range` — перевести на другое числовое поле-пин той же ноды или соседней, например `WaitTask.Seconds`),
  `L/Scripts/Tests/AttackTests.cs`.
- Изменить сборщики стенда: `SkeletonGraphBuilder`, `JumpIslandBuilder`, `VillageLabBuilder`, `ArcherSetup` —
  `Move = "Normal"` / `"Heavy"` / `"Shot"` вместо чисел (графы не запускать).
- Тест: создать `M/Tests/Editor/WeaponTests.cs`.

**Интерфейсы:**
- Даёт:

```csharp
namespace AIKit
{
    /// <summary>One move of a weapon: how far, how hard, how long the swing and the rest after it are.</summary>
    [System.Serializable]
    public sealed class WeaponMove
    {
        public string Name = "Normal";
        [Tooltip("The action the body shows for it (a state of the animator); empty — its plain swing")]
        public string Action = "";
        [Min(0f)] public float Reach = 2f;
        public float Damage = 1f;
        [Tooltip("Seconds from the start of the swing until it lands — the warning the target gets")]
        [Min(0f)] public float WindUp = 0.4f;
        [Tooltip("Seconds the character stands after it")]
        [Min(0f)] public float Recovery = 0.5f;
        [Tooltip("Only with a clear line to the target (a shot)")]
        public bool NeedsSight;
    }

    /// <summary>A blow that lands: who, at whom, with which move, how hard.</summary>
    public readonly struct StrikeContext
    {
        public readonly AgentContext Agent;
        public readonly Transform Attacker;
        public readonly Transform Target;
        public readonly Vector3 Point;
        public readonly WeaponMove Move;
        public readonly float Damage;

        public StrikeContext(AgentContext agent, Transform attacker, Transform target, Vector3 point, WeaponMove move,
            float damage)
        {
            Agent = agent;
            Attacker = attacker;
            Target = target;
            Point = point;
            Move = move;
            Damage = damage;
        }
    }

    /// <summary>
    /// What a character attacks with: a list of moves (handbook §20b.4: a monster has moves, each with its own
    /// distance and timing). The Attack node picks a move by name. Shared by every character that holds it — no state
    /// here (handbook C.5): the swing in progress lives in the node's memory.
    /// </summary>
    [CreateAssetMenu(menuName = "AI Kit/Weapon", fileName = "Weapon")]
    public class WeaponAsset : ScriptableObject
    {
        [SerializeField] private System.Collections.Generic.List<WeaponMove> _moves = new() { new WeaponMove() };

        public System.Collections.Generic.IReadOnlyList<WeaponMove> Moves => _moves;

        /// <summary>The move of this name; empty name — the first move; null — none.</summary>
        public WeaponMove Find(string move)
        {
            if (_moves.Count == 0)
                return null;
            if (string.IsNullOrEmpty(move))
                return _moves[0];
            for (int i = 0; i < _moves.Count; i++)
            {
                if (_moves[i].Name == move)
                    return _moves[i];
            }
            return null;
        }

        /// <summary>Builds a weapon in code (tests, builders).</summary>
        public static T Create<T>(params WeaponMove[] moves) where T : WeaponAsset
        {
            var weapon = CreateInstance<T>();
            weapon._moves = new System.Collections.Generic.List<WeaponMove>(moves);
            return weapon;
        }

        /// <summary>The blow lands on a target in reach. By default: straight into its IHitReceiver.</summary>
        public virtual void Strike(in StrikeContext strike) =>
            DirectStriker.Deliver(strike.Attacker, strike.Target, strike.Damage);
    }
}
```

  `AttackTask`: поля `Target` (как было), `[WeaponMoveName] public string Move = "";`; свойство
  `bool NeedsSightFor(AgentContext)` для значка. `AICharacter`: `[Header("Combat")] [SerializeField] private WeaponAsset _weapon;`,
  `public WeaponAsset Weapon { get; set; }` (пишет и в `Context.Weapon`). `GraphRig`: `public void GiveWeapon(WeaponAsset weapon) => Agent.Weapon = weapon;`.

- [ ] **Шаг 1. Падающие тесты** в `WeaponTests` (на `GraphRig`, образец ноды и цели — `GroupNodeTests`):

```csharp
[Test]
public void AttackTask_MoveChosen_StrikesWithThatMovesNumbers()
{
    var heavy = new WeaponMove { Name = "Heavy", Reach = 3f, WindUp = 0.6f, Recovery = 0.4f, Damage = 5f };
    var weapon = WeaponAsset.Create<WeaponAsset>(new WeaponMove { Name = "Normal", Reach = 1f, Damage = 1f }, heavy);
    var rig = new GraphRig();
    rig.GiveWeapon(weapon);
    HitCounter victim = TestTargets.HitCounterAt(new Vector3(0f, 0f, heavy.Reach - 0.1f));   // in reach of Heavy only
    rig.Context.Blackboard.Set("Victim", victim.transform);
    rig.SetGraph(Graphs.OneState(new AttackTask { Target = "Victim", Move = "Heavy" }));

    rig.Run(heavy.WindUp - 0.05f);
    Assert.That(victim.Hits, Is.Zero, "the blow comes after the wind-up");
    rig.Run(0.1f);
    Assert.That(victim.Damage, Is.EqualTo(heavy.Damage));
}

[Test]
public void AttackTask_NoWeaponOrNoSuchMove_DoesNotStrike()
{
    var rig = new GraphRig();
    HitCounter victim = TestTargets.HitCounterAt(new Vector3(0f, 0f, 0.5f));
    rig.Context.Blackboard.Set("Victim", victim.transform);
    rig.SetGraph(Graphs.OneState(new AttackTask { Target = "Victim", Move = "Heavy" }));
    rig.Run(2f);
    Assert.That(victim.Hits, Is.Zero, "no weapon");

    rig.GiveWeapon(WeaponAsset.Create<WeaponAsset>(new WeaponMove { Name = "Normal" }));
    rig.Run(2f);
    Assert.That(victim.Hits, Is.Zero, "no such move");
}

[Test]
public void GraphSerializer_OldAttackNumbers_GraphStaysEditable()
{
    // A record written before this change: the node's JSON still holds Range / Windup / Recovery / Damage
    var asset = ScriptableObject.CreateInstance<BehaviorGraphAsset>();
    var graph = new BehaviorGraph("Old");
    graph.Root.AddChild(new AgentState("Strike").AddTask(new AttackTask { Target = "Victim" }));
    asset.Write(graph);
    GraphRecord record = asset.Records.Find(r => r.Type == AIKitNodeRegistry.IdOf(typeof(AttackTask)));
    record.Data = record.Data.TrimEnd('}') + ",\"Range\":{\"_constant\":2.6},\"Damage\":{\"_constant\":3.0}}";

    var issues = new System.Collections.Generic.List<GraphIssue>();
    BehaviorGraph read = GraphSerializer.Read(asset, issues);

    Assert.That(read, Is.Not.Null);
    Assert.That(issues.Exists(i => i.Code == GraphIssueCode.UnknownField), Is.False);
    Object.DestroyImmediate(asset);
}
```

  Перед запуском сверить имена вспомогательных классов тестов (`HitCounter`, способ «прогнать N секунд»,
  построение графа из одной ноды, `AIKitNodeRegistry.IdOf`, `GraphSerializer.Read`) с тем, что есть в
  `M/Tests/Editor` (`GroupNodeTests`, `GraphAssetTests`), и взять существующие. Если нужного помощника нет — завести
  его в `GraphRig`, а не в тесте.
- [ ] **Шаг 2.** `compile-chain.sh` → ошибки: нет `WeaponAsset`, нет `AttackTask.Move`.
- [ ] **Шаг 3. Реализация `AttackTask`.** Убрать `Range`, `Windup`, `Recovery`, `Damage`, `NeedsSight` и кэш
  `_target` не трогать. В памяти `Mem` добавить `public WeaponMove Move;`.

```csharp
        [WeaponMoveName] public string Move = "";

        private static WeaponMove MoveOf(AgentContext context, string move) => context?.Weapon?.Find(move);

        private bool InReach(AgentContext context, WeaponMove move, Transform target) =>
            move != null && target != null && Vector3.Distance(context.Position, target.position) <= move.Reach &&
            (!move.NeedsSight || Sees(context, target));
```

  `OnEnter`: `m.Move = MoveOf(context, Move); m.Swings = InReach(context, m.Move, target);` затем при `m.Swings`
  показать замах:

```csharp
            if (m.Swings)
            {
                IActionAnimator animator = context.ActionAnimator;
                if (!string.IsNullOrEmpty(m.Move.Action))
                    animator?.Play(m.Move.Action);
                else
                    animator?.Swing();
            }
```

  `OnTick`: `Windup.Get(context)` → `m.Move.WindUp`, `Recovery.Get(context)` → `m.Move.Recovery`; удар:

```csharp
                m.Landed = InReach(context, m.Move, target);
                if (m.Landed)
                {
                    Transform attacker = context.Agent != null && context.Agent.EntityRoot != null
                        ? context.Agent.EntityRoot
                        : context.Self;
                    context.Weapon.Strike(new StrikeContext(context, attacker, target, target.position, m.Move,
                        m.Move.Damage));
                }
```

  Остальные `InReach(context, target)` → `InReach(context, m.Move, target)`.
- [ ] **Шаг 4. Проблемы графа.** В `GraphValidator` добавить проверку по `AttackTask`: в графе есть `Attack` с
  непустым `Move`, — запомнить имена. В редакторе (`GraphDocument` / кнопка проблем) при открытом персонаже:
  - у персонажа нет оружия — проблема «`Attack` needs a weapon on the character»;
  - у оружия нет приёма — «weapon has no move 'X'».

  Делать по образцу проверки имени умения (`grep -rn "no such card" M/Editor`).
- [ ] **Шаг 5. Редактор.**
  - `WeaponMoveNameAttribute` — копия `AbilityNameAttribute`.
  - В `ElementInspector` — `MovePopup`: имена приёмов `ElementInspector.Character.Weapon.Moves`, неизвестное имя —
    с пометкой `(no such move)`, как в `AbilityPopup`.
  - `NodeIcons`: `task is AttackTask { NeedsSight: true }` → прицел, если у оружия открытого персонажа приём
    `Move` требует видимости; без персонажа значка нет.
- [ ] **Шаг 6. Убрать `IStriker`.**
  - `AgentContext.Striker`, `IStriker`, `DirectStriker` как класс-страйкер — убрать; `DirectStriker.Deliver`
    оставить статическим помощником (переименовывать не нужно).
  - `IStrikeDelivery` пока оставить: им пользуется `AgentAnimator` до задачи 7.
  - `AICharacter.Initialize` — убрать строку `Context.Striker = …`, добавить `Context.Weapon = _weapon;`.
  - `AgentAnimator`:
    - `IStriker.Windup` → `IActionAnimator.Swing()` (тот же код: `Swings++`, триггер `Attack`);
    - `IStriker.Strike` убрать.
  - `AgentAbility.Begin`: `context?.Striker?.Windup(...)` → `context?.ActionAnimator?.Swing()`.
  - `AgentAbility.OnStrike` по умолчанию: `DirectStriker.Deliver(User, target, _damage)`.
  - `LabStriker` (стенд) реализует `IActionAnimator` только ради `Swing` — проще убрать его в задаче 9. Сейчас: снять
    с него `IStriker`, оставить пустым компонентом (тесты стенда его ставят).
  - Тест `LifeNodeTests.BodyActions` — без изменений: `Swing` у интерфейса по умолчанию пустой.
- [ ] **Шаг 7.** Перевести тесты из списка «Файлы» на оружие:
  - в начале теста `rig.GiveWeapon(WeaponAsset.Create<WeaponAsset>(new WeaponMove { Name = "Normal", Reach = …, WindUp = …, Recovery = …, Damage = … }))`
    с прежними числами;
  - ноде — `Move = "Normal"` или пусто;
  - у двух ударов в `BrainGraphAssetTests` — два приёма, `Normal` и `Special`.
- [ ] **Шаг 8. Сборщики стенда.**
  - `SkeletonGraphBuilder`: `Strike` → `Move = "Normal"`, `Special Strike` → `Move = "Heavy"`.
  - `JumpIslandBuilder`, `VillageLabBuilder`: `Move = "Normal"`.
  - `ArcherSetup`: `Move = "Shot"`.

  Ассеты оружия появятся в задаче 9, до неё персонажи стенда без оружия не бьют. Это ожидаемо: PlayMode-тесты
  атаки стенда (`AttackTests`) сами дают оружие через `AICharacter.Weapon`.
- [ ] **Шаг 9.** `compile-chain.sh` → `ALL OK`;
  `run.ps1 -Filter "WeaponTests|BrainDecisionTests|BrainGraphAssetTests|GroupNodeTests|BlackboardUsageTests|LifeNodeTests" -Name t5` → зелёное;
  `run.ps1 -Platform PlayMode -Assembly AIKitLab.Tests -Filter AttackTests -Name t5p` → зелёное.
- [ ] **Контрольная точка.**

---

### Задача 6: умения — `AbilityAsset` и `AbilityRunner`

**Файлы:**
- Создать: `M/Runtime/Core/Combat/AbilityAsset.cs`, `AbilityRunner.cs`.
- Изменить: `AICharacter.cs` — список умений; `M/Editor/Graph/ElementInspector.cs` — `CardsOf` читает и умения
  персонажа.
- Тест: создать `M/Tests/Editor/AbilityAssetTests.cs`.

**Интерфейсы:**
- Даёт:

```csharp
    /// <summary>
    /// An ability as an asset put into a character (handbook §16: an ability is data). Shared by every character that
    /// has it — nothing here changes in play (handbook C.5): each character gets its own AbilityRunner.
    /// The name is the action the body shows for it (a state of the animator). What the landing does is OnStrike.
    /// </summary>
    [CreateAssetMenu(menuName = "AI Kit/Ability", fileName = "Ability")]
    public class AbilityAsset : ScriptableObject
    {
        public string Name = "Ability";
        [Header("When it can be used")]
        [Min(0f)] public float MinRange;
        [Min(0f)] public float MaxRange = 2f;
        [Min(0f)] public float Cooldown = 5f;
        public bool NeedsSight;
        public bool NeedsMyPlace;
        [Header("How it goes")]
        [Min(0f)] public float WindUp = 0.8f;
        [Min(0f)] public float Recovery = 0.6f;
        public float Damage = 1f;
        [Header("Among several abilities and several characters")]
        [Min(0f)] public float Weight = 1f;
        [Min(0)] public int AtOnce;

        /// <summary>The swing has started.</summary>
        public virtual void OnWindUp(in StrikeContext strike)
        {
        }

        /// <summary>The swing lands. By default a blow to the target if it is still within MaxRange.</summary>
        public virtual void OnStrike(in StrikeContext strike)
        {
            if (strike.Target == null ||
                Vector3.Distance(strike.Attacker.position, strike.Target.position) > MaxRange)
                return;

            DirectStriker.Deliver(strike.Attacker, strike.Target, strike.Damage);
        }

        public virtual void OnCancelled(AgentContext context)
        {
        }
    }
```

  `public sealed class AbilityRunner : ITickedAbilityRunner, IAbilitySource, IAgentNumbers` —
  `new AbilityRunner(AbilityAsset asset, Transform user)`; `Asset`, `Uses`, `Definition`, `Damage` (копия числа
  ассета: числа доски меняют копию, а не ассет). В `AICharacter`:
  `[SerializeField] private List<AbilityAsset> _abilityAssets = new();`, `public IReadOnlyList<AbilityRunner> AbilityRunners`.

- [ ] **Шаг 1. Падающие тесты.**

```csharp
[Test]
public void AbilityAsset_SharedByTwoCharacters_CooldownIsPerCharacter()
{
    var asset = ScriptableObject.CreateInstance<AbilityAsset>();
    asset.Name = "Grenade"; asset.MaxRange = 10f; asset.Cooldown = 5f; asset.WindUp = 0.1f; asset.Recovery = 0.1f;
    AICharacter first = Make(asset), second = Make(asset);

    Assert.That(first.Abilities.TryUse("Grenade", first.Context, true), Is.True);
    first.Step(0.3f);                                                    // wind-up + recovery: now resting

    Assert.That(first.Abilities.CooldownLeft("Grenade"), Is.GreaterThan(0f));
    Assert.That(second.Abilities.CooldownLeft("Grenade"), Is.Zero, "the other character's rest is its own");
    Assert.That(second.Abilities.IsReady("Grenade", second.Context), Is.True);
    Object.DestroyImmediate(asset);
}

private sealed class CountingAbility : AbilityAsset
{
    public int Strikes;
    public override void OnStrike(in StrikeContext strike) => Strikes++;
}

[Test]
public void AbilityAsset_Subclass_OnStrikeCalledAtLanding()
{
    var asset = ScriptableObject.CreateInstance<CountingAbility>();
    asset.Name = "Spell"; asset.MaxRange = 10f; asset.WindUp = 0.5f; asset.Recovery = 0.2f;
    AICharacter character = Make(asset);
    character.Abilities.TryUse("Spell", character.Context, true);

    character.Step(asset.WindUp - 0.1f);
    Assert.That(asset.Strikes, Is.Zero);
    character.Step(0.2f);
    Assert.That(asset.Strikes, Is.EqualTo(1));
    Object.DestroyImmediate(asset);
}
```

  `Make(asset)` — помощник теста: `AICharacter` с `SimpleBody`, `Manual`, у списка умений — `asset`, цель на
  расстоянии 1 (`SetTarget`); создан объект — в список на удаление в `TearDown`. Ассету умения нужен
  `public void AddAbility(AbilityAsset)` у `AICharacter` (до `Initialize`), как у `Body`. Сверить сигнатуры
  `TryUse` / `IsReady` / `CooldownLeft` с `AgentAbilities` — они уже такие (см. строки 111–148).
- [ ] **Шаг 2.** `compile-chain.sh` → ошибки: нет `AbilityAsset`.
- [ ] **Шаг 3. Реализация `AbilityRunner`** — перенос тела `AgentAbility` строка в строку:
  - поля `_name`… → чтение из `_asset`, но числа, которые пишет доска (`IAgentNumbers`), — свои копии в раннере
    (`_damage`, `_cooldown`, `_minRange`, `_maxRange`, `_windUp`, `_recovery`, в конструкторе — из ассета);
  - `enabled` → всегда `true`; `transform` → `_user`;
  - `OnWindUp(target)` → `_asset.OnWindUp(new StrikeContext(_context, User, _target, _aimPoint, null, _damage))`;
  - `OnStrike(target, point)` → `_asset.OnStrike(new StrikeContext(_context, User, target, point, null, _damage))`;
  - `OnCancelled()` → `_asset.OnCancelled(_context)`;
  - `Striker?.Windup` → `ActionAnimator?.Swing()` (как в задаче 5).

  В `AICharacter.Initialize`, рядом с поиском раннеров-компонентов:

```csharp
            for (int i = 0; i < _abilityAssets.Count; i++)
            {
                if (_abilityAssets[i] == null)
                    continue;

                var runner = new AbilityRunner(_abilityAssets[i], EntityRoot);
                _abilityRunners.Add(runner);
                Abilities.Add(runner.Definition);
                Abilities.Register(runner);
            }
```

  В `PublishNumbers` к владельцам чисел добавить раннеры. Старое поле `AbilityDefinition[] _abilities` убрать вместе
  с `OwnAbilities` (найти потребителей: `grep -rn OwnAbilities M`; архетип уходит в задаче 10, а до тех пор он
  читает только свои умения).
- [ ] **Шаг 4.** `ElementInspector.CardsOf`: к именам карточек-компонентов добавить
  `character.AbilityAssets[i].Name`.
- [ ] **Шаг 5.** `compile-chain.sh` → `ALL OK`;
  `run.ps1 -Filter "AbilityAssetTests|AbilityCardTests|AbilityChoiceTests|AbilityTests" -Name t6` → зелёное.
- [ ] **Контрольная точка.**

---

### Задача 7: раздел Animation — `CharacterAnimation`

**Файлы:**
- Создать: `M/Runtime/Core/Agent/CharacterAnimation.cs`.
- Изменить: `AgentAnimator.cs` → обёртка; `AICharacter.cs`.
- Тест: `CharacterComponentTests.cs`.

**Интерфейсы:**
- Даёт: `[Serializable] public sealed class CharacterAnimation : IActionAnimator`. Публичные поля — имена
  параметров и числа `AgentAnimator`:
  - `Animator`, `Speed = "Speed"`, `MoveRate = "MoveRate"`, `MoveX`, `MoveZ`, `Attack = "Attack"`;
  - `Locomotion = "Locomotion"`, `ActionTag = "Action"`, `Blend = 0.15f`, `ClipSpeed = 1.6f`, `Smoothing = 0.1f`.

  Методы и свойства:
  - `void Attach(Transform owner)`, `void FrameTick(float dt)`;
  - `Swings`, `CurrentAction`, `ShownSpeed`, `event Action<string> ActionChanged`.

  В `AICharacter`: `[SerializeField] private bool _animated;`,
  `[SerializeField] private CharacterAnimation _animation = new();`,
  `public CharacterAnimation Animation => _animated ? _animation : null;`.

- [ ] **Шаг 1. Падающий тест.**

```csharp
[Test]
public void AICharacter_Animated_ShowsTheSwingOfAnAttack()
{
    AICharacter character = Make();
    character.SetAnimated(true);                 // no Animator under it: the swing is counted, nothing is played
    character.Initialize();

    Assert.That(character.Context.ActionAnimator, Is.SameAs(character.Animation));
    character.Context.ActionAnimator.Swing();
    Assert.That(character.Animation.Swings, Is.EqualTo(1));
}
```

- [ ] **Шаг 2.** `compile-chain.sh` → ошибка: нет `SetAnimated`.
- [ ] **Шаг 3. Реализация.**
  - Код `AgentAnimator` переносится в `CharacterAnimation` по правилу задачи 4 (`transform` → `_owner`,
    `Awake` → `Attach`, `Update` → `FrameTick(dt)`, `OnEnable` → `ResetPosition()`). Ищет `Animator` у `_owner`
    (`GetComponentInChildren<Animator>()`), если поле пусто.
  - `IStrikeDelivery` больше не нужен: удар летит через оружие. Интерфейс удалить; `LabArrowShooter` в стенде
    пока снять с интерфейса (заменяется в задаче 9 на `LabBow`).
  - `AgentAnimator` хранит свои `[SerializeField]`, в `Awake` строит `CharacterAnimation` и делегирует в неё.
  - В `AICharacter`: `public void SetAnimated(bool on)` (до `Initialize`); в `Initialize`:
    `if (_animated) { _animation.Attach(transform); Context.ActionAnimator = _animation; } else Context.ActionAnimator = EntityRoot.GetComponentInChildren<IActionAnimator>(true);`;
    в `Update` — `if (_animated) _animation.FrameTick(Time.deltaTime);`; в `OnEnable` — `_animation.ResetPosition()`.
- [ ] **Шаг 4.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter "CharacterComponentTests|LifeNodeTests" -Name t7` → зелёное.
- [ ] **Контрольная точка.**

---

### Задача 8: инспектор `AI Character`

**Файлы:**
- Создать: `M/Editor/AICharacterEditor.cs`.
- Изменить: `M/Editor/ValidateAll.cs` — проверки персонажа.
- Тест: `M/Tests/Editor/CharacterComponentTests.cs` (логика без окна — статические функции редактора).

**Интерфейсы:**
- Даёт: `[CustomEditor(typeof(AICharacter))] public sealed class AICharacterEditor : Editor`; статические
  `public static List<Type> BodyKinds()` (через `TypeCache.GetTypesDerivedFrom<AgentBody>()`, без абстрактных),
  `public static void EnsureRequired(AICharacter character)` (добавляет `RequiredComponents` тела через `Undo`),
  `public static List<string> Problems(AICharacter character)`.

- [ ] **Шаг 1. Падающие тесты** (в `CharacterComponentTests`; сборке тестов редактор доступен):

```csharp
[Test]
public void AICharacterEditor_BodyKinds_ListsSimpleAndNavMesh()
{
    List<System.Type> kinds = AICharacterEditor.BodyKinds();
    Assert.That(kinds, Does.Contain(typeof(SimpleBody)));
    Assert.That(kinds, Does.Contain(typeof(AIKit.NavMeshNavigation.NavMeshBody)));
}

[Test]
public void AICharacterEditor_NavMeshBodyChosen_AddsNavMeshAgent()
{
    _go = new GameObject("Character") { hideFlags = HideFlags.HideAndDontSave };
    AICharacter character = _go.AddComponent<AICharacter>();
    character.Body = new AIKit.NavMeshNavigation.NavMeshBody();
    AICharacterEditor.EnsureRequired(character);
    Assert.That(_go.GetComponent<UnityEngine.AI.NavMeshAgent>(), Is.Not.Null);
}

[Test]
public void AICharacterEditor_GraphAttacksWithoutWeapon_ReportsIt()
{
    AICharacter character = Make();
    var asset = ScriptableObject.CreateInstance<BehaviorGraphAsset>();
    var graph = new BehaviorGraph("Fighter");
    graph.Root.AddChild(new AgentState("Strike").AddTask(new AttackTask { Target = "Victim" }));
    asset.Write(graph);
    character.GraphAsset = asset;

    Assert.That(AICharacterEditor.Problems(character), Has.Some.Contains("weapon"));
    Object.DestroyImmediate(asset);
}
```

- [ ] **Шаг 2.** `compile-chain.sh` → ошибка: нет `AICharacterEditor`.
- [ ] **Шаг 3. Реализация.** Инспектор рисует шесть разделов (`EditorGUILayout.Foldout`, состояние раскрытия — в
  `SessionState`), сверху вниз:
  1. **Behavior** — `_graph`, `_bindings`, кнопка *Open Behavior Graph*.
  2. **Body** — выпадающий список «None / Simple Body / NavMesh Body…» по `BodyKinds()`: имя — `ObjectNames.NicifyVariableName(type.Name)`.
     Смена создаёт новый экземпляр (`Activator.CreateInstance`) в `_body` через `serializedObject` и
     `managedReferenceValue`, затем зовёт `EnsureRequired`. Ниже — поля тела (`EditorGUILayout.PropertyField(body, true)`).
  3. **Senses** — `_perception`.
  4. **Animation** — `_animated`, при включённом — `_animation`.
  5. **Combat** — `_weapon`, `_abilityAssets`.
  6. **Advanced** (свёрнут по умолчанию) — `_simulation`, `_thinkInterval`, `_seed`, `_trace`, `_drawSensors`,
     `_showState`, `_stateHeight`, `_showName`.

  Внизу — `Problems(character)` строками `EditorGUILayout.HelpBox(…, MessageType.Warning)`.
  `Problems`:
  - нет тела;
  - тело требует компонент, а его нет;
  - граф содержит `AttackTask`, а нет оружия;
  - у `AttackTask` приём, которого нет у оружия;
  - `UseAbilityTask` / `UseAbilityReasoner` с именем, которого нет среди `_abilityAssets`.

  Ноды графа брать через `GraphAsset.Peek()`, как в отрисовке сенсоров. `ValidateAll` проходит все `AICharacter`
  в открытых сценах и префабах и печатает `Problems`.
- [ ] **Шаг 4.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter CharacterComponentTests -Name t8` → зелёное.
- [ ] **Контрольная точка.** Попросить пользователя посмотреть инспектор глазами (Ctrl+R, выбрать персонажа):
  разделы, выбор тела, проблемы. Глазами Claude это не проверено.

---

### Задача 9: перенос — *Convert to AI Character*, оружие и граната стенда

**Файлы:**
- Создать: `M/Editor/AICharacterConverter.cs`.
- Создать в стенде: `L/Scripts/Runtime/LabBow.cs`, `L/Scripts/Runtime/GrenadeAbility.cs`,
  `L/Scripts/Editor/LabConvert.cs` (меню *Tools → AI Kit Lab → Convert Lab Scenes*).
- Изменить: `LabSceneTools`, `ArcherSetup`, `SkeletonSetup`, `IslandsLabBuilder`, `JumpIslandBuilder`,
  `VillageLabBuilder`, `M/Demo/Editor/AIKitDemoSceneBuilder.cs`, `M/Demo3D/Scripts/ArenaSpawner.cs`,
  `M/Editor/AgentSetup.cs` — ставят `AICharacter` с телом, оружием, умениями.
- Тест: создать `M/Tests/Editor/ConvertTests.cs`.

**Интерфейсы:**
- Даёт:

```csharp
    public sealed class ConvertOptions
    {
        /// <summary>The weapon for an old character (null — none; the converter only logs the old Attack numbers).</summary>
        public System.Func<GameObject, WeaponAsset> WeaponFor;

        /// <summary>An asset for an old ability card (null — a plain AbilityAsset is made with the card's numbers).</summary>
        public System.Func<AgentAbility, AbilityAsset> AbilityFor;

        /// <summary>Where new ability assets are saved (a folder under Assets).</summary>
        public string AbilityFolder = "Assets";
    }

    public static class AICharacterConverter
    {
        /// <summary>Moves the settings of the old parts of one character into its AICharacter and removes the parts.</summary>
        public static AICharacter Convert(GameObject character, ConvertOptions options);

        [MenuItem("Tools/AI Kit/Convert to AI Character")]
        private static void ConvertSelectionOrScene();
    }
```

- [ ] **Шаг 1. Падающий тест.**

```csharp
[Test]
public void ConvertToAICharacter_OldSkeleton_SettingsCarriedOver()
{
    _go = new GameObject("Old Skeleton") { hideFlags = HideFlags.HideAndDontSave };
    _go.AddComponent<UnityEngine.AI.NavMeshAgent>();
    _go.AddComponent<AIKit.NavMeshNavigation.NavMeshActuator>();
    _go.AddComponent<AIKit.NavMeshNavigation.NavMeshNavigator>();
    _go.AddComponent<AIKit.NavMeshNavigation.PhysicsProbes3D>();
    _go.AddComponent<AIKit.NavMeshNavigation.NavMeshJumper>();
    _go.AddComponent<AgentAnimator>();
    var behavior = _go.AddComponent<AIBehavior>();
    var graph = ScriptableObject.CreateInstance<BehaviorGraphAsset>();
    behavior.Graph = graph;
    var target = new GameObject("Player") { hideFlags = HideFlags.HideAndDontSave };
    behavior.Bind("Target", target.transform);
    _go.AddComponent<AgentAbility>().Configure(name: "Kick", maxRange: 3f, cooldown: 4f);
    _go.AddComponent<AICharacter>();
    var sword = WeaponAsset.Create<WeaponAsset>(new WeaponMove { Name = "Normal" });

    AICharacter converted = AICharacterConverter.Convert(_go, new ConvertOptions
    {
        WeaponFor = _ => sword,
        AbilityFor = card => { var a = ScriptableObject.CreateInstance<AbilityAsset>(); a.Name = card.Id; a.MaxRange = card.MaxRange; return a; }
    });

    Assert.That(converted.GraphAsset, Is.SameAs(graph));
    Assert.That(converted.BoundTo("Target"), Is.SameAs(target.transform));
    Assert.That(converted.Body, Is.InstanceOf<AIKit.NavMeshNavigation.NavMeshBody>());
    Assert.That(((AIKit.NavMeshNavigation.NavMeshBody)converted.Body).JumpsOverLinks, Is.True);
    Assert.That(converted.IsAnimated, Is.True);
    Assert.That(converted.Weapon, Is.SameAs(sword));
    Assert.That(converted.AbilityAssets, Has.Count.EqualTo(1));
    Assert.That(converted.AbilityAssets[0].Name, Is.EqualTo("Kick"));
    Assert.That(_go.GetComponent<AIBehavior>(), Is.Null);
    Assert.That(_go.GetComponent<AIKit.NavMeshNavigation.NavMeshActuator>(), Is.Null);
    Assert.That(_go.GetComponent<AgentAbility>(), Is.Null);
    Assert.That(_go.GetComponent<UnityEngine.AI.NavMeshAgent>(), Is.Not.Null, "Unity's own agent stays");
    Object.DestroyImmediate(target);
    Object.DestroyImmediate(graph);
}
```

  В `AICharacter` для этого: `public bool IsAnimated => _animated;`, `public IReadOnlyList<AbilityAsset> AbilityAssets`.
  У старых компонентов нужны публичные чтения настроек, которых нет (числа `NavMeshActuator`, маски
  `PhysicsProbes3D`, числа прыжка, имена параметров `AgentAnimator`). Добавить свойства только для чтения.
- [ ] **Шаг 2.** `compile-chain.sh` → ошибка: нет `AICharacterConverter`.
- [ ] **Шаг 3. Реализация `Convert`.** Через `Undo.RecordObject` / `Undo.DestroyObjectImmediate`, порядок:
  1. Найти или добавить `AICharacter` на корне персонажа. Корень — объект старого `AIAgent`: он уже стал
     `AICharacter` по GUID.
  2. `AIBehavior` → `GraphAsset`, привязки, флаги отрисовки.
  3. Тело:
     - есть `NavMeshActuator` → `NavMeshBody` с числами актуатора, навигатора, `PhysicsProbes3D`, `NavMeshJumper`
       (`JumpsOverLinks = jumper != null`);
     - есть `TransformActuator` → `SimpleBody` с его числами.
  4. `AgentAnimator` → `_animated = true`, `_animation` с его параметрами.
  5. `WeaponFor`. Нет оружия → `Debug.Log` с числами всех `AttackTask` графа: «set them on a weapon move».
  6. Каждая `AgentAbility` → `AbilityFor` или новый `AbilityAsset`. Один ассет на имя: если в папке уже есть ассет с
     тем же `Name` и теми же числами — взять его. Ассет сохраняется в `AbilityFolder` (`AssetDatabase.CreateAsset`),
     но только когда объект не `HideAndDontSave` (в тесте не сохраняется).
  7. Удалить старые компоненты: `AIBehavior`, тело, `AgentAnimator`, `AgentAbility`, а также `IStrikeDelivery`-подобные
     и `LabStriker`. Последние модуль не знает, их удаляет `LabConvert` после `Convert`.
  8. `EditorUtility.SetDirty`, сцена помечается изменённой.

  Меню: выделение → каждый выделенный объект; без выделения → все объекты открытой сцены со старым `AIBehavior`
  или телом.
- [ ] **Шаг 4. Стенд.**
  - `LabBow : WeaponAsset` — поля `Speed = 22f`, `Height = 1.4f`, `HitRadius = 0.7f`; `Strike` — тело
    `LabArrowShooter.Deliver` (стрела `LabArrow`).
  - `GrenadeAbility : AbilityAsset` — поля `Flight`, `Arc`, `Radius`, `Hand`; `OnStrike` — тело
    `LabGrenadeAbility.OnStrike`; `Reset` — числа `SetUpAsGrenade`.
  - `LabConvert` (*Tools → AI Kit Lab → Convert Lab Scenes*). Для каждой из `Content/Scenes/IslandsLab.unity` и
    `VillageLab.unity`: открыть сцену, `ScriptsAreFresh(menu)`, создать (если нет) ассеты:
    - `Content/Weapons/Sword.asset` — приёмы `Normal` (2.2 / 0.55 / 0.9 / 1) и `Heavy` (2.6 / 1 / 1.2 / 3);
    - `Content/Weapons/Bow.asset` (`LabBow`, приём `Shot` с числами нынешнего `ArcherSetup`, `NeedsSight = true`);
    - `Content/Abilities/Grenade.asset`.

    Затем `Convert` каждого персонажа: `WeaponFor` — `Bow`, если на объекте `LabArrowShooter`, иначе `Sword` для
    тех, у кого в графе есть `AttackTask`; `AbilityFor` — `LabGrenadeAbility` → `Grenade.asset`. Удалить
    `LabStriker` / `LabArrowShooter`, сохранить сцену.
  - Сборщики стенда, демо и визард ставят `AICharacter` с `Body = new NavMeshBody { … }` (или `SimpleBody` в 2D-демо),
    `Weapon`, `AbilityAssets`, а не старые компоненты.
- [ ] **Шаг 5.** `compile-chain.sh` → `ALL OK`; `run.ps1 -Filter "ConvertTests|VillageSceneTests" -Name t9` → зелёное.
- [ ] **Шаг 6. Решение пользователя — перевод сцен.** Спросить, как переводить: в его редакторе (Ctrl+R, затем меню
  *Convert Lab Scenes*) или на копии `Platformer-AIKit-Chk` в batchmode с копированием сцен назад. Сцены — файлы
  пользователя, без его «да» не трогать.
- [ ] **Шаг 7.** Сказать пользователю: у ноды `Special Strike` в графе скелета выбрать приём `Heavy` (одно поле;
  граф не пересобирается).
- [ ] **Контрольная точка.**

---

### Задача 10: удаление старого

Только после того, как сцены переведены (задача 9, шаг 6).

**Файлы — удалить (вместе с `.meta`):**
- `M/Runtime/Core/Agent/`: `AIBehavior.cs`, `AgentAnimator.cs`, `TransformActuator.cs`;
- `M/Runtime/Core/Combat/AgentAbility.cs`; `M/Runtime/Core/Graph/IBehaviorGraphProvider.cs`;
- `M/Runtime/Core/Archetype/` целиком; `M/Runtime/Core/Presets/PresetGraphProvider.cs` (код пресетов-графов, если
  его используют сборщики, — оставить, удалить только компонент);
- `M/Adapters/NavMesh/`: `NavMeshActuator.cs`, `NavMeshNavigator.cs`, `PhysicsProbes3D.cs`, `NavMeshJumper.cs`;
- `L/Scripts/Runtime/`: `LabStriker.cs`, `LabArrowShooter.cs`, `LabGrenadeAbility.cs`;
- `CharacterGraph.Of` (задача 2);
- `KnownVariables` в `M/Editor/Drawers.cs` (читал архетипы) и его потребители;
- тесты архетипа: `ArchetypeTests.cs`, `ArchetypeGapTests.cs`.

**Изменить:**
- `AICharacter`: убрать поиск частей компонентами — `FindActuator`, `FindRootAbove`, `GetComponentInChildren<…>` для
  `INavigator`, `ISightProbe`, `IGroundProbe`, `IAllyProbe`, `ITargetScanner`, `IAbilityRunner`,
  `IBehaviorGraphProvider`, `IActionAnimator`.
  - Части — только из `SetParts` (тесты), тела, анимации, умений.
  - `EntityRoot = transform`.
  - `ITargetFilter` и `IAgentNumbers` компонентами оставить: это не части управления, их даёт игра.
  - Без тела и без `SetParts` — предупреждение «AI Character has no body».
- Тесты, которые ставят `TransformActuator` компонентом (`AgentComponentTests`, `AgentGapTests`,
  `CharacterComponentTests.Make`, тесты стенда
  `AttackTests`, `AttackTurnsTests`, `ConditionArrowTests`, `DebugLogTests`, `GraphEndTests`, `GroupTests`,
  `PatrolAreaTests`, `SensorTests`, `SensorTypeTests`), — на `character.Body = new SimpleBody()`.
  - Тест `TransformActuator_JumpsCrouchesAndDropsDoNothing_MovesOnlyWhereTold` → `TransformMover_…` над
    `new TransformMover(go.transform, new SimpleBody())`.
  - Тесты `AgentComponentTests` про поиск частей в иерархии (парт на дочернем объекте, выбор из двух актуаторов)
    теряют смысл — удалить с пометкой в отчёте, какие и почему.
- `AbilityCardTests` → на `AbilityAsset` (те же ожидания).
- `AgentDebugComponent` — поле `_agent` типа `AICharacter` (уже после задачи 1), поиск на `EntityRoot`.

- [ ] **Шаг 1.** Удалить файлы, поправить `AICharacter`.
- [ ] **Шаг 2.** `compile-chain.sh` — разобрать ошибки по одной; каждое исправление — перевод на новый API, а не
  возврат старого.
- [ ] **Шаг 3.** Проверка, что старых имён не осталось:

```bash
grep -rnw "AIBehavior\|AgentAnimator\|AgentAbility\|TransformActuator\|NavMeshActuator\|NavMeshNavigator\|PhysicsProbes3D\|NavMeshJumper\|IStriker\|IStrikeDelivery\|AgentArchetype\|ArchetypeGraphProvider\|PresetGraphProvider\|IBehaviorGraphProvider\|LabStriker\|LabArrowShooter\|LabGrenadeAbility" --include=*.cs Assets/Game/Scripts/Modules/AIKit Projects/AIKitLab/Assets/Scripts
```

  Ожидается: только `AICharacterConverter` не может ссылаться на удалённые типы. Поэтому **конвертер удаляется в
  этой же задаче** вместе с `ConvertTests` и `LabConvert`: сцены уже переведены. Записать это в отчёте.
- [ ] **Шаг 4.** В файлах сцен стенда не должно остаться ссылок на GUID удалённых скриптов:

```bash
for f in AIBehavior AgentAnimator AgentAbility TransformActuator; do g=$(grep -h "^guid:" $(git ls-files -- "*$f.cs.meta" | head -1) 2>/dev/null | cut -d' ' -f2); [ -n "$g" ] && grep -l "$g" Projects/AIKitLab/Assets/Content/Scenes/*.unity; done
```

  (GUID брать из `.meta` до удаления — в шаге 1 сначала выписать их.) Ожидается пусто.
- [ ] **Шаг 5.** `compile-chain.sh` → `ALL OK`.
- [ ] **Контрольная точка.**

---

### Задача 11: документы и полный прогон

**Файлы:**
- Изменить:
  - `Assets/AI/Docs/AIKit.md` — раздел о сборке персонажа: компоненты → `AICharacter`, тело, оружие, умения;
  - `M/README.md`, `Projects/AIKitLab/README.md`;
  - `Assets/AI/CLAUDE.md` (список сборок, «Персонаж», «Чего здесь нет» — 2D-тело при переносе в игру переводится на
    `AgentBody`; «При переносе в ветки игры» — игровые враги переводятся пунктом *Convert*, которого после задачи 10
    нет: взять его из истории git на время переноса);
  - запись шага в `Assets/AI/Docs/AIKit_Flow.md` со сверкой с учебником (§16, §20б.4, §32.1, §32.2, C.5, отличие
    от §32.1 — названо);
  - `AIKit_Character.md` — пометка «сделано» и расхождения с планом, если были.
- [ ] **Шаг 1.** Полный прогон EditMode: `run.ps1 -Name full-e` → все зелёные. Число тестов записать
  (было 691: плюс новые, минус удалённые — перечислить).
- [ ] **Шаг 2.** Полный прогон PlayMode стенда: `run.ps1 -Platform PlayMode -Assembly AIKitLab.Tests -Name full-p` → зелёные.
- [ ] **Шаг 3.** Обновить документы.
- [ ] **Шаг 4. Контрольная точка.** Сводка всех изменений, предложение коммита пользователю; глазами не проверено:
  инспектор, бой на островах (скелет мечом, лучник луком, граната), деревня.
