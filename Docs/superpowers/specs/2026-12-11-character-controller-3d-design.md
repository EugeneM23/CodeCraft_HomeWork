# Контроллер персонажа для 3D от третьего лица

**Дата:** 2026-12-11
**Статус:** дизайн согласован с пользователем 2026-12-11, ждёт просмотра спецификации. Стадия — прототип (`Docs/Rules/Project.md` §0).

## 1. Задача

Сделать на Atomic 3.0 контроллер персонажа для 3D с камерой от третьего лица. Персонаж:

- ходит относительно камеры, бегает (спринт) и приседает;
- прыгает и падает, с coyote time и буфером прыжка;
- ходит по склонам до предельного угла, а с более крутых соскальзывает;
- шагает на ступени и не подпрыгивает на спусках;
- ездит на движущихся платформах;
- толкает физические ящики.

Вся игровая логика — в статических UseCase (`Project.md` §2). Персонаж в первом прототипе — капсула с «носом». Человек с анимациями — следующий шаг, после того как движение устроит пользователя.

## 2. Решения пользователя (2026-12-11)

| Вопрос | Решение |
|---|---|
| Что в ветке | Чистый проект: только Atomic, Odin, URP, Input System и правила. Ветка `character/develop` без истории воксельной игры |
| Вид | От третьего лица: камера за спиной, мышь вращает её вокруг персонажа, WASD относительно камеры, персонаж разворачивается по ходу |
| Первый прототип | Ходьба и камера плюс прыжок и падение, спринт и присед, склоны и ступени, платформы и ящики |
| Внешность | Сначала капсула, человек с анимациями — потом |
| Физика | Своё кинематическое тело: kinematic Rigidbody + CapsuleCollider, collide-and-slide на `CapsuleCast` |
| Контексты | Пока без GameContext и PlayerContext: две сущности (персонаж, камера) и мост ввода |

## 3. Устройство

### 3.1. Сборки и папки

Сборка `Game` (`Assets/Game/Scripts`, `namespace Game`), редакторская `Game.Editor` (`Assets/Game/Scripts/Editor`, `namespace Game.EditorTools`). Обе ссылаются на `Atomic.Elements`, `Atomic.Entities`, `Unity.InputSystem`; `Game.Editor` — ещё и на `Game`.

```
Assets/Game/
  Scripts/
    Game.asmdef
    Declarations/EntityAPI.cs                 общие ключи: Transform, GameObject
    Features/Character/
      CharacterAPI.cs                         ключи персонажа
      CharacterInstaller.cs                   собирает персонажа
      CharacterMotorConfig.cs                 ScriptableObject с настройками
      Motor/  CharacterMotorBehaviour.cs      FixedTick: зовёт UseCase по порядку
              CharacterMotorUseCase.cs        земля, скольжение, ступень, прилипание, выталкивание
              LocomotionUseCase.cs            скорость по вводу, разгон, air control
              GroundHit.cs                    результат проверки земли (struct)
              PlatformAnchor.cs               где стоим на платформе (struct)
              PlatformRideUseCase.cs          перенос вместе с платформой
              PushUseCase.cs                  толчок динамических тел
      Jump/   JumpUseCase.cs                  буфер, coyote, скорость прыжка, гравитация
      Crouch/ CharacterCrouchBehaviour.cs     Tick: плавная высота капсулы и точки камеры
              CrouchUseCase.cs                можно ли встать, высота капсулы
      Facing/ CharacterFacingBehaviour.cs     FixedTick: разворот по ходу
    Features/Cameras/ThirdPerson/
      CameraAPI.cs
      ThirdPersonCameraInstaller.cs
      ThirdPersonCameraConfig.cs
      ThirdPersonCameraBehaviour.cs           LateTick
      OrbitCameraUseCase.cs                   поворот, точка взгляда, столкновение камеры
    Features/Platforms/
      PlatformAPI.cs
      MovingPlatformInstaller.cs
      MovingPlatformBehaviour.cs              FixedTick
      MovingPlatformUseCase.cs                поза платформы по времени
    Shared/Input/PlayerInputBridge.cs         MonoBehaviour: Input System → Values
    Shared/Math/RotateUseCase.cs              поворот к направлению с угловой скоростью
    Editor/
      Game.Editor.asmdef
      CharacterSandboxBuilder.cs              строит префабы, конфиги и сцену песочницы
  Configs/   HeroMotorConfig.asset, HeroCameraConfig.asset
  Input/     PlayerControls.inputactions
  Materials/ MT_Ground, MT_Ramp, MT_Platform, MT_Prop, MT_Character
  Prefabs/   Character/Character_01.prefab, Cameras/ThirdPersonCamera_01.prefab
  Scenes/    CharacterSandbox.unity
```

