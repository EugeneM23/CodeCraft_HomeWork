# Правила порядка в проекте

**Дата:** 2026-11-17
**Статус:** действует. Согласовано с пользователем 2026-11-17.
**Владелец:** команда «Производительность и порядок».
**Проверяет:** агент `perf-check` (`/perf-check`, см. `Docs/Rules/README.md`).

Правила собраны из того, что уже принято в коде прототипа (обход 2026-11-17), и из общего плана `Docs/superpowers/specs/2026-11-17-game-production-plan.md`. Новое помечено **(новое)**.

**Старое и новое.** Правила обязательны для новых и изменённых файлов. Старые нарушения агент записывает в отчёт как долг с числом, и долг должен только уменьшаться. Ветку блокируют только нарушения в файлах и строках, которые она добавила или изменила. Переименование старых ассетов и файлов — работа команды чистки или владельца папки, а не попутная правка.

## 0. Как делаем фичу: сначала прототип, потом чистовая (новое)

Решение пользователя 2026-11-22: «сперва мы любую фичу разрабатываем в прототипном качестве, не делаем тесты и замеры. После того как нас всё устроило — оптимизируем и покрываем тестированием».

1. **Прототип.** Фича делается так, чтобы её можно было увидеть и потрогать в игре как можно быстрее. Тестов не пишем, бенчмарков и замеров не делаем, `perf-check` не гоняем. Код может быть черновым, но устройство — по Atomic: логика в UseCase, поведения тонкие (раздел 2, «Логика — в UseCase», обязательно с 2026-11-26). Правки по словам пользователя идут итерациями, пока ему не понравится. Проверка — глазами: компилируется, запускается, снимок или видео, пользователь смотрит сам.
2. **Чистовая — только после слова пользователя, что всё устроило.** Тогда фичу оптимизируют под `Performance.md`, приводят к этим правилам, покрывают тестами (раздел 4) и меряют; ветку проверяет `perf-check` перед влитием.

Тимлид не просит у команд тестов и замеров на стадии прототипа, а команды не тратят на них время. Что фича прототипная, пишут в сообщении коммита («прототип: ...»). Влить прототип в `game/develop`, чтобы пользователь играл с ним, можно по его слову; чистовая доводка идёт следующим шагом.

## 1. Папки

```
Assets/
  Modules/<Name>/            модули Platformer как есть, с package.json и asmdef
  Game/
    Scripts/
      App/                   AppContext, поток игры, загрузка уровней, инсталлеры
      Adapters/<Модуль>/     сборки-адаптеры модулей Platformer: Game.<Модуль>.Adapters (ядро — GameLoop, Loading, SaveSystem)
      Contexts/{Game,Player} контексты уровня и игрока (уже есть)
      Declarations/          общий EntityAPI.cs и ключи прототипа (уже есть)
      UI/                    экраны и их логика
      Features/<Фича>/       игровые фичи: танк, камеры, здоровье, грязь...
      Features/AI/           адаптеры AIKit, мозги монстров (своя сборка Game.AIKit.Adapters, в Editor/ — её редакторская)
      Shared/<Тема>/         общий код без своей фичи: Audio, Events, Physics, Spawning, Timers, Vfx
      Editor/                редакторский код игры (своя сборка)
    Horde/                   подсистема орды (своя сборка):
      Runtime/               симуляция, сетка навигации, поле потока, отрисовка
      Editor/                запекание VAT-анимации (своя сборка)
      Tests/                 тесты орды (своя сборка)
      Art/                   меши монстра и трупа, материал, VAT-текстура, конфиг орды
      Shaders/               VAT-шейдер толпы и трупов
    Voxels/                  воксельный модуль: Runtime, Editor (в нём Voxelizer), Demo, Tests, Shaders, Resources, Scenes
    Tests/                   тесты сборки Game; повторяет дерево Scripts/
    Audio/                   звук: Banks/, Events/, Clips/<банк>/<ключ>/, Resources/, микшер; Scripts/ — адаптер AudioEngine (своя сборка), Tests/
    Scenes/                  Boot, MainMenu, Hangar, Levels/<Уровень>/...
    Animations/ Configs/ Fonts/ Materials/ Models/ Prefabs/ Shaders/ Sprites/ Textures/
                             ассеты по типу, внутри — папки по фиче или объекту
  Plugins/ TextMesh Pro/     сторонний код. Не правим, кроме исправления ошибок, с пометкой в коммите
  3rdParty/<Пак>/            паки из магазина целиком, как пришли (в git, кроме исходников из 3rdParty/.gitignore)
Docs/
  Rules/                     эти правила
  Reports/                   отчёты агента perf-check и perf-history.jsonl
  Game/                      геймдизайн-документ
  AtomicGuide/               гайд по Atomic
  superpowers/specs/, plans/ спецификации и планы
Tools/<Инструмент>/          скрипты вне Unity (Maya, PerfCheck)
.claude/agents/, skills/     агенты и команды Claude Code проекта
```

