# Передача работы: контроллер персонажа 3D

**Дата:** 2026-12-12
**Ветка:** `character/develop` (запушена в `origin`, `github.com/EugeneM23/CodeCraft_HomeWork`)
**Папка:** `C:\!!!Work\CodeCraft_Character3D` — worktree репозитория `C:\!!!Work\CodeCraft_HomeWork_ATOMIC`
**Стадия:** прототип (`Docs/Rules/Project.md` §0): тестов и замеров нет, правки идут итерациями по словам пользователя.

Документ для агента, который продолжит работу. Сначала прочитать `CLAUDE.md` и `Docs/Rules/Project.md`.

---

## 1. Что это за проект

Чистый Unity-проект (6000.3.28f1, URP 17.3, только новый Input System) с фреймворком Atomic 3.0 (`Assets/Plugins/Atomic`) и Odin. В нём делается контроллер персонажа от третьего лица.

- **Ветка orphan:** общей истории с воксельной игрой (`game/develop`) нет, туда ничего не вливается.
- **Игровой код** — сборка `Game` (`Assets/Game/Scripts`, `namespace Game`).
- **Редакторский код** — `Game.Editor` (`Assets/Game/Scripts/Editor`, `namespace Game.EditorTools`).
- **Обязательное правило:** вся игровая логика — в статических `…UseCase` без состояния. Поведения, инсталлеры и мосты тонкие, в прототипах тоже.

## 2. Что сделано

### 2.1 Персонаж — движение (принято пользователем: «с персонажем все ок»)

Своё кинематическое тело: kinematic Rigidbody + CapsuleCollider, collide-and-slide на `CapsuleCast`. Спецификация: `Docs/superpowers/specs/2026-12-11-character-controller-3d-design.md`.

- **Перемещение:** ходьба относительно камеры, спринт (Shift), разворот по ходу.
- **Склоны и ступени:** склоны до 45°, с более крутых соскальзывает; ступени до 0.35 м; прилипание к земле на спусках.
- **Прыжок** (Space): coyote time и буфер нажатия.
- **Присед** (Ctrl или C): капсула 1.8 → 1.0 м; встать нельзя, если сверху потолок.
- **Окружение:** движущиеся платформы (перенос по позе платформы между шагами), толчок динамических тел по массе.
- **Порядок шага:** `CharacterMotorUseCase.Step`.
- **Запросы физики:** `CapsuleMotionUseCase`.
- **Поведение:** `CharacterMotorBehaviour` (FixedTick, читает Values и пишет их обратно).
- **Настройки:** `Assets/Game/Configs/HeroMotorConfig.asset`. Пользователь поставил прыжок 4 м.

### 2.2 Камера от третьего лица — динамическая

Спецификация: `Docs/superpowers/specs/2026-12-11-dynamic-camera-design.md`.

- **Базовая камера:**
  - орбита мышью, плечо;
  - не уходит в стены (SphereCast);
  - мягкое следование на пружине: по горизонтали быстрее, по вертикали мягче;
  - угол обзора и дистанция растут к спринту, в приседе камера ближе;
  - доворот за спину, если мышь не трогали 1.2 с и персонаж бежит.

  Код: `ThirdPersonCameraBehaviour` + `CameraFollowUseCase`, `CameraFramingUseCase`, `CameraRecenterUseCase`, `OrbitCameraUseCase`.
- **Качание камеры** — `CameraShakeBehaviour`, поверх базовой позы:
  - бобинг — порт режима Bobbing из `C:\!!!Work\MayaScripts\SkeldarAnim\maya_camshake.py`: формула по скорости из исследований походки, форма шага маятник или пружина, толчок на каждый шаг;
  - Handheld — порт режима Handheld оттуда же: шум на B-сплайне, тремор, дрейф;
  - толчок приземления.

  Код: `CameraBobUseCase`, `CameraShakeUseCase`, общий шум `Shared/Math/SmoothNoiseUseCase`.
- **Пресеты качания** — ассеты `CameraShakeConfig` в `Assets/Game/Configs/CameraShake/`: Subtle, Standard, Action, Documentary.
  - Переключение в Play: F1–F4, имя пресета на 2.5 с слева вверху.
  - Стартовый — **Documentary** (выбор пользователя).
  - Общие ручки пресета: `master`, `bobbing`, `handheld`, `landing`.
  - Множители `walkScale` и `sprintScale`.
  - Ручки частей бобинга: подъём, вбок, кивок, поворот, крен, толчок шага, разброс.
