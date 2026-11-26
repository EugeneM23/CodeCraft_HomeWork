# Мозг из ризонеров — план переделки (шаг 67)

> **Для исполнителя:** схема согласована с пользователем — [AIKit_Flow, шаг 67](AIKit_Flow.md). Задачи идут по
> порядку, у каждой свой проверяемый итог. Отмечать `- [x]` по ходу.

**Цель:** мозг выбирает между подключёнными к нему ризонерами по приоритету, их условиям и списку «нельзя из»; каждый
ризонер ведёт пином `Do` в цепочку готовых блоков; граф скелета собран заново; логические ноды убраны с полотна.

**Архитектура:** ризонер — это состояние графа с задачей-наследником `ReasonerTask` (как нынешний `Mode`, но без рамки
и `Exit`). Провод `Brain` → ризонер — это переход мозга без условий (членство). Пин `Do` — это переход ризонера к
первому блоку. Выбор — новый метод `BehaviorGraphInstance.ChooseReasoner` вместо перебора правил по порядку в
`Supervise`. Конец цепочки и «не посреди удара» работают на нынешней механике режимов (`IsBrain`, `IsCommittedFor`).

**Стек:** Unity 6000.5.6f1, C#, модуль `AIKit` (`Runtime/Core`, `Editor/Graph`), стенд `Projects/AIKitLab`.

## Общие ограничения

- Прототип: **тестов не писать** (слово пользователя, 12.11.2026); существующие не чинить и не ломать сверх нужного.
- **Не коммитить** без явной просьбы пользователя. Перед коммитом — сводка изменений.
- Комментарии, имена, сообщения — на английском; Allman, 4 пробела, `_camelCase`.
- Время — только `dt` / `context.LocalTime`; рандом — сид агента (учебник §29).
- Никаких неявных переменных: что ризонер читает — через провод `Target` мозга (правило проекта).
- Логика — в C#: на полотне только готовые блоки и их настройки (правило «Граф — конструктор из готовых блоков»).
- Редактор пользователя открыт и Auto Refresh выключен: проверка сборки — компиляцией вне редактора; после правок
  сказать пользователю «Ctrl+R». В Play проверяет пользователь.
- Пути ниже — от `Assets/Game/Scripts/Modules/AIKit/`, если не сказано иначе.

## Файлы

| Файл | Что |
|---|---|
| `Runtime/Core/Nodes/Reasoners/ReasonerTask.cs` (новый) | база ризонера: приоритет, «нельзя из», `Holds`, `WhyNot` |
| `Runtime/Core/Nodes/Reasoners/TargetFacts.cs` (новый) | факты о цели раз в размышление: дистанция, место, «я первый» |
| `Runtime/Core/Nodes/Reasoners/CombatReasoners.cs` (новый) | `Fight`, `Throw Grenade`, `Chase`, `Flank`, `Circle`, `Patrol` |
| `Runtime/Core/Graph/AgentState.cs` | `Reasoner` (задача-ризонер состояния), `IsBrain` знает ризонер |
| `Runtime/Core/Graph/BehaviorGraphInstance.cs` | `ChooseReasoner`, минимальное время, причины для Play |
| `Runtime/Core/Nodes/CombatBrainTask.cs` | мозг не пишет факты на доску; держит `TargetFacts` |
| `Runtime/Core/Nodes/AttackTask.cs` | «каждый N-й удар — особый» |
| `Runtime/Core/Nodes/UseAbilityTask.cs` | пауза карточки снова считается; неудача — повтор через `Retry` |
| `Runtime/Core/Graph/Asset/GraphValidator.cs` | равные приоритеты, ризонер без `Do`, «нельзя из» на чужое |
| `Editor/Graph/GraphViewCanvas.cs` | квадратик приоритета, строка «нельзя из», пин `Do`, провод мозга, список нод, Play |
| `Editor/Graph/GraphDocument.cs` | подключить/отключить ризонер, «нельзя из», приоритет |
| `Projects/AIKitLab/Assets/Lab/Editor/SkeletonGraphBuilder.cs` | граф скелета в новой схеме |
| `Assets/AI/Docs/AIKit_Flow.md`, `Assets/AI/CLAUDE.md` | итог шага |

---

### Задача 1: база ризонера и факты о цели