**Внутри фичи** действует `Docs/superpowers/specs/2026-11-06-installers-in-features.md`:
- фича делится по объекту, потом по части: `Features/Controllables/Tank/{Drive,Gun,Suspension}`;
- инсталлер лежит в корне папки того объекта, который он собирает;
- общий для группы код — в `Common/`;
- представление — в подпапках `Animation/`, `Audio/`, `Vfx/`, `UI/`;
- папки `Entities/` нет;
- маленькая фича остаётся плоской: `Features/Mud/`.

**Запрещено:**
- файлы в корне `Assets/` (сейчас там `TestAnim.cs` и `TestAnimIK.cs` — долг);
- в корне репозитория — мусор вроде `mono_crash.*.json`. Папка `.idea/` в git не нужна **(новое)**;
- папки-опечатки и служебные имена: `{Aspects`, `New Folder`, `New Material.mat`, `[Archive]`, `Copy of`, `… 1`, `(1)`;
- пустые папки (Unity держит для них `.meta`);
- `.meta` без ассета и ассет без `.meta`.

## 2. Код

### Сборки (asmdef)

| Сборка | Папка | rootNamespace | Платформы |
|---|---|---|---|
| `Game` | `Game/Scripts` | `Game` | все |
| `Game.Editor` | `Game/Scripts/Editor` | `Game.EditorTools` | Editor |
| `Game.Tests` | `Game/Tests` | `Game.Tests` | Editor (EditMode) |
| `Game.Voxels` | `Game/Voxels/Runtime` | `Game.Voxels` | все |
| `Game.Voxels.Editor` | `Game/Voxels/Editor` | `Game.Voxels.EditorTools` | Editor |
| `Game.Voxels.Demo` | `Game/Voxels/Demo` | `Game.Voxels.Demo` | все |
| `Game.Voxels.Tests` | `Game/Voxels/Tests` | `Game.Voxels.Tests` | все |
| `Game.Voxels.SceneTests` | `Game/Voxels/Tests/Scene` | `Game.Voxels.Tests` | Editor (PlayMode-тесты сцены) |
| `Game.Voxels.VoxelizerTests` | `Game/Voxels/Tests/Voxelizer` | `Game.Voxels.Tests` | Editor (EditMode-тесты вокселизатора) |
| `Game.AudioEngine.Adapters` | `Game/Audio/Scripts` | `Game.AudioEngine.Adapters` | все |
| `Game.AudioEngine.Adapters.Editor` | `Game/Audio/Scripts/Editor` | `Game.AudioEngine.Adapters.EditorTools` | Editor |
| `Game.AudioEngine.Adapters.Tests` | `Game/Audio/Tests` | `Game.AudioEngine.Adapters.Tests` | Editor (EditMode) |
| `Game.Horde` | `Game/Horde/Runtime` | `Game.Horde` | все |
| `Game.Horde.Editor` | `Game/Horde/Editor` | `Game.Horde.EditorTools` | Editor |
| `Game.Horde.Tests` | `Game/Horde/Tests` | `Game.Horde.Tests` | Editor (EditMode) |
| `Game.AIKit.Adapters` | `Game/Scripts/Features/AI` | `Game.AIKit.Adapters` | все |
| `Game.AIKit.Adapters.Editor` | `Game/Scripts/Features/AI/Editor` | `Game.AIKit.Adapters.EditorTools` | Editor |
| `Game.AIKit.Adapters.Tests` | `Game/Tests/AI` | `Game.AIKit.Adapters.Tests` | Editor (EditMode) |
| `Game.AIKit.Adapters.SceneTests` | `Game/Tests/AI/Scene` | `Game.AIKit.Adapters.Tests` | Editor (PlayMode-тесты сцены) |
| `Game.Combat.SceneTests` | `Game/Tests/Features/Combat/Scene` | `Game.Tests` | Editor (PlayMode-тесты сцены боя) |
| `Game.Village.SceneTests` | `Game/Tests/Village/Scene` | `Game.Tests` | Editor (PlayMode-тесты сцены деревни) |
| `Game.GameLoop.Adapters` (и другие модули ядра) | `Game/Scripts/Adapters/<Модуль>` | `Game.<Модуль>.Adapters` | все |
| `Game.UI.Adapters` | `Game/Scripts/UI/Adapters` | `Game.UI.Adapters` | все (мост меню к звуку: `Game` не видит `Game.AudioEngine.Adapters`, который ссылается на него) |
| `Game.App.SceneTests` | `Game/Tests/App/PlayMode` | `Game.Tests` | все (PlayMode-тесты потока игры) |

