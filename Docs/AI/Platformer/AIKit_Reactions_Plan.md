# Реакции поверх мозга и правый клик полотна — план работ

> **Для исполнителя:** по задачам, по порядку; шаги — чекбоксы `- [ ]`. Схема — [AIKit_Flow, шаг 79](AIKit_Flow.md).
> Правила проекта — [CLAUDE.md](../CLAUDE.md): комментарии и имена на английском, Allman, 4 пробела, `_camelCase`.

**Цель:** ноды-реакции (`My Health Low`, `Target Health Low`, `Ally Health Low`, `Someone Enters Zone`), которые
в момент события перебивают решение мозга (не посреди удара), проходят свою цепочку `Do` и возвращают управление
мозгу; правый клик по пустому месту полотна — то же окно поиска, что у отпущенного пина.

**Устройство:** реакция — состояние-ребёнок корня с задачей `ReactionTask` (как ризонер), выбором по дереву не
берётся. `BehaviorGraphInstance` раз в размышление, после глобальных рефлексов и до мозга, опрашивает все реакции
(`Watch`), берёт первую готовую, пока не идёт удар и другая реакция; конец её цепочки отдаёт выбор мозгу. Жизни —
интерфейс `IHealth`, союзники — `AgentRoster.AlliesNear`, зона — слушатель `AIZoneListener` на объекте-триггере.

**Стек:** Unity 6000.5.6f1, C#, NUnit (EditMode, `AIKit.Tests`), GraphView / UI Toolkit (редактор).

## Общие ограничения

- Тесты обязательны (прототип закончен, шаг 77): поведение — с тестом, имена `Класс_Ситуация_Ожидание`.
- Время — только `context.LocalTime` / `dt`; рандом — `context.NextRandom()`; без выделений в размышлении, кроме
  строк причин при `context.ExplainsDecisions`.
- «Никаких неявных переменных»: всё, что реакция читает или пишет, — пин с проводом.
- Не коммитить: в конце — сводка изменений пользователю (правило проекта).
- Пока идёт работа — прогоны с фильтром; полный прогон `AIKit.Tests` и PlayMode стенда — один раз в конце.
- Проверка компиляции: `bash "/c/!!!Work/Platformer-AIKit-Chk/compile-chain.sh"` (секунды, ALL OK).
- Прогон тестов на копии: `powershell -File "C:\!!!Work\Platformer-AIKit-Chk\run.ps1" -Filter <Имя> -Name rx`
  (итог `total … passed … failed …`). Проект у пользователя может быть открыт — не запускать Unity на самом проекте.
- Параллельно может идти работа по [AIKit_Character_Plan](AIKit_Character_Plan.md) (`AttackTask`, умения): этот план
  её файлов не трогает; при конфликте в общем файле — остановиться и спросить.

## Файлы

| Файл | Что |
|---|---|
| `Runtime/Core/Combat/IHealth.cs` (новый) | `IHealth`, `Health.TryPercent` |
| `Runtime/Core/Combat/AgentRoster.cs` | `AlliesNear` |
| `Runtime/Core/Nodes/Reactions/ReactionTask.cs` (новый) | `ReactionMemory`, `ReactionTask`, `ReactionTask<TMemory>` |
| `Runtime/Core/Nodes/Reactions/HealthReactions.cs` (новый) | `My / Target / Ally Health Low` |
| `Runtime/Core/Nodes/Reactions/ZoneReaction.cs` (новый) | `Someone Enters Zone` |
| `Runtime/Core/Perception/AIZoneListener.cs` (новый) | кто вошёл в триггер |
| `Runtime/Core/Graph/AgentState.cs` | `Reaction` |
| `Runtime/Core/Graph/BehaviorGraphInstance.cs` | опрос реакций, конец цепочки, выбор по дереву без реакций |
| `Runtime/Core/Graph/Asset/GraphValidator.cs` | реакция не «недостижима»; вход без провода — проблема |
| `Editor/Graph/ValueFields.cs` | `IsWriter`, `Writers`; `Pins` без писателей |
| `Editor/Graph/GraphDocument.cs` | `WireEveryReader` и для выхода `Object` |
| `Editor/Graph/GraphViewCanvas.cs` | нода реакции (`Do`, `Object`, без `In`), группа `Reactions`, правый клик |
| `Tests/Editor/ReactionTests.cs` (новый), `Tests/Editor/ReactionCanvasTests.cs` (новый) | тесты |
| `Projects/AIKitLab/Assets/Scripts/Runtime/LabHitTarget.cs` | `IHealth` |

Пути модуля — от `Assets/Game/Scripts/Modules/AIKit/`. Новые `.cs` — без `.meta` руками: Unity создаст при импорте
(копия проверки создаёт свои); после первого импорта у пользователя `.meta` появятся в рабочей папке.

---

### Задача 1: жизни и союзники

**Файлы:** создать `Runtime/Core/Combat/IHealth.cs`; изменить `Runtime/Core/Combat/AgentRoster.cs`; тест —
`Tests/Editor/ReactionTests.cs`.

**Даёт:** `IHealth { float Current; float Max; }`, `Health.TryPercent(Transform, out float percent) : bool`,
`AgentRoster.AlliesNear(AICharacter self, Vector3 at, float radius, List<AICharacter> into)`; в тестах —
`TestHealth : MonoBehaviour, IHealth` с полями `Current`, `Max`.

- [ ] **Шаг 1. Тесты.** Создать `Tests/Editor/ReactionTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AIKit.Tests
{
    /// <summary>
    /// Reactions on a real agent: a node outside the Brain that takes the agent the moment its event happens (health
    /// below a line, somebody walked into a zone), runs its Do chain and hands the choice back to the Brain — never in
    /// the middle of a blow, never over another reaction.
    /// </summary>
    public sealed class ReactionTests
    {
        private readonly List<Object> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in _created)
                Object.DestroyImmediate(created);
            _created.Clear();
            GraphRig.DestroyAll();
        }

        [Test]
        public void Health_TryPercent_ReadsTheHealthOfTheThingOrItsParent()
        {
            GameObject body = NewObject("Body");
            body.AddComponent<TestHealth>().Set(3f, 10f);
            GameObject hand = NewObject("Hand");
            hand.transform.SetParent(body.transform);

            Assert.IsTrue(Health.TryPercent(hand.transform, out float percent));
            Assert.AreEqual(30f, percent, 1e-4f);
        }

        [Test]
        public void Health_TryPercent_NoHealthOrNoMax_IsUnknown()
        {
            Assert.IsFalse(Health.TryPercent(NewObject("Rock").transform, out _));
            GameObject broken = NewObject("Broken");
            broken.AddComponent<TestHealth>().Set(3f, 0f);
            Assert.IsFalse(Health.TryPercent(broken.transform, out _));
            Assert.IsFalse(Health.TryPercent(null, out _));
        }

        [Test]
        public void AgentRoster_AlliesNear_SameFactionWithinTheRadius_NotSelf()
        {
            var world = new AIWorld();
            var me = new GraphRig(world: world);
            var near = new GraphRig(world: world);
            var far = new GraphRig(world: world);
            var stranger = new GraphRig(world: world);
            near.Agent.transform.position = new Vector3(3f, 0f, 0f);
            far.Agent.transform.position = new Vector3(30f, 0f, 0f);
            stranger.Agent.transform.position = new Vector3(2f, 0f, 0f);
            var enemy = ScriptableObject.CreateInstance<PerceptionProfile>();
            _created.Add(enemy);
            enemy.Faction = 2;
            stranger.GivePerception(enemy);

            var allies = new List<AICharacter>();
            world.Roster.AlliesNear(me.Agent, Vector3.zero, 10f, allies);

            CollectionAssert.AreEquivalent(new[] { near.Agent }, allies);
        }

        internal GameObject NewObject(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            _created.Add(go);
            return go;
        }
    }

    /// <summary>Health for the tests: set by hand.</summary>
    internal sealed class TestHealth : MonoBehaviour, IHealth
    {
        public float Current { get; set; } = 10f;
        public float Max { get; set; } = 10f;

        public TestHealth Set(float current, float max)
        {
            Current = current;
            Max = max;
            return this;
        }
    }
}
```

  Проверить по `GraphRig.GivePerception` и `PerceptionProfile`, что профиль — `ScriptableObject` с полем `Faction`
  (`Runtime/Core/Perception/PerceptionProfile.cs:64`); если профиль — не `ScriptableObject`, создать его так, как
  создают в `Tests/Editor/PerceptionTests.cs`.

- [ ] **Шаг 2. Компиляция падает** — `compile-chain.sh`: нет `Health`, `AlliesNear`.

- [ ] **Шаг 3. `IHealth.cs`:**