**Файлы:** создать `Runtime/Core/Nodes/Reasoners/ReasonerTask.cs`, `Runtime/Core/Nodes/Reasoners/TargetFacts.cs`
(с `.meta` — их создаст Unity при Ctrl+R; GUID не важны, на скрипты не ссылаются ассеты).

**Даёт дальше:** `ReasonerTask.Priority`, `ReasonerTask.NotFrom`, `ReasonerTask.Holds(ReasonerQuery)`,
`ReasonerQuery`, `TargetFacts.Of(context, target)`.

- [x] **Шаг 1:** `TargetFacts` — то, что сейчас считает `SensorTask.PublishFacts`, но без записи на доску:

```csharp
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// What a reasoner may ask about the brain's Target in this think: computed once per think tick and kept on the
    /// context (handbook §3.2: world queries cached for one think). Nothing is written to the blackboard.
    /// </summary>
    public readonly struct TargetFacts
    {
        public readonly Transform Target;
        public readonly float Distance;
        public readonly bool HasAttackPlace;
        public readonly bool IsFirstToAttack;

        public TargetFacts(Transform target, float distance, bool hasPlace, bool isFirst)
        {
            Target = target;
            Distance = distance;
            HasAttackPlace = hasPlace;
            IsFirstToAttack = isFirst;
        }

        public bool Sees => Target != null;

        public static TargetFacts Of(AgentContext context, Transform target)
        {
            if (target == null)
                return new TargetFacts(null, SensorTask.FAR, false, false);

            float distance = Vector3.Distance(context.Position, target.position);
            bool hasPlace = SensorTask.HoldsAttackPlace(context, target);
            bool isFirst = AttackSlots.OtherHolder(context, target) == null;
            return new TargetFacts(target, distance, hasPlace, isFirst);
        }
    }
}
```

  В `SensorTask` вынести из `PublishFacts` строку `HAS_PLACE` в `public static bool HoldsAttackPlace(AgentContext,
  Transform)` и звать её в `PublishFacts` (старые графы не меняются).

- [x] **Шаг 2:** `ReasonerTask`:

```csharp
using System;
using System.Collections.Generic;

namespace AIKit
{
    /// <summary>What the brain hands a reasoner when it asks "do you hold now?".</summary>
    public readonly struct ReasonerQuery
    {
        public readonly AgentContext Context;
        public readonly TargetFacts Facts;
        public readonly bool IsCurrent;     // the agent acts on this decision now: the far threshold of a slack applies

        public ReasonerQuery(AgentContext context, TargetFacts facts, bool isCurrent)
        {
            Context = context;
            Facts = facts;
            IsCurrent = isCurrent;
        }
    }

    /// <summary>
    /// A decision the Brain can take: a node wired to the Brain. It says when it holds (its own settings, in plain
    /// words), its priority (1 — the most important), and the decisions it cannot be taken from. What the agent does
    /// once it is taken is the chain of ready blocks behind its Do pin (handbook §0.1: deciding and acting are layers
    /// apart). The task itself only holds the agent while the chain runs.
    /// </summary>
    [Serializable]
    public abstract class ReasonerTask : AgentTask
    {
        /// <summary>1 — the most important. Equal numbers are a problem the canvas shows; the current one keeps, else the older.</summary>
        public int Priority = 1;

        /// <summary>Ids of the reasoner states this decision cannot be taken from. Empty — from any.</summary>
        public List<int> NotFrom = new();

        /// <summary>The decision holds now; whyNot — the first condition that does not, with its value, for the canvas.</summary>
        public abstract bool Holds(in ReasonerQuery query, out string whyNot);

        public bool IsBlockedFrom(AgentState current) => current != null && NotFrom.Contains(current.Id);

        protected override TaskStatus OnTick(AgentContext context, float dt) => TaskStatus.Running;
    }
}
```

- [x] **Шаг 3:** в `AgentState` добавить свойство `public ReasonerTask Reasoner` (первая задача-ризонер или null) и
  в `IsBrain` учитывать `Tasks[i] is ReasonerTask` — тогда конец цепочки ризонера работает как конец потока режима
  (`Supervise`, ветка `action.IsBrain`).
- [x] **Шаг 4:** собрать вне редактора — ошибок `error CS` нет.