Имена файлов окончательно уточняет план. Если два UseCase окажутся одной темой, их сливают (`Project.md` §2, п. 7).

### 3.2. Сущности

**Персонаж** — `MonoEntity` + `CharacterInstaller`, префаб `Character_01`.

- На корне: kinematic `Rigidbody` (интерполяция Interpolate, без гравитации), `CapsuleCollider` (радиус 0.35, высота 1.8, низ в нуле), слой `Character`.
- Дочерние объекты: `Visual` (капсула без коллайдера и «нос» спереди) и `CameraPivot` (точка, за которой следит камера, на высоте 1.6 м).

| Ключ | Тип | Что |
|---|---|---|
| `CharacterBody` | `Rigidbody` | тело |
| `CharacterCapsule` | `CapsuleCollider` | капсула |
| `CameraPivot` | `Transform` | точка взгляда камеры |
| `MotorConfig` | `CharacterMotorConfig` | настройки |
| `MoveInput` | `IVariable<Vector3>` | желаемое направление в мире, длина до 1 |
| `SprintInput`, `CrouchInput` | `IVariable<bool>` | кнопки зажаты |
| `JumpBuffer` | `IVariable<float>` | сколько секунд ещё живёт нажатие прыжка |
| `Velocity` | `IVariable<Vector3>` | скорость тела |
| `IsGrounded` | `IReactiveVariable<bool>` | стоит на земле |
| `GroundNormal` | `IVariable<Vector3>` | нормаль земли |
| `TimeSinceGrounded` | `IVariable<float>` | для coyote time |
| `IsCrouching` | `IReactiveVariable<bool>` | сидит |
| `Platform` | `IVariable<PlatformAnchor>` | на чём стоит и где |
| `Jumped` | `IEvent` | прыгнул |
| `Landed` | `IEvent<float>` | приземлился, скорость удара |

**Камера** — `MonoEntity` + `ThirdPersonCameraInstaller`, префаб `ThirdPersonCamera_01` (Camera, AudioListener).

| Ключ | Тип | Что |
|---|---|---|
| `CameraTarget` | `Transform` | `CameraPivot` персонажа |
| `CameraConfig` | `ThirdPersonCameraConfig` | настройки |
| `LookInput` | `IVariable<Vector2>` | смещение мыши за кадр |
| `CameraYaw`, `CameraPitch` | `IVariable<float>` | углы, градусы |
| `CameraDistance` | `IVariable<float>` | текущее расстояние после столкновений |

**Платформа** — `MonoEntity` + `MovingPlatformInstaller`, kinematic `Rigidbody`, слой `Platform`. Values: точка старта, смещение, период, скорость вращения, время. Поведение в FixedTick зовёт `MovingPlatformUseCase.Evaluate` и двигает тело `MovePosition` и `MoveRotation`.

**Мост ввода** — `PlayerInputBridge` (MonoBehaviour в сцене).

- Ссылки: сущности персонажа и камеры, `InputActionReference` на Move, Look, Jump, Sprint, Crouch.
- В `Update`:
  - WASD переводится в мир по `CameraYaw` через `LocomotionUseCase.ToWorldDirection`;
  - ввод пишется в Values;
  - нажатие прыжка ставит `JumpBuffer = jumpBufferTime`;
  - Look копится в `LookInput`.