```csharp
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// How alive a thing is: a component of the game on a character or a target. The module only reads it — the
    /// reactions to health (My / Target / Ally Health Low) find it on the object or its parents.
    /// </summary>
    public interface IHealth
    {
        float Current { get; }

        float Max { get; }
    }

    public static class Health
    {
        /// <summary>
        /// The thing's health in percent of its Max (0 when dead or below); false — it has no IHealth (on itself or a
        /// parent, active or not) or its Max is not above zero.
        /// </summary>
        public static bool TryPercent(Transform thing, out float percent)
        {
            percent = 0f;
            if (thing == null)
                return false;

            IHealth health = thing.GetComponentInParent<IHealth>(true);
            if (health == null || health.Max <= 0f)
                return false;

            percent = Mathf.Max(0f, health.Current) / health.Max * 100f;
            return true;
        }
    }
}
```

- [ ] **Шаг 4. `AgentRoster.AlliesNear`** — после `AllyAhead`:

```csharp
        /// <summary>
        /// The members of the agent's faction within radius of a point, the agent itself left out (handbook §21.4: allies
        /// are a roster query, an agent never scans the scene). The list is cleared first; nothing is allocated.
        /// </summary>
        public void AlliesNear(AICharacter self, Vector3 at, float radius, List<AICharacter> into)
        {
            into.Clear();
            if (self == null)
                return;

            int faction = ((ISignalListener)self).Faction;
            float most = radius * radius;
            for (int i = 0; i < _members.Count; i++)
            {
                AICharacter other = _members[i];
                if (other == null || other == self || other.Context == null)
                    continue;

                if (((ISignalListener)other).Faction != faction)
                    continue;

                if ((other.transform.position - at).sqrMagnitude <= most)
                    into.Add(other);
            }
        }
```

- [ ] **Шаг 5. Тесты проходят** — `run.ps1 -Filter ReactionTests -Name rx`: 3 passed.

---

### Задача 2: реакция — основа и `My Health Low`

**Файлы:** создать `Runtime/Core/Nodes/Reactions/ReactionTask.cs`, `Runtime/Core/Nodes/Reactions/HealthReactions.cs`;
тест — `ReactionTests.cs`.

**Даёт:** `ReactionTask` (`Cooldown`, `ReactionTime`, `SPREAD`, `bool Watch(AgentContext)`, `void Fired(AgentContext)`,
`string StatusOf(AgentContext)`, `virtual string MissingWire`), `ReactionTask<TMemory>`, `ReactionMemory`,
`HealthMemory`, `MyHealthLowReaction` (`Below`).

- [ ] **Шаг 1. Тесты** — в `ReactionTests` (поле `_rig` и помощники ниже — общие для задач 2–5):

```csharp
        private const float STEP = 0.1f;
        private GraphRig _rig;

        private GraphRig Rig()
        {
            _rig = new GraphRig(trace: false) { ThinkInterval = 0f };
            _rig.Context.ExplainsDecisions = true;
            return _rig;
        }

        private TestHealth MyHealth(float current) => _rig.Agent.gameObject.AddComponent<TestHealth>().Set(current, 10f);

        // One think's look of the reaction, the clock moved on by a step first
        private bool WatchAfter(ReactionTask reaction, float seconds = STEP)
        {
            _rig.Step(seconds);
            return reaction.Watch(_rig.Context);
        }

        [Test]
        public void MyHealthLow_FiresTheMomentHealthGoesBelow_NotWhileItStaysThere()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            var reaction = new MyHealthLowReaction { Below = 30f, ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction), "Full health: nothing happened");
            health.Current = 2f;
            Assert.IsTrue(WatchAfter(reaction), "Health went below 30%: the reaction is due");
            reaction.Fired(_rig.Context);
            Assert.IsFalse(WatchAfter(reaction), "Still low: no new event");
            health.Current = 9f;
            Assert.IsFalse(WatchAfter(reaction));
            health.Current = 1f;
            Assert.IsTrue(WatchAfter(reaction), "Up and down again: a new event");
        }

        [Test]
        public void Reaction_Cooldown_AnEventSoonerIsLost()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            var reaction = new MyHealthLowReaction { Below = 30f, ReactionTime = 0f, Cooldown = 1f };
            WatchAfter(reaction);
            health.Current = 2f;
            Assert.IsTrue(WatchAfter(reaction));
            reaction.Fired(_rig.Context);

            health.Current = 9f;
            WatchAfter(reaction);
            health.Current = 1f;
            Assert.IsFalse(WatchAfter(reaction), "Within its cooldown the reaction does not fire");
            StringAssert.StartsWith("rests", reaction.StatusOf(_rig.Context));
        }

        [Test]
        public void Reaction_ReactionTime_DueOnlyAfterTheDelay()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            var reaction = new MyHealthLowReaction { Below = 30f, ReactionTime = 0.3f };
            WatchAfter(reaction);
            health.Current = 2f;

            Assert.IsFalse(WatchAfter(reaction), "Noticed — but a reaction takes time (handbook §19.2)");
            float waited = 0f;
            while (!WatchAfter(reaction) && waited < 1f)
                waited += STEP;
            Assert.That(waited, Is.InRange(0.3f - ReactionTask.SPREAD - STEP, 0.3f + ReactionTask.SPREAD + STEP));
        }

        [Test]
        public void MyHealthLow_NoHealth_NeverFires_AndSaysWhy()
        {
            Rig();
            var reaction = new MyHealthLowReaction { ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction));
            StringAssert.StartsWith("no health on", reaction.StatusOf(_rig.Context));
        }
```

- [ ] **Шаг 2. Компиляция падает** — нет `MyHealthLowReaction`, `ReactionTask`.

- [ ] **Шаг 3. `ReactionTask.cs`:**

```csharp
using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>What a reaction remembers for one agent; a reaction of its own kind adds its fields to a subclass.</summary>
    public class ReactionMemory
    {
        /// <summary>An event was noticed and waits to be taken (the reaction time, a blow, another reaction).</summary>
        public bool Pending;

        public float DueAt;

        /// <summary>Before this the reaction does not fire again (its cooldown).</summary>
        public float ReadyAt = float.NegativeInfinity;

        /// <summary>The object of the event noticed in this look (an ally, who came in); null — none.</summary>
        public Transform Found;

        /// <summary>The object of the event that waits to be taken.</summary>
        public Transform Due;

        /// <summary>What the canvas shows in Play; written only while somebody looks (ExplainsDecisions).</summary>
        public string Status;
    }

    /// <summary>
    /// A reaction: a node outside the Brain that takes the agent the moment its event happens — on the change, not for
    /// as long as it holds (handbook §3.2: reflexes first; §20: "hurt → a reaction over everything"; §20б.4). The graph
    /// looks at every reaction once per think (Watch); one that is due takes the agent — never in the middle of a blow
    /// or an ability (§18.2), never over another reaction — its Do chain runs, and when the chain ends the Brain chooses
    /// again. A reaction is never selected by the tree (the start of the graph, "select again from the root").
    /// </summary>
    [Serializable]
    public abstract class ReactionTask : AgentTask
    {
        /// <summary>The reaction time is ReactionTime ± this, at random (handbook §19.2: 0.1–0.35 s).</summary>
        public const float SPREAD = 0.1f;

        /// <summary>Seconds after it fired when it does not fire again; an event in that time is not taken.</summary>
        [Min(0f)] public float Cooldown;

        /// <summary>Seconds from the event to taking the agent (± SPREAD at random); 0 — at once.</summary>
        [Min(0f)] public float ReactionTime = 0.2f;

        /// <summary>Looks once per think: true — an event waits and its time has come (the graph takes it now if it may).</summary>
        public abstract bool Watch(AgentContext context);

        /// <summary>The graph took the agent for this reaction: its cooldown starts, its object goes to its variable.</summary>
        public abstract void Fired(AgentContext context);

        /// <summary>What the reaction sees now, in plain words, for the canvas in Play (null — nothing to say).</summary>
        public abstract string StatusOf(AgentContext context);

        /// <summary>The pin the reaction cannot work without and that has no wire (null — none): a problem of the graph.</summary>
        public virtual string MissingWire => null;

        protected override TaskStatus OnTick(AgentContext context, float dt) => TaskStatus.Running;
    }

    /// <summary>A reaction with its own memory: its event is noticed by Notice, the rest — delay, cooldown — is here.</summary>
    [Serializable]
    public abstract class ReactionTask<TMemory> : ReactionTask where TMemory : ReactionMemory, new()
    {
        /// <summary>
        /// One look: true — the event happened now (memory.Found — its object). free — the reaction can take an event
        /// now (nothing waits, no cooldown): a reaction with a queue of events (allies) takes one only then. explain —
        /// write memory.Status.
        /// </summary>
        protected abstract bool Notice(AgentContext context, TMemory memory, bool free, bool explain);

        /// <summary>The object of the event taken: a reaction with an Object pin writes it to its variable.</summary>
        protected virtual void Deliver(AgentContext context, Transform found)
        {
        }

        public override bool Watch(AgentContext context)
        {
            if (context == null)
                return false;

            TMemory memory = Memory<TMemory>(context);
            float now = context.LocalTime;
            bool explain = context.ExplainsDecisions;
            bool free = !memory.Pending && now >= memory.ReadyAt;
            memory.Found = null;
            bool happened = Notice(context, memory, free, explain);
            if (happened && free)
            {
                memory.Pending = true;
                memory.Due = memory.Found;
                memory.DueAt = now + Delay(context);
            }

            if (explain && memory.Pending)
                memory.Status = now < memory.DueAt ? "reacting…" : "waits for its turn";
            else if (explain && now < memory.ReadyAt)
                memory.Status = $"rests {memory.ReadyAt - now:0.0} s";

            return memory.Pending && now >= memory.DueAt;
        }

        public override void Fired(AgentContext context)
        {
            if (context == null)
                return;

            TMemory memory = Memory<TMemory>(context);
            memory.Pending = false;
            memory.ReadyAt = context.LocalTime + Cooldown;
            Deliver(context, memory.Due);
            memory.Due = null;
            if (context.ExplainsDecisions)
                memory.Status = "fired";
        }

        public override string StatusOf(AgentContext context) => context == null ? null : Memory<TMemory>(context).Status;

        private float Delay(AgentContext context) =>
            ReactionTime <= 0f ? 0f : Mathf.Max(0f, ReactionTime + ((float)context.NextRandom() * 2f - 1f) * SPREAD);
    }
}
```