### Задача 2: ризонеры скелета

**Файлы:** создать `Runtime/Core/Nodes/Reasoners/CombatReasoners.cs`.

**Берёт:** `ReasonerTask`, `ReasonerQuery`, `TargetFacts`. **Даёт:** шесть классов с id из таблицы.

| Класс | id | Название | Настройки (поля) |
|---|---|---|---|
| `FightReasoner` | `aikit.reasoner.fight` | Fight | `Closer = 1.9`, `LetGoAfter = 2.2`, `NeedsAttackPlace = true` |
| `ThrowGrenadeReasoner` | `aikit.reasoner.use-ability` | Throw Grenade | `Ability = "Grenade"`; дальность и готовность — из карточки |
| `ChaseReasoner` | `aikit.reasoner.chase` | Chase | `NeedsAttackPlace = true`, `OnlyFirst = true` |
| `FlankReasoner` | `aikit.reasoner.flank` | Flank | `NeedsAttackPlace = true`, `OnlyNotFirst = true` |
| `CircleReasoner` | `aikit.reasoner.circle` | Circle | — (цель видна) |
| `PatrolReasoner` | `aikit.reasoner.patrol` | Patrol | — (всегда) |

- [x] **Шаг 1:** классы. Образец — `FightReasoner` (два порога: пока решение текущее, отпускает на `LetGoAfter`):

```csharp
[Serializable]
[AIKitNode("Reasoners/Fight", "Task", "aikit.reasoner.fight", Simple = true, Endless = true)]
public sealed class FightReasoner : ReasonerTask
{
    [Min(0f)] public float Closer = 1.9f;
    [Min(0f)] public float LetGoAfter = 2.2f;
    public bool NeedsAttackPlace = true;

    public override bool Holds(in ReasonerQuery query, out string whyNot)
    {
        TargetFacts facts = query.Facts;
        if (!facts.Sees) { whyNot = "no target"; return false; }

        float limit = query.IsCurrent ? Mathf.Max(Closer, LetGoAfter) : Closer;
        if (facts.Distance > limit) { whyNot = $"target {facts.Distance:0.0} m, needs ≤ {limit:0.0}"; return false; }
        if (NeedsAttackPlace && !facts.HasAttackPlace) { whyNot = "no attack place"; return false; }

        whyNot = null;
        return true;
    }
}
```

  `ThrowGrenadeReasoner.Holds`: цель видна; `context.Abilities` знает умение `Ability` (нет карточки — `whyNot = "no
  Grenade card"`); карточка отдохнула (тот же вопрос, что `AgentAbilities.TryUse(id, context, false)` задаёт до
  запуска, — вынести его в `public bool IsRested(string id, AgentContext context)`); дистанция в `MinRange..MaxRange`
  карточки. `Chase` / `Flank`: видна + место + первый / не первый. `Circle`: видна. `Patrol`: всегда `true`.
- [x] **Шаг 2:** собрать вне редактора.

### Задача 3: выбор мозга

**Файлы:** `Runtime/Core/Graph/BehaviorGraphInstance.cs`, `Runtime/Core/Nodes/CombatBrainTask.cs`.

**Берёт:** `AgentState.Reasoner`, `ReasonerTask.Holds`. **Даёт:** `BehaviorGraphInstance.LastChoice` (для полотна) —
`IReadOnlyList<ReasonerVerdict>`, где `ReasonerVerdict { AgentState State; bool Won; string WhyNot; }`.

- [x] **Шаг 1:** `CombatBrainTask` — убрать запись фактов (`WriteFacts`, `WriteFactsOf`), добавить
  `public static TargetFacts FactsOf(AgentState brain, AgentContext context)` — находит `CombatBrainTask` состояния,
  берёт его `Target` с доски и считает `TargetFacts.Of` (кеш на размышление по `context.ThinkStamp` в памяти ноды). Вызов `WriteBrainFacts` в `ThinkCore` оставить только для старых графов — мозг, у которого
  ризонеров нет (переходы ведут в `BrainTask`).
- [x] **Шаг 2:** в `Supervise` перед перебором правил: если у мозга есть переходы в состояния с `Reasoner`, выбрать
  ризонер методом ниже вместо «первого правила по порядку». Остальное (`Discharge`, `Charge`, `SelectFrom`, `Trace`,
  «не посреди удара») — прежнее.

