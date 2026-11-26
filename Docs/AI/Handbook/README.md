# AI Kit и ИИ проекта: справочник

Собрано 2026-11-24 по `game/develop` (`b47add295`). Всё сверено с кодом, а не только со старыми документами; где
старый документ расходится с кодом, это сказано прямо.

Задача пользователя: «Отдельно по AI Kit собери всю документацию, которая есть на данный момент: учебник, Atomic, то,
как сделано у нас, обзор стека технологий, который мы использовали для толпы, существующие документы, и отдельно то,
как это реализовано сейчас в нашем проекте».

> **Переход в работе.** План [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) — все монстры через AI Kit (агент,
> группа, толпа). Его ведёт команда `aikit-all`, ветка `claude/aikit-all`. Этот справочник описывает состояние
> **до** перехода; после влития шагов плана его нужно обновить (прежде всего части 1, 3, 4, 6).

## Главный источник — учебник `AI_Handbook.md`

**[AI_Handbook.md](../Platformer/AI_Handbook.md) (учебник, «AI book») — самый основной источник документации и знаний
по ИИ в проекте. Всё сверяем с ним:** решения по AI Kit, новые ноды и монстров, правила, ревью кода ИИ, этот
справочник. Если наш документ или код расходится с учебником, это либо ошибка, либо осознанное отличие — и тогда оно
записано с причиной (как «тип врага — компонент и варианты префаба, а не ассет-архетип», учебник §32.1).