- [ ] **Шаг 4. `HealthReactions.cs`** (пока только основа и `My Health Low`; задача 4 добавит ещё две):

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AIKit
{
    /// <summary>What a health reaction remembers: whose health it watched and whether it was below the line.</summary>
    public sealed class HealthMemory : ReactionMemory
    {
        public Transform Of;
        public bool Known;
        public bool WasBelow;
    }

    /// <summary>Health below a line: fires when it goes below (the first look counts as "it was above").</summary>
    [Serializable]
    public abstract class HealthReaction : ReactionTask<HealthMemory>
    {
        /// <summary>The line, in percent of the Max: fires when health goes below it.</summary>
        [Range(0f, 100f)] public float Below = 30f;

        protected bool Crossed(HealthMemory memory, Transform whose, bool explain)
        {
            if (whose != memory.Of)
            {
                memory.Of = whose;
                memory.Known = false;               // another object: its health was never seen
            }

            if (!Health.TryPercent(whose, out float percent))
            {
                memory.Known = false;
                if (explain)
                    memory.Status = whose == null ? "nobody to watch" : $"no health on {whose.name}";
                return false;
            }

            bool below = percent < Below;
            bool crossed = below && !(memory.Known && memory.WasBelow);
            memory.Known = true;
            memory.WasBelow = below;
            memory.Found = whose;
            if (explain)
                memory.Status = $"health {percent:0}%, fires below {Below:0}%";
            return crossed;
        }
    }

    /// <summary>My Health Low: the character's own health goes below the line.</summary>
    [Serializable]
    [AIKitNode("Reactions/My Health Low", "Task", "aikit.reaction.my-health-low", Simple = true, Endless = true)]
    public sealed class MyHealthLowReaction : HealthReaction
    {
        protected override bool Notice(AgentContext context, HealthMemory memory, bool free, bool explain) =>
            Crossed(memory, context.Agent != null ? context.Agent.transform : null, explain);
    }
}
```

- [ ] **Шаг 5. Тесты проходят** — `run.ps1 -Filter ReactionTests`: 7 passed. `EveryNodeTests` подхватит
  `My Health Low` сам — прогнать `-Filter EveryNodeTests`: всё зелёное.

---

### Задача 3: реакция в исполнении графа

**Файлы:** `Runtime/Core/Graph/AgentState.cs`, `Runtime/Core/Graph/BehaviorGraphInstance.cs`,
`Runtime/Core/Graph/Asset/GraphValidator.cs`; тест — `ReactionTests.cs`.

**Использует:** `ReactionTask.Watch / Fired / MissingWire`. **Даёт:** `AgentState.Reaction`,
`BehaviorGraphInstance.Reaction` (реакция, чья цепочка идёт; null — нет).

- [ ] **Шаг 1. Тесты** — граф: мозг с одним решением (`Patrol` → долгий `Wait`), реакция `My Health Low` → короткий
  `Wait` «Flee»:

```csharp
        private AgentState _root;
        private AgentState _brain;

        private void BrainWithPatrol()
        {
            _root = new AgentState("Root");
            _brain = State(_root, "Brain", new CombatBrainTask { Target = "Target" });
            AgentState patrol = State(_root, "Patrol", new PatrolReasoner { Priority = 1 });
            _brain.AddTransition(new Transition { Target = patrol });
            patrol.AddTransition(new Transition { Target = State(_root, "Patrol Block", new WaitTask(100f)) });
        }

        private AgentState React(string name, ReactionTask reaction, AgentState chain)
        {
            AgentState state = State(_root, name, reaction);
            if (chain != null)
                state.AddTransition(new Transition { Target = chain });       // its Do pin
            return state;
        }

        private static AgentState State(AgentState root, string name, AgentTask task)
        {
            var state = new AgentState(name);
            state.AddTask(task);
            root.AddChild(state);
            return state;
        }

        private void Run()
        {
            var graph = new BehaviorGraph(_root) { ReselectWhenComplete = false };
            graph.Variables.Add(new VariableDeclaration("Target", VariableType.Transform));
            graph.Variables.Add(new VariableDeclaration("Hurt Ally", VariableType.Transform));
            graph.Variables.Add(new VariableDeclaration("Zone", VariableType.Transform));
            graph.Variables.Add(new VariableDeclaration("Who", VariableType.Transform));
            graph.Link();
            graph.AssignIds();
            _rig.SetGraph(graph);
            _rig.Agent.Blackboard.Set("Target", _rig.Agent.transform);   // the Brain has something to think about
        }

        private bool Reaches(string state, float seconds = 2f) => _rig.StepUntil(() => _rig.StateName == state, seconds, STEP);

        [Test]
        public void Reaction_Fires_TakesTheAgentFromTheBrainsDecision_RunsItsChain_ThenTheBrainChoosesAgain()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            BrainWithPatrol();
            React("Hurt", new MyHealthLowReaction { ReactionTime = 0f }, State(_root, "Flee", new WaitTask(0.3f)));
            Run();
            Assert.IsTrue(Reaches("Patrol Block"));

            health.Current = 1f;

            Assert.IsTrue(Reaches("Flee"), "The reaction takes the agent over the Brain");
            Assert.IsNull(_rig.Instance.Decision, "No decision is in charge while the reaction runs");
            Assert.IsTrue(Reaches("Patrol Block"), "Its chain ended: the Brain chooses again");
            Assert.IsNull(_rig.Instance.Reaction);
        }

        [Test]
        public void Reaction_IsNeverSelectedByTheTree_EvenWhenItComesFirst()
        {
            Rig();
            MyHealth(10f);
            _root = new AgentState("Root");
            React("Hurt", new MyHealthLowReaction { ReactionTime = 0f }, null);
            _brain = State(_root, "Brain", new CombatBrainTask { Target = "Target" });
            AgentState patrol = State(_root, "Patrol", new PatrolReasoner { Priority = 1 });
            _brain.AddTransition(new Transition { Target = patrol });
            patrol.AddTransition(new Transition { Target = State(_root, "Patrol Block", new WaitTask(100f)) });
            Run();

            Assert.IsTrue(Reaches("Patrol Block"), "The graph starts at the Brain, not at the reaction made first");
        }

        [Test]
        public void Reaction_DuringABlow_WaitsForItsEnd()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            GameObject dummy = NewObject("Dummy");
            dummy.transform.position = new Vector3(0.5f, 0f, 0f);
            dummy.AddComponent<HitProbe>();
            _root = new AgentState("Root");
            _brain = State(_root, "Brain", new CombatBrainTask { Target = "Target" });
            AgentState fight = State(_root, "Patrol", new PatrolReasoner { Priority = 1 });
            _brain.AddTransition(new Transition { Target = fight });
            fight.AddTransition(new Transition
            {
                Target = State(_root, "Strike", new AttackTask { Target = "Who", Range = 100f, Windup = 0.5f, Recovery = 0.5f })
            });
            React("Hurt", new MyHealthLowReaction { ReactionTime = 0f }, State(_root, "Flee", new WaitTask(0.3f)));
            Run();
            _rig.Agent.Blackboard.Set("Who", dummy.transform);
            Assert.IsTrue(Reaches("Strike"));
            _rig.Step(STEP);                                    // the swing has started

            health.Current = 1f;
            _rig.Step(STEP, 2);

            Assert.AreEqual("Strike", _rig.StateName, "A blow that has started is not cut short (§18.2)");
            Assert.IsTrue(Reaches("Flee"), "Right after the blow the reaction takes the agent");
        }

        [Test]
        public void Reaction_WhileAnotherRuns_WaitsForItsChainToEnd()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            BrainWithPatrol();
            React("First", new MyHealthLowReaction { Below = 50f, ReactionTime = 0f }, State(_root, "First Block", new WaitTask(0.5f)));
            React("Second", new MyHealthLowReaction { Below = 30f, ReactionTime = 0f }, State(_root, "Second Block", new WaitTask(0.3f)));
            Run();
            Assert.IsTrue(Reaches("Patrol Block"));

            health.Current = 4f;                                // below 50%: the first
            Assert.IsTrue(Reaches("First Block"));
            health.Current = 1f;                                // below 30% now: the second waits
            _rig.Step(STEP);
            Assert.AreEqual("First Block", _rig.StateName, "A reaction is not cut short by another");

            Assert.IsTrue(Reaches("Second Block"), "The waiting reaction runs when the first chain ends");
        }

        [Test]
        public void Reaction_DoNotWired_TakesNothing()
        {
            Rig();
            TestHealth health = MyHealth(10f);
            BrainWithPatrol();
            React("Hurt", new MyHealthLowReaction { ReactionTime = 0f }, null);
            Run();
            Assert.IsTrue(Reaches("Patrol Block"));

            health.Current = 1f;
            _rig.Step(STEP, 5);

            Assert.AreEqual("Patrol Block", _rig.StateName);
        }