```csharp
private readonly List<ReasonerVerdict> _verdicts = new();
private float _chosenAt;

public IReadOnlyList<ReasonerVerdict> LastChoice => _verdicts;

// Handbook §1.2: the most important that holds wins; §17 / §19.4: a decision is kept for MIN_DECISION_TIME
private Transition ChooseReasoner(AgentState brain, AgentState current, AgentContext context)
{
    const float MIN_DECISION_TIME = 0.3f;
    _verdicts.Clear();
    TargetFacts facts = CombatBrainTask.FactsOf(brain, context);
    Transition best = null;
    ReasonerTask bestTask = null;

    for (int i = 0; i < brain.Transitions.Count; i++)
    {
        Transition wire = brain.Transitions[i];
        ReasonerTask task = wire.Target?.Reasoner;
        if (task == null)
            continue;

        bool isCurrent = wire.Target == current;
        string whyNot;
        bool holds = !isCurrent && task.IsBlockedFrom(current)
            ? Fail($"not from {current.DisplayName}", out whyNot)
            : task.Holds(new ReasonerQuery(context, facts, isCurrent), out whyNot);

        _verdicts.Add(new ReasonerVerdict(wire.Target, false, whyNot));
        if (!holds)
            continue;

        bool better = bestTask == null || task.Priority < bestTask.Priority ||
            task.Priority == bestTask.Priority && (isCurrent || best.Target != current && wire.Target.Id < best.Target.Id);
        if (better)
        {
            best = wire;
            bestTask = task;
        }
    }

    // A fresh decision is kept a little: the current one stays while it holds and the minimum time has not passed
    if (best != null && current != null && best.Target != current && current.Reasoner != null &&
        context.LocalTime - _chosenAt < MIN_DECISION_TIME && IsHolding(current))
        best = WireTo(brain, current);

    MarkWinner(best);
    return best;
}
```

  `Fail`, `IsHolding` (вердикт текущего — `holds`), `WireTo`, `MarkWinner` — маленькие помощники в том же файле;
  `_chosenAt = context.LocalTime` ставится в `Charge`, когда мозг сменил ризонер. «Текущий ризонер» — это
  `_ruleTargets[level]`, а не `Current` (`Current` — блок цепочки).
- [x] **Шаг 3:** нет победителя — агент возвращается в мозг и стоит (прежнее поведение «нет правила»); мозг в Play
  пишет «no decision» (задача 5).
- [x] **Шаг 4:** собрать вне редактора.

### Задача 4: блоки `Strike` и `Throw`

**Файлы:** `Runtime/Core/Nodes/AttackTask.cs`, `Runtime/Core/Nodes/UseAbilityTask.cs`, `Runtime/Core/Combat/AgentAbilities.cs`.

- [x] **Шаг 1:** `AttackTask` — поля `SpecialEvery = 0` (0 — нет особого), `SpecialWindup`, `SpecialRecovery`,
  `SpecialDamage`, `SpecialRange`. Счёт ударов — в памяти ноды (`Memory<Mem>`, сбрасывается на входе): каждый
  `SpecialEvery`-й удар берёт особые числа. Название на полотне — `Strike` (поле `[AIKitNode]` path), id не менять.
- [x] **Шаг 2:** `UseAbilityTask` — новое поле `Retry = 1f`. На полотне снова спрашивается пауза карточки (убрать
  `ignoreRest: true` для названного умения, шаг 59); не применилось — карточка получает отдых `Retry` секунд
  (`AgentAbilities.Rest(id, seconds)` — новый метод, рядом с пометкой паузы от конца умения). Пины `Used` / `Not
  Used` остаются. Имя ноды на полотне — имя умения, как сейчас («Throw Grenade»).
- [x] **Шаг 3:** собрать вне редактора.

### Задача 5: полотно

**Файлы:** `Editor/Graph/GraphViewCanvas.cs`, `Editor/Graph/GraphDocument.cs`, `Runtime/Core/Graph/Asset/GraphValidator.cs`.