- **Новая сборка** называется `Game.<Подсистема>`, её части — `Game.<Подсистема>.Editor`, `.Tests`, `.Adapters`. Пример — `Game.Horde`. `rootNamespace` равен имени сборки, а у редакторских — `….EditorTools`, чтобы не спорить с `UnityEditor`.
- **Модуль** в `Assets/Modules/<Name>` сохраняет свои сборки как есть. Всё про нашу игру лежит в отдельной сборке-адаптере `Game.<Name>.Adapters` рядом с кодом игры, а не внутри модуля: `Game/Scripts/Adapters/<Name>/` или, у подсистемы со своей папкой, в ней (`Game/Audio/Scripts`).
- Рантайм-сборка не ссылается на редакторские. `using UnityEditor` в рантайм-коде — только внутри `#if UNITY_EDITOR`.
- Тяжёлая подсистема без зависимостей от `Game` (воксели, орда) — своя сборка. Она ссылается только на Burst, Collections и Mathematics, а `Game` ссылается на неё, но не наоборот.
- Тестовые сборки: `UNITY_INCLUDE_TESTS` в `defineConstraints`, `autoReferenced: false`.

### Пространства имён

- Пространство имён равно `rootNamespace` сборки и **не повторяет папки**: весь код сборки `Game` лежит в `namespace Game`. Так устроены все 455 файлов прототипа.
- Каждый файл объявляет пространство имён. Код без пространства имён (`Assets/TestAnim.cs`) — долг.

### Файлы и типы

- **Один верхнеуровневый тип на файл, имя файла равно имени типа.**
  - Вложенные типы не считаются.
  - Исключение — файлы-наборы Burst-задач и простых структур одной подсистемы: `VoxelJobs.cs`, `VoxelTypes.cs`. Новые такие файлы называются `<Подсистема>Jobs.cs`, `<Подсистема>Types.cs`.
  - Сейчас 12 файлов держат лишние типы, например `GameContextInstaller.cs` + `EnemyController`. Это долг.
- Имена файлов и папок в коде — PascalCase, латиница, без пробелов.

### Имена типов

Принятые суффиксы — использовать их, а не придумывать синонимы:

| Суффикс | Что это | Сейчас |
|---|---|---|
| `…Behaviour` | поведение Atomic-сущности (`IEntityInit`, `IEntityTick`…) | 72 |
| `…Installer` | инсталлер сущности или контекста | 48 |
| `…UseCase` | статический алгоритм без состояния; **вся игровая логика** (см. «Логика — в UseCase») | 50 |
| `…Controller` | контроллер контекста игрока | 14 |
| `…Config` | ScriptableObject с настройками | 14 |
| `…Builder` | редакторский сборщик префаба | 12 |
| `…Context` | Atomic-контекст (`AppContext`, `GameContext`) | 4 |
| `…API` | ключи сущностей, `[EntityExtensionsAPI]` | 4 |
| `…View` | отображение без логики | 2 |
| `…Job` | Burst-задача | |
| `…Pool`, `…Factory`, `…Settings`, `…Buff`, `…Math` | по смыслу | |
| `…Tests` | класс тестов типа `<Тип>` | |