```

  `HitProbe` уже есть в `Tests/Editor/AbilityCardTests.cs:221` (internal, тот же namespace). Если
  `PatrolReasoner` не держится без цели в радиусе — см. `CombatReasoners.cs`: `Patrol` держится всегда.

- [ ] **Шаг 2. Компиляция падает** — нет `AgentState.Reaction`, `BehaviorGraphInstance.Reaction`.

- [ ] **Шаг 3. `AgentState.Reaction`** — рядом с `Reasoner`:

```csharp
        /// <summary>The reaction this state is (a node outside the Brain that takes the agent on its event); null — none.</summary>
        public ReactionTask Reaction
        {
            get
            {
                for (int i = 0; i < Tasks.Count; i++)
                {
                    if (Tasks[i] is ReactionTask reaction)
                        return reaction;
                }

                return null;
            }
        }
```

- [ ] **Шаг 4. Выбор по дереву без реакций.** В `BehaviorGraphInstance.SelectChild` и в цикле детей `TrySelect`
  пропускать реакцию (явный выбор `SelectFrom(reaction)` идёт через `TrySelect(target)` и не затронут):

```csharp
        private static bool SelectChild(AgentState state, AgentContext context, List<AgentState> path)
        {
            for (int i = 0; i < state.Children.Count; i++)
            {
                if (state.Children[i].Reaction != null)
                    continue;                       // a reaction is taken by its event only, never by the tree

                if (TrySelect(state.Children[i], context, path))
                    return true;
            }

            return false;
        }
```

  и в `TrySelect`:

```csharp
            for (int i = 0; i < state.Children.Count; i++)
            {
                if (state.Children[i].Reaction != null)
                    continue;                       // a reaction is taken by its event only, never by the tree

                if (TrySelect(state.Children[i], context, path))
                    return true;
            }
```

- [ ] **Шаг 5. Опрос реакций и конец цепочки.** Поля — к полям мозга (`_brain`, `_decision`):

```csharp
        // The reactions of the tree in its order (made once per root) and the one whose chain runs now
        private readonly List<AgentState> _reactions = new();
        private AgentState _reactionsOf;
        private AgentState _reaction;

        /// <summary>The reaction whose Do chain runs now (null — none: the Brain is in charge, or nobody).</summary>
        public AgentState Reaction => _reaction;
```

  `ThinkCore` — три места:

```csharp
            _clock = context != null ? context.LocalTime : _clock;
            if (TryFire(_graph.GlobalTransitions, Current, context, false))
            {
                _reaction = null;                   // a reflex of the graph takes the agent from a reaction too
                Follow(context);
                return;
            }

            if (WatchReactions(context))
            {
                Follow(context);
                return;
            }

            WriteBrainFacts(context);
            RunTicks(context);

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (TryFire(_active[i].Transitions, _active[i], context, true))
                {
                    Follow(context);
                    return;
                }
            }

            // A reaction's chain runs: the Brain does not take the agent back until it ends
            if (_reaction != null)
            {
                if (EndReaction(context))
                    Follow(context);
                return;
            }

            if (Supervise(context))
            ...
```

  `Follow` — решение и реакция проходят свой `Do` одинаково:

```csharp
                if (node.Reasoner != null || node.Reaction != null)
                {
                    if (!TryFire(node.Transitions, node, context, true))
                        return;                     // a decision with no chain: it holds the agent

                    continue;
                }
```

  Новые методы — после `Supervise`:

```csharp
        // ---------- Reactions ----------

        /// <summary>
        /// Every reaction looks once per think, after the graph's reflexes and before the Brain (handbook §3.2). The
        /// first that is due — in the tree's order — takes the agent, unless a blow or an ability is under way (§18.2)
        /// or another reaction's chain runs: then it waits (it stays due). A reaction whose Do leads nowhere takes
        /// nothing: it only spends its event. All of them look every think, so none misses the moment of its event.
        /// </summary>
        private bool WatchReactions(AgentContext context)
        {
            List<AgentState> reactions = ReactionsUnder(Root);
            AgentState due = null;
            for (int i = 0; i < reactions.Count; i++)
            {
                if (reactions[i].Reaction.Watch(context) && due == null)
                    due = reactions[i];
            }

            if (due == null || _reaction != null || IsCommitted(context))
                return false;

            if (due.Transitions.Count == 0)
            {
                due.Reaction.Fired(context);
                return false;
            }

            AgentState previousLeaf = Current;
            if (!SelectFrom(due, context, TransitionScope.Self))
                return false;

            DropCharge(context);                    // no decision is in charge while the reaction runs
            due.Reaction.Fired(context);
            _reaction = due;
            Trace(context, previousLeaf, null);
            return true;
        }

        /// <summary>
        /// The reaction's chain has come to its end — its node is done and no arrow led on (a repeating block counts
        /// after its step): the Brain chooses again. False — the chain goes on.
        /// </summary>
        private bool EndReaction(AgentContext context)
        {
            if (Current != _reaction && !(Current.HasForegroundTasks && Current.TasksFinishedFor(context)))
                return false;

            _reaction = null;
            AgentState brain = BrainUnder(Root);
            if (brain != null)
                return TakeDecision(brain, null, context, hold: false);

            return SelectFrom(Root, context, TransitionScope.Branch);
        }

        private bool IsCommitted(AgentContext context)
        {
            for (int i = 0; i < _active.Count; i++)
            {
                if (_active[i].IsCommittedFor(context))
                    return true;
            }

            return false;
        }

        private List<AgentState> ReactionsUnder(AgentState root)
        {
            if (_reactionsOf != root)
            {
                _reactions.Clear();
                CollectReactions(root);
                _reactionsOf = root;
            }

            return _reactions;
        }

        private void CollectReactions(AgentState state)
        {
            if (state == null)
                return;

            if (state.Reaction != null)
                _reactions.Add(state);

            for (int i = 0; i < state.Children.Count; i++)
                CollectReactions(state.Children[i]);
        }

        private static AgentState BrainUnder(AgentState state)
        {
            if (state == null)
                return null;

            if (state.IsBrain)
                return state;

            for (int i = 0; i < state.Children.Count; i++)
            {
                AgentState found = BrainUnder(state.Children[i]);
                if (found != null)
                    return found;
            }

            return null;
        }
```

  Сброс `_reaction = null;` — в `Stop` (после `_active.Clear()`) и в `EnterState` (перед `DropCharge(context)`).

- [ ] **Шаг 6. Валидатор.** В `GraphValidator`: строка про `IsShadowed` —
  `if (state.Reasoner == null && state.Reaction == null && IsShadowed(state, targeted))`; рядом с проверкой мозга:

```csharp
                if (state.Reaction?.MissingWire is { } pin)
                    issues.Add(new GraphIssue(GraphIssueCode.UnwiredPin, true, state.Id, "aikit.state",
                        $"'{state.DisplayName}' has nothing wired into {pin}: it never fires"));