- Захватывает курсор, Esc отпускает, клик возвращает.

Тики — штатный `TickableManager` Atomic (`MonoEntity` с Unity Lifecycle). Нашего GameLoop и паузы нет.

### 3.3. Шаг мотора

`CharacterMotorBehaviour.OnFixedTick` — тонкий: читает Values, по очереди зовёт UseCase и пишет результат. Буферы `RaycastHit[]` и `Collider[]` принадлежат поведению.

1. **Платформа.** `PlatformRideUseCase.Carry`. Если в прошлом шаге стояли на платформе, точка якоря в её локальных координатах переводится в мир. Разница со старой позицией — сдвиг персонажа. Поворот платформы вокруг вертикали поворачивает персонажа.
2. **Выталкивание.** `CharacterMotorUseCase.Depenetrate`: `OverlapCapsuleNonAlloc` + `Physics.ComputePenetration`, если в капсулу въехала платформа или ящик.
3. **Земля.** `CharacterMotorUseCase.ProbeGround`: `CapsuleCast` вниз на `groundProbeDistance` с зазором `skinWidth`.
   - Землёй считается поверхность с углом до `slopeLimit`.
   - На более крутой поверхности персонаж не стоит на земле: гравитация тянет его вниз вдоль склона.
   - Результат — `GroundHit`: стоит ли на земле, нормаль, коллайдер, точка.
   - Переход с «не на земле» на «на земле» вызывает `Landed` в итоге шага (п. 10).
4. **Скорость по вводу.** `LocomotionUseCase.Accelerate`.
   - Целевая скорость = `MoveInput` × скорость режима: присед, спринт или ходьба. Спринта в приседе нет.
   - Горизонтальная скорость тянется к целевой `MoveTowards`: на земле с `groundAcceleration` / `groundDeceleration`, в воздухе с `airAcceleration`.
   - На земле скорость кладётся на плоскость склона, так при беге вниз персонаж не отрывается.
5. **Прыжок и гравитация.** `JumpUseCase`. Каждый шаг `JumpBuffer` уменьшается на `dt`, `TimeSinceGrounded` вне земли растёт на `dt`, на земле равен нулю.
   - Прыжок возможен, если `JumpBuffer > 0` и (на земле или `TimeSinceGrounded <= coyoteTime`).
   - Вертикальная скорость прыжка v = √(2·g·jumpHeight). Буфер и coyote гасятся, вызывается `Jumped`.
   - Вне земли действует гравитация `gravity`. Когда персонаж падает (vy < 0), она умножается на `fallGravityMultiplier`. Скорость падения ограничена `maxFallSpeed`.
   - Прыжок с платформы добавляет её скорость.
6. **Перемещение.** `CharacterMotorUseCase.Move`: collide-and-slide.
   - До `maxSlideIterations` итераций `CapsuleCast` по оставшемуся смещению. При ударе персонаж встаёт на `skinWidth` перед препятствием, а остаток смещения проецируется на плоскость препятствия.
   - На земле крутой склон и стена считаются вертикальной стеной: проекция без вертикальной составляющей, чтобы не «залезать» на них.
   - Если удар в стену на земле, сначала пробуем ступень (п. 7).
   - Попадание в динамический Rigidbody запоминается для толчка (п. 9).
7. **Ступень.** `CharacterMotorUseCase.TryStepUp`: три шага — вверх на `stepHeight`, вперёд на остаток, вниз до земли. Шаг засчитывается, если внизу земля с допустимым углом и подъём не больше `stepHeight`. Иначе обычное скольжение.
8. **Прилипание.** `CharacterMotorUseCase.SnapToGround`. Если в прошлом шаге стояли на земле и не прыгали, `CapsuleCast` вниз до `snapDistance` опускает персонажа на землю. Так персонаж не отрывается на спусках и рёбрах ступеней.
9. **Толчок.** `PushUseCase.Push`. Для каждого задетого динамического тела:
   - скорость тела вдоль направления толчка тянется к скорости персонажа;
   - импульс за шаг ограничен `maxPushForce · dt`;
   - лёгкий ящик идёт вместе с персонажем, тяжёлый ползёт, неподъёмный (500 кг) трение не отпускает.