- Предметные типы без суффикса — нормально: `Health`, `TankEngine`, `VoxelWorld`.
- Интерфейсы начинаются с `I`.
- Новых суффиксов `…Manager`, `…Helper`, `…Utils`, `…System` (кроме Atomic `EntitySystem`) не вводим **(новое)**. Вместо них — `UseCase` или предметное имя.

### Поля и константы

| Что | Стиль | Пример |
|---|---|---|
| приватное и `[SerializeField]` поле | `_camelCase` | `_shotsToClean` |
| приватное статическое поле | `s_camelCase` | `s_hits` |
| `static readonly` | PascalCase | `VoxelLayers` |
| `const` | `UPPER_SNAKE` | `FULL_STICK` |
| публичное поле `[Serializable]`-класса данных | camelCase | `minSpeed` |
| свойство, метод, событие | PascalCase | |
| локальная переменная, параметр | camelCase | |

Префикса `m_` нет. У `[SerializeField]` с неочевидным смыслом есть `[Tooltip]`. Рядом в коде такие тултипы уже есть.

### Логика — в UseCase (обязательно, с 2026-11-26)

Решение пользователя 2026-11-26: «Правило про usecase должно быть обязательным для проекта. Мы должны строго следовать философии». Эталон — upstream Atomic: `Docs/Tutorials/5. Interaction Between Entities.md` (`CombatUseCase.DealDamage`), `Docs/BestPractices/EntitySystem.md` (`UnitsUseCase.Spawn`), `Docs/Entities/Systems/Manual.md` (`MoveUseCase`, `AIUseCase`). Разбор нашего долга — `Docs/Reports/2026-11-25-atomic-conventions.md`, раздел Д7.

**Правило действует для всего нового и изменённого кода, в том числе для прототипов.** Раздел 0 освобождает прототип от тестов и замеров, но не от архитектуры: черновой код тоже пишется по этому правилу.

1. **Игровая логика живёт только в UseCase.** Это формулы, решения и правила игры («кого давить», «сколько урона», «куда идти», «когда падать»), изменения других сущностей и контекста, спавн и деспавн.
   - UseCase — `public static class <Предмет>UseCase` без состояния.
   - Всё нужное он получает параметрами: сущность, контекст, Values, конфиг, буфер.
   - Методы называются глаголом: `DealDamage`, `TryCrush`, `PickTarget`. Можно писать их как расширения сущности: `this IEntity tank`.
   - Изменяемых статических полей в UseCase нет. Буферы без аллокаций (`RaycastHit[]` и т.п.) принадлежат поведению и передаются параметром; исключение — `static readonly` константы и таблицы.
2. **Поведение (`…Behaviour`), контроллер (`…Controller`) и система — тонкие.** Они подписываются на событие или тик, читают Values, вызывают UseCase и записывают результат в Values. Своих формул и ветвлений по правилам игры в них нет. Ориентир: метод тика или обработчик — до 15 строк, файл поведения — до 150 строк.
3. **Инсталлер только собирает.** Он кладёт Values, добавляет поведения и передаёт конфиги. Логики и публичного API у инсталлера нет.
4. **MonoBehaviour вне сущности** — только мост Unity → сущность (коллизии, анимационные события, ввод) или вид (`…View`). Если ему нужно решение, он зовёт UseCase.
5. **Вид** (`…View`, отрисовка, эффекты) может держать своё визуальное состояние: кадры анимации, частицы, материалы. А «что показать и сколько» считает UseCase.
6. **Исключения:**
   - подсистемы на Burst (`Game.Voxels`, `Game.Horde`): там логика живёт в Jobs, и Job считается эквивалентом UseCase (раздел «Сборки»);
   - сгенерированный код;
   - отладочные инструменты (DebugPanel и его реестр `DebugPanelRegistry`): могут держать статическое состояние, потому что работают и в сценах без контекстов (песочница без App).

   Любое другое исключение помечается в файле комментарием `// usecase-ok: <причина>` и разбирается на ревью.