```

- [ ] **Шаг 7. Тесты проходят** — `-Filter ReactionTests`: 12 passed; `-Filter BrainDecisionTests` и
  `-Filter GraphSemanticsTests`: без новых падений.

---

### Задача 4: `Target Health Low` и `Ally Health Low`

**Файлы:** `Runtime/Core/Nodes/Reactions/HealthReactions.cs`; тест — `ReactionTests.cs`.

**Использует:** `HealthReaction.Crossed`, `AgentRoster.AlliesNear`. **Даёт:** `TargetHealthLowReaction` (`Target`),
`AllyHealthLowReaction` (`Radius`, `StoreIn`), `AllyMemory`.

- [ ] **Шаг 1. Тесты:**

```csharp
        [Test]
        public void TargetHealthLow_WatchesTheObjectWiredIn()
        {
            Rig();
            GameObject victim = NewObject("Victim");
            TestHealth health = victim.AddComponent<TestHealth>().Set(10f, 10f);
            _rig.Agent.Blackboard.Set("Target", victim.transform);
            var reaction = new TargetHealthLowReaction { Target = "Target", ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction));
            health.Current = 2f;
            Assert.IsTrue(WatchAfter(reaction));
        }

        [Test]
        public void TargetHealthLow_NoWire_NeverFires_AndIsAProblem()
        {
            Rig();
            var reaction = new TargetHealthLowReaction { ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction));
            Assert.AreEqual("Target", reaction.MissingWire);
        }

        [Test]
        public void AllyHealthLow_AnAllyGoesBelow_FiresAndWritesTheAlly_NotForStrangers()
        {
            var world = new AIWorld();
            _rig = new GraphRig(trace: false, world: world) { ThinkInterval = 0f };
            var ally = new GraphRig(world: world);
            var stranger = new GraphRig(world: world);
            ally.Agent.transform.position = new Vector3(3f, 0f, 0f);
            stranger.Agent.transform.position = new Vector3(2f, 0f, 0f);
            var enemy = ScriptableObject.CreateInstance<PerceptionProfile>();
            _created.Add(enemy);
            enemy.Faction = 2;
            stranger.GivePerception(enemy);
            TestHealth allyHealth = ally.Agent.gameObject.AddComponent<TestHealth>().Set(10f, 10f);
            TestHealth strangerHealth = stranger.Agent.gameObject.AddComponent<TestHealth>().Set(10f, 10f);
            var reaction = new AllyHealthLowReaction { Radius = 10f, StoreIn = "Hurt Ally", ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction));
            strangerHealth.Current = 1f;
            Assert.IsFalse(WatchAfter(reaction), "Another faction is no ally");
            allyHealth.Current = 1f;
            Assert.IsTrue(WatchAfter(reaction));
            reaction.Fired(_rig.Context);

            Assert.AreEqual(ally.Agent.transform, _rig.Agent.Blackboard.Get<Transform>("Hurt Ally"),
                "The hurt ally goes to the variable wired to Object");
        }

        [Test]
        public void AllyHealthLow_TwoAlliesAtOnce_TheNearerFirst_TheOtherNext()
        {
            var world = new AIWorld();
            _rig = new GraphRig(trace: false, world: world) { ThinkInterval = 0f };
            var near = new GraphRig(world: world);
            var farther = new GraphRig(world: world);
            near.Agent.transform.position = new Vector3(2f, 0f, 0f);
            farther.Agent.transform.position = new Vector3(6f, 0f, 0f);
            TestHealth nearHealth = near.Agent.gameObject.AddComponent<TestHealth>().Set(10f, 10f);
            TestHealth fartherHealth = farther.Agent.gameObject.AddComponent<TestHealth>().Set(10f, 10f);
            var reaction = new AllyHealthLowReaction { Radius = 10f, StoreIn = "Hurt Ally", ReactionTime = 0f };
            WatchAfter(reaction);

            nearHealth.Current = 1f;
            fartherHealth.Current = 1f;
            Assert.IsTrue(WatchAfter(reaction));
            reaction.Fired(_rig.Context);
            Assert.AreEqual(near.Agent.transform, _rig.Agent.Blackboard.Get<Transform>("Hurt Ally"));
            Assert.IsTrue(WatchAfter(reaction), "The other hurt ally waited its turn");
            reaction.Fired(_rig.Context);
            Assert.AreEqual(farther.Agent.transform, _rig.Agent.Blackboard.Get<Transform>("Hurt Ally"));
        }
```

  Переменная `Hurt Ally` на доске агента без графа: если `Blackboard.Set` требует объявления — объявить в начале
  теста так, как это делает `GraphRig` / `VariableDeclaration.DeclareOn` (`Runtime/Core/Blackboard/VariableDeclaration.cs`).

- [ ] **Шаг 2. Компиляция падает.**

- [ ] **Шаг 3. Код** — в `HealthReactions.cs`:

```csharp
    /// <summary>Target Health Low: the health of the object wired into Target goes below the line.</summary>
    [Serializable]
    [AIKitNode("Reactions/Target Health Low", "Task", "aikit.reaction.target-health-low", Simple = true, Endless = true)]
    public sealed class TargetHealthLowReaction : HealthReaction
    {
        /// <summary>The object whose health is watched: only by a wire (no wire — the reaction never fires).</summary>
        [VariableName(VariableType.Transform)] public string Target = "";

        public override string MissingWire => string.IsNullOrEmpty(Target) ? "Target" : null;

        protected override bool Notice(AgentContext context, HealthMemory memory, bool free, bool explain)
        {
            if (string.IsNullOrEmpty(Target))
            {
                if (explain)
                    memory.Status = "no Target wired in";
                return false;
            }

            return Crossed(memory, context.Blackboard.Get<Transform>(Target), explain);
        }
    }

    /// <summary>What Ally Health Low remembers: the allies below the line, and those whose event waits its turn.</summary>
    public sealed class AllyMemory : ReactionMemory
    {
        public readonly HashSet<AICharacter> Low = new();
        public readonly List<AICharacter> Waiting = new();
    }

    /// <summary>
    /// Ally Health Low: an ally (the same faction, from the roster) within Radius goes below the line — once per
    /// ally. Several at once: the nearest first, the others wait their turn. The ally goes to the variable wired to
    /// the Object pin, at the moment the reaction takes the agent.
    /// </summary>
    [Serializable]
    [AIKitNode("Reactions/Ally Health Low", "Task", "aikit.reaction.ally-health-low", Simple = true, Endless = true)]
    public sealed class AllyHealthLowReaction : ReactionTask<AllyMemory>
    {
        [Range(0f, 100f)] public float Below = 30f;

        [Min(0f)] public float Radius = 10f;

        /// <summary>The variable the hurt ally is written to (the Object pin); empty — nowhere.</summary>
        [VariableName(VariableType.Transform)] public string StoreIn = "";

        // One look at a time (the main thread)
        private static readonly List<AICharacter> Near = new();

        protected override bool Notice(AgentContext context, AllyMemory memory, bool free, bool explain)
        {
            AgentRoster roster = context.Roster;
            if (roster == null || context.Agent == null)
            {
                if (explain)
                    memory.Status = "no world: no allies known";
                return false;
            }

            Vector3 at = context.Agent.transform.position;
            roster.AlliesNear(context.Agent, at, Radius, Near);
            for (int i = 0; i < Near.Count; i++)
            {
                AICharacter ally = Near[i];
                if (!Health.TryPercent(ally.transform, out float percent))
                    continue;

                if (percent < Below)
                {
                    if (memory.Low.Add(ally))
                        memory.Waiting.Add(ally);
                }
                else
                {
                    memory.Low.Remove(ally);
                    memory.Waiting.Remove(ally);
                }
            }

            for (int i = memory.Waiting.Count - 1; i >= 0; i--)
            {
                if (memory.Waiting[i] == null || !Near.Contains(memory.Waiting[i]))
                    memory.Waiting.RemoveAt(i);     // gone or out of the radius: no longer this reaction's event
            }

            if (explain)
                memory.Status = memory.Waiting.Count > 0
                    ? $"{memory.Waiting.Count} hurt ally near"
                    : $"no ally below {Below:0}% within {Radius:0} m";

            if (!free || memory.Waiting.Count == 0)
                return false;

            int nearest = 0;
            for (int i = 1; i < memory.Waiting.Count; i++)
            {
                if ((memory.Waiting[i].transform.position - at).sqrMagnitude <
                    (memory.Waiting[nearest].transform.position - at).sqrMagnitude)
                    nearest = i;
            }

            memory.Found = memory.Waiting[nearest].transform;
            memory.Waiting.RemoveAt(nearest);
            return true;
        }

        protected override void Deliver(AgentContext context, Transform found)
        {
            if (!string.IsNullOrEmpty(StoreIn))
                context.Blackboard.Set(StoreIn, found);
        }
    }