- **Решения пользователя по камере:**
  - Крен горизонта выключен во всех пресетах («избавимся от горизонтальных наклонов»).
  - Documentary последовательно ослабляли. Сейчас: `master` 0.5, `bobbing` 0.35, Handheld медленнее вдвое (`handheldSpeed` 0.245), `landing` 1.25, `walkScale` 0.26, `sprintScale` 0.61. Последние два числа пользователь подстроил сам.
  - В `HeroCameraConfig` пользователь поставил стартовый наклон 5° и отход на спринте 0.55 м.

### 2.3 Анимация персонажа (тестовая)

Модель — **Paladin** из Mixamo (`Assets/Game/Models/Characters/Paladin/SK_Paladin.fbx`, текстуры вынуты в `Textures/`). Клипы — Mixamo «Pro Sword and Shield»: пак целиком лежит в `Assets/3rdParty/ProSwordAndShieldPack`, нужное скопировано в `Assets/Game/Animations/Characters/YBot/` под нашими именами.

- **Аватары.** Клипы импортируются на аватаре **Y Bot** (`Assets/Game/Models/Characters/YBot/SK_YBot.fbx`) — это их родной скелет. У Paladin свой аватар. Humanoid переносит анимацию между ними сам. Копировать аватар Paladin на клипы нельзя: у его скелета есть кости глаз, клипы не импортируются (см. грабли).
- **Root motion выключен.** У клипов в позу вложены поворот и высота, а перемещение XZ **не** вложено: оно уходит в root motion, и Animator его отбрасывает. Тело стоит над капсулой, двигает его мотор. Если включить Bake Into Pose XZ, тело за цикл уезжает от капсулы и отскакивает назад.
- **`AC_Hero`** — один слой:
  - `Locomotion` — смешивание по скорости: айдл (0) → ходьба (1.39 м/с) → бег (3.77 м/с). Быстрее бег проигрывается ускоренно (`MotionScale`), так получается спринт: отдельного клипа спринта нет;
  - присед: `CrouchDown` → `Crouch` (сидит) → `StandUp`. Ходьбы на корточках нет, в движении ноги скользят;
  - `Jump` — по триггеру: прыжок на месте или с разбега, по скорости;
  - `Landing` — при касании земли. Клип пользователя `Landing.fbx`, кадры 10–45: начало с полётом обрезано. На бегу приземление отдаёт бегу через ~0.2 с;
  - `SlashFull` — удар мечом **всем телом** (левая кнопка мыши).
- **Атака** (`CharacterAttackUseCase`):
  - только на земле и стоя (не в приседе);
  - пока идёт удар, персонаж стоит: движение и прыжок блокируются на `attackDuration` = 1.3 с в `HeroMotorConfig`;
  - повторный клик во время удара не срабатывает;
  - урона и попаданий нет, только анимация;
  - решение пользователя: «удары на бегу не нужны, всегда full body, персонаж статичен».
- **Код анимации:**
  - `CharacterAnimationInstaller` — отдельный инсталлер на том же объекте;
  - `CharacterAnimationBehaviour` — Tick плюс подписки на `Jumped` и `AttackRequested`;
  - `CharacterAnimationUseCase` — параметры и триггеры Animator.

### 2.4 Песочница

Сцена `Assets/Game/Scenes/CharacterSandbox.unity` из простых коробок:
- рампы 20/35/45/55°;
- лестницы 0.2/0.35/0.5 м;
- низкий проход 1.2 м;
- уступы и пропасти;
- челнок и карусель;
- ящики 10/50/500 кг;
- колонны и стена для проверки камеры.

Всё строит **`CharacterSandboxBuilder`** (меню `Tools/Character/Build Sandbox`, батч-вход `BuildBatch`, вход без диалогов `BuildIfClean`):
- материалы;
- конфиги — **только если их нет**, настройки пользователя сохраняются;
- пресеты качания — только если их нет;
- `PlayerControls.inputactions`;
- импорт и Animator (`CharacterAnimationBuilder`);
- префабы персонажа и камеры (`CharacterPrefabBuilder`);
- сцену.

**Сцену, префабы, контроллер и `.inputactions` руками не править:** при пересборке они создаются заново. Настройки — в конфигах.

## 3. Как работать с редактором

- **Открыть редактор:**

  ```
  "C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe" -projectPath "C:\!!!Work\CodeCraft_Character3D"
  ```

  Не через Hub и не через `unity open`.
- **Управление** — только через `unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" …`: `script eval`, `editor status`, `editor.playmode start/stop`, `console get`. Пакет `com.unity.pipeline` для этого стоит в манифесте.
- **Порт.** Инструменты `mcp__unity-editor-mcp__*` подключены к порту 7800. Это порт того редактора, что запустился первым, не обязательно нашего. Ими не пользоваться.
- **Компиляция:**
  - автообновление ассетов у пользователя выключено (`kAutoRefresh` false), поэтому после правки `.cs` нужен `AssetDatabase.Refresh()` через `script eval`;
  - первой строкой — проверка `EditorApplication.isPlaying`, **в Play не перекомпилировать**;
  - перекомпиляция в Play стоит «после окончания Play».