- [x] **Шаг 1 — список нод** (`GraphViewCanvas.Groups`, строка ~955): убрать группы `Flow` (кроме `wait`), числа
  (`set-number` … `set-flag`), `Modes` (`brain`, `exit`), события; добавить группу `Decisions` с шестью id задачи 2;
  `Brain` (`aikit.task.combat-brain`) — в неё же. Условия (`Compare`, `AND`, `OR`) из списка и из меню пина убрать.
- [x] **Шаг 2 — провод мозга:** у ноды `Brain` один выход `Decisions` (много проводов); провод в ризонер =
  `GraphDocument.ConnectReasoner(brainId, reasonerId)` — переход мозга без условий; удаление провода —
  `DisconnectReasoner`. Строки-правила шага 66 у мозга с ризонерами не рисуются.
- [x] **Шаг 3 — ризонер на полотне** (`StateNode` для состояния с `Reasoner`): над шапкой квадратик с `Priority`
  (поле правится на месте, `GraphDocument.SetPriority`; равный другому ризонеру того же мозга — красный); тело —
  настройки задачи как у обычной ноды; строка `🚫 not from: Fight, Swim` с `+` (меню — ризонеры того же мозга,
  `GraphDocument.SetNotFrom`) и `×` у каждого; выход `Do` — обычный пин потока (переход без условий к первому блоку).
- [x] **Шаг 4 — Play:** в живой подсветке (`RefreshRules` → для ризонеров `RefreshVerdicts`) победитель — зелёная
  рамка и квадратик; у остальных под шапкой красная строка `WhyNot` из `LastChoice`; у мозга без победителя — `no
  decision`.
- [x] **Шаг 5 — проблемы графа** (`GraphValidator`): `EqualPriority` (два ризонера одного мозга с одним числом,
  предупреждение), `NoChain` (у ризонера нет `Do`, ошибка), `NotFromStranger` (в «нельзя из» не ризонер этого мозга,
  предупреждение); `UnwiredPin` для мозга без `Target` — как сейчас.
- [x] **Шаг 6:** собрать вне редактора.

### Задача 6: граф скелета

**Файлы:** `Projects/AIKitLab/Assets/Lab/Editor/SkeletonGraphBuilder.cs`.

- [x] **Шаг 1:** переписать сборку по таблице шага 67: `Detection` → `Brain { Target = PLAYER }`; шесть ризонеров
  (приоритеты 1–6, у `Throw Grenade` `NotFrom = { fight.Id }`); `Do`: `Fight` → `Strike` (`Range 2.2, Windup 0.55,
  Recovery 0.9, Damage 1, SpecialEvery 3, SpecialWindup 1, SpecialRecovery 1.2, SpecialDamage 3, SpecialRange 2.6`),
  `Throw Grenade` → `UseAbilityTask("Grenade") { Retry = 1 }`, `Chase` → `ChaseTask`, `Flank` → `FlankTask`, `Circle` →
  `CircleTargetTask`, `Patrol` → `PatrolAreaTask` (числа — нынешние из сборщика). Убрать рамки-режимы, `Exit`, `Tick`,
  `Set` / `Add` / `Subtract` / `Branch`, переменные `Grenade Timer`, `Grenade Retry`, `Attacks`, `Grenade Min/Max
  Range`, `Grenade Cooldown`.
- [x] **Шаг 2:** собрать вне редактора; сказать пользователю: Ctrl+R → *Tools → AI Kit Lab → Rebuild Skeleton Graph*
  → Play в `FlankLab` / `IslandsLab`.

### Задача 7: документы

- [x] `AIKit_Flow.md`, шаг 67: заголовок «(прототип)», раздел «Что сделано» с именами классов, «Проверка» —
  что собрано и что не проверено. `CLAUDE.md`: пункт «Мозг из ризонеров» — убрать «ещё не сделано», дописать имена.
  Пункты про `Mode`, `Compare`, `Branch`, `Tick`, события, `Do Until` пометить «заменено шагом 67» или сократить.

## Проверка в конце

- Все сборки модуля и стенда компилируются вне редактора (как в шагах 60–66).
- Пользователь в Play: скелет патрулирует → видит → одни гонятся, другие обходят, лишние кружат → бьют, каждый 3-й удар
  особый → гренадёр бросает на 4–9 м, не из ближнего боя. В окне графа подсвечен победивший ризонер, у остальных —
  причина.