```

  `context.Roster` — `AgentContext.cs:301`; `Blackboard.Get<Transform>` / `Set` — как в
  `GraphViewCanvas.HighlightSensors` и `BrainDecisionTests.Run`.

- [ ] **Шаг 4. Тесты проходят** — `-Filter ReactionTests`: 16 passed; `-Filter EveryNodeTests` зелёный.

---

### Задача 5: `Someone Enters Zone`

**Файлы:** создать `Runtime/Core/Perception/AIZoneListener.cs`, `Runtime/Core/Nodes/Reactions/ZoneReaction.cs`;
тест — `ReactionTests.cs`.

**Даёт:** `AIZoneListener.On(Transform) : AIZoneListener`, `.Last`, `.HasTrigger`, `internal void Admit(Transform)`,
`.EnteredAfter(int after, string tag, out int number) : Transform`; `SomeoneEntersZoneReaction` (`Zone`, `Tag`, `StoreIn`).

- [ ] **Шаг 1. Тесты:**

```csharp
        [Test]
        public void SomeoneEntersZone_AnObjectWithTheTagComesIn_Fires_AndWritesWho()
        {
            Rig();
            GameObject zone = NewObject("Zone");
            zone.AddComponent<BoxCollider>().isTrigger = true;
            GameObject player = NewObject("Player");
            player.tag = "Player";
            GameObject crate = NewObject("Crate");
            _rig.Agent.Blackboard.Set("Zone", zone.transform);
            var reaction = new SomeoneEntersZoneReaction { Zone = "Zone", Tag = "Player", StoreIn = "Who", ReactionTime = 0f };

            Assert.IsFalse(WatchAfter(reaction), "Nobody came in");
            AIZoneListener listener = zone.GetComponent<AIZoneListener>();
            Assert.IsNotNull(listener, "The reaction puts its listener on the zone by itself");

            listener.Admit(crate.transform);
            Assert.IsFalse(WatchAfter(reaction), "A crate is not who the reaction waits for");
            listener.Admit(player.transform);
            Assert.IsTrue(WatchAfter(reaction));
            reaction.Fired(_rig.Context);
            Assert.AreEqual(player.transform, _rig.Agent.Blackboard.Get<Transform>("Who"));
        }

        [Test]
        public void SomeoneEntersZone_NoTriggerCollider_SaysSo_NoWire_IsAProblem()
        {
            Rig();
            GameObject zone = NewObject("Zone");
            _rig.Agent.Blackboard.Set("Zone", zone.transform);
            var reaction = new SomeoneEntersZoneReaction { Zone = "Zone", ReactionTime = 0f };

            WatchAfter(reaction);
            Assert.AreEqual("Zone has no trigger collider", reaction.StatusOf(_rig.Context));
            Assert.AreEqual("Zone", new SomeoneEntersZoneReaction().MissingWire);
        }
```

  Тег `Player` встроенный. Переменные `Zone`, `Who` на доске — как в задаче 4 (объявить, если нужно).

- [ ] **Шаг 2. Компиляция падает.**

- [ ] **Шаг 3. `AIZoneListener.cs`:**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace AIKit
{
    /// <summary>
    /// Who came into a trigger collider: put on the zone by the Someone Enters Zone reaction the first time it looks
    /// (the author only needs a collider with Is Trigger). Events of the physics, not a scan of the scene (AIKit §1.4:
    /// a task does not scan the world). Keeps the last entries, each with a running number.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class AIZoneListener : MonoBehaviour
    {
        private const int KEPT = 32;

        private static readonly List<Collider> Colliders = new();
        private static readonly List<Collider2D> Colliders2D = new();

        private readonly List<(Transform Who, int Number)> _entries = new();

        /// <summary>The number of the last entry (0 — nobody came in yet).</summary>
        public int Last { get; private set; }

        /// <summary>The zone's listener, put on it if it has none; null — no zone.</summary>
        public static AIZoneListener On(Transform zone)
        {
            if (zone == null)
                return null;

            if (!zone.TryGetComponent(out AIZoneListener listener))
                listener = zone.gameObject.AddComponent<AIZoneListener>();
            return listener;
        }

        /// <summary>The zone has a trigger collider (3D or 2D): without one nobody is ever seen coming in.</summary>
        public bool HasTrigger
        {
            get
            {
                GetComponents(Colliders);
                foreach (Collider found in Colliders)
                {
                    if (found.isTrigger)
                        return true;
                }

                GetComponents(Colliders2D);
                foreach (Collider2D found in Colliders2D)
                {
                    if (found.isTrigger)
                        return true;
                }

                return false;
            }
        }

        /// <summary>The first entry after the given number of an object with the tag (number — its number); null — none.</summary>
        public Transform EnteredAfter(int after, string tag, out int number)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                (Transform who, int at) = _entries[i];
                if (at <= after || who == null || !who.CompareTag(tag))
                    continue;

                number = at;
                return who;
            }

            number = Last;
            return null;
        }

        internal void Admit(Transform who)
        {
            if (who == null)
                return;

            Last++;
            _entries.Add((who, Last));
            if (_entries.Count > KEPT)
                _entries.RemoveAt(0);
        }

        // The body that came in: its rigidbody's object when it has one (one entry per body, not per collider)
        private void OnTriggerEnter(Collider other) =>
            Admit(other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform);

        private void OnTriggerEnter2D(Collider2D other) =>
            Admit(other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform);
    }
}
```

- [ ] **Шаг 4. `ZoneReaction.cs`:**

```csharp
using System;
using UnityEngine;

namespace AIKit
{
    /// <summary>What Someone Enters Zone remembers: the zone's listener and the last entry it has seen.</summary>
    public sealed class ZoneMemory : ReactionMemory
    {
        public AIZoneListener Listener;
        public int Seen;
    }

    /// <summary>
    /// Someone Enters Zone: an object with the tag comes into the trigger collider of the object wired into Zone
    /// (handbook §25а: "let out when the player enters the zone"). Who came in goes to the variable wired to Object.
    /// Who came in while the reaction could not take an event (it waits, it rests) is not taken later.
    /// </summary>
    [Serializable]
    [AIKitNode("Reactions/Someone Enters Zone", "Task", "aikit.reaction.someone-enters-zone", Simple = true, Endless = true)]
    public sealed class SomeoneEntersZoneReaction : ReactionTask<ZoneMemory>
    {
        /// <summary>The object of the scene with a trigger collider: only by a wire.</summary>
        [VariableName(VariableType.Transform)] public string Zone = "";

        /// <summary>Who counts: a Unity tag (picked from the project's tags).</summary>
        [TagName] public string Tag = "Player";

        /// <summary>The variable who came in is written to (the Object pin); empty — nowhere.</summary>
        [VariableName(VariableType.Transform)] public string StoreIn = "";

        public override string MissingWire => string.IsNullOrEmpty(Zone) ? "Zone" : null;

        protected override bool Notice(AgentContext context, ZoneMemory memory, bool free, bool explain)
        {
            Transform zone = string.IsNullOrEmpty(Zone) ? null : context.Blackboard.Get<Transform>(Zone);
            if (zone == null)
            {
                if (explain)
                    memory.Status = string.IsNullOrEmpty(Zone) ? "no Zone wired in" : "Zone is empty";
                return false;
            }

            if (memory.Listener == null || memory.Listener.transform != zone)
            {
                memory.Listener = AIZoneListener.On(zone);
                memory.Seen = memory.Listener.Last;         // who came in before the reaction looked does not count
            }

            if (explain)
                memory.Status = memory.Listener.HasTrigger ? $"waits for {Tag}" : "Zone has no trigger collider";

            if (!free)
            {
                memory.Seen = memory.Listener.Last;
                return false;
            }

            Transform who = memory.Listener.EnteredAfter(memory.Seen, Tag, out int number);
            memory.Seen = number;
            if (who == null)
                return false;

            memory.Found = who;
            if (explain)
                memory.Status = $"{who.name} came in";
            return true;
        }

        protected override void Deliver(AgentContext context, Transform found)
        {
            if (!string.IsNullOrEmpty(StoreIn))
                context.Blackboard.Set(StoreIn, found);
        }
    }
}
```

  `EnteredAfter` при `who == null` отдаёт `number = Last` — записи без тега пропущены и больше не смотрятся.