- **Пересборка после правок кода строителя:**

  ```
  unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'Game.EditorTools.CharacterSandboxBuilder.BuildBatch(); return "built";' --timeout 300
  ```

  Перед этим проверить, что сцена не изменена пользователем (см. грабли про URP).
- **Пользователь играет сам**, пока агент проверяет. Проверка — числами из скрипта: регистрировать `EditorApplication.update`, отключать `PlayerInputBridge`, писать результат в `AppDomain.CurrentDomain.SetData`, читать вторым вызовом. Снимков экрана не делать без просьбы.
- **Свой Play** после проверки закрывать.
- **Коммиты** — `прототип: …` по-русски, только свои пути. Правки пользователя в конфигах коммитить только с его согласия. Не пушить без просьбы.

## 4. Грабли (уже наступали)

1. **`script eval --internals true` ломает все следующие eval и `script run`** (ошибка телеметрии Pipeline `Asset path cannot be null or empty`). Лечится входом и выходом из Play — это перезагружает домен.
2. **URP сам добавляет `UniversalAdditionalCameraData` камере**, когда её выделяют в инспекторе. Сцена становится «грязной» без правок пользователя. Перед пересборкой сверить: на камере есть этот компонент, корней 6, у `Sandbox` 53 ребёнка — тогда можно пересобирать.
3. **Аватар чужой модели на клипы не копировать.** Если скелеты не совпадают, Unity отдаёт пустой список клипов, играет сырой `mixamo.com`, поза замирает или двигается половина тела. Теперь строитель в этом случае пишет ошибку, а не пустой список.
4. **Bake Into Pose XZ для клипов с перемещением не включать** (см. 2.3).
5. **В Mixamo-клипах свои скорости:** ходьба 1.39, бег 3.77, прыжок с разбега 2.87 м/с. Они вписаны в `CharacterAnimationBuilder` как пороги смешивания. Новые клипы надо замерить (`clip.averageSpeed`) **до** того, как вынимать перемещение.
6. **Клип приземления начинается с падения.** Начало обрезается по высоте корпуса (кривая `RootT.y`): касание там, где падение переходит в приседание.
7. **В `using UnityEngine` есть свой `Event`** (IMGUI). Atomic-событие без параметра писать полностью: `new Atomic.Elements.Event()`.

## 5. Что дальше (не сделано)

- **Ходьба на корточках** — нужен клип (Mixamo «Crouch Walk»). Встанет смешиванием по скорости в состояние приседа.
- **Полёт в цикле** («Falling Idle»). Прыжок пользователя длиннее клипа прыжка, и в конце полёта держится последняя поза. Падение без прыжка (сход с края) тоже сейчас без анимации.
- **Попадания и урон от удара** — нет, только анимация.
- **Чистовая движения персонажа** (пользователь его принял, но ещё не просил): EditMode-тесты публичных методов UseCase, проверка аллокаций в шаге мотора, приведение к `Project.md`.
- **Лишние ассеты:** копия Y Bot (`SK_YBot.fbx`) нужна как аватар клипов. Капсула-визуал на префабе скрыта, остаётся запасной вид без анимации.
- **Обновить Unity CLI** (`unity self-update`, 1.0.1 → 1.3.0) — по согласию пользователя.

## 6. Где что лежит

| Что | Где |
|---|---|
| Правила проекта | `Docs/Rules/Project.md` |
| Гайд по Atomic | `Docs/AtomicGuide/00-README.md` |
| Спецификации и планы | `Docs/superpowers/specs/`, `Docs/superpowers/plans/` |
| Движение персонажа | `Assets/Game/Scripts/Features/Character/{Motor,Jump,Crouch,Attack,Animation}` |
| Камера | `Assets/Game/Scripts/Features/Cameras/ThirdPerson/{Follow,Framing,Recenter,Shake}` |
| Платформы | `Assets/Game/Scripts/Features/Platforms` |
| Ввод | `Assets/Game/Scripts/Shared/Input` (`PlayerInputBridge`, `ShakePresetHotkeysBridge`) |
| Общие UseCase | `Assets/Game/Scripts/Shared/Math` (`RotateUseCase`, `SpringUseCase`, `SmoothNoiseUseCase`) |
| Строители | `Assets/Game/Scripts/Editor` |
| Конфиги | `Assets/Game/Configs` (`HeroMotorConfig`, `HeroCameraConfig`, `CameraShake/*`) |
| Модели и клипы | `Assets/Game/Models/Characters`, `Assets/Game/Animations/Characters/YBot` |
| Пак Mixamo целиком | `Assets/3rdParty/ProSwordAndShieldPack` |
