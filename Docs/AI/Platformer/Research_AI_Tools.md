# Исследование: инструменты игрового ИИ — что есть на рынке и что из этого брать

Обзор того, чем люди делают ИИ сегодня: встроенные системы движков, пакеты Unity, платные ассеты, открытые
библиотеки. Для каждого — **что это умеет, в каком оно состоянии и что мы берём** (идею, код или ничего).

Справочник «как делать» — **[AI_Handbook](AI_Handbook.md)**; сводный вход в тему — **[AI](AI.md)** (принципы, архитектура, трассируемость, состояние).

Часть серии: [Research_AI](Research_AI.md) · [Research_AI_Games](Research_AI_Games.md) ·
[Research_AI_Genres](Research_AI_Genres.md) · **Research_AI_Tools** ·
[Research_AI_Unity](Research_AI_Unity.md) · [Research_AI_Code](Research_AI_Code.md) · [Research_AI_Sources](Research_AI_Sources.md).

Цены и версии — на 31.10.2026 по публичным страницам; перед покупкой проверять заново.

---

## 1. Движки: что встроено

### 1.1 Unreal Engine — самый богатый набор

| Система | Что это | Что берём |
|---|---|---|
| **Behavior Tree + Blackboard** | классический BT с декораторами-наблюдателями (`Observer aborts: Self / Lower Priority / Both`) | саму идею прерываний — но **явно на ребре**, а не скрытым флагом: форумы полны жалоб на непредсказуемость аборта |
| **[StateTree](https://dev.epicgames.com/documentation/en-us/unreal-engine/overview-of-state-tree-in-unreal-engine)** | «селекторы из BT + состояния и переходы из FSM»: State с Enter Conditions, несколько Tasks работают параллельно пока состояние активно, переходы проверяются от листа к корню, **выбор состояния по требованию**, Global Tasks | **основу формата нашего графа** (см. [AIKit §4.2](AIKit.md)) |
| **EQS (Environment Query System)** | запросы окружения: генераторы точек + тесты (фильтр/вес) → лучшая точка, с профилированием | модель запросов позиций |
| **Smart Objects** | объект объявляет слоты взаимодействия; слот имеет состояния Claimed/Occupied, аннотации (точка входа и её проверка по навигации, теги, проверка коллизий) | «умные объекты» как способ наполнять уровень поведением |
| **Mass AI / MassEntity / ZoneGraph** | ECS-толпа, движение по графу «полос», LOD | подход к толпе; не копируем (у нас не ECS) |
| **AI Perception** | компоненты зрения/слуха/урона с «стимулами» | устройство сенсоров и стимулов |
| **Gameplay Ability System** | абилки с кулдаунами, тегами, эффектами | мысль «абилка — данные, а не состояние графа» |

Главный урок Unreal: **разделение «что делать» (StateTree/BT) и «где это делать» (EQS)** — две разные системы,
и это правильно.

### 1.2 Unity — что даёт сама

| Пакет | Состояние | Суть |
|---|---|---|
| **[com.unity.behavior](https://docs.unity3d.com/Packages/com.unity.behavior@1.0/manual/index.html)** | бесплатный, 1.0.x | BT-граф (Unity зовёт «behavior graph»): ветки могут сходиться; узлы Action/Flow/Events; `Abort`/`Restart`; подграфы (включая динамические через `BlackboardVariable<Subgraph>`); blackboard перекрывается на агенте; узлы — `[SerializeReference]` + `GeneratePropertyBag` |
| **[com.unity.ai.navigation](https://docs.unity3d.com/Packages/com.unity.ai.navigation@2.0/manual/Reference.html)** | 2.x, поддерживается | NavMeshSurface (запекание в рантайме, плитками), NavMeshModifier, **NavMeshLink** (гибче и дешевле OffMeshLink) |
| **`UnityEngine.Experimental.AI` (NavMeshQuery)** | «experimental», набор фич не закончен | поиск пути **внутри джобов** (`BeginFindPath`/`UpdateFindPath`/`EndFindPath`/`GetPathResult`, пул узлов 1…65535); возвращает список полигонов, превращать в точки надо самому |
| **[com.unity.graphtoolkit](https://docs.unity3d.com/Packages/com.unity.graphtoolkit@0.1/manual/index.html)** | экспериментальный, с 6.2 | фреймворк для своих графовых редакторов на UI Toolkit; **рантайм-исполнения не даёт** — бэкенд пишешь сам |
| **`UnityEditor.Experimental.GraphView`** | «experimental» с 2019, живёт в 6.3–6.6 | на нём сделаны Shader Graph/VFX Graph и почти все ассеты-редакторы BT |
| **[ML-Agents](https://github.com/Unity-Technologies/ml-agents)** | Release 23+, Apache 2.0 | обучение агентов (PPO, SAC, MA-POCA), имитация (GAIL, behavioral cloning), инференс через `com.unity.ai.inference` |
| **Visual Scripting** | поддерживается | общая логика, не ИИ: Unity сама пишет, что Behavior — «уровнем выше» |

Вывод по Unity: **восприятия, координации, толпы и пространственных запросов в движке нет вообще**; есть
навигация и (отдельно) BT-граф. Это и есть «дыра», которую закрывает плагин.

### 1.3 Прочие движки — за чем смотреть

- **Godot + [LimboAI](https://github.com/limbonaut/limboai)** — эталон отладчика: активные деревья живого
  проекта, свойства задачи в remote inspector, blackboard по областям с правкой на ходу, окно отстёгивается.
- **O3DE + Kythera AI** — браузерный инспектор ИИ с отдельными вкладками blackboard'ов и живым просмотром
  деревьев.
- **CryEngine** — родина TPS (язык запросов позиций) и Target Tracks (треки восприятия).

---

## 2. Unity Asset Store: платные решения

| Ассет | Цена / статус | Что внутри | Что берём |
|---|---|---|---|
| **Behavior Designer** (Opsive) | v1.7.12 (февраль 2025), 85k+ оценок; дальше **только поддержка**, новые фичи — в Pro | BT, большая библиотека задач, рантайм-отладка, **conditional aborts** | семантику conditional abort, формат задач |
| **Behavior Designer Pro** (Opsive) | **$145** (+ «Senses Pack» $27.50), требует Unity 2022.3.11+ | рантайм на DOTS, новый UI | идею «ядро на данных, рантайм отдельно» |
| **NodeCanvas** (Paradox Notion) | цену смотреть на странице ассета | BT + FSM + visual scripting в одном, много готовых узлов | BT и FSM в одном инструменте; но библиотека узлов часто расширяется платными паками |
| **Panda BT** | бесплатная/платная версии | дерево **описывается скриптом**, лёгкий визуал | скриптовое описание как альтернатива графу (у нас это `GraphBuilder`) |
| **A\* Pathfinding Project** (Aron Granberg) | Free и Pro (цену смотреть на сайте) | grid/point/navmesh-графы, funnel modifier, RVO local avoidance, пересчёт в рантайме | интерфейс навигации, funnel, RVO как **опциональный адаптер** |
| **Emerald AI**, **Invector** и подобные киты | платные | «готовый враг» целиком: анимация, бой, лут | ничего: это контент-киты, а не каркас |
| **Sensing/Senses-паки** | от ~$25 | конусы зрения, слух, периодическое обновление | мысль «восприятие — отдельный пакет» |

Что люди пишут про них (обсуждение [Unity Discussions](https://discussions.unity.com/t/are-other-people-going-to-continue-using-the-behavior-package-or-switch-to-a-third-party-asset/1599273)):

- Хвалят у Unity Behavior: UI и интеграцию с редактором, **лёгкость добавления своих узлов**, маленькое ядро,
  тесты.
- Ругают: мало готовых узлов и инструментов, баги, неясность поддержки.
- У NodeCanvas хвалят производительность, объём готового и малое число багов; ругают UI «не в стиле Unity» и
  платные паки узлов.
- Независимый тест (Reddit) на ~19.7k объектов: «пока у вас нет ~20 000 агентов на GameObject'ах, упрётесь во
  что-то другое раньше, чем в накладные расходы дерева».

**Вывод:** дыра рынка не в «ещё одном BT», а в том, что **никто не даёт целиком** восприятие + координацию +
бой + 2D-навигацию + толпу в одном переносимом модуле с живой отладкой. Поэтому наш плагин оправдан — но
обязан быть сильным именно в этих частях, а не в «ещё одном редакторе дерева».

---

## 3. Открытые библиотеки по темам

### 3.1 Деревья поведения

| Проект | Язык | Чем ценен |
|---|---|---|
| [BehaviorTree.CPP](https://github.com/BehaviorTree/BehaviorTree.CPP) | C++ | строгая и документированная семантика (`ReactiveSequence`, `RetryUntilSuccessful`…), логирование, редактор Groot |
| [py_trees](https://github.com/splintered-reality/py_trees) | Python | лучшая документация семантики: что считается «висящим» состоянием и как его прерывать |
| [thekiwicoder0/UnityBehaviourTreeEditor](https://github.com/thekiwicoder0/UnityBehaviourTreeEditor) | C#/Unity | компактный GraphView-редактор: узлы-подассеты, `viewDataKey = guid`, подсветка статусов в рантайме |
| [AkiBT](https://github.com/unitycoder/AkiBT) | C#/Unity | цвет узла по последнему статусу, сериализация, инспекторы |
| [LimboAI](https://github.com/limbonaut/limboai) | C++/Godot | отладчик, blackboard по областям, hot-reload |
| Bursted Behavior Trees (диплом, Карлов университет; `dspace.cuni.cz/handle/20.500.11956/171779` — из нашей среды репозиторий не открывается) | C#/Unity | BT на Job System + Burst и честное сравнение с коммерческими ассетами |

### 3.2 Планировщики

| Проект | Чем ценен |
|---|---|
| [crashkonijn/GOAP](https://github.com/crashkonijn/GOAP) | многопоточный планировщик; **Capabilities** — модульные наборы goals/actions/sensors; раздельные компоненты «решение» и «исполнение»; Node Viewer |
| [luxkun/ReGoap](https://github.com/luxkun/ReGoap) | A\* по действиям на чистом C#, адаптеры Unity/Godot |
| [GOAP «с нуля» с кодом](https://victorromeo.github.io/2020/12/17/GOAP.html) | понятная учебная реализация (действия, пред/постусловия, стоимость) |
| [fluid-hierarchical-task-network](https://www.github.com/ptrefall/fluid-hierarchical-task-network) | HTN с Domain Builder, слоты поддоменов в рантайме; визуального редактора нет |
| [goaprs](https://docs.rs/crate/goaprs/latest/source/src/planner.rs) | Rust-реализация с чистым кодом A\*-планировщика (как референс алгоритма) |

### 3.3 Utility

| Проект | Чем ценен |
|---|---|
| [sinbad/SUSS](https://github.com/sinbad/SUSS) | utility для Unity с акцентом на отладку оценок |
| [NWagter/Utility_AI_Unity](https://github.com/NWagter/Utility_AI_Unity) | простая реализация, видно устройство |
| [apoch/curvature](https://www.github.com/apoch/curvature) | редактор кривых отклика (авторинг IAUS) |
| [ProjectBorealis/IAUS](https://github.com/ProjectBorealis/IAUS) | IAUS внутри Unreal BT, с предупреждениями «что не стыкуется» |
| [gameai.com: Response Curve](https://www.gameai.com/manuals/index.php/Response_Curve) | формальное описание кривых (linear, polynomial, logistic, logit, normal, sine) и параметров m,k,b,c |

### 3.4 Навигация, steering, толпа

| Проект | Чем ценен |
|---|---|
| [recastnavigation](https://github.com/recastnavigation/recastnavigation) | индустриальный стандарт генерации navmesh (Recast) + рантайм (Detour): так устроено почти всё, что умеет navmesh |
| [snape/RVO2](https://github.com/snape/RVO2) | референс ORCA |
| [h8man/NavMeshPlus](https://github.com/h8man/NavMeshPlus) | NavMesh для 2D: коллекторы из tilemap, спрайтов, 2D-коллайдеров, поворот поверхности в XY |
| [ShiroiUnity2DPathfinding](https://github.com/BrunoSilvaFreire/ShiroiUnity2DPathfinding) | 2D-платформер: граф с прыжковыми рёбрами |
| [LlamAcademy ai-series](https://www.github.com/llamacademy/ai-series-part-5) | практические примеры NavMeshLink + свой `AgentLinkMover` |
| [NativeFlowField](https://github.com/nathanrun1/NativeFlowField) | flow field на compute shader (2D) |
| [UnitySensorySystem](https://github.com/ntk4/UnitySensorySystem) | восприятие: несколько конусов, слух с затуханием на препятствиях |

### 3.5 Обучение (ML)

- **[ML-Agents](https://github.com/Unity-Technologies/ml-agents)** (Apache 2.0): тренеры PPO/SAC/MA-POCA,
  имитация через GAIL и behavioral cloning, инференс в билде через `com.unity.ai.inference`.
- Честная оценка: публичных примеров **шипнутых** игр, где NPC-поведение целиком на обученной модели, почти
  нет. Применимо точечно — для «водителей», «пилотов», балансировочных ботов и автоплей-тестов
  ([OE21 ch.10](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter10_AI-Driven_Autoplay_Agents_for_Prelaunch_Game_Tuning.pdf)).
- Для `AIKit` — **не цель** (см. §0 спека). Но интерфейс узла позволяет подключить модель как один узел решения
  (ровно как [GAIP ch.30](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter30_Using_Neural_Networks_to_Control_Agent_Threat_Response.pdf)).

---

## 4. Сводная таблица: что берём, а что нет

| Берём идею | Откуда | Куда в `AIKit` |
|---|---|---|
| состояния + задачи + переходы, выбор по требованию | Unreal StateTree, FFXV AI Graph | формат графа (ядро) |
| узел = Start/Update/Finalize/условие завершения | FFXV | `AgentTask`/`AgentState` |
| события с режимами (Default/Restart/Once/Queue), подграфы | Unity Behavior | сигналы и подграфы |
| `[SerializeReference]`-узлы + стабильные id | Unity Behavior | ассет графа (этап 2) |
| один корень задач, не разводить классы | GAIP3 ch.9 | `AgentTask` как единственная база |
| Capabilities — модульные наборы | crashkonijn GOAP | «способности» графа в архетипе |
| запрос позиции: генератор → фильтры → веса → fallback | Crysis 2 TPS, Unreal EQS | `PositionQuery` (этап 6) |
| слоты/жетоны с весами и ёмкостями | Kingdoms of Amalur | `AttackTokens` (этап 4) |
| роль как под-поведение в слоте | Days Gone | роли отряда (этап 6) |
| контекстные карты interest/danger | F1 2011 | steering (этап 5) |
| flow field + boids + spatial hash + LOD | GAIP crowd-главы | `AIKit.Crowd` (этап 8) |
| треки восприятия с уверенностью | Crytek Target Tracks, TLoU | `AgentPerception` (этап 3) |
| источники интереса данными | Mark of the Ninja | интересы (этап 3) |
| LOD как бюджет, а не порог дистанции | LOD Trader | `AgentScheduler` + `AgentLod` |
| отладчик: активный путь, blackboard, hot reload | FFXV, LimboAI | окно графа (этап 2) |
| тесты: два персонажа, таймауты, restart/repeat | OE21 ch.1 | стенд `BrainRig` |

| Не берём | Почему |
|---|---|
| зависимость от `com.unity.behavior`, A\*PP, DOTS | модуль должен быть переносимым и работать без них (адаптеры — опционально) |
| ECS-рантайм как основа | отдельная большая тема; API делаем «jobs-ready», но не на джобах |
| ML как механизм поведения | нет предсказуемости и отладки, которые нужны геймдизайну |
| поиск по дереву игры (минимакс/MCTS) | для реального времени не нужен; тактика по ходам — вне целей |
| «готовый враг» (контент-кит) | плагин — каркас, а не набор монстров |

---

## 5. Build vs buy: почему свой модуль

Три причины, по которым свой `AIKit` оправдан, несмотря на наличие Behavior Designer/NodeCanvas:

1. **Нужны слои, которых нет ни у кого в одном пакете:** восприятие с треками, координация с ролями и
   жетонами, запросы позиций, 2D-граф навигации с рёбрами-способами, толпа. Чужой BT даёт только «что делать»,
   а 70% работы — в остальном.
2. **Переносимость и правила проекта:** модуль без зависимостей, тикается игровым циклом (честная пауза),
   тесты и README внутри, никакого Odin и сторонних рантаймов.
3. **Интеграция с `CharacterKit`:** «виртуальный геймпад» уже доказан в нашем коде; чужой ассет пришлось бы
   прошивать адаптерами к его собственным представлениям о движении.

Контраргументы (их тоже надо держать в голове):

- Чужой редактор графа зрелее — наш догонит не сразу; поэтому этап 1 нарочно обходится без редактора.
- Своя навигация никогда не догонит A\*PP по 3D-случаям — поэтому там адаптер, а не своё.
- Поддержка «вечная»: пока модуль живёт в нашем проекте, это нормально; если когда-нибудь выкладывать в
  Asset Store, объём работ по упаковке (демо, документация, примеры) сравним с самим рантаймом.