- [ ] **Шаг 5. Тесты проходят** — `-Filter ReactionTests`: 18 passed; `-Filter EveryNodeTests` зелёный (если
  запуск на «пустом» агенте ругается на `AIZoneListener` без зоны — проверить, что пустой `Zone` выходит раньше).

---

### Задача 6: нода реакции на полотне

**Файлы:** `Editor/Graph/ValueFields.cs`, `Editor/Graph/GraphDocument.cs`, `Editor/Graph/GraphViewCanvas.cs`;
тест — создать `Tests/Editor/ReactionCanvasTests.cs`.

**Даёт:** `ValueFields.IsWriter(object, FieldInfo)`, `ValueFields.Writers(object)`; у `StateNode` — `WriterPorts`.

- [ ] **Шаг 1. Тесты:**

```csharp
using System.Linq;
using AIKit.Editor;
using NUnit.Framework;
using UnityEditor.Experimental.GraphView;
using UnityEngine;

namespace AIKit.Tests
{
    /// <summary>A reaction on the canvas: no In pin, a Do pin, an Object pin out for what it writes, wires visible.</summary>
    public sealed class ReactionCanvasTests
    {
        private BehaviorGraphAsset _asset;
        private GraphDocument _document;

        [SetUp]
        public void SetUp()
        {
            _asset = ScriptableObject.CreateInstance<BehaviorGraphAsset>();
            _document = new GraphDocument(_asset);
            _document.DeclareVariable("Hurt Ally", VariableType.Transform);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_asset);

        [Test]
        public void ValueFields_AReactionsStoreIn_IsWrittenNotRead()
        {
            var reaction = new AllyHealthLowReaction();

            Assert.IsFalse(ValueFields.Pins(reaction).Any(field => field.Name == "StoreIn"), "No input pin for what it writes");
            CollectionAssert.AreEqual(new[] { "StoreIn" }, ValueFields.Writers(reaction).Select(field => field.Name));
        }

        [Test]
        public void GraphDocument_AReactionWritingAVariable_GetsAVisibleWireToANodeOfIt()
        {
            AgentState state = _document.AddStateWithTask(null, "aikit.reaction.ally-health-low", Vector2.zero);
            ((AllyHealthLowReaction)state.Tasks[0]).StoreIn = "Hurt Ally";

            _document.Touch();

            Assert.IsNotNull(_document.WiredNode(state.Tasks[0], "Hurt Ally"),
                "A variable named in the node comes with a node of it, wired (no hidden variables)");
        }

        [Test]
        public void Canvas_AReactionNode_HasDoAndObject_AndNoIn()
        {
            _document.AddStateWithTask(null, "aikit.reaction.ally-health-low", Vector2.zero);
            var canvas = new GraphViewCanvas();
            canvas.Show(_document);

            Node node = canvas.nodes.ToList().First(found => found.title.Contains("Ally Health Low"));
            var ports = node.Query<Port>().ToList();
            Assert.IsTrue(ports.Any(port => port.portName == "Do" && port.direction == Direction.Output));
            Assert.IsTrue(ports.Any(port => port.portName == "Object" && port.direction == Direction.Output));
            Assert.IsFalse(ports.Any(port => port.portName == "In" && port.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None &&
                                             port.style.display != UnityEngine.UIElements.DisplayStyle.None),
                "Nothing leads into a reaction: it is taken by its event");
        }
    }
}
```

  `_document.Touch()` вызывает `EnsureVariableNodes` → `WireEveryReader` (проверить по `GraphDocument.cs:735`;
  если нет — вызвать `_document.EnsureVariableNodes()`). Если нода называется иначе, чем `Ally Health Low`, — взять
  имя из `state.DisplayName`.

- [ ] **Шаг 2. Тесты падают** (нет `ValueFields.Writers`).

- [ ] **Шаг 3. `ValueFields`:**

```csharp
        /// <summary>
        /// The field names a variable the element writes, not one it reads — a reaction's StoreIn (the Object pin
        /// out). The canvas draws it as an output pin wired into a node of the variable.
        /// </summary>
        public static bool IsWriter(object element, FieldInfo field) =>
            element is ReactionTask && field.Name == "StoreIn" && field.FieldType == typeof(string);

        /// <summary>The fields the element writes into (output pins), in their order.</summary>
        public static IEnumerable<FieldInfo> Writers(object element)
        {
            foreach (FieldInfo field in element.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (IsWriter(element, field))
                    yield return field;
            }
        }
```

  В `Pins` первой строкой цикла: `if (IsWriter(element, field)) continue;`.

- [ ] **Шаг 4. `GraphDocument.WireEveryReader`** — после цикла по `ValueFields.Pins(task)`:

```csharp
                    // What a reaction writes comes out by a wire too: a node of its variable to the right of it
                    foreach (System.Reflection.FieldInfo field in ValueFields.Writers(task))
                    {
                        string variable = ValueFields.VariableOf(task, field);
                        if (string.IsNullOrEmpty(variable) || WiredNode(task, variable) != null)
                            continue;

                        var node = new GraphVariableNode { Variable = variable, Position = PositionOf(state) + new Vector2(340f, 30f) };
                        node.Readers.Add(task.Id);
                        Asset.VariableNodes.Add(node);
                        changed = true;
                    }
```

  (`Readers` здесь — «к какой ноде переменной идёт провод этого поля», для писателя то же самое; удаление ноды
  переменной отвязывает поле через `Unwire` — реакция перестаёт писать, как и требует правило.)

- [ ] **Шаг 5. `StateNode`** (`GraphViewCanvas.cs`, класс `StateNode`):
  - поле: `public List<Port> WriterPorts { get; } = new();` (рядом с объявлением `DataPorts`, `CanvasNode` ~2704 —
    или в `StateNode`, если `DataPorts` там);
  - вход: `if (state.IsBrain || state.Reaction != null) In.style.display = DisplayStyle.None;`
  - после цикла входных пинов:

```csharp
                // What a reaction writes (the ally it saw, who came in): an Object pin out, wired into a node of the variable
                foreach (AgentTask task in state.Tasks)
                {
                    foreach (System.Reflection.FieldInfo field in ValueFields.Writers(task))
                    {
                        Port port = Add(Direction.Output, Port.Capacity.Single, typeof(Transform), "Object");
                        port.portColor = FillColor;
                        port.userData = new DataLink { Owner = task, Field = field };
                        port.tooltip = "The object of the event goes here, the moment the reaction takes the character: " +
                                       "wire it into a variable node, and the blocks of Do take it from that variable";
                        WriterPorts.Add(port);
                    }
                }
```

  - после `if (decision != null) BuildDecision(decision);` — `if (state.Reaction != null) BuildReaction();`, метод:

```csharp
            // A reaction: what it sees now (in Play), and Do — the blocks it runs when its event happens
            private void BuildReaction()
            {
                _verdict = new Label();
                _verdict.style.color = new Color(0.72f, 0.72f, 0.72f);
                _verdict.style.paddingLeft = 6;
                _verdict.style.whiteSpace = WhiteSpace.Normal;
                _verdict.style.display = DisplayStyle.None;
                extensionContainer.Add(_verdict);

                _do = Add(Direction.Output, Port.Capacity.Single, typeof(Transition), "Do");
                _do.userData = TransitionTrigger.Condition;
                _do.portColor = SuccessColor;
                _do.tooltip = "The ready blocks the character does when this happens, one after another — over the " +
                              "Brain, never in the middle of a blow. When the chain ends, the Brain chooses again";
                Out = _do;
            }
```

  - в цикле строк-стрелок условие пропуска:
    `if (decision != null && transition.Trigger == TransitionTrigger.Condition || state.IsBrain || state.Reaction != null && transition.Trigger == TransitionTrigger.Condition) continue;`
  - `RefreshLive`: `if (State.Reaction != null) RefreshReaction();` и метод:

```csharp
            // In Play: what the reaction sees now ("health 64%, fires below 30%", "rests 1.2 s"); lit while its chain runs
            private void RefreshReaction()
            {
                AgentContext live = LiveContext();
                AgentState running = Running(State);
                string text = live != null && running?.Reaction != null ? running.Reaction.StatusOf(live) : null;
                _verdict.text = text ?? "";
                _verdict.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
```

  Агент окна должен объяснять — `AgentContext.ExplainsDecisions` уже включается окном для агента, на которого оно
  смотрит (шаг 77); проверить, что включается и без мозга в графе.
  - `HoldsTheFlow`: добавить `ReactionTask` в список исключений (`task is CombatBrainTask or BranchTask or ReasonerTask or ReactionTask`) — у реакции нет `↻` и `On Tick`.
  - `TitleColor`: первой проверкой в цикле — `if (task is ReactionTask) return new Color(0.7f, 0.42f, 0.05f);`.

