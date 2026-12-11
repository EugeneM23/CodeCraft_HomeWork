# Динамическая камера: план реализации

> Выполняет та же сессия, что писала план, сразу после него. Поэтому код здесь не повторяется. Шаги дают файлы, интерфейсы и формулы, а код пишется прямо в файлы. Прототип: проверка — компиляция и числа в Play, без тестов.

**Цель:** камера от третьего лица:
- мягко следует за персонажем;
- меняет угол обзора и дистанцию по скорости;
- сама доворачивает за спину;
- качается в такт шагам по алгоритму Bobbing из MayaScripts;
- проседает при приземлении.

**Спецификация:** `Docs/superpowers/specs/2026-12-11-dynamic-camera-design.md`.

## Общие ограничения

Те же, что в `2026-12-11-character-controller-3d.md`, раздел «Общие ограничения».

Редактор этого проекта сейчас открыт, поэтому компиляция идёт в нём:

```
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'if (UnityEditor.EditorApplication.isPlaying) return "abort: playing"; UnityEditor.AssetDatabase.Refresh(); return "refreshed";'
```

Затем дождаться конца компиляции и прочитать `console get`: ошибок нет, `compilationFailed: false`.

## Задача 1: следование, ракурс, доворот

**Файлы:**
- `Shared/Math/SpringUseCase.cs`:
  - `Damp(float, float, ref float, float time, float dt)`;
  - `Damp(Vector3, Vector3, ref Vector3, float time, float dt)` — обёртки SmoothDamp без состояния.
- `Features/Cameras/ThirdPerson/Follow/CameraFollowState.cs` — `point`, `velocity`.
- `Features/Cameras/ThirdPerson/Follow/CameraFollowUseCase.cs`:
  - `Start(Vector3)`;
  - `Follow(state, target, config, dt)` — x и z за `followTime`, y за `followTimeVertical`, отставание не больше `maxLag`.
- `Features/Cameras/ThirdPerson/Framing/CameraFramingState.cs` — `sprint`, `sprintVelocity`, `crouch`, `crouchVelocity`, `lookAhead`, `lookAheadVelocity`.
- `Features/Cameras/ThirdPerson/Framing/CameraFramingUseCase.cs`:
  - `Planar(Vector3)`;
  - `Step(state, planarVelocity, crouching, motor, config, dt)`: sprint = InverseLerp(walk, sprint, speed); lookAhead = planar / sprintSpeed · `lookAhead`, сглажено за `framingTime`;
  - `FieldOfView(state, config)` = `fieldOfView + sprintFieldOfView · sprint`;
  - `Distance(state, config)` = `distance + sprintDistance · sprint − crouchDistance · crouch`.
- `Features/Cameras/ThirdPerson/Recenter/CameraRecenterUseCase.cs`:
  - `IdleTime(idle, look, dt)`;
  - `Recenter(yaw, idle, planar, motor, config, dt)` — MoveTowardsAngle к курсу бега со скоростью `recenterSpeed · speed/sprintSpeed · ease`, где ease = Clamp01((idle − delay) / 0.5). Не работает быстрее медленного шага (`recenterMinSpeed`) и при угле больше `recenterMaxAngle`.
- `OrbitCameraUseCase`:
  - `Distance(...)` получает желаемую дистанцию параметром;
  - новый `Reachable(from, to, config)` — SphereCast от персонажа до сглаженной точки, чтобы отстающая точка не уходила в стену.
- `ThirdPersonCameraConfig` — разделы Follow, Framing, Recenter.
- `CameraAPI`:
  - вместо `CameraTarget` — `CameraSubject` (IEntity), `CameraLens` (Camera);
  - новые Values: `LookIdleTime`, `CameraFollow`, `CameraFraming`.
- `ThirdPersonCameraInstaller` — поля `_subject` (MonoEntity) и `_lens` (Camera) вместо `_target`.
- `ThirdPersonCameraBehaviour` — новый порядок: мышь → доворот → следование → ракурс → Reachable → плечо → стены → поза и угол обзора. Цель — `subject.GetCameraPivot()` в Init.
- Builder:
  - `CharacterPrefabBuilder.BuildCamera` ставит `_lens`;
  - `CharacterSandboxBuilder.BuildScene` ставит `_subject`.

## Задача 2: бобинг из Maya и толчок приземления

**Файлы** — все в `Features/Cameras/ThirdPerson/Shake/`.
- `GaitBob.cs` — `run`, `tempo` (шагов в минуту), `bob`, `side` (см), `nod`, `turn` (°), `softness` (0..1).
- `CameraShakePose.cs`:
  - `offset` (м: x вбок и z вперёд по курсу, y вверх мира) и `euler` (° в осях Unity: x — кивок вниз, y — вправо, z — верх влево);
  - сложение `+`.
- `CameraBobState.cs` — `phase` (шаги), `weight`, `time`.
- `CameraKickState.cs` — `age`, `drop`, `pitch`.
- `CameraBobUseCase.cs` — порт `maya_camshake.py`:
  - `FromSpeed` — таблицы `WALK_*` и `RUN_*` без изменений;
  - `StepShape` — ходьба из таблиц `static readonly` на 11 уровнях мягкости с размытием по гауссу, бег аналитически со своей нормировкой;
  - `Advance(state, speed, grounded, config, dt)` — фаза += темп/60 · dt; вес тянется к 1 на земле и в движении, иначе к 0, со скоростью `bobFade`;
  - `Pose(state, speed, config)` — подъём, качка, кивок, поворот, крен, толчок шага `Waves(τ, 0.2, min(0.5, шаг))`, разброс по Perlin, всё × `bobStrength` × вес.
  - Знаки переведены из Maya (−Z вперёд) в Unity: кивок вниз — +x, поворот к ударной ноге — +y при правой ноге, крен к опорной ноге — `−0.5 · lean · lateral`.
- `CameraShakeUseCase.cs`:
  - `Waves(t, wave, span)` — sin · (1 − t/span)^6, у первого гребня ровно 1;
  - `Kick(landingSpeed, config)`, `Age`, `KickPose`;
  - `Apply(transform, pose, yaw)`.
- `CameraShakeBehaviour.cs` — LateTick после базовой позы: Advance → Pose + KickPose → Apply. Подписан на `Landed` персонажа, отписка в Dispose.
- `ThirdPersonCameraConfig` — разделы Bobbing, Landing.
- `CameraAPI` — `CameraBob`, `CameraKick`.
- Инсталлер добавляет `CameraShakeBehaviour` после `ThirdPersonCameraBehaviour`.

## Задача 3: пересборка и проверка

1. Компиляция в редакторе.
2. `CharacterSandboxBuilder.BuildIfClean()` через `script eval` — ответ `built`.
3. Play. Одним скриптом снять:
   - угол обзора в покое — 60;
   - вес бобинга в покое — 0;
   - отставание точки взгляда в покое — около 0;
   - ошибок в консоли нет.
4. Коммиты `прототип: …` после задач 1, 2 и 3, отдать пользователю.