7. **UseCase универсальны везде, где это возможно** (решение пользователя 2026-11-26: «не нужно писать spawn use case для каждого эффекта, можно использовать один»).
   - UseCase описывает действие или предмет, а не конкретного потребителя. Один `SpawnUseCase` на все эффекты, один `DamageUseCase` на все виды урона, общие `MoveUseCase` и `RotateUseCase`, общие затухание, пружина, кулдаун. Параметризуется он конфигом или аргументами, а не копией кода.
   - Прежде чем писать новый UseCase, ищи готовый в `Shared/` и у соседних фич. Найденный расширяй перегрузкой или параметром.
   - Если одна и та же формула или порядок шагов нужны в двух местах, это общий UseCase в `Shared/<Тема>/`: `Spawning`, `Vfx`, `Physics`, `Timers`, `Math`.
   - Предметный UseCase (`TankCrushUseCase`) оправдан, только когда в нём правила именно этого предмета. Общие шаги внутри него вызывают универсальные UseCase.
   - Признак ошибки — группа почти одинаковых `XxxSpawnUseCase`, `YyySpawnUseCase`, `ZzzFadeUseCase`.
8. **Где лежит UseCase.** В папке своей фичи, рядом с поведениями: `Features/Controllables/Tank/Drive/TankCrushUseCase.cs`. Общий для нескольких фич — в `Shared/<Тема>/`. Один UseCase на предмет, а не на поведение: `CombatUseCase`, а не `BulletHitUseCase` плюс `RocketHitUseCase`.
9. **Тесты.** На чистовой стадии каждый публичный метод UseCase покрывается EditMode-тестом чистой функции (раздел 4). Поведения отдельно тестировать не нужно.

**Проверка** (`static_check.sh`, правило `usecase`):
- рантайм-файл `Assets/Game` (кроме `Voxels/`, `Horde/`, `…View`, `…UseCase` и сгенерированного) с поведением, MonoBehaviour или инсталлером длиннее 150 строк, где меньше одного вызова `…UseCase.` на 50 строк;
- правило `usecase-state`: изменяемое статическое поле в `…UseCase`.

Новые и изменённые веткой файлы блокируют влитие, остальное записывается в долг.

### Ключи сущностей

Каждая команда объявляет свои ключи в файле `<Команда>API.cs` с `[EntityExtensionsAPI]` внутри своей папки, по образцу `Declarations/AbilityAPI.cs` и `GameContextAPI.cs`. Общий `Declarations/EntityAPI.cs` правит только команда чистки.

### Комментарии и язык

Код, имена и комментарии — на английском. Документы — на русском.

## 3. Ассеты

### Префиксы (новое)

Для **новых** ассетов. Старые без префикса — долг, переименовывает команда чистки или владелец папки.

| Тип | Префикс | Пример |
|---|---|---|
| материал | `MT_` | `MT_Tank_Body` |
| текстура | `T_` | `T_MudClump`, `T_Tank_Body_N` (нормаль `_N`, маска `_M`) |
| статичный меш | `SM_` | `SM_House_01` |
| скелетный меш | `SK_` | `SK_Regax` |
| Animator Controller и Override | `AC_` | `AC_BaseCharacter` |
| эффект (префаб частиц, VFX) | `FX_` | `FX_RocketExplosion` |
| воксельный префаб | `VX_` | `VX_House_01` |
| материал эффекта | `MT_FX_` | `MT_FX_Smoke` |

**Без префикса** (PascalCase):
- **Префабы** геймплея, вариант через `_NN`: `Tank_01`, `Regax_Gibs`.
- **Конфиги** — `<Имя><Тип>Config.asset`: `DashAbilityConfig`.
- **Сцены**: `VoxelSandbox`, `MainMenu`.
- **Анимации** — `<Субъект>_<Действие>[_NN]`: `Zombie_Attack`.
- **Шейдеры** — `Shaders/<Фича>/<Имя>.shader`, имя шейдера в коде — `Game/<Имя>`.

### Имена

- Латиница, цифры, `_`. **Без пробелов, скобок и точек в середине.** Сейчас таких 25+, например `Gunshot 5-5.wav` и `SM_Prop_Cage_Cart_Door_01 (1).prefab`. Это долг.
- Без опечаток и дублей: `Outiline.mat`, `AudioSurce.prefab`, `1.png` — долг.
- Номер варианта — `_01`, `_02`, а не ` 1` или ` (1)`.

### Импорт