- [ ] **Шаг 6. Провода выхода `Object`** (`GraphViewCanvas.Show`, после цикла `node.DataPorts`):

```csharp
                foreach (Port port in node.WriterPorts)
                {
                    var link = (DataLink)port.userData;
                    string variable = ValueFields.VariableOf(link.Owner, link.Field);
                    GraphVariableNode into = string.IsNullOrEmpty(variable) ? null : document.WiredNode(link.Owner, variable);
                    if (into != null && _variables.TryGetValue(into, out VariableNodeView filled))
                        LinkWire(port, filled.In, link, link.Owner);
                }
```

  `Create(Edge)`, ветка `edge.input.node is VariableNodeView filled` — первой строкой в ней:

```csharp
                // A reaction's Object pin wired into a node of a variable: the reaction writes into that variable now
                if (edge.output.userData is DataLink written && ValueFields.IsWriter(written.Owner, written.Field))
                {
                    if (_document.TypeOfVariable(filled.Data.Variable) == VariableType.Transform)
                    {
                        _document.SetReader(filled.Data, (AgentNode)written.Owner);
                        _document.BindField(written.Owner, written.Field, filled.Data.Variable);
                    }
                    else
                    {
                        Show(_document);                // an object goes into an object variable only
                    }

                    return;
                }
```

  Удаление провода уже идёт через `Edge { userData: DataLink wire } → BindField(…, "")`. `MayConnect`: в начале,
  после получения `source` / `target`, — `if (target.State.Reaction != null) return false;` (в реакцию ничего не
  ведёт); в `WhyNot` — `if (input.node is StateNode { State: { Reaction: not null } }) return "Nothing leads into a reaction: it is taken by its event";`.

- [ ] **Шаг 7. Группа в списке нод** — в `Groups` после `Decisions`:

```csharp
            // Reactions: outside the Brain, they take the character the moment their event happens (step 79)
            ("Reactions", new[]
            {
                "aikit.reaction.my-health-low", "aikit.reaction.target-health-low", "aikit.reaction.ally-health-low",
                "aikit.reaction.someone-enters-zone"
            }),
```

  Пин `Do` реакции, отпущенный в пустоту, — `OfferFor` даёт обычные блоки (`source` не мозг и не ризонер) — так и
  надо; проверить, что решения (`Decisions`) в этом списке не предлагаются.

- [ ] **Шаг 8. Тесты проходят** — `-Filter ReactionCanvasTests`: 3 passed; `-Filter GraphDocumentTests`,
  `-Filter BlackboardUsageTests` — без новых падений.

---

### Задача 7: правый клик по пустому месту — окно поиска

**Файлы:** `Editor/Graph/GraphViewCanvas.cs`; тест — `ReactionCanvasTests.cs`.

**Даёт:** `public List<(string Path, string Id)> NodesForEmptyPlace()`; префикс `SENSOR = "sensor:"`.

- [ ] **Шаг 1. Тест:**

```csharp
        [Test]
        public void Canvas_EmptyPlaceList_HasEveryGroupOfThePinList_PlusSensorsAndReactions()
        {
            var canvas = new GraphViewCanvas();
            canvas.Show(_document);

            var items = canvas.NodesForEmptyPlace();

            Assert.IsTrue(items.Any(item => item.Path.StartsWith("Sensors/")), "Sensors are in the list");
            Assert.IsTrue(items.Any(item => item.Path == "Reactions/My Health Low"));
            Assert.IsTrue(items.Any(item => item.Path.StartsWith("Decisions/")));
            Assert.IsTrue(items.Any(item => item.Path.StartsWith("Movement/")));
        }
```

- [ ] **Шаг 2. Тест падает** — нет `NodesForEmptyPlace`.

- [ ] **Шаг 3. Код.** Константа рядом с `FLAG`: `private const string SENSOR = "sensor:";`. Метод рядом с
  `EverythingToAdd`:

```csharp
        /// <summary>
        /// What a right click on an empty place offers: the same list as a pin let go there and the space key — every
        /// group of nodes — plus the sensors (each goes into Detection).
        /// </summary>
        public List<(string Path, string Id)> NodesForEmptyPlace()
        {
            List<(string Path, string Id)> items = EverythingToAdd();
            foreach ((string path, string id) in ShapesToAdd())
                items.Add(("Sensors/" + path, SENSOR + id));
            return items;
        }

        private void OfferEverything(Vector2 screen, Vector2 at)
        {
            SearchWindow.Open(new SearchWindowContext(screen), NodeLibrary.Of("Add Node", NodesForEmptyPlace(), id =>
            {
                if (id.StartsWith(SENSOR))
                    _document.AddShape(id.Substring(SENSOR.Length), at);
                else
                    AddFromList(id, at);
            }));
        }
```

  `nodeCreationRequest` (пробел) — тоже через `OfferEverything(context.screenMousePosition, ToGraph(context.screenMousePosition))`.
  В `BuildContextualMenu` весь хвост после `if (evt.target is not GraphView) return;` заменить на:

```csharp
            // An empty place: the same searchable list as a pin let go there (step 79), not a drop-down menu
            Vector2 at = contentViewContainer.WorldToLocal(evt.mousePosition);
            EditorWindow window = EditorWindow.focusedWindow;
            Vector2 screen = (window != null ? window.position.position : Vector2.zero) + evt.mousePosition;
            schedule.Execute(() => OfferEverything(screen, at));
```

  Меню без пунктов Unity не показывает. Если `ShapesToAdd` отдаёт пути уже с группой — убрать лишний префикс.

- [ ] **Шаг 4. Тест проходит** — `-Filter ReactionCanvasTests`: 4 passed.

- [ ] **Шаг 5. Глазами (пользователь, после Ctrl+R):** правый клик по пустому месту — окно с поиском; правый клик
  по ноде — прежнее меню. Без пользователя не проверяется (headless-стенд правый клик не жмёт).

---

### Задача 8: стенд, документы, полный прогон

**Файлы:** `Projects/AIKitLab/Assets/Scripts/Runtime/LabHitTarget.cs`; `Assets/AI/Docs/AIKit_Flow.md`;
`Assets/AI/CLAUDE.md`.

- [ ] **Шаг 1. `LabHitTarget` — жизни:**

```csharp
    public sealed class LabHitTarget : MonoBehaviour, IHitReceiver, IHealth
    {
        ...
        [SerializeField, Min(0.1f)] private float _max = 10f;

        private float _current = float.NaN;

        public float Max => _max;

        /// <summary>Health left: a blow takes its damage, it never goes below zero (nobody dies in the lab).</summary>
        public float Current => float.IsNaN(_current) ? _max : _current;
```

  в `ReceiveHit` перед логом: `_current = Mathf.Max(0f, Current - hit.Damage);`, в лог — `(health: {Current:0.#}/{Max:0.#})`.

- [ ] **Шаг 2.** `compile-chain.sh` — ALL OK (сборка стенда тоже).

- [ ] **Шаг 3. Документы.** В шаг 79 `AIKit_Flow` — раздел «Что сделано» (классы, тесты, что глазами не проверено:
  правый клик, вид ноды реакции, статус в Play). В `Assets/AI/CLAUDE.md`, в список «Текущая работа», — запись шага 79
  (реакции поверх мозга, `IHealth`, `AIZoneListener`, правый клик — окно поиска; группа `Reactions` в `Groups`).

- [ ] **Шаг 4. Полный прогон** — `run.ps1 -Name rfull` (все `AIKit.Tests`) и
  `run.ps1 -Platform PlayMode -Assembly AIKitLab.Tests -Name rplay`: падений нет (число тестов модуля — 691 + новые).

- [ ] **Шаг 5. Сводка пользователю** (без коммита): что сделано, что проверено тестами, что смотреть глазами
  (Ctrl+R в редакторе — Auto Refresh выключен).

---

## Сверка плана со схемой (шаг 79)

| Требование схемы | Задача |
|---|---|
| реакция вне мозга, срабатывает на переходе, `Do`, возврат мозгу | 2, 3 |
| не посреди удара, вторая ждёт первую, `Do` без провода — ничего | 3 |
| `Cooldown`, `Reaction Time` ±0,1 | 2 |
| статус в Play | 2 (строки), 6 (показ) |
| 4 ноды, входы проводом, выходы `Object` | 2, 4, 5, 6 |
| `IHealth`, союзники из ростера, слушатель зоны | 1, 4, 5 |
| проблема при пустом входе | 3 (валидатор), 4, 5 (`MissingWire`) |
| правый клик — окно поиска, группы `Sensors`, `Reactions` | 6, 7 |
| стенд: `LabHitTarget` — `IHealth` | 8 |
| тесты на всё перечисленное | 1–7 |