Как пользоваться: §0.3 «Указатель „мне нужно…“» ([строка 144](../Platformer/AI_Handbook.md#L144)) ведёт от задачи к
разделу; перед новым типом врага — чеклист §37.1 ([строка 3636](../Platformer/AI_Handbook.md#L3636)); перед ревью —
§37.3 ([3663](../Platformer/AI_Handbook.md#L3663)) и «Сорок грабель» §38 ([3677](../Platformer/AI_Handbook.md#L3677)).
Номер строки — «страница» учебника: ссылка `#L…` открывает файл на ней.

Остальное исходное лежит рядом, в [Docs/AI/Platformer](../Platformer/README.md), без правок:

- **большое исследование** — [Research_AI.md](../Platformer/Research_AI.md) и ещё шесть `Research_*` (из него учебник собран);
- спека, план, журнал шагов и все решения модуля (`AIKit*.md`), удалённые там разборы — в `Archive/`.

## Части

| # | Документ | Что внутри | Кому |
|---|---|---|---|
| 1 | [Пошаговое руководство](01_Tutorial.md) | ИИ-персонаж на AI Kit шаг за шагом: граф, ноды, blackboard, сенсоры, utility, редактор, атомарный слой (`AIAgentInstaller`, значения сущности, `EntityActuator`); пример — мозг-граф для `Zombie.prefab` | тому, кто делает нового монстра |
| 2 | [Atomic для ИИ](02_Atomic.md) | агент = сущность, ключи и кодогенерация, значения, запросы и события, инсталлеры; как ИИ на Atomic сделан в учебном курсе и как у нас; ключи игры | тому, кто связывает ИИ с игрой |
| 3 | [Как сделано у нас](03_Architecture.md) | сборки и зависимости, ядро `AIKit`, адаптеры (`AIKit.Atomic`, NavMesh, Mecanim), редактор, тесты, `PORTING`; адаптеры игры `Features/AI` по файлам | тому, кто правит модуль |
| 4 | [Стек толпы](04_CrowdStack.md) | орда: Burst-задачи и раскладка данных, хэш, сетка и поле потока, VAT и инстансинг, виды, лазание и Overrun, змейка, всадники, выпуск из домов, числа; почему толпа не на AI Kit | тому, кто трогает орду |
| 5 | [Существующие документы](05_ExistingDocs.md) | каталог всех документов про ИИ с отметкой «актуален / частично / история / в работе» | всем |
| 6 | [Текущая реализация](06_CurrentState.md) | что работает сегодня: где AI Kit есть и где нет; таблица по каждому монстру (мозг, тело, файлы, сцена) | всем, в первую очередь |

## Части справочника → главы учебника

Для каждой части — главы [AI_Handbook.md](../Platformer/AI_Handbook.md), с которыми она сверяется; «стр.» — строка
файла, ссылка открывает учебник на ней.

| Часть | Главы учебника |
|---|---|
| **1. Пошаговое руководство** | §0.1 Пять слоёв ИИ ([стр. 74](../Platformer/AI_Handbook.md#L74)) · §0.2 Как выбрать модель решений ([115](../Platformer/AI_Handbook.md#L115)) · §3 Граф состояний и задач ([559](../Platformer/AI_Handbook.md#L559)) · §4 Utility AI и IAUS ([671](../Platformer/AI_Handbook.md#L671)) · §8 Blackboard ([1326](../Platformer/AI_Handbook.md#L1326)) · §9 Восприятие ([1379](../Platformer/AI_Handbook.md#L1379)) · §11 Три уровня навигации ([1631](../Platformer/AI_Handbook.md#L1631)) · §15 Арбитр движения ([2024](../Platformer/AI_Handbook.md#L2024)) · §16 Умение как данные ([2084](../Platformer/AI_Handbook.md#L2084)) · §17 Выбор умения ([2126](../Platformer/AI_Handbook.md#L2126)) · §18 Жетоны и слоты ([2145](../Platformer/AI_Handbook.md#L2145)) · §31 Редакторы графов ([3429](../Platformer/AI_Handbook.md#L3429)) · §32 Авторинг для дизайнера ([3473](../Platformer/AI_Handbook.md#L3473)) · §33 Отладка ([3518](../Platformer/AI_Handbook.md#L3518)) · §37.1 Чеклист нового врага ([3636](../Platformer/AI_Handbook.md#L3636)) |
| **2. Atomic для ИИ** | §7 Шов «планировщик → план → исполнитель» ([1246](../Platformer/AI_Handbook.md#L1246)) · §8 Blackboard ([1326](../Platformer/AI_Handbook.md#L1326)) · §21 Координатор ([2631](../Platformer/AI_Handbook.md#L2631)) · §22 Намерения, роль — подмена мозга ([2705](../Platformer/AI_Handbook.md#L2705)) · §28 Аллокации и форма API ([3262](../Platformer/AI_Handbook.md#L3262)) · A.13 Учебный AI-фреймворк — разбор кода курса ([3879](../Platformer/AI_Handbook.md#L3879)) · C.1 Где в Unity живёт ИИ ([3992](../Platformer/AI_Handbook.md#L3992)) · C.5 Данные и сериализация ([4039](../Platformer/AI_Handbook.md#L4039)) |
| **3. Как сделано у нас** | §0.1 Пять слоёв ([74](../Platformer/AI_Handbook.md#L74)) · §12 Поиск пути ([1674](../Platformer/AI_Handbook.md#L1674)) · §27 Расписание и LOD ([3194](../Platformer/AI_Handbook.md#L3194)) · §29 Детерминизм ([3289](../Platformer/AI_Handbook.md#L3289)) · §30 Профилирование ([3357](../Platformer/AI_Handbook.md#L3357)) · §34 Три яруса тестов ([3563](../Platformer/AI_Handbook.md#L3563)) · §35 Стенды и приёмы ([3574](../Platformer/AI_Handbook.md#L3574)) · §36 Что покрывать обязательно ([3614](../Platformer/AI_Handbook.md#L3614)) · §37.3 Ревью кода ИИ ([3663](../Platformer/AI_Handbook.md#L3663)) · D.4 Брать или писать ([4143](../Platformer/AI_Handbook.md#L4143)) |
| **4. Стек толпы** | §26 Толпа — отдельная подсистема ([3073](../Platformer/AI_Handbook.md#L3073)): 26.1 Поле потока, 26.2 Лёгкий юнит и повышение, 26.3 Числа · §12.6 Волна и Dijkstra ([1780](../Platformer/AI_Handbook.md#L1780)) · §14 Steering ([1946](../Platformer/AI_Handbook.md#L1946)) · §18.3 Кольца и пространство ([2186](../Platformer/AI_Handbook.md#L2186)) · §20 Анимация, эффекты, звук ([2345](../Platformer/AI_Handbook.md#L2345)) · §25 Директор и сложность ([2914](../Platformer/AI_Handbook.md#L2914)) · §25а Спавнеры и волны ([2968](../Platformer/AI_Handbook.md#L2968)) · §27 LOD ([3194](../Platformer/AI_Handbook.md#L3194)) · §30а Джобы и многопоточность ([3369](../Platformer/AI_Handbook.md#L3369)) · A.7 Project Highrise — 1000 NPC при 60 FPS ([3809](../Platformer/AI_Handbook.md#L3809)) · A.11 Left 4 Dead — директор ([3851](../Platformer/AI_Handbook.md#L3851)) |
| **5. Существующие документы** | §0.3 Указатель «мне нужно…» ([144](../Platformer/AI_Handbook.md#L144)) · §0.4 Чего в справочнике нет ([186](../Platformer/AI_Handbook.md#L186)) · E.1–E.3 Источники ([4159](../Platformer/AI_Handbook.md#L4159)) · E.4 Внутренние источники проекта ([4230](../Platformer/AI_Handbook.md#L4230)) · «Куда дальше по нашему модулю» ([4308](../Platformer/AI_Handbook.md#L4308)) |
| **6. Текущая реализация** | §0.2 Выбор модели решений ([115](../Platformer/AI_Handbook.md#L115)) · §26 Толпа ([3073](../Platformer/AI_Handbook.md#L3073)) — орда и тараканы · §26а.1 Транспорт ([3142](../Platformer/AI_Handbook.md#L3142)) — танки · §20б Боссы: фазы, паттерны, арены ([2541](../Platformer/AI_Handbook.md#L2541)) — паук, сколопендра, червь · §21–22 Координация ([2631](../Platformer/AI_Handbook.md#L2631)) — группы из плана · §25а Энкаунтеры ([2968](../Platformer/AI_Handbook.md#L2968)) — режиссёр арены · §38 Сорок грабель ([3677](../Platformer/AI_Handbook.md#L3677)) |

## Коротко о сегодняшнем дне

```
                 ┌──────────────── AI Kit (Packages/com.eugenem23.ai-kit) ────────────────┐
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
| модуль AI Kit | пакет `com.eugenem23.ai-kit` (`Packages/manifest.json`, ветка `module/AIKit` Platformer, закреплён на коммите) |
| слой Atomic модуля | `Packages/com.eugenem23.ai-kit/Adapters/Atomic` (сборка `AIKit.Atomic`, пространство имён `AIKit.Entities`) |
| адаптеры и мозги игры | `Assets/Game/Scripts/Features/AI` (сборка `Game.AIKit.Adapters`) |
| орда | `Assets/Game/Horde` (сборка `Game.Horde`), мост — `Features/AI/Horde` |
| тесты | `Packages/com.eugenem23.ai-kit/Tests/*`, `Assets/Game/Tests/AI`, `Assets/Game/Horde/Tests` |
| планы и разборы | [AIKit_Atomic.md](../AIKit_Atomic.md), [AIKit_AllMonsters.md](../AIKit_AllMonsters.md), [Platformer/](../Platformer/README.md) |
| гайд по Atomic | [Docs/AtomicGuide](../../AtomicGuide/00-README.md) |
| учебный курс | `C:\Users\MY PC\Downloads\Extracted 2026-10-31` (вне репозитория) |