- Текстуры: размер не больше нужного. Для UI и эффектов — до 1024, для атласов — до 2048. 4096 — только с объяснением в спецификации.
- У мешей Read/Write выключен, если меш не читается из кода (вокселизатор читает — для его входных моделей можно).
- Звук: короткие клипы — Decompress On Load, музыка — Streaming. Правила банков пишет команда звука.

### Лишнее

- Ассет без ссылок из сцен в Build Settings, префабов, `Resources/` и кода считается кандидатом на удаление. Агент приводит их в отчёте списком. Удаляет команда чистки после подтверждения.
- **Паки (новое, решение пользователя 2026-11-25).** Каждый пак лежит целиком в `Assets/3rdParty/<Пак>/` и в git, кроме тяжёлых исходников (PSD, сцены DCC, архивы, видео — `Assets/3rdParty/.gitignore`). Игра на паки **не ссылается**: всё, что нужно, копируется в `Assets/Game/…` под нашими именами, и ссылки ведут на копию. Так пак можно обновить или убрать, не сломав игру. Только редакторские инструменты (запекатели, сборщики UI) могут читать пак по пути, и если его нет, они говорят об этом.
  - Копия: строка в `Tools/Cleanup/pack-copies.tsv`, затем `Tools/Cleanup/copy-pack-assets.sh <Assets>` и `Tools/Cleanup/remap-pack-guids.sh`.
  - Проверка: `Tools/Cleanup/check-pack-refs.sh` (GUID-скан) и `Tools/Cleanup/Check Scenes And Prefabs` в редакторе (пропавшие скрипты, ссылки, розовые материалы).
  - Plugins/ (библиотеки кода) и TextMesh Pro (Essentials) остаются на месте, на них ссылаться можно.
  - Демо-сцены и примеры паков (`Demo/`, `Scenes/`, `Samples/`) остаются внутри своего пака в `3rdParty/` (исключение по слову пользователя). В `Assets/Game` демо-контента паков нет.

## 4. Тесты

- Тесты сборки `Game` лежат в `Game/Tests/` и повторяют дерево `Scripts/`: `Tests/Features/Controllables/Tank/Gun/...`.
- Тесты подсистемы со своей сборкой лежат рядом с ней: `Voxels/Tests`, `Horde/Tests`.
- Класс тестов — `<Тип>Tests.cs`. Сценарные тесты сцены — `<Сцена><Что>Test.cs`, например `SandboxVoxelSmokeTest`.
- Имя теста описывает поведение: `Fast_TheTankCrushesTheEnemy_AndBloodSpraysFromUnderIt`.
- EditMode и PlayMode разделяются **сборками**, а не папками. PlayMode-тесты сцены — в отдельной сборке `….SceneTests`, только Editor.
- Фича получает тесты на чистовой стадии, когда пользователь её принял (раздел 0); прототип приходит без тестов. Тесты в общем редакторе не запускаются, пока в нём открыта несохранённая сцена.

## 5. Документы

- Документы на русском, идентификаторы и пути — в обратных кавычках.
- Спецификации: `Docs/superpowers/specs/YYYY-MM-DD-<тема>.md`. Планы: `Docs/superpowers/plans/YYYY-MM-DD-<тема>.md` с той же датой и темой, что у спецификации.
- В шапке спецификации: `**Дата:**`, `**Статус:**`. Дальше разделы по смыслу: задача, что было, решение, правила, риски, как проверяем.
- Правила — `Docs/Rules/<Тема>.md`. Отчёты агента — `Docs/Reports/YYYY-MM-DD-<что>.md`.
- Геймдизайн — `Docs/Game/`.
- Даты абсолютные (`2026-11-17`), не «вчера» и не «на прошлой неделе».

## 6. Git

- Ветка команды — `game/<команда>`, интеграция — `game/develop`.
- Коммитятся только свои пути (`git add <пути>`), без `git add -A`.
- Сообщение коммита: `<Область>: <что сделано>` по-английски, например `Spec: ...`, `Voxels: ...`, `Rules: ...`. В конце — строка `Co-Authored-By`, которую даёт системное напоминание сессии.
- Ничего не пушить без просьбы пользователя.
- Крупные бинарные файлы (больше 50 МБ) в git не кладутся без согласия пользователя.
