# AI Kit и ИИ проекта: справочник

Собрано 2026-11-24 по `game/develop` (`b47add295`). Всё сверено с кодом, а не только со старыми документами; где
старый документ расходится с кодом, это сказано прямо.

Задача пользователя: «Отдельно по AI Kit собери всю документацию, которая есть на данный момент: учебник, Atomic, то,
как сделано у нас, обзор стека технологий, который мы использовали для толпы, существующие документы, и отдельно то,
как это реализовано сейчас в нашем проекте».

> **Переход в работе.** План [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) — все монстры через AI Kit (агент,
> группа, толпа). Его ведёт команда `aikit-all`, ветка `claude/aikit-all`. Этот справочник описывает состояние
> **до** перехода; после влития шагов плана его нужно обновить (прежде всего части 1, 3, 4, 6).

## Исходные материалы

Всё лежит в репозитории, в [Docs/AI/Platformer](../Platformer/README.md), без правок:

- **учебник** — [AI_Handbook.md](../Platformer/AI_Handbook.md) (4314 строк);
- **большое исследование** — [Research_AI.md](../Platformer/Research_AI.md) и ещё шесть `Research_*`;
- спека, план, журнал шагов и все решения модуля (`AIKit*.md`), удалённые там разборы — в `Archive/`.

## Части

| # | Документ | Что внутри | Кому |
|---|---|---|---|
| 1 | [Учебник](01_Tutorial.md) | ИИ-персонаж на AI Kit шаг за шагом: граф, ноды, blackboard, сенсоры, utility, редактор, атомарный слой (`AIAgentInstaller`, значения сущности, `EntityActuator`); пример — мозг-граф для `Zombie.prefab` | тому, кто делает нового монстра |
| 2 | [Atomic для ИИ](02_Atomic.md) | агент = сущность, ключи и кодогенерация, значения, запросы и события, инсталлеры; как ИИ на Atomic сделан в учебном курсе и как у нас; ключи игры | тому, кто связывает ИИ с игрой |
| 3 | [Как сделано у нас](03_Architecture.md) | сборки и зависимости, ядро `AIKit`, адаптеры (`AIKit.Atomic`, NavMesh, Mecanim), редактор, тесты, `PORTING`; адаптеры игры `Features/AI` по файлам | тому, кто правит модуль |
| 4 | [Стек толпы](04_CrowdStack.md) | орда: Burst-задачи и раскладка данных, хэш, сетка и поле потока, VAT и инстансинг, виды, лазание и Overrun, змейка, всадники, выпуск из домов, числа; почему толпа не на AI Kit | тому, кто трогает орду |
| 5 | [Существующие документы](05_ExistingDocs.md) | каталог всех документов про ИИ с отметкой «актуален / частично / история / в работе» | всем |
| 6 | [Текущая реализация](06_CurrentState.md) | что работает сегодня: где AI Kit есть и где нет; таблица по каждому монстру (мозг, тело, файлы, сцена) | всем, в первую очередь |

## Коротко о сегодняшнем дне

```
                 ┌──────────────── AI Kit (Assets/Modules/AIKit) ────────────────┐
                 │  ядро AIKit (граф, доска, utility, восприятие) — чистый C#     │
                 │  AIKit.Atomic — агент и мир на сущностях                       │
                 └──────────────┬─────────────────────────────┬──────────────────┘
                                │ мир ИИ уровня               │ IAIAgent, INavigator, IAgentActuator
                                ▼                             ▼
   [LevelAI] (Chapter1_Arena / LevelAI.Ensure)  ──шаг──►  Zombie.prefab ×5 (ZombieChaseBehaviour, без графа)

   Без AI Kit:  орда зомби и тараканов (Game.Horde, Burst + VAT) · танки (TankAIBrain)
                паук, сколопендра (MonoBehaviour) · червь (корутина)
```

- Графов AI Kit в игре нет ни одного; граф водит только агента PlayMode-теста `AtomicAgentPlayModeTests`.
- AI Kit работает каркасом: мир ИИ уровня и шаг скелетного зомби.
- Орда — отдельная Burst-система; с AI Kit её связывает только общая сетка навигации `LevelNav`.

## Где что лежит

| Что | Путь |
|---|---|
| модуль AI Kit | `Assets/Modules/AIKit` (+ `README.md`, `PORTING.md`) |
| слой Atomic модуля | `Assets/Modules/AIKit/Adapters/Atomic` (сборка `AIKit.Atomic`, пространство имён `AIKit.Entities`) |
| адаптеры и мозги игры | `Assets/Game/Scripts/Features/AI` (сборка `Game.AIKit.Adapters`) |
| орда | `Assets/Game/Horde` (сборка `Game.Horde`), мост — `Features/AI/Horde` |
| тесты | `Assets/Modules/AIKit/Tests/*`, `Assets/Game/Tests/AI`, `Assets/Game/Horde/Tests` |
| планы и разборы | [AIKit_Atomic.md](../AIKit_Atomic.md), [AIKit_AllMonsters.md](../AIKit_AllMonsters.md), [Platformer/](../Platformer/README.md) |
| гайд по Atomic | [Docs/AtomicGuide](../../AtomicGuide/00-README.md) |
| учебный курс | `C:\Users\MY PC\Downloads\Extracted 2026-10-31` (вне репозитория) |