10. **Итог.** Тело двигается `Rigidbody.MovePosition` — так работает интерполяция. Пишутся `Velocity`, `IsGrounded`, `GroundNormal`, `TimeSinceGrounded`, `Platform`. Якорь платформы перезаписывается от новой позиции.

**Присед** — `CharacterCrouchBehaviour` (Tick) и `CrouchUseCase`.

- `CrouchInput` зажат — сесть: целевая высота `crouchHeight`.
- Отпущен — встать, если `CrouchUseCase.CanStandUp`: `CheckCapsule` полной высоты свободен. Иначе остаёмся сидеть.
- Высота капсулы и `CameraPivot` плавно идут к целевой со скоростью `crouchTransitionSpeed`. Низ капсулы стоит на месте.

**Разворот** — `CharacterFacingBehaviour` (FixedTick). `RotateUseCase.RotateTowards` поворачивает тело к горизонтальной `Velocity` (а без скорости — к `MoveInput`) с угловой скоростью `facingSpeed`, через `Rigidbody.MoveRotation`.

### 3.4. Камера

`ThirdPersonCameraBehaviour.OnLateTick` зовёт `OrbitCameraUseCase`:

1. `Rotate`: yaw += LookInput.x · sensitivity, pitch −= LookInput.y · sensitivity. Pitch ограничен от `minPitch` (−30°) до `maxPitch` (70°). `LookInput` обнуляется.
2. `PivotPosition`: `CameraTarget.position` + вправо по камере на `shoulderOffset`.
3. `ResolveDistance`: `SphereCast` радиусом `collisionRadius` от точки взгляда к желаемой позиции на `distance`, кроме слоя `Character`.
   - При ударе камера встаёт сразу перед препятствием, не меньше `minDistance`.
   - Без удара плавно возвращается со скоростью `returnSpeed`.
4. Камера ставится в позицию и смотрит на точку взгляда.

Камера идёт за интерполированной позой `CameraPivot` в LateTick, поэтому не дрожит.

### 3.5. Настройки по умолчанию

`CharacterMotorConfig` (`HeroMotorConfig.asset`). Правится в инспекторе прямо в Play.

| Поле | Значение | Поле | Значение |
|---|---|---|---|
| `walkSpeed` | 4 м/с | `slopeLimit` | 45° |
| `sprintSpeed` | 7 м/с | `stepHeight` | 0.35 м |
| `crouchSpeed` | 2 м/с | `snapDistance` | 0.3 м |
| `groundAcceleration` | 40 м/с² | `groundProbeDistance` | 0.1 м |
| `groundDeceleration` | 50 м/с² | `skinWidth` | 0.02 м |
| `airAcceleration` | 10 м/с² | `maxSlideIterations` | 4 |
| `jumpHeight` | 1.2 м | `standHeight` | 1.8 м |
| `gravity` | 25 м/с² | `crouchHeight` | 1.0 м |
| `fallGravityMultiplier` | 1.6 | `radius` | 0.35 м |
| `maxFallSpeed` | 40 м/с | `crouchTransitionSpeed` | 8 м/с |
| `coyoteTime` | 0.12 с | `facingSpeed` | 720 °/с |
| `jumpBufferTime` | 0.15 с | `maxPushForce` | 800 Н |
| `collisionMask` | всё, кроме `Character` | | |

`ThirdPersonCameraConfig` (`HeroCameraConfig.asset`):

| Поле | Значение |
|---|---|
| `distance` | 4 м |
| `minDistance` | 0.5 м |
| `shoulderOffset` | 0.35 м |
| `sensitivity` | 0.12 °/пиксель |
| `minPitch`, `maxPitch` | −30°, 70° |
| `collisionRadius` | 0.2 м |
| `returnSpeed` | 6 м/с |
| `collisionMask` | всё, кроме `Character` |

### 3.6. Ввод

`PlayerControls.inputactions`, карта `Player`:

| Действие | Клавиатура и мышь | Геймпад |
|---|---|---|
| Move | WASD | левый стик |
| Look | смещение мыши | правый стик |
| Jump | Space | South |
| Sprint | Left Shift | нажатие левого стика |
| Crouch | Left Ctrl, C | East |

Активный ввод — только новый Input System (`activeInputHandler: 1`).

## 4. Песочница `CharacterSandbox`

Сцену, префабы, конфиги и материалы строит `CharacterSandboxBuilder` (меню `Tools/Character/Build Sandbox`). Пересборка повторяема, ручных правок в сцене нет. Всё из простых коробок Unity. В сцене: направленный свет, URP-объём со стандартным профилем, персонаж, камера, мост ввода.

| Участок | Что проверяет |
|---|---|
| Пол 60×60 м, слой `Ground` | ходьба, спринт, разворот |
| Рампы 20°, 35°, 45°, 55° шириной 3 м, наверху площадка | склон до 45° проходится, на 55° соскальзывает |
| Лестницы: подъём ступени 0.2, 0.35, 0.5 м | на 0.2 и 0.35 шагает, на 0.5 нужен прыжок; на спуске не подпрыгивает |
| Проход высотой 1.2 м и длиной 4 м | присед; внутри встать нельзя |
| Уступы 0.5, 1.0, 1.5 м и пропасти 2, 3, 4 м | прыжок, coyote time, буфер |
| Платформа: 6 м туда-сюда за 6 с | езда, прыжок с платформы |
| Вращающаяся площадка 4×4 м, 30 °/с | поворот вместе с платформой |
| Ящики 1 м — 10 и 50 кг, ящик 1.5 м — 500 кг, слой `Prop` | толчок по массе |
| Стены и колонны рядом с проходом | камера не уходит в стену |

## 5. Как проверяем (прототип)

1. Компиляция без ошибок.
2. Сборка песочницы `Tools/Character/Build Sandbox`, в консоли нет ошибок и пропавших скриптов.
3. Пользователь играет в редакторе этой папки и говорит, что поправить.
4. Я проверяю числами через `unity cmd --project-path … script eval`, одним скриптом за раз. Например: `IsGrounded` и `GroundNormal` на каждой рампе, высота после ступени, смещение персонажа на платформе за секунду.

Снимков экрана нет, тестов и замеров нет (`Project.md` §0). Числа в конфигах правятся итерациями по словам пользователя.

Чистовая (после «устраивает»): EditMode-тесты публичных методов UseCase, проверка аллокаций в шаге мотора, приведение к `Project.md`.

## 6. Риски

- **Задержка на платформе на один шаг физики.** Порядок тика сущностей в `TickableManager` не задан. Поэтому персонаж берёт сдвиг платформы из её позы между своими шагами, а не из её скорости. В худшем случае он отстаёт на один шаг (около 6 см при 3 м/с) — ровно, без дрожи. Если будет заметно, платформы получат ранний порядок тика или своё поле скорости.
- **Края collide-and-slide.** Углы между коробками, швы пола, острые рёбра ступеней. Лечится подстройкой `skinWidth` и `groundProbeDistance` и проверкой нормали дополнительным `Raycast`. Время на подстройку закладываем.
- **Интерполяция kinematic-тела** работает только при движении через `MovePosition` и `MoveRotation`. Прямо в `transform` тела не пишем; присед меняет только капсулу и `CameraPivot`.
- **Odin.** Defines `ODIN_INSPECTOR…` стоят в ProjectSettings, Odin поддерживает их сам. Без Odin Atomic работает, но инспектор сущностей беднее.

## 7. Что не входит

- Человек с анимациями, IK ног, звук шагов — следующий шаг.
- Режим прицеливания и стрейф относительно камеры, лазание, плавание, рывок.
- Контексты Game/Player, меню, сохранения, сеть.
- Тесты и замеры — только на чистовой стадии.
