# Контроллер персонажа 3D: план реализации

> **Для исполнителей-агентов:** обязательный навык — superpowers:subagent-driven-development (рекомендуется) или superpowers:executing-plans. Шаги отмечаются чекбоксами (`- [ ]`).

**Цель:** капсула от третьего лица на Atomic 3.0. Она ходит, бегает, приседает, прыгает (coyote time, буфер), держит склоны до 45°, шагает на ступени до 0.35 м, ездит на платформах и толкает ящики. Песочница из коробок собирается одной командой.

**Устройство:**
- Персонаж, камера и платформа — `MonoEntity` с инсталлерами.
- Шаг физики персонажа:
  - порядок шагов — `CharacterMotorUseCase.Step`;
  - запросы физики капсулы — `CapsuleMotionUseCase`;
  - поведение `CharacterMotorBehaviour` только читает Values, зовёт UseCase и пишет результат.
- Ввод идёт через MonoBehaviour-мост `PlayerInputBridge`.
- Сцену, префабы и конфиги строит редакторский `CharacterSandboxBuilder`.

**Стек:** Unity 6000.3.28f1, URP 17.3, Input System 1.20.1 (только новый ввод), Atomic 3.0 (`Assets/Plugins/Atomic`, генератор `[EntityExtensionsAPI]`), Odin.

Спецификация: `Docs/superpowers/specs/2026-12-11-character-controller-3d-design.md`.

## Общие ограничения

- **Прототип (`Docs/Rules/Project.md` §0).** Тестов и замеров не пишем — это решение пользователя, оно сильнее TDD из навыка. Проверка каждой задачи: компиляция без `error CS`. Последняя задача — проверка числами в Play и игра пользователя.
- **Логика — только в `public static class …UseCase` без изменяемых статических полей.** Поведения, инсталлеры и мост тонкие. Буферы запросов физики принадлежат поведению и передаются параметром.
- **Код:**
  - `namespace Game` у всей сборки `Game`, `namespace Game.EditorTools` у `Game.Editor`;
  - один верхнеуровневый тип на файл, имя файла = имени типа;
  - поля `_camelCase`, константы `UPPER_SNAKE`, `static readonly` — PascalCase;
  - публичные поля конфигов и структур данных — camelCase;
  - код и комментарии — на английском.
- **В `using UnityEngine` есть свой `Event` (IMGUI).** Atomic-событие без параметра пишем полностью: `new Atomic.Elements.Event()`.
- **`Assets/Plugins/**` не трогаем.**
- **Unity:**
  - этим редактором управляем только через `unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" …`;
  - инструменты `mcp__unity-editor-mcp__*` ведут в чужой редактор — не пользоваться;
  - батч-компиляция — только когда редактор этого проекта закрыт;
  - не перекомпилировать в Play.
- **Коммиты** — в ветку `character/develop`, только свои пути, сообщение `прототип: …` и строка `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Не пушить.
- **Рабочая папка всех команд:** `C:\!!!Work\CodeCraft_Character3D` (в Git Bash — `/c/!!!Work/CodeCraft_Character3D`).

### Батч-компиляция (используется в задачах 1–6)

Сначала проверить, что редактора этого проекта нет: `unity status` не показывает строку с `CodeCraft_Character3D`. Затем:

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
"/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe" -batchmode -nographics -quit \
  -projectPath "C:/!!!Work/CodeCraft_Character3D" -logFile "C:/!!!Work/CodeCraft_Character3D/Logs/batch-compile.log"; echo "exit=$?"
grep -E "error CS|Scripts have compiler errors" Logs/batch-compile.log
```

Ожидается `exit=0` и пустой вывод `grep`. Займёт 1–3 минуты. Запускать с внешним таймаутом 15 минут.

## Отличия от спецификации, принятые в плане

Спецификация оставляла имена файлов плану (§3.1).

- Шаг мотора разделён:
  - `CharacterMotorUseCase.Step` — порядок правил;
  - `CapsuleMotionUseCase` — запросы капсулы: земля, скольжение, ступень, прилипание, выталкивание.
- Разворот по ходу — последний шаг `CharacterMotorUseCase.Step`, без отдельного `CharacterFacingBehaviour`. Так поворот платформы и разворот идут одним `MoveRotation`, а не перетирают друг друга.
- Добавлены структуры-параметры: `CapsuleQuery`, `MotorState`, `MotorInput`, `PushContact`.
- Добавлены ключи и поля:
  - ключ `CharacterVisual` — присед сжимает видимую капсулу;
  - `pivotBelowTop` в конфиге мотора;
  - `startPitch` в конфиге камеры.
- Ключ платформы `PlatformPath` хранит структуру `PlatformRoute`. Имя ключа не совпадает с именем типа.
- Толчок ящика не гасит скорость персонажа «в ящик». Иначе толчок каждый шаг шёл бы только с разгоном одного шага.

## Файлы

```
Packages/manifest.json                                   + com.unity.pipeline (нужен unity cmd)
Assets/Game/Scripts/Game.asmdef
Assets/Game/Scripts/Declarations/EntityAPI.cs            Transform
Assets/Game/Scripts/Shared/Math/RotateUseCase.cs         разворот к направлению
Assets/Game/Scripts/Features/Character/
  CharacterAPI.cs                                        ключи персонажа
  CharacterMotorConfig.cs                                настройки мотора
  CharacterInstaller.cs                                  сборка персонажа
  Motor/CapsuleQuery.cs                                  что нужно запросам капсулы
  Motor/GroundHit.cs                                     результат проверки земли
  Motor/PushContact.cs                                   задетое динамическое тело
  Motor/PlatformAnchor.cs                                где стоим на платформе
  Motor/MotorState.cs                                    состояние шага мотора
  Motor/MotorInput.cs                                    ввод шага мотора
  Motor/CapsuleMotionUseCase.cs                          запросы капсулы
  Motor/LocomotionUseCase.cs                             скорость по вводу
  Motor/PlatformRideUseCase.cs                           перенос с платформой
  Motor/PushUseCase.cs                                   толчок тел
  Motor/CharacterMotorUseCase.cs                         порядок шага
  Motor/CharacterMotorBehaviour.cs                       FixedTick
  Jump/JumpUseCase.cs                                    прыжок, гравитация, буфер
  Crouch/CrouchUseCase.cs                                присед
  Crouch/CharacterCrouchBehaviour.cs                     Tick
Assets/Game/Scripts/Features/Cameras/ThirdPerson/
  CameraAPI.cs, ThirdPersonCameraConfig.cs, OrbitCameraUseCase.cs,
  ThirdPersonCameraBehaviour.cs, ThirdPersonCameraInstaller.cs
Assets/Game/Scripts/Features/Platforms/
  PlatformAPI.cs, PlatformRoute.cs, MovingPlatformUseCase.cs,
  MovingPlatformBehaviour.cs, MovingPlatformInstaller.cs
Assets/Game/Scripts/Shared/Input/PlayerInputBridge.cs
Assets/Game/Scripts/Editor/
  Game.Editor.asmdef, EntityWiring.cs, SandboxMaterials.cs, PlayerControlsBuilder.cs,
  CharacterPrefabBuilder.cs, SandboxGeometryBuilder.cs, CharacterSandboxBuilder.cs
Генерируются строителем: Assets/Game/{Configs,Input,Materials/Sandbox,Prefabs,Scenes}/…
```

---

### Задача 1: Подготовка проекта

**Файлы:**
- Изменить: `Packages/manifest.json`
- Создать: `Assets/Game/Scripts/Game.asmdef`, `Assets/Game/Scripts/Declarations/EntityAPI.cs`

**Интерфейсы:**
- Даёт: сборку `Game` (ссылки `Atomic.Elements`, `Atomic.Entities`, `Unity.InputSystem`) и ключ `EntityAPI.Transform` → `entity.AddTransform(Transform)`, `entity.GetTransform()`.

- [ ] **Шаг 1: добавить пакет Pipeline.** Без него `unity cmd` не подключится к редактору. В `Packages/manifest.json` в `dependencies` после `"com.unity.mathematics": "1.3.3",` вставить строку:

```json
    "com.unity.pipeline": "0.10.0-exp.1",
```

- [ ] **Шаг 2: создать `Assets/Game/Scripts/Game.asmdef`**

```json
{
    "name": "Game",
    "rootNamespace": "Game",
    "references": [
        "Atomic.Elements",
        "Atomic.Entities",
        "Unity.InputSystem"
    ],
    "includePlatforms": [],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Шаг 3: создать `Assets/Game/Scripts/Declarations/EntityAPI.cs`**

```csharp
using Atomic.Entities;

namespace Game
{
    /// <summary>
    /// Keys every kind of entity may have. The Add/Get/Set/Has/Del extension methods are generated into this
    /// partial class at compile time by Atomic's EntityAPIGenerator.
    /// </summary>
    [EntityExtensionsAPI]
    public static partial class EntityAPI
    {
        public static readonly ValueKey<IEntity, UnityEngine.Transform> Transform = new(nameof(Transform));
    }
}
```

- [ ] **Шаг 4: батч-компиляция** (раздел «Батч-компиляция»). Ожидается `exit=0`, без `error CS`. В `Packages/packages-lock.json` появится `com.unity.pipeline`.

- [ ] **Шаг 5: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Packages/manifest.json Packages/packages-lock.json Assets/Game.meta Assets/Game/Scripts.meta Assets/Game/Scripts/Game.asmdef Assets/Game/Scripts/Game.asmdef.meta Assets/Game/Scripts/Declarations.meta Assets/Game/Scripts/Declarations
git commit -m "прототип: сборка Game, пакет Pipeline для unity cmd

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Если каких-то `.meta` нет (Unity создаёт их при импорте), `git add` назовёт их — добавить существующие, проверив `git status --short`.

---

### Задача 2: Логика мотора — ключи, конфиг, структуры, UseCase

**Файлы:** создать всё ниже в `Assets/Game/Scripts/`.

**Интерфейсы:**
- Берёт: `EntityAPI` (задача 1).
- Даёт:
  - **ключи `CharacterAPI`:** `CharacterBody` Rigidbody, `CharacterCapsule` CapsuleCollider, `CameraPivot` Transform, `CharacterVisual` Transform, `MotorConfig` CharacterMotorConfig, `MoveInput` IVariable<Vector3>, `SprintInput` IVariable<bool>, `CrouchInput` IVariable<bool>, `JumpBuffer` IVariable<float>, `Velocity` IVariable<Vector3>, `IsGrounded` IReactiveVariable<bool>, `GroundNormal` IVariable<Vector3>, `TimeSinceGrounded` IVariable<float>, `IsCrouching` IReactiveVariable<bool>, `Platform` IVariable<PlatformAnchor>, `Jumped` IEvent, `Landed` IEvent<float>;
  - **шаг мотора:** `CharacterMotorUseCase.Step(ref MotorState, in MotorInput, in CapsuleQuery, CharacterMotorConfig, float dt, List<PushContact>)`;
  - **остальные UseCase:** `PushUseCase.PushAll(List<PushContact>, float maxForce, float dt)`, `LocomotionUseCase.ToWorldDirection(Vector2, float yaw)`, `JumpUseCase.RequestJump(IEntity)`, `RotateUseCase.TurnTowards(Quaternion, Vector3, float, float)`.

- [ ] **Шаг 1: `Features/Character/CharacterMotorConfig.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>The character motor's tuning: speeds, jump, ground rules, capsule, pushing.</summary>
    [CreateAssetMenu(menuName = "Game/Character/Motor Config", fileName = "CharacterMotorConfig")]
    public sealed class CharacterMotorConfig : ScriptableObject
    {
        [Header("Speed")]
        [Min(0)] public float walkSpeed = 4f;
        [Min(0)] public float sprintSpeed = 7f;
        [Min(0)] public float crouchSpeed = 2f;
        [Tooltip("How fast the body gets to the input speed on the ground, m/s².")]
        [Min(0)] public float groundAcceleration = 40f;
        [Tooltip("How fast the body stops on the ground without input, m/s².")]
        [Min(0)] public float groundDeceleration = 50f;
        [Tooltip("Air control: how fast the horizontal speed changes in the air, m/s².")]
        [Min(0)] public float airAcceleration = 10f;

        [Header("Jump and fall")]
        [Min(0)] public float jumpHeight = 1.2f;
        [Min(0)] public float gravity = 25f;
        [Tooltip("Gravity multiplier while falling: above 1 makes the fall heavier than the rise.")]
        [Min(1)] public float fallGravityMultiplier = 1.6f;
        [Min(0)] public float maxFallSpeed = 40f;
        [Tooltip("How long after leaving the ground a jump still works, s.")]
        [Min(0)] public float coyoteTime = 0.12f;
        [Tooltip("How long a jump press waits for the ground, s.")]
        [Min(0)] public float jumpBufferTime = 0.15f;

        [Header("Ground")]
        [Tooltip("The steepest slope the character stands and walks on, degrees; steeper ones it slides down.")]
        [Range(0, 89)] public float slopeLimit = 45f;
        [Tooltip("The highest step the character walks up without jumping, m.")]
        [Min(0)] public float stepHeight = 0.35f;
        [Tooltip("How far down the body is pulled to stay on the ground over slopes and step edges, m.")]
        [Min(0)] public float snapDistance = 0.3f;
        [Tooltip("How far below the capsule the ground is still found, m.")]
        [Min(0)] public float groundProbeDistance = 0.1f;
        [Tooltip("The gap kept between the capsule and what it touches, m.")]
        [Min(0.001f)] public float skinWidth = 0.02f;
        [Range(1, 8)] public int maxSlideIterations = 4;
        [Tooltip("What the capsule collides with. Must leave out the Character layer.")]
        public LayerMask collisionMask = ~0;

        [Header("Capsule")]
        [Min(0.05f)] public float radius = 0.35f;
        [Min(0.1f)] public float standHeight = 1.8f;
        [Min(0.1f)] public float crouchHeight = 1f;
        [Tooltip("How fast the capsule grows or shrinks when standing up or crouching, m/s.")]
        [Min(0)] public float crouchTransitionSpeed = 8f;
        [Tooltip("How far below the top of the capsule the camera looks from, m.")]
        [Min(0)] public float pivotBelowTop = 0.2f;

        [Header("Facing")]
        [Tooltip("How fast the body turns to the input direction, degrees/s.")]
        [Min(0)] public float facingSpeed = 720f;

        [Header("Pushing")]
        [Tooltip("The most force the character pushes a dynamic body with, N.")]
        [Min(0)] public float maxPushForce = 800f;
    }
}
```

- [ ] **Шаг 2: структуры `Features/Character/Motor/`** — пять файлов.

`CapsuleQuery.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>
    /// What the capsule queries need: its size, the gap it keeps, what it collides with, its own collider to skip and
    /// the buffers the queries fill. The buffers belong to the behaviour, so the queries do not allocate.
    /// </summary>
    public readonly struct CapsuleQuery
    {
        public readonly float height;
        public readonly float radius;
        public readonly float skin;
        public readonly LayerMask mask;
        public readonly Collider self;
        public readonly RaycastHit[] hits;
        public readonly Collider[] overlaps;

        public CapsuleQuery(float height, float radius, float skin, LayerMask mask, Collider self, RaycastHit[] hits,
            Collider[] overlaps)
        {
            this.height = height;
            this.radius = radius;
            this.skin = skin;
            this.mask = mask;
            this.self = self;
            this.hits = hits;
            this.overlaps = overlaps;
        }
    }
}
```

`GroundHit.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>What is under the capsule: walkable or not, its surface normal, the contact and the collider.</summary>
    public struct GroundHit
    {
        public bool isGrounded;
        public Vector3 normal;
        public Vector3 point;
        public Collider collider;

        public static GroundHit None => new() { normal = Vector3.up };
    }
}
```

`PushContact.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>A dynamic body the capsule ran into this step: where, which way and how fast it was going into it.</summary>
    public readonly struct PushContact
    {
        public readonly Rigidbody body;
        public readonly Vector3 point;
        public readonly Vector3 direction;
        public readonly float speed;

        public PushContact(Rigidbody body, Vector3 point, Vector3 direction, float speed)
        {
            this.body = body;
            this.point = point;
            this.direction = direction;
            this.speed = speed;
        }
    }
}
```

`PlatformAnchor.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where the character stood on a kinematic body at the end of the last step, in that body's own space, and how
    /// fast the body carried it. Default (no body) means it stands on nothing that moves.
    /// </summary>
    public readonly struct PlatformAnchor
    {
        public readonly Rigidbody body;
        public readonly Vector3 localPosition;
        public readonly Quaternion rotation;
        public readonly Vector3 velocity;

        public bool IsValid => body != null;

        public PlatformAnchor(Rigidbody body, Vector3 localPosition, Quaternion rotation, Vector3 velocity)
        {
            this.body = body;
            this.localPosition = localPosition;
            this.rotation = rotation;
            this.velocity = velocity;
        }
    }
}
```

`MotorState.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>The motor's state through one physics step: read from the entity, stepped, written back.</summary>
    public struct MotorState
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 velocity;
        public bool isGrounded;
        public Vector3 groundNormal;
        public float timeSinceGrounded;
        public float jumpBuffer;
        public PlatformAnchor platform;

        // What happened this step.
        public bool jumped;
        public bool landed;
        public float landingSpeed;
    }
}
```

`MotorInput.cs`:

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>What the player wants this step: a world direction (length up to 1), sprint, and whether it crouches.</summary>
    public readonly struct MotorInput
    {
        public readonly Vector3 move;
        public readonly bool sprint;
        public readonly bool crouching;

        public MotorInput(Vector3 move, bool sprint, bool crouching)
        {
            this.move = move;
            this.sprint = sprint;
            this.crouching = crouching;
        }
    }
}
```

- [ ] **Шаг 3: `Features/Character/CharacterAPI.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The character's keys. Extension methods are generated by Atomic's EntityAPIGenerator.</summary>
    [EntityExtensionsAPI]
    public static partial class CharacterAPI
    {
        // Body
        public static readonly ValueKey<IEntity, Rigidbody> CharacterBody = new(nameof(CharacterBody));
        public static readonly ValueKey<IEntity, CapsuleCollider> CharacterCapsule = new(nameof(CharacterCapsule));
        public static readonly ValueKey<IEntity, Transform> CameraPivot = new(nameof(CameraPivot));
        public static readonly ValueKey<IEntity, Transform> CharacterVisual = new(nameof(CharacterVisual));
        public static readonly ValueKey<IEntity, CharacterMotorConfig> MotorConfig = new(nameof(MotorConfig));

        // Input
        public static readonly ValueKey<IEntity, IVariable<Vector3>> MoveInput = new(nameof(MoveInput));
        public static readonly ValueKey<IEntity, IVariable<bool>> SprintInput = new(nameof(SprintInput));
        public static readonly ValueKey<IEntity, IVariable<bool>> CrouchInput = new(nameof(CrouchInput));
        // Seconds a jump press still waits for the ground.
        public static readonly ValueKey<IEntity, IVariable<float>> JumpBuffer = new(nameof(JumpBuffer));

        // State
        public static readonly ValueKey<IEntity, IVariable<Vector3>> Velocity = new(nameof(Velocity));
        public static readonly ValueKey<IEntity, IReactiveVariable<bool>> IsGrounded = new(nameof(IsGrounded));
        public static readonly ValueKey<IEntity, IVariable<Vector3>> GroundNormal = new(nameof(GroundNormal));
        public static readonly ValueKey<IEntity, IVariable<float>> TimeSinceGrounded = new(nameof(TimeSinceGrounded));
        public static readonly ValueKey<IEntity, IReactiveVariable<bool>> IsCrouching = new(nameof(IsCrouching));
        public static readonly ValueKey<IEntity, IVariable<PlatformAnchor>> Platform = new(nameof(Platform));

        // Events
        public static readonly ValueKey<IEntity, IEvent> Jumped = new(nameof(Jumped));
        // Argument: how fast it was falling when it touched down, m/s.
        public static readonly ValueKey<IEntity, IEvent<float>> Landed = new(nameof(Landed));
    }
}
```

- [ ] **Шаг 4: `Shared/Math/RotateUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>Turning about the vertical.</summary>
    public static class RotateUseCase
    {
        private const float MIN_DIRECTION = 0.0001f;

        /// <summary>Turns toward a horizontal direction at a limited speed; no direction keeps the rotation.</summary>
        public static Quaternion TurnTowards(Quaternion rotation, Vector3 direction, float degreesPerSecond, float dt)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < MIN_DIRECTION)
                return rotation;

            Quaternion target = Quaternion.LookRotation(direction, Vector3.up);
            return Quaternion.RotateTowards(rotation, target, degreesPerSecond * dt);
        }
    }
}
```

- [ ] **Шаг 5: `Features/Character/Motor/CapsuleMotionUseCase.cs`**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The kinematic capsule's physics: sweeps, the ground under it, collide-and-slide, steps, keeping to the ground
    /// and getting out of what moved into it. A position is the capsule's feet; the capsule stands upright.
    /// </summary>
    public static class CapsuleMotionUseCase
    {
        private const float MIN_MOVE = 0.0001f;
        private const float FACE_PROBE = 0.05f;
        private const float FACE_NUDGE = 0.01f;
        private const float SLOPE_EPSILON = 0.01f;

        public static void CapsulePoints(Vector3 position, float height, float radius, out Vector3 bottom, out Vector3 top)
        {
            bottom = position + Vector3.up * radius;
            top = position + Vector3.up * Mathf.Max(radius, height - radius);
        }

        public static bool IsWalkable(Vector3 normal, float slopeLimit) =>
            Vector3.Angle(normal, Vector3.up) <= slopeLimit + SLOPE_EPSILON;

        /// <summary>The closest hit of the capsule swept along a direction, skipping itself and what it starts inside.</summary>
        public static bool Cast(Vector3 position, in CapsuleQuery query, Vector3 direction, float distance, out RaycastHit closest)
        {
            CapsulePoints(position, query.height, query.radius, out Vector3 bottom, out Vector3 top);
            int count = Physics.CapsuleCastNonAlloc(bottom, top, query.radius, direction, query.hits, distance, query.mask,
                QueryTriggerInteraction.Ignore);

            closest = default;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = query.hits[i];
                if (hit.collider == query.self)
                    continue;
                // Overlapping at the start (distance 0, point zero): Depenetrate deals with that, not the sweep.
                if (hit.distance <= 0f && hit.point == Vector3.zero)
                    continue;
                if (!found || hit.distance < closest.distance)
                {
                    closest = hit;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>
        /// A capsule resting on a box edge reports a slanted normal. The face just past the edge, away from the
        /// capsule's axis, gives the surface's own normal.
        /// </summary>
        public static Vector3 FaceNormal(RaycastHit hit, Vector3 position)
        {
            Vector3 away = hit.point - position;
            away.y = 0f;
            Vector3 origin = hit.point + Vector3.up * FACE_PROBE + Vector3.ClampMagnitude(away.normalized, 1f) * FACE_NUDGE;
            return hit.collider.Raycast(new Ray(origin, Vector3.down), out RaycastHit face, FACE_PROBE * 2f)
                ? face.normal
                : hit.normal;
        }

        /// <summary>What is under the capsule, within groundProbeDistance.</summary>
        public static GroundHit ProbeGround(Vector3 position, in CapsuleQuery query, CharacterMotorConfig config)
        {
            GroundHit ground = GroundHit.None;
            Vector3 start = position + Vector3.up * query.skin;
            if (!Cast(start, query, Vector3.down, config.groundProbeDistance + query.skin * 2f, out RaycastHit hit))
                return ground;

            Vector3 normal = IsWalkable(hit.normal, config.slopeLimit) ? hit.normal : FaceNormal(hit, position);
            ground.normal = normal;
            ground.point = hit.point;
            ground.collider = hit.collider;
            ground.isGrounded = IsWalkable(normal, config.slopeLimit);
            return ground;
        }

        /// <summary>
        /// Collide-and-slide: moves by the displacement, stopping a skin short of what it hits and sliding the rest
        /// along it. On the ground a wall or a too-steep slope counts as vertical, so walking does not climb it, and a
        /// low obstacle is tried as a step first. Velocity into what it hit is taken out, except into dynamic bodies:
        /// those are pushed (collected in pushes) and the character keeps pressing.
        /// </summary>
        public static Vector3 Move(Vector3 position, Vector3 displacement, in CapsuleQuery query, CharacterMotorConfig config,
            bool grounded, ref Vector3 velocity, List<PushContact> pushes)
        {
            Vector3 remaining = displacement;
            for (int i = 0; i < config.maxSlideIterations; i++)
            {
                float distance = remaining.magnitude;
                if (distance < MIN_MOVE)
                    break;

                Vector3 direction = remaining / distance;
                if (!Cast(position, query, direction, distance + query.skin, out RaycastHit hit))
                {
                    position += remaining;
                    break;
                }

                float travel = Mathf.Max(0f, hit.distance - query.skin);
                position += direction * travel;
                remaining = direction * (distance - travel);

                Rigidbody body = hit.rigidbody;
                bool dynamic = body != null && !body.isKinematic;
                if (dynamic)
                    pushes.Add(new PushContact(body, hit.point, direction, Mathf.Max(0f, Vector3.Dot(velocity, direction))));

                bool wallLike = grounded && hit.normal.y > -SLOPE_EPSILON && !IsWalkable(hit.normal, config.slopeLimit);
                if (wallLike && !dynamic && TryStepUp(position, remaining, query, config, out Vector3 stepped))
                {
                    position = stepped;
                    break;
                }

                Vector3 normal = wallLike ? Flatten(hit.normal, direction) : hit.normal;
                remaining = Vector3.ProjectOnPlane(remaining, normal);
                if (!dynamic && Vector3.Dot(velocity, normal) < 0f)
                    velocity = Vector3.ProjectOnPlane(velocity, normal);
            }

            return position;
        }

        /// <summary>
        /// Up by stepHeight, forward by the move, down to the ground. It succeeds only on walkable ground whose
        /// contact is no higher than stepHeight above the feet, so a taller block is not climbed bit by bit.
        /// </summary>
        public static bool TryStepUp(Vector3 position, Vector3 move, in CapsuleQuery query, CharacterMotorConfig config,
            out Vector3 stepped)
        {
            stepped = position;
            Vector3 forward = new(move.x, 0f, move.z);
            float length = forward.magnitude;
            if (length < MIN_MOVE || config.stepHeight <= 0f)
                return false;
            forward /= length;

            float rise = config.stepHeight + query.skin;
            if (Cast(position, query, Vector3.up, rise + query.skin, out RaycastHit ceiling))
                rise = Mathf.Max(0f, ceiling.distance - query.skin);
            Vector3 raised = position + Vector3.up * rise;

            float ahead = length;
            if (Cast(raised, query, forward, length + query.skin, out RaycastHit wall))
                ahead = Mathf.Max(0f, wall.distance - query.skin);
            if (ahead < MIN_MOVE)
                return false;
            Vector3 advanced = raised + forward * ahead;

            if (!Cast(advanced, query, Vector3.down, rise + query.skin, out RaycastHit floor))
                return false;
            if (floor.point.y - position.y > config.stepHeight + query.skin)
                return false;
            Vector3 normal = IsWalkable(floor.normal, config.slopeLimit) ? floor.normal : FaceNormal(floor, advanced);
            if (!IsWalkable(normal, config.slopeLimit))
                return false;

            stepped = advanced + Vector3.down * Mathf.Max(0f, floor.distance - query.skin);
            return true;
        }

        /// <summary>Pulls the capsule down onto walkable ground within snapDistance, keeping the skin gap.</summary>
        public static Vector3 SnapToGround(Vector3 position, in CapsuleQuery query, CharacterMotorConfig config)
        {
            Vector3 start = position + Vector3.up * query.skin;
            if (!Cast(start, query, Vector3.down, config.snapDistance + query.skin * 2f, out RaycastHit hit))
                return position;

            Vector3 normal = IsWalkable(hit.normal, config.slopeLimit) ? hit.normal : FaceNormal(hit, position);
            if (!IsWalkable(normal, config.slopeLimit))
                return position;

            return position + Vector3.down * (hit.distance - query.skin * 2f);
        }

        /// <summary>Moves the capsule out of colliders that moved into it (a platform, a box).</summary>
        public static Vector3 Depenetrate(Vector3 position, Quaternion rotation, in CapsuleQuery query)
        {
            CapsulePoints(position, query.height, query.radius, out Vector3 bottom, out Vector3 top);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, query.radius, query.overlaps, query.mask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = query.overlaps[i];
                if (other == query.self)
                    continue;

                Transform otherTransform = other.transform;
                Rigidbody otherBody = other.attachedRigidbody;
                bool onBody = otherBody != null && otherBody.transform == otherTransform;
                Vector3 otherPosition = onBody ? otherBody.position : otherTransform.position;
                Quaternion otherRotation = onBody ? otherBody.rotation : otherTransform.rotation;

                if (Physics.ComputePenetration(query.self, position, rotation, other, otherPosition, otherRotation,
                        out Vector3 direction, out float depth))
                    position += direction * (depth + query.skin * 0.5f);
            }

            return position;
        }

        private static Vector3 Flatten(Vector3 normal, Vector3 direction)
        {
            normal.y = 0f;
            if (normal.sqrMagnitude < MIN_MOVE)
                normal = new Vector3(-direction.x, 0f, -direction.z);
            return normal.sqrMagnitude < MIN_MOVE ? Vector3.up : normal.normalized;
        }
    }
}
```

- [ ] **Шаг 6: `Features/Character/Motor/LocomotionUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>Turns the player's wish to move into the body's velocity.</summary>
    public static class LocomotionUseCase
    {
        private const float MIN_SPEED = 0.00001f;

        /// <summary>A stick or WASD (x right, y forward) as a world direction for a camera turned by yaw degrees.</summary>
        public static Vector3 ToWorldDirection(Vector2 input, float yawDegrees)
        {
            Vector3 local = Vector3.ClampMagnitude(new Vector3(input.x, 0f, input.y), 1f);
            return Quaternion.Euler(0f, yawDegrees, 0f) * local;
        }

        public static float TargetSpeed(CharacterMotorConfig config, bool sprint, bool crouching) =>
            crouching ? config.crouchSpeed : sprint ? config.sprintSpeed : config.walkSpeed;

        /// <summary>
        /// On the ground the velocity follows the surface toward the input speed (accelerating or braking); in the air
        /// only the horizontal part changes, by air control.
        /// </summary>
        public static Vector3 Accelerate(Vector3 velocity, Vector3 moveInput, float speed, in GroundHit ground, bool grounded,
            CharacterMotorConfig config, float dt)
        {
            Vector3 target = moveInput * speed;
            if (grounded)
            {
                Vector3 current = Vector3.ProjectOnPlane(velocity, ground.normal);
                float rate = target.sqrMagnitude > MIN_SPEED ? config.groundAcceleration : config.groundDeceleration;
                return Vector3.MoveTowards(current, AlongSurface(target, ground.normal), rate * dt);
            }

            Vector3 horizontal = new(velocity.x, 0f, velocity.z);
            horizontal = Vector3.MoveTowards(horizontal, target, config.airAcceleration * dt);
            return new Vector3(horizontal.x, velocity.y, horizontal.z);
        }

        /// <summary>A horizontal velocity laid onto a surface, keeping its speed (so running downhill does not take off).</summary>
        public static Vector3 AlongSurface(Vector3 horizontal, Vector3 normal)
        {
            float speed = horizontal.magnitude;
            if (speed < MIN_SPEED)
                return Vector3.zero;

            Vector3 along = Vector3.ProjectOnPlane(horizontal, normal);
            return along.sqrMagnitude < MIN_SPEED ? Vector3.zero : along.normalized * speed;
        }
    }
}
```

- [ ] **Шаг 7: `Features/Character/Jump/JumpUseCase.cs`**

```csharp
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The jump (buffered press, coyote time, take-off speed) and the fall.</summary>
    public static class JumpUseCase
    {
        /// <summary>A jump press: it waits jumpBufferTime for the ground.</summary>
        public static void RequestJump(IEntity character) =>
            character.GetJumpBuffer().Value = character.GetMotorConfig().jumpBufferTime;

        public static float Countdown(float timer, float dt) => Mathf.Max(0f, timer - dt);

        public static bool CanJump(float jumpBuffer, bool grounded, float timeSinceGrounded, CharacterMotorConfig config) =>
            jumpBuffer > 0f && (grounded || timeSinceGrounded <= config.coyoteTime);

        public static float TakeOffSpeed(CharacterMotorConfig config) => Mathf.Sqrt(2f * config.gravity * config.jumpHeight);

        /// <summary>Leaves the ground: keeps the horizontal speed, adds the platform's motion, rises to jumpHeight.</summary>
        public static Vector3 Jump(Vector3 velocity, Vector3 platformVelocity, CharacterMotorConfig config)
        {
            Vector3 result = new Vector3(velocity.x, 0f, velocity.z) + new Vector3(platformVelocity.x, 0f, platformVelocity.z);
            result.y = Mathf.Max(0f, platformVelocity.y) + TakeOffSpeed(config);
            return result;
        }

        /// <summary>Gravity, heavier on the way down, with the fall speed capped.</summary>
        public static Vector3 ApplyGravity(Vector3 velocity, CharacterMotorConfig config, float dt)
        {
            float gravity = velocity.y < 0f ? config.gravity * config.fallGravityMultiplier : config.gravity;
            velocity.y = Mathf.Max(velocity.y - gravity * dt, -config.maxFallSpeed);
            return velocity;
        }
    }
}
```

- [ ] **Шаг 8: `Features/Character/Motor/PlatformRideUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Riding kinematic bodies. The character keeps where it stood in the body's own space and follows the body's
    /// pose between its steps. It does not use the body's velocity, so the order in which the two tick does not matter.
    /// </summary>
    public static class PlatformRideUseCase
    {
        /// <summary>Where the character stands on the ground, if that ground is a kinematic body; otherwise none.</summary>
        public static PlatformAnchor Anchor(in GroundHit ground, bool standing, Vector3 position, Vector3 carriedVelocity)
        {
            if (!standing || ground.collider == null)
                return default;

            Rigidbody body = ground.collider.attachedRigidbody;
            if (body == null || !body.isKinematic)
                return default;

            Quaternion rotation = body.rotation;
            return new PlatformAnchor(body, Quaternion.Inverse(rotation) * (position - body.position), rotation, carriedVelocity);
        }

        /// <summary>Moves the position with the body since the anchor was taken; gives the turn about the vertical and the speed.</summary>
        public static Vector3 Carry(in PlatformAnchor anchor, Vector3 position, float dt, out Quaternion turn, out Vector3 velocity)
        {
            turn = Quaternion.identity;
            velocity = Vector3.zero;
            if (!anchor.IsValid)
                return position;

            Rigidbody body = anchor.body;
            Vector3 carried = body.position + body.rotation * anchor.localPosition;
            Quaternion delta = body.rotation * Quaternion.Inverse(anchor.rotation);
            turn = Quaternion.Euler(0f, delta.eulerAngles.y, 0f);
            if (dt > 0f)
                velocity = (carried - position) / dt;
            return carried;
        }
    }
}
```

- [ ] **Шаг 9: `Features/Character/Motor/PushUseCase.cs`**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character pushing dynamic bodies. The body's speed along the push is pulled up to the character's, with a
    /// capped force: a light crate goes along, a heavy one creeps, one too heavy for its friction stays put.
    /// </summary>
    public static class PushUseCase
    {
        private const float MIN_DIRECTION = 0.000001f;

        public static void PushAll(List<PushContact> pushes, float maxForce, float dt)
        {
            for (int i = 0; i < pushes.Count; i++)
                Push(pushes[i], maxForce, dt);
        }

        public static void Push(in PushContact contact, float maxForce, float dt)
        {
            Vector3 direction = new(contact.direction.x, 0f, contact.direction.z);
            if (direction.sqrMagnitude < MIN_DIRECTION || contact.speed <= 0f)
                return;
            direction.Normalize();

            Rigidbody body = contact.body;
            float missing = contact.speed - Vector3.Dot(body.linearVelocity, direction);
            if (missing <= 0f)
                return;

            float impulse = Mathf.Min(missing * body.mass, maxForce * dt);
            Vector3 point = new(contact.point.x, body.worldCenterOfMass.y, contact.point.z);
            body.AddForceAtPosition(direction * impulse, point, ForceMode.Impulse);
        }
    }
}
```

- [ ] **Шаг 10: `Features/Character/Motor/CharacterMotorUseCase.cs`**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The order of one physics step of the character:
    /// - ride the platform, get out of what moved in, find the ground;
    /// - turn the input into velocity, jump or fall;
    /// - slide and step, keep to the ground;
    /// - note landing and the new platform anchor, turn to the input.
    /// </summary>
    public static class CharacterMotorUseCase
    {
        private const float STANDING_SPEED = 0.05f;

        public static void Step(ref MotorState state, in MotorInput input, in CapsuleQuery query, CharacterMotorConfig config,
            float dt, List<PushContact> pushes)
        {
            bool wasGrounded = state.isGrounded;
            state.jumped = false;
            state.landed = false;
            state.landingSpeed = 0f;

            state.position = PlatformRideUseCase.Carry(state.platform, state.position, dt, out Quaternion turn,
                out Vector3 platformVelocity);
            state.rotation = turn * state.rotation;
            state.position = CapsuleMotionUseCase.Depenetrate(state.position, state.rotation, query);

            GroundHit ground = CapsuleMotionUseCase.ProbeGround(state.position, query, config);
            bool grounded = IsStanding(ground, state.velocity);
            state.jumpBuffer = JumpUseCase.Countdown(state.jumpBuffer, dt);
            state.timeSinceGrounded = grounded ? 0f : state.timeSinceGrounded + dt;

            float speed = LocomotionUseCase.TargetSpeed(config, input.sprint, input.crouching);
            state.velocity = LocomotionUseCase.Accelerate(state.velocity, input.move, speed, ground, grounded, config, dt);

            if (JumpUseCase.CanJump(state.jumpBuffer, grounded, state.timeSinceGrounded, config))
            {
                state.velocity = JumpUseCase.Jump(state.velocity, platformVelocity, config);
                state.jumpBuffer = 0f;
                state.timeSinceGrounded = float.PositiveInfinity; // no second jump from coyote time
                state.jumped = true;
                grounded = false;
            }

            if (!grounded)
                state.velocity = JumpUseCase.ApplyGravity(state.velocity, config, dt);

            float fallSpeed = Mathf.Max(0f, -state.velocity.y);
            state.position = CapsuleMotionUseCase.Move(state.position, state.velocity * dt, query, config, grounded,
                ref state.velocity, pushes);
            if (grounded)
                state.position = CapsuleMotionUseCase.SnapToGround(state.position, query, config);

            GroundHit end = CapsuleMotionUseCase.ProbeGround(state.position, query, config);
            state.isGrounded = !state.jumped && IsStanding(end, state.velocity);
            state.groundNormal = end.normal;
            if (state.isGrounded && !wasGrounded)
            {
                state.landed = true;
                state.landingSpeed = fallSpeed;
            }

            state.platform = PlatformRideUseCase.Anchor(end, state.isGrounded, state.position, platformVelocity);
            state.rotation = RotateUseCase.TurnTowards(state.rotation, input.move, config.facingSpeed, dt);
        }

        /// <summary>On walkable ground and not moving away from it (a jump moves away along the normal).</summary>
        public static bool IsStanding(in GroundHit ground, Vector3 velocity) =>
            ground.isGrounded && Vector3.Dot(velocity, ground.normal) <= STANDING_SPEED;
    }
}
```

- [ ] **Шаг 11: батч-компиляция.** Ожидается `exit=0`, без `error CS`. Если генератор не создал `GetJumpBuffer` или `GetMotorConfig` (ошибка `CS1061`), проверить в `Logs/batch-compile.log` ошибки генератора: `EntityAPIGenerator` и предупреждения `ATOM…`.

- [ ] **Шаг 12: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Assets/Game/Scripts/Features.meta Assets/Game/Scripts/Features/Character.meta Assets/Game/Scripts/Features/Character Assets/Game/Scripts/Shared.meta Assets/Game/Scripts/Shared/Math.meta Assets/Game/Scripts/Shared/Math
git commit -m "прототип: логика мотора персонажа — земля, скольжение, ступени, прыжок, платформы, толчок

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Задача 3: Сущность персонажа — инсталлер, мотор, присед

**Файлы:**
- Создать: `Features/Character/Crouch/CrouchUseCase.cs`, `Features/Character/Crouch/CharacterCrouchBehaviour.cs`, `Features/Character/Motor/CharacterMotorBehaviour.cs`, `Features/Character/CharacterInstaller.cs`

**Интерфейсы:**
- Берёт: всё из задачи 2.
- Даёт: `CharacterInstaller` с полями `_body`, `_capsule`, `_cameraPivot`, `_visual`, `_config` — строитель задачи 7 заполняет их по этим именам.

- [ ] **Шаг 1: `Features/Character/Crouch/CrouchUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>Crouching: how tall the capsule should be, whether there is room to stand, and the capsule's shape.</summary>
    public static class CrouchUseCase
    {
        private const float HEIGHT_EPSILON = 0.001f;

        /// <summary>Crouch while the key is held; otherwise stand, but only if a standing capsule fits.</summary>
        public static float TargetHeight(bool crouchHeld, float currentHeight, Vector3 position, CharacterMotorConfig config)
        {
            if (crouchHeld)
                return config.crouchHeight;
            if (currentHeight >= config.standHeight - HEIGHT_EPSILON)
                return config.standHeight;
            return CanStandUp(position, config) ? config.standHeight : config.crouchHeight;
        }

        /// <summary>Nothing is in the space of a standing capsule (the own collider is on the Character layer, outside the mask).</summary>
        public static bool CanStandUp(Vector3 position, CharacterMotorConfig config)
        {
            float radius = config.radius - config.skinWidth;
            Vector3 bottom = position + Vector3.up * (config.radius + config.skinWidth);
            Vector3 top = position + Vector3.up * (config.standHeight - config.radius);
            return !Physics.CheckCapsule(bottom, top, radius, config.collisionMask, QueryTriggerInteraction.Ignore);
        }

        public static bool IsCrouched(float targetHeight, CharacterMotorConfig config) =>
            targetHeight < config.standHeight - HEIGHT_EPSILON;

        public static float MoveHeight(float current, float target, CharacterMotorConfig config, float dt) =>
            Mathf.MoveTowards(current, target, config.crouchTransitionSpeed * dt);

        /// <summary>Sets the capsule (bottom stays at the feet), the camera's look point and the squashed look.</summary>
        public static void ApplyHeight(float height, CapsuleCollider capsule, Transform pivot, Transform visual,
            CharacterMotorConfig config, bool force)
        {
            if (!force && Mathf.Approximately(capsule.height, height) && Mathf.Approximately(capsule.radius, config.radius))
                return;

            capsule.radius = config.radius;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);
            pivot.localPosition = new Vector3(0f, height - config.pivotBelowTop, 0f);
            visual.localScale = new Vector3(1f, height / config.standHeight, 1f);
        }
    }
}
```

- [ ] **Шаг 2: `Features/Character/Crouch/CharacterCrouchBehaviour.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>Every frame: the capsule's height goes toward crouching or standing (CrouchUseCase).</summary>
    public sealed class CharacterCrouchBehaviour : IEntityInit, IEntityTick
    {
        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private Transform _pivot;
        private Transform _visual;
        private CharacterMotorConfig _config;
        private IVariable<bool> _crouchInput;
        private IReactiveVariable<bool> _isCrouching;

        public void Init(IEntity entity)
        {
            _body = entity.GetCharacterBody();
            _capsule = entity.GetCharacterCapsule();
            _pivot = entity.GetCameraPivot();
            _visual = entity.GetCharacterVisual();
            _config = entity.GetMotorConfig();
            _crouchInput = entity.GetCrouchInput();
            _isCrouching = entity.GetIsCrouching();
            CrouchUseCase.ApplyHeight(_config.standHeight, _capsule, _pivot, _visual, _config, true);
        }

        public void Tick(IEntity entity, float deltaTime)
        {
            float target = CrouchUseCase.TargetHeight(_crouchInput.Value, _capsule.height, _body.position, _config);
            float height = CrouchUseCase.MoveHeight(_capsule.height, target, _config, deltaTime);
            CrouchUseCase.ApplyHeight(height, _capsule, _pivot, _visual, _config, false);
            _isCrouching.Value = CrouchUseCase.IsCrouched(target, _config);
        }
    }
}
```

- [ ] **Шаг 3: `Features/Character/Motor/CharacterMotorBehaviour.cs`**

```csharp
using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character's physics step. It reads the entity's values into a MotorState and runs
    /// CharacterMotorUseCase.Step. Then it pushes the bodies it hit, writes the values back, moves the kinematic body
    /// (MovePosition and MoveRotation, so interpolation works) and raises Jumped and Landed.
    /// </summary>
    public sealed class CharacterMotorBehaviour : IEntityInit, IEntityFixedTick
    {
        private const int MAX_HITS = 16;

        private readonly RaycastHit[] _hits = new RaycastHit[MAX_HITS];
        private readonly Collider[] _overlaps = new Collider[MAX_HITS];
        private readonly List<PushContact> _pushes = new(MAX_HITS);

        private Rigidbody _body;
        private CapsuleCollider _capsule;
        private CharacterMotorConfig _config;
        private IVariable<Vector3> _moveInput;
        private IVariable<bool> _sprintInput;
        private IVariable<float> _jumpBuffer;
        private IVariable<Vector3> _velocity;
        private IReactiveVariable<bool> _isGrounded;
        private IVariable<Vector3> _groundNormal;
        private IVariable<float> _timeSinceGrounded;
        private IReactiveVariable<bool> _isCrouching;
        private IVariable<PlatformAnchor> _platform;
        private IEvent _jumped;
        private IEvent<float> _landed;

        public void Init(IEntity entity)
        {
            _body = entity.GetCharacterBody();
            _capsule = entity.GetCharacterCapsule();
            _config = entity.GetMotorConfig();
            _moveInput = entity.GetMoveInput();
            _sprintInput = entity.GetSprintInput();
            _jumpBuffer = entity.GetJumpBuffer();
            _velocity = entity.GetVelocity();
            _isGrounded = entity.GetIsGrounded();
            _groundNormal = entity.GetGroundNormal();
            _timeSinceGrounded = entity.GetTimeSinceGrounded();
            _isCrouching = entity.GetIsCrouching();
            _platform = entity.GetPlatform();
            _jumped = entity.GetJumped();
            _landed = entity.GetLanded();
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            CapsuleQuery query = new(_capsule.height, _capsule.radius, _config.skinWidth, _config.collisionMask, _capsule,
                _hits, _overlaps);
            MotorInput input = new(_moveInput.Value, _sprintInput.Value, _isCrouching.Value);
            MotorState state = ReadState();

            _pushes.Clear();
            CharacterMotorUseCase.Step(ref state, input, query, _config, deltaTime, _pushes);
            PushUseCase.PushAll(_pushes, _config.maxPushForce, deltaTime);

            WriteState(state);
            _body.MovePosition(state.position);
            _body.MoveRotation(state.rotation);
            if (state.jumped)
                _jumped.Invoke();
            if (state.landed)
                _landed.Invoke(state.landingSpeed);
        }

        private MotorState ReadState() => new()
        {
            position = _body.position,
            rotation = _body.rotation,
            velocity = _velocity.Value,
            isGrounded = _isGrounded.Value,
            groundNormal = _groundNormal.Value,
            timeSinceGrounded = _timeSinceGrounded.Value,
            jumpBuffer = _jumpBuffer.Value,
            platform = _platform.Value,
        };

        private void WriteState(in MotorState state)
        {
            _velocity.Value = state.velocity;
            _isGrounded.Value = state.isGrounded;
            _groundNormal.Value = state.groundNormal;
            _timeSinceGrounded.Value = state.timeSinceGrounded;
            _jumpBuffer.Value = state.jumpBuffer;
            _platform.Value = state.platform;
        }
    }
}
```

- [ ] **Шаг 4: `Features/Character/CharacterInstaller.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character: a kinematic Rigidbody with a CapsuleCollider on this object (feet at its origin), a look (Visual)
    /// and the camera's look point (CameraPivot). Crouching runs before the motor, so the motor steps the current capsule.
    /// </summary>
    public sealed class CharacterInstaller : MonoEntityInstaller
    {
        [SerializeField] private Rigidbody _body;
        [SerializeField] private CapsuleCollider _capsule;
        [Tooltip("The point the third-person camera looks from; crouching lowers it.")]
        [SerializeField] private Transform _cameraPivot;
        [Tooltip("The body's look, a child without colliders; crouching squashes it.")]
        [SerializeField] private Transform _visual;
        [SerializeField] private CharacterMotorConfig _config;

        public override void Install(IEntity entity)
        {
            entity.AddTransform(transform);
            entity.AddCharacterBody(_body);
            entity.AddCharacterCapsule(_capsule);
            entity.AddCameraPivot(_cameraPivot);
            entity.AddCharacterVisual(_visual);
            entity.AddMotorConfig(_config);

            entity.AddMoveInput(new Variable<Vector3>());
            entity.AddSprintInput(new Variable<bool>());
            entity.AddCrouchInput(new Variable<bool>());
            entity.AddJumpBuffer(new Variable<float>());

            entity.AddVelocity(new Variable<Vector3>());
            entity.AddIsGrounded(new ReactiveVariable<bool>());
            entity.AddGroundNormal(new Variable<Vector3>(Vector3.up));
            entity.AddTimeSinceGrounded(new Variable<float>());
            entity.AddIsCrouching(new ReactiveVariable<bool>());
            entity.AddPlatform(new Variable<PlatformAnchor>());

            entity.AddJumped(new Atomic.Elements.Event());
            entity.AddLanded(new Event<float>());

            entity.AddBehaviour<CharacterCrouchBehaviour>();
            entity.AddBehaviour<CharacterMotorBehaviour>();
        }
    }
}
```

- [ ] **Шаг 5: батч-компиляция.** Ожидается `exit=0`, без `error CS`.

- [ ] **Шаг 6: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Assets/Game/Scripts/Features/Character
git commit -m "прототип: сущность персонажа — инсталлер, мотор в FixedTick, присед

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Задача 4: Камера от третьего лица

**Файлы:** создать в `Assets/Game/Scripts/Features/Cameras/ThirdPerson/`: `CameraAPI.cs`, `ThirdPersonCameraConfig.cs`, `OrbitCameraUseCase.cs`, `ThirdPersonCameraBehaviour.cs`, `ThirdPersonCameraInstaller.cs`.

**Интерфейсы:**
- Берёт: `EntityAPI.Transform`.
- Даёт:
  - ключи `CameraTarget` Transform, `CameraConfig` ThirdPersonCameraConfig, `LookInput` IVariable<Vector2>, `CameraYaw`, `CameraPitch`, `CameraDistance` IVariable<float>;
  - поля `ThirdPersonCameraInstaller`: `_target`, `_config`.

- [ ] **Шаг 1: `CameraAPI.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The orbit camera's keys. Extension methods are generated by Atomic's EntityAPIGenerator.</summary>
    [EntityExtensionsAPI]
    public static partial class CameraAPI
    {
        public static readonly ValueKey<IEntity, Transform> CameraTarget = new(nameof(CameraTarget));
        public static readonly ValueKey<IEntity, ThirdPersonCameraConfig> CameraConfig = new(nameof(CameraConfig));
        // Mouse motion since the camera last turned, pixels.
        public static readonly ValueKey<IEntity, IVariable<Vector2>> LookInput = new(nameof(LookInput));
        public static readonly ValueKey<IEntity, IVariable<float>> CameraYaw = new(nameof(CameraYaw));
        public static readonly ValueKey<IEntity, IVariable<float>> CameraPitch = new(nameof(CameraPitch));
        // The distance after walls, m.
        public static readonly ValueKey<IEntity, IVariable<float>> CameraDistance = new(nameof(CameraDistance));
    }
}
```

- [ ] **Шаг 2: `ThirdPersonCameraConfig.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>The third-person orbit camera's tuning.</summary>
    [CreateAssetMenu(menuName = "Game/Cameras/Third Person Camera Config", fileName = "ThirdPersonCameraConfig")]
    public sealed class ThirdPersonCameraConfig : ScriptableObject
    {
        [Tooltip("How far behind the look point the camera stays, m.")]
        [Min(0)] public float distance = 4f;
        [Tooltip("The closest a wall may push the camera, m.")]
        [Min(0)] public float minDistance = 0.5f;
        [Tooltip("How far right of the character the camera looks from (over the shoulder), m; negative is the left shoulder.")]
        public float shoulderOffset = 0.35f;
        [Tooltip("Degrees per pixel of mouse motion.")]
        [Min(0)] public float sensitivity = 0.12f;
        [Range(-89, 89)] public float minPitch = -30f;
        [Range(-89, 89)] public float maxPitch = 70f;
        [Tooltip("The pitch the camera starts with, degrees.")]
        [Range(-89, 89)] public float startPitch = 15f;
        [Tooltip("The camera's size against walls, m.")]
        [Min(0)] public float collisionRadius = 0.2f;
        [Tooltip("How fast the camera comes back out after a wall, m/s.")]
        [Min(0)] public float returnSpeed = 6f;
        [Tooltip("What the camera does not go through. Must leave out the Character layer.")]
        public LayerMask collisionMask = ~0;
    }
}
```

- [ ] **Шаг 3: `OrbitCameraUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>The orbit camera: turning by the mouse, the look point over the shoulder, keeping out of walls.</summary>
    public static class OrbitCameraUseCase
    {
        public static void Rotate(ref float yaw, ref float pitch, Vector2 look, ThirdPersonCameraConfig config)
        {
            yaw = Mathf.Repeat(yaw + look.x * config.sensitivity, 360f);
            pitch = Mathf.Clamp(pitch - look.y * config.sensitivity, config.minPitch, config.maxPitch);
        }

        public static Quaternion Orientation(float yaw, float pitch) => Quaternion.Euler(pitch, yaw, 0f);

        /// <summary>The target moved sideways by the shoulder offset, short of a wall at the side.</summary>
        public static Vector3 LookPoint(Vector3 target, float yaw, ThirdPersonCameraConfig config)
        {
            float side = Mathf.Abs(config.shoulderOffset);
            if (side <= 0f)
                return target;

            Vector3 direction = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * Mathf.Sign(config.shoulderOffset);
            if (Physics.SphereCast(target, config.collisionRadius, direction, out RaycastHit hit, side, config.collisionMask,
                    QueryTriggerInteraction.Ignore))
                side = hit.distance;
            return target + direction * side;
        }

        /// <summary>How far back the camera may be: at once closer when a wall is in the way, back out smoothly.</summary>
        public static float Distance(Vector3 lookPoint, Quaternion orientation, float current, ThirdPersonCameraConfig config,
            float dt)
        {
            float wanted = config.distance;
            if (Physics.SphereCast(lookPoint, config.collisionRadius, orientation * Vector3.back, out RaycastHit hit,
                    config.distance, config.collisionMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(config.minDistance, hit.distance);

            return wanted < current ? wanted : Mathf.MoveTowards(current, wanted, config.returnSpeed * dt);
        }
    }
}
```

- [ ] **Шаг 4: `ThirdPersonCameraBehaviour.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// LateTick, after the character's interpolated pose: turns by LookInput, takes the look point over the shoulder
    /// and puts the camera behind it, short of walls.
    /// </summary>
    public sealed class ThirdPersonCameraBehaviour : IEntityInit, IEntityLateTick
    {
        private Transform _transform;
        private Transform _target;
        private ThirdPersonCameraConfig _config;
        private IVariable<Vector2> _look;
        private IVariable<float> _yaw;
        private IVariable<float> _pitch;
        private IVariable<float> _distance;

        public void Init(IEntity entity)
        {
            _transform = entity.GetTransform();
            _target = entity.GetCameraTarget();
            _config = entity.GetCameraConfig();
            _look = entity.GetLookInput();
            _yaw = entity.GetCameraYaw();
            _pitch = entity.GetCameraPitch();
            _distance = entity.GetCameraDistance();

            _yaw.Value = _target.eulerAngles.y;
            _pitch.Value = _config.startPitch;
            _distance.Value = _config.distance;
        }

        public void LateTick(IEntity entity, float deltaTime)
        {
            float yaw = _yaw.Value;
            float pitch = _pitch.Value;
            OrbitCameraUseCase.Rotate(ref yaw, ref pitch, _look.Value, _config);
            _look.Value = Vector2.zero;
            _yaw.Value = yaw;
            _pitch.Value = pitch;

            Quaternion orientation = OrbitCameraUseCase.Orientation(yaw, pitch);
            Vector3 lookPoint = OrbitCameraUseCase.LookPoint(_target.position, yaw, _config);
            _distance.Value = OrbitCameraUseCase.Distance(lookPoint, orientation, _distance.Value, _config, deltaTime);
            _transform.SetPositionAndRotation(lookPoint + orientation * Vector3.back * _distance.Value, orientation);
        }
    }
}
```

- [ ] **Шаг 5: `ThirdPersonCameraInstaller.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>The third-person orbit camera on this object; it orbits a target (the character's CameraPivot).</summary>
    public sealed class ThirdPersonCameraInstaller : MonoEntityInstaller
    {
        [Tooltip("What the camera orbits: the character's CameraPivot.")]
        [SerializeField] private Transform _target;
        [SerializeField] private ThirdPersonCameraConfig _config;

        public override void Install(IEntity entity)
        {
            entity.AddTransform(transform);
            entity.AddCameraTarget(_target);
            entity.AddCameraConfig(_config);
            entity.AddLookInput(new Variable<Vector2>());
            entity.AddCameraYaw(new Variable<float>());
            entity.AddCameraPitch(new Variable<float>());
            entity.AddCameraDistance(new Variable<float>());
            entity.AddBehaviour<ThirdPersonCameraBehaviour>();
        }
    }
}
```

- [ ] **Шаг 6: батч-компиляция.** Ожидается `exit=0`, без `error CS`.

- [ ] **Шаг 7: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Assets/Game/Scripts/Features/Cameras.meta Assets/Game/Scripts/Features/Cameras
git commit -m "прототип: камера от третьего лица — орбита мышью, плечо, не уходит в стены

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Задача 5: Движущиеся платформы

**Файлы:** создать в `Assets/Game/Scripts/Features/Platforms/`: `PlatformAPI.cs`, `PlatformRoute.cs`, `MovingPlatformUseCase.cs`, `MovingPlatformBehaviour.cs`, `MovingPlatformInstaller.cs`.

**Интерфейсы:**
- Даёт: поля `MovingPlatformInstaller`: `_body` (Rigidbody), `_offset` (Vector3), `_period` (float), `_spinSpeed` (float) — строитель заполняет их по именам.
- Персонаж узнаёт платформу сам: по kinematic `Rigidbody` под ногами (`PlatformRideUseCase`, задача 2).

- [ ] **Шаг 1: `PlatformRoute.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>A platform's motion: from its start to start + offset and back each period, turning at spinSpeed.</summary>
    public readonly struct PlatformRoute
    {
        public readonly Vector3 origin;
        public readonly Quaternion startRotation;
        public readonly Vector3 offset;
        public readonly float period;
        public readonly float spinSpeed;

        public PlatformRoute(Vector3 origin, Quaternion startRotation, Vector3 offset, float period, float spinSpeed)
        {
            this.origin = origin;
            this.startRotation = startRotation;
            this.offset = offset;
            this.period = period;
            this.spinSpeed = spinSpeed;
        }
    }
}
```

- [ ] **Шаг 2: `PlatformAPI.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>A moving platform's keys. Extension methods are generated by Atomic's EntityAPIGenerator.</summary>
    [EntityExtensionsAPI]
    public static partial class PlatformAPI
    {
        public static readonly ValueKey<IEntity, Rigidbody> PlatformBody = new(nameof(PlatformBody));
        public static readonly ValueKey<IEntity, PlatformRoute> PlatformPath = new(nameof(PlatformPath));
        // Seconds since the platform set off.
        public static readonly ValueKey<IEntity, IVariable<float>> PlatformTime = new(nameof(PlatformTime));
    }
}
```

- [ ] **Шаг 3: `MovingPlatformUseCase.cs`**

```csharp
using UnityEngine;

namespace Game
{
    /// <summary>Where a moving platform is at a time: an eased there-and-back and a steady turn.</summary>
    public static class MovingPlatformUseCase
    {
        public static Vector3 Position(in PlatformRoute route, float time)
        {
            if (route.period <= 0f)
                return route.origin;

            float phase = 0.5f - 0.5f * Mathf.Cos(time / route.period * 2f * Mathf.PI);
            return route.origin + route.offset * phase;
        }

        public static Quaternion Rotation(in PlatformRoute route, float time) =>
            Quaternion.Euler(0f, route.spinSpeed * time, 0f) * route.startRotation;
    }
}
```

- [ ] **Шаг 4: `MovingPlatformBehaviour.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>Each physics step: the platform's kinematic body goes to its pose for the time (MovingPlatformUseCase).</summary>
    public sealed class MovingPlatformBehaviour : IEntityInit, IEntityFixedTick
    {
        private Rigidbody _body;
        private PlatformRoute _route;
        private IVariable<float> _time;

        public void Init(IEntity entity)
        {
            _body = entity.GetPlatformBody();
            _route = entity.GetPlatformPath();
            _time = entity.GetPlatformTime();
        }

        public void FixedTick(IEntity entity, float deltaTime)
        {
            _time.Value += deltaTime;
            _body.MovePosition(MovingPlatformUseCase.Position(_route, _time.Value));
            _body.MoveRotation(MovingPlatformUseCase.Rotation(_route, _time.Value));
        }
    }
}
```

- [ ] **Шаг 5: `MovingPlatformInstaller.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>A moving platform: a kinematic Rigidbody on this object, travelling from where it stands and turning.</summary>
    public sealed class MovingPlatformInstaller : MonoEntityInstaller
    {
        [SerializeField] private Rigidbody _body;
        [Tooltip("Where the platform goes and back from where it stands, m.")]
        [SerializeField] private Vector3 _offset;
        [Tooltip("Seconds for there and back; 0 does not travel.")]
        [SerializeField, Min(0)] private float _period = 6f;
        [Tooltip("Turn about the vertical, degrees/s.")]
        [SerializeField] private float _spinSpeed;

        public override void Install(IEntity entity)
        {
            entity.AddPlatformBody(_body);
            entity.AddPlatformPath(new PlatformRoute(transform.position, transform.rotation, _offset, _period, _spinSpeed));
            entity.AddPlatformTime(new Variable<float>());
            entity.AddBehaviour<MovingPlatformBehaviour>();
        }
    }
}
```

- [ ] **Шаг 6: батч-компиляция.** Ожидается `exit=0`, без `error CS`.

- [ ] **Шаг 7: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Assets/Game/Scripts/Features/Platforms.meta Assets/Game/Scripts/Features/Platforms
git commit -m "прототип: движущиеся платформы — туда-обратно и вращение

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Задача 6: Мост ввода

**Файлы:** создать `Assets/Game/Scripts/Shared/Input/PlayerInputBridge.cs`.

**Интерфейсы:**
- Берёт: ключи `MoveInput`, `SprintInput`, `CrouchInput` персонажа и `LookInput`, `CameraYaw` камеры; `LocomotionUseCase.ToWorldDirection`, `JumpUseCase.RequestJump`.
- Даёт: поля `_character`, `_camera` (MonoEntity), `_move`, `_look`, `_jump`, `_sprint`, `_crouch` (InputActionReference).

- [ ] **Шаг 1: `PlayerInputBridge.cs`**

```csharp
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game
{
    /// <summary>
    /// The Unity-to-entities bridge for the player's controls. Every frame it reads the Input System:
    /// - move turns into a world direction by the camera's yaw;
    /// - the buttons and the mouse go to the character's and the camera's input values.
    /// The cursor is locked while playing: Esc frees it, a click takes it back.
    /// </summary>
    public sealed class PlayerInputBridge : MonoBehaviour
    {
        [SerializeField] private MonoEntity _character;
        [SerializeField] private MonoEntity _camera;
        [SerializeField] private InputActionReference _move;
        [SerializeField] private InputActionReference _look;
        [SerializeField] private InputActionReference _jump;
        [SerializeField] private InputActionReference _sprint;
        [SerializeField] private InputActionReference _crouch;

        private IVariable<Vector3> _moveInput;
        private IVariable<bool> _sprintInput;
        private IVariable<bool> _crouchInput;
        private IVariable<Vector2> _lookInput;
        private IVariable<float> _cameraYaw;

        private void OnEnable()
        {
            SetActionsEnabled(true);
            LockCursor(true);
        }

        private void OnDisable()
        {
            SetActionsEnabled(false);
            LockCursor(false);
        }

        private void Start()
        {
            _moveInput = _character.GetMoveInput();
            _sprintInput = _character.GetSprintInput();
            _crouchInput = _character.GetCrouchInput();
            _lookInput = _camera.GetLookInput();
            _cameraYaw = _camera.GetCameraYaw();
        }

        private void Update()
        {
            UpdateCursor();
            _moveInput.Value = LocomotionUseCase.ToWorldDirection(_move.action.ReadValue<Vector2>(), _cameraYaw.Value);
            _sprintInput.Value = _sprint.action.IsPressed();
            _crouchInput.Value = _crouch.action.IsPressed();
            if (_jump.action.WasPressedThisFrame())
                JumpUseCase.RequestJump(_character);
            if (Cursor.lockState == CursorLockMode.Locked)
                _lookInput.Value += _look.action.ReadValue<Vector2>();
        }

        private static void UpdateCursor()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                LockCursor(false);
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                LockCursor(true);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void SetActionsEnabled(bool enabled)
        {
            SetEnabled(_move, enabled);
            SetEnabled(_look, enabled);
            SetEnabled(_jump, enabled);
            SetEnabled(_sprint, enabled);
            SetEnabled(_crouch, enabled);
        }

        private static void SetEnabled(InputActionReference reference, bool enabled)
        {
            if (reference == null || reference.action == null)
                return;
            if (enabled)
                reference.action.Enable();
            else
                reference.action.Disable();
        }
    }
}
```

- [ ] **Шаг 2: батч-компиляция.** Ожидается `exit=0`, без `error CS`.

- [ ] **Шаг 3: коммит**

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git add Assets/Game/Scripts/Shared/Input.meta Assets/Game/Scripts/Shared/Input
git commit -m "прототип: мост ввода Input System — WASD по камере, мышь, прыжок, спринт, присед

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Задача 7: Строитель песочницы и первый запуск

**Файлы:** создать в `Assets/Game/Scripts/Editor/`: `Game.Editor.asmdef`, `EntityWiring.cs`, `SandboxMaterials.cs`, `PlayerControlsBuilder.cs`, `CharacterPrefabBuilder.cs`, `SandboxGeometryBuilder.cs`, `CharacterSandboxBuilder.cs`.

Строитель создаёт:
- `Assets/Game/Configs/HeroMotorConfig.asset`, `HeroCameraConfig.asset`;
- `Assets/Game/Input/PlayerControls.inputactions`;
- `Assets/Game/Materials/Sandbox/MT_*.mat`;
- `Assets/Game/Prefabs/Character/Character_01.prefab`, `Assets/Game/Prefabs/Cameras/ThirdPersonCamera_01.prefab`;
- `Assets/Game/Scenes/CharacterSandbox.unity`.

**Интерфейсы:**
- Берёт: имена полей инсталлеров и моста из задач 3–6; слои `Ground` (3), `Character` (6), `Platform` (7), `Prop` (8).
- Даёт:
  - меню `Tools/Character/Build Sandbox` (`CharacterSandboxBuilder.Build`);
  - батч-вход `CharacterSandboxBuilder.BuildBatch`;
  - живой вход без диалогов `CharacterSandboxBuilder.BuildIfClean() → string`.
- Пересборка не трогает уже созданные конфиги: настройки пользователя сохраняются.

- [ ] **Шаг 1: `Game.Editor.asmdef`**

```json
{
    "name": "Game.Editor",
    "rootNamespace": "Game.EditorTools",
    "references": [
        "Game",
        "Atomic.Entities",
        "Unity.InputSystem"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Шаг 2: `EntityWiring.cs`**

```csharp
using Atomic.Entities;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Fills serialized fields of components the builders make: references, numbers, a MonoEntity's installers.</summary>
    public static class EntityWiring
    {
        public static void SetReference(Object target, string field, Object value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetFloat(Object target, string field, float value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetVector3(Object target, string field, Vector3 value)
        {
            SerializedObject serialized = new(target);
            serialized.FindProperty(field).vector3Value = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds a MonoEntity that installs itself with these installers on Awake.</summary>
        public static MonoEntity AddEntity(GameObject gameObject, params MonoEntityInstaller[] installers)
        {
            MonoEntity entity = gameObject.AddComponent<MonoEntity>();
            SerializedObject serialized = new(entity);
            SerializedProperty list = serialized.FindProperty("sceneInstallers");
            list.arraySize = installers.Length;
            for (int i = 0; i < installers.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = installers[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return entity;
        }
    }
}
```

- [ ] **Шаг 3: `SandboxMaterials.cs`**

```csharp
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>The sandbox's plain-colour materials.</summary>
    public readonly struct SandboxMaterials
    {
        public readonly Material ground;
        public readonly Material block;
        public readonly Material platform;
        public readonly Material prop;
        public readonly Material character;

        public SandboxMaterials(Material ground, Material block, Material platform, Material prop, Material character)
        {
            this.ground = ground;
            this.block = block;
            this.platform = platform;
            this.prop = prop;
            this.character = character;
        }
    }
}
```

- [ ] **Шаг 4: `PlayerControlsBuilder.cs`**

```csharp
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.EditorTools
{
    /// <summary>Writes the player's Input System actions (PlayerControls.inputactions) and finds their references.</summary>
    public static class PlayerControlsBuilder
    {
        public const string PATH = "Assets/Game/Input/PlayerControls.inputactions";

        public static void Build()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            asset.name = "PlayerControls";
            InputActionMap map = asset.AddActionMap("Player");

            InputAction move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            move.AddBinding("<Gamepad>/leftStick");

            InputAction look = map.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            look.AddBinding("<Mouse>/delta");
            look.AddBinding("<Gamepad>/rightStick").WithProcessor("scaleVector2(x=20,y=20)");

            AddButton(map, "Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            AddButton(map, "Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            AddButton(map, "Crouch", "<Keyboard>/leftCtrl", "<Keyboard>/c", "<Gamepad>/buttonEast");

            Directory.CreateDirectory(Path.GetDirectoryName(PATH));
            File.WriteAllText(PATH, asset.ToJson());
            Object.DestroyImmediate(asset);
            AssetDatabase.ImportAsset(PATH, ImportAssetOptions.ForceUpdate);
        }

        /// <summary>The reference to an action of the asset, as the importer made it (one per action).</summary>
        public static InputActionReference Find(string action) =>
            AssetDatabase.LoadAllAssetsAtPath(PATH)
                .OfType<InputActionReference>()
                .First(reference => reference.action != null && reference.action.name == action);

        private static void AddButton(InputActionMap map, string name, params string[] bindings)
        {
            InputAction action = map.AddAction(name, InputActionType.Button);
            foreach (string binding in bindings)
                action.AddBinding(binding);
        }
    }
}
```

- [ ] **Шаг 5: `CharacterPrefabBuilder.cs`**

```csharp
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>Builds the character's and the camera's prefabs.</summary>
    public static class CharacterPrefabBuilder
    {
        public const string CHARACTER_PATH = "Assets/Game/Prefabs/Character/Character_01.prefab";
        public const string CAMERA_PATH = "Assets/Game/Prefabs/Cameras/ThirdPersonCamera_01.prefab";

        public static GameObject BuildCharacter(Material material, CharacterMotorConfig config)
        {
            int layer = LayerMask.NameToLayer("Character");
            GameObject root = new("Character_01") { layer = layer };

            Rigidbody body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            CapsuleCollider capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = config.radius;
            capsule.height = config.standHeight;
            capsule.center = new Vector3(0f, config.standHeight * 0.5f, 0f);

            Transform visual = new GameObject("Visual") { layer = layer }.transform;
            visual.SetParent(root.transform, false);
            AddLook(visual, PrimitiveType.Capsule, "Body", new Vector3(0f, config.standHeight * 0.5f, 0f),
                new Vector3(config.radius * 2f, config.standHeight * 0.5f, config.radius * 2f), material, layer);
            AddLook(visual, PrimitiveType.Cube, "Nose", new Vector3(0f, config.standHeight - 0.35f, config.radius),
                new Vector3(0.15f, 0.15f, 0.3f), material, layer);

            Transform pivot = new GameObject("CameraPivot") { layer = layer }.transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3(0f, config.standHeight - config.pivotBelowTop, 0f);

            CharacterInstaller installer = root.AddComponent<CharacterInstaller>();
            EntityWiring.SetReference(installer, "_body", body);
            EntityWiring.SetReference(installer, "_capsule", capsule);
            EntityWiring.SetReference(installer, "_cameraPivot", pivot);
            EntityWiring.SetReference(installer, "_visual", visual);
            EntityWiring.SetReference(installer, "_config", config);
            EntityWiring.AddEntity(root, installer);

            return Save(root, CHARACTER_PATH);
        }

        public static GameObject BuildCamera(ThirdPersonCameraConfig config)
        {
            GameObject root = new("ThirdPersonCamera_01") { tag = "MainCamera" };
            Camera camera = root.AddComponent<Camera>();
            camera.nearClipPlane = 0.1f;
            camera.fieldOfView = 60f;
            root.AddComponent<AudioListener>();

            ThirdPersonCameraInstaller installer = root.AddComponent<ThirdPersonCameraInstaller>();
            EntityWiring.SetReference(installer, "_config", config);
            EntityWiring.AddEntity(root, installer);

            return Save(root, CAMERA_PATH);
        }

        private static void AddLook(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale,
            Material material, int layer)
        {
            GameObject look = GameObject.CreatePrimitive(shape);
            look.name = name;
            look.layer = layer;
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(parent, false);
            look.transform.localPosition = position;
            look.transform.localScale = scale;
            look.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static GameObject Save(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
```

- [ ] **Шаг 6: `SandboxGeometryBuilder.cs`.** Раскладка:
  - **Север (z > 0):**
    - рампы 20°, 35°, 45°, 55° на x = −24…−12;
    - лестницы со ступенями 0.2, 0.35, 0.5 м на x = −6…2;
    - проход высотой 1.2 м на x = 8;
    - уступы на x = 14;
    - пропасти на x = 20;
    - колонны и стена за проходом.
  - **Юг (z = −12):** челнок с причалами на x = −15…−3, карусель на x = 8, ящики на x = 16…23.

```csharp
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// The sandbox's geometry, all of plain Unity boxes: floor, ramps, stairs, a low passage, ledges and gaps,
    /// moving platforms, crates to push, columns and a wall for the camera.
    /// </summary>
    public static class SandboxGeometryBuilder
    {
        private const float NORTH_Z = 8f;
        private const float SOUTH_Z = -12f;
        private const float LANE_WIDTH = 3f;
        private const float RAMP_HEIGHT = 2f;
        private const float RAMP_THICKNESS = 0.2f;

        private static readonly float[] RampAngles = { 20f, 35f, 45f, 55f };
        private static readonly float[] StepRises = { 0.2f, 0.35f, 0.5f };
        private static readonly float[] StepDepths = { 0.3f, 0.35f, 0.4f };
        private static readonly int[] StepCounts = { 8, 5, 4 };
        private static readonly float[] LedgeHeights = { 0.5f, 1f, 1.5f };
        private static readonly float[] Gaps = { 2f, 3f, 4f };

        public static void Build(SandboxMaterials materials)
        {
            Transform root = new GameObject("Sandbox").transform;
            int ground = LayerMask.NameToLayer("Ground");

            Box(root, "Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f), materials.ground, ground);
            Ramps(root, materials.block, ground);
            Stairs(root, materials.block, ground);
            Passage(root, materials.block, ground);
            Ledges(root, materials.block, ground);
            GapRun(root, materials.block, ground);
            CameraObstacles(root, materials.block, ground);
            Platforms(root, materials, ground, LayerMask.NameToLayer("Platform"));
            Crates(root, materials.prop, LayerMask.NameToLayer("Prop"));
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, int layer)
        {
            return Box(parent, name, center, size, Quaternion.identity, material, layer);
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation,
            Material material, int layer)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.layer = layer;
            box.transform.SetParent(parent, false);
            box.transform.SetPositionAndRotation(center, rotation);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
            return box;
        }

        private static void Ramps(Transform root, Material material, int layer)
        {
            for (int i = 0; i < RampAngles.Length; i++)
            {
                float angle = RampAngles[i];
                float x = -24f + i * 4f;
                float radians = angle * Mathf.Deg2Rad;
                float run = RAMP_HEIGHT / Mathf.Tan(radians);
                float length = RAMP_HEIGHT / Mathf.Sin(radians);
                Quaternion tilt = Quaternion.Euler(-angle, 0f, 0f);
                Vector3 surface = new(x, RAMP_HEIGHT * 0.5f, NORTH_Z + run * 0.5f);
                Vector3 center = surface - tilt * Vector3.up * (RAMP_THICKNESS * 0.5f);

                Box(root, $"Ramp_{angle:0}deg", center, new Vector3(LANE_WIDTH, RAMP_THICKNESS, length), tilt, material, layer);
                Box(root, $"RampTop_{angle:0}deg", new Vector3(x, RAMP_HEIGHT * 0.5f, NORTH_Z + run + 1.5f),
                    new Vector3(LANE_WIDTH, RAMP_HEIGHT, 3f), material, layer);
            }
        }

        private static void Stairs(Transform root, Material material, int layer)
        {
            for (int f = 0; f < StepRises.Length; f++)
            {
                float rise = StepRises[f];
                float depth = StepDepths[f];
                int count = StepCounts[f];
                float x = -6f + f * 4f;
                string flight = $"{rise * 100f:0}cm";

                for (int s = 1; s <= count; s++)
                {
                    float height = rise * s;
                    Box(root, $"Step_{flight}_{s:00}", new Vector3(x, height * 0.5f, NORTH_Z + depth * (s - 0.5f)),
                        new Vector3(LANE_WIDTH, height, depth), material, layer);
                }

                float top = rise * count;
                Box(root, $"Landing_{flight}", new Vector3(x, top * 0.5f, NORTH_Z + depth * count + 1.5f),
                    new Vector3(LANE_WIDTH, top, 3f), material, layer);
            }
        }

        private static void Passage(Transform root, Material material, int layer)
        {
            const float x = 8f;
            const float z = NORTH_Z + 2f;
            const float length = 4f;
            const float clear = 1.2f;
            const float width = 2.4f;

            Box(root, "Passage_WallLeft", new Vector3(x - width * 0.5f - 0.15f, 1f, z), new Vector3(0.3f, 2f, length), material, layer);
            Box(root, "Passage_WallRight", new Vector3(x + width * 0.5f + 0.15f, 1f, z), new Vector3(0.3f, 2f, length), material, layer);
            Box(root, "Passage_Roof", new Vector3(x, clear + 0.4f, z), new Vector3(width + 0.6f, 0.8f, length), material, layer);
        }

        private static void Ledges(Transform root, Material material, int layer)
        {
            for (int i = 0; i < LedgeHeights.Length; i++)
            {
                float height = LedgeHeights[i];
                Box(root, $"Ledge_{height * 100f:0}cm", new Vector3(14f, height * 0.5f, NORTH_Z + 1f + i * 2f),
                    new Vector3(LANE_WIDTH, height, 2f), material, layer);
            }
        }

        private static void GapRun(Transform root, Material material, int layer)
        {
            const float x = 20f;
            Box(root, "Gap_Step", new Vector3(x, 0.25f, NORTH_Z - 1f), new Vector3(LANE_WIDTH, 0.5f, 2f), material, layer);

            float z = NORTH_Z;
            Box(root, "Gap_Platform_1", new Vector3(x, 0.5f, z + 1.5f), new Vector3(LANE_WIDTH, 1f, 3f), material, layer);
            z += 3f;
            for (int i = 0; i < Gaps.Length; i++)
            {
                z += Gaps[i];
                Box(root, $"Gap_Platform_{i + 2}_After{Gaps[i]:0}m", new Vector3(x, 0.5f, z + 1.5f),
                    new Vector3(LANE_WIDTH, 1f, 3f), material, layer);
                z += 3f;
            }
        }

        private static void CameraObstacles(Transform root, Material material, int layer)
        {
            for (int i = 0; i < 3; i++)
                Box(root, $"Column_{i + 1:00}", new Vector3(5f + i * 3f, 1.5f, NORTH_Z + 8f), new Vector3(0.6f, 3f, 0.6f),
                    material, layer);
            Box(root, "Wall", new Vector3(8f, 1.5f, NORTH_Z + 11f), new Vector3(8f, 3f, 0.3f), material, layer);
        }

        private static void Platforms(Transform root, SandboxMaterials materials, int groundLayer, int platformLayer)
        {
            // Shuttle: a dock 1 m high reached by two 0.33 m steps, a platform 6 m there and back in 6 s, a far dock.
            Box(root, "Shuttle_Step_1", new Vector3(-15f, 0.165f, SOUTH_Z + 3f), new Vector3(LANE_WIDTH, 0.33f, 1f),
                materials.block, groundLayer);
            Box(root, "Shuttle_Step_2", new Vector3(-15f, 0.33f, SOUTH_Z + 2f), new Vector3(LANE_WIDTH, 0.66f, 1f),
                materials.block, groundLayer);
            Box(root, "Shuttle_DockStart", new Vector3(-15f, 0.5f, SOUTH_Z), new Vector3(LANE_WIDTH, 1f, 3f), materials.block, groundLayer);
            Box(root, "Shuttle_DockEnd", new Vector3(-3f, 0.5f, SOUTH_Z), new Vector3(LANE_WIDTH, 1f, 3f), materials.block, groundLayer);
            MovingPlatform(root, "Shuttle", new Vector3(-12f, 0.85f, SOUTH_Z), new Vector3(LANE_WIDTH, 0.3f, 3f),
                new Vector3(6f, 0f, 0f), 6f, 0f, materials.platform, platformLayer);

            // Carousel: 4×4 m, 0.3 m high (one step up), turning 30 °/s.
            MovingPlatform(root, "Carousel", new Vector3(8f, 0.15f, SOUTH_Z), new Vector3(4f, 0.3f, 4f),
                Vector3.zero, 0f, 30f, materials.platform, platformLayer);
        }

        private static void MovingPlatform(Transform root, string name, Vector3 center, Vector3 size, Vector3 offset,
            float period, float spinSpeed, Material material, int layer)
        {
            GameObject platform = Box(root, name, center, size, material, layer);
            Rigidbody body = platform.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;

            MovingPlatformInstaller installer = platform.AddComponent<MovingPlatformInstaller>();
            EntityWiring.SetReference(installer, "_body", body);
            EntityWiring.SetVector3(installer, "_offset", offset);
            EntityWiring.SetFloat(installer, "_period", period);
            EntityWiring.SetFloat(installer, "_spinSpeed", spinSpeed);
            EntityWiring.AddEntity(platform, installer);
        }

        private static void Crates(Transform root, Material material, int layer)
        {
            Crate(root, "Crate_10kg", new Vector3(16f, 0.5f, SOUTH_Z + 2f), 1f, 10f, material, layer);
            Crate(root, "Crate_50kg", new Vector3(19f, 0.5f, SOUTH_Z + 2f), 1f, 50f, material, layer);
            Crate(root, "Crate_500kg", new Vector3(23f, 0.75f, SOUTH_Z + 2f), 1.5f, 500f, material, layer);
        }

        private static void Crate(Transform root, string name, Vector3 center, float size, float mass, Material material, int layer)
        {
            GameObject crate = Box(root, name, center, Vector3.one * size, material, layer);
            Rigidbody body = crate.AddComponent<Rigidbody>();
            body.mass = mass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }
}
```

- [ ] **Шаг 7: `CharacterSandboxBuilder.cs`**

```csharp
using System.IO;
using Atomic.Entities;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the character sandbox from nothing: materials, configs (only if missing, so tuning survives), input
    /// actions, the character's and the camera's prefabs, and the CharacterSandbox scene of plain boxes.
    /// </summary>
    public static class CharacterSandboxBuilder
    {
        public const string SCENE_PATH = "Assets/Game/Scenes/CharacterSandbox.unity";
        private const string MATERIALS = "Assets/Game/Materials/Sandbox";
        private const string CONFIGS = "Assets/Game/Configs";
        private const string MOTOR_CONFIG_PATH = CONFIGS + "/HeroMotorConfig.asset";
        private const string CAMERA_CONFIG_PATH = CONFIGS + "/HeroCameraConfig.asset";

        [MenuItem("Tools/Character/Build Sandbox")]
        public static void Build()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CharacterSandboxBuilder] Stop Play before building the sandbox.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            BuildAll();
        }

        /// <summary>For -batchmode -executeMethod: no dialogs.</summary>
        public static void BuildBatch() => BuildAll();

        /// <summary>For a script in the live editor: refuses instead of asking, so no modal dialog blocks it.</summary>
        public static string BuildIfClean()
        {
            if (EditorApplication.isPlaying)
                return "refused: playing";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    return $"refused: unsaved scene {SceneManager.GetSceneAt(i).path}";

            BuildAll();
            return "built";
        }

        private static void BuildAll()
        {
            foreach (string folder in new[] { MATERIALS, CONFIGS, "Assets/Game/Prefabs/Character", "Assets/Game/Prefabs/Cameras", "Assets/Game/Scenes" })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            SandboxMaterials materials = new(
                MaterialAsset("MT_Ground", new Color(0.55f, 0.56f, 0.58f)),
                MaterialAsset("MT_Ramp", new Color(0.45f, 0.6f, 0.75f)),
                MaterialAsset("MT_Platform", new Color(0.95f, 0.55f, 0.2f)),
                MaterialAsset("MT_Prop", new Color(0.6f, 0.42f, 0.25f)),
                MaterialAsset("MT_Character", new Color(0.2f, 0.45f, 0.95f)));

            LayerMask solid = ~LayerMask.GetMask("Character");
            CharacterMotorConfig motor = ConfigAsset<CharacterMotorConfig>(MOTOR_CONFIG_PATH, config => config.collisionMask = solid);
            ThirdPersonCameraConfig cameraConfig = ConfigAsset<ThirdPersonCameraConfig>(CAMERA_CONFIG_PATH, config => config.collisionMask = solid);

            PlayerControlsBuilder.Build();
            GameObject characterPrefab = CharacterPrefabBuilder.BuildCharacter(materials.character, motor);
            GameObject cameraPrefab = CharacterPrefabBuilder.BuildCamera(cameraConfig);
            AssetDatabase.SaveAssets();

            BuildScene(materials, characterPrefab, cameraPrefab);
            Debug.Log($"[CharacterSandboxBuilder] Built {SCENE_PATH}.");
        }

        private static void BuildScene(SandboxMaterials materials, GameObject characterPrefab, GameObject cameraPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AddSun();
            SandboxGeometryBuilder.Build(materials);

            GameObject character = (GameObject)PrefabUtility.InstantiatePrefab(characterPrefab);
            character.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            GameObject camera = (GameObject)PrefabUtility.InstantiatePrefab(cameraPrefab);
            camera.transform.position = new Vector3(0.35f, 2.6f, -4f);
            EntityWiring.SetReference(camera.GetComponent<ThirdPersonCameraInstaller>(), "_target",
                character.transform.Find("CameraPivot"));

            AddInputBridge(character.GetComponent<MonoEntity>(), camera.GetComponent<MonoEntity>());

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE_PATH, true) };
        }

        private static void AddSun()
        {
            Light sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void AddInputBridge(MonoEntity character, MonoEntity camera)
        {
            PlayerInputBridge bridge = new GameObject("PlayerInput").AddComponent<PlayerInputBridge>();
            EntityWiring.SetReference(bridge, "_character", character);
            EntityWiring.SetReference(bridge, "_camera", camera);
            EntityWiring.SetReference(bridge, "_move", PlayerControlsBuilder.Find("Move"));
            EntityWiring.SetReference(bridge, "_look", PlayerControlsBuilder.Find("Look"));
            EntityWiring.SetReference(bridge, "_jump", PlayerControlsBuilder.Find("Jump"));
            EntityWiring.SetReference(bridge, "_sprint", PlayerControlsBuilder.Find("Sprint"));
            EntityWiring.SetReference(bridge, "_crouch", PlayerControlsBuilder.Find("Crouch"));
        }

        private static Material MaterialAsset(string name, Color color)
        {
            string path = $"{MATERIALS}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static T ConfigAsset<T>(string path, System.Action<T> setUpNew) where T : ScriptableObject
        {
            T config = AssetDatabase.LoadAssetAtPath<T>(path);
            if (config != null)
                return config;

            config = ScriptableObject.CreateInstance<T>();
            setUpNew(config);
            AssetDatabase.CreateAsset(config, path);
            return config;
        }
    }
}
```

- [ ] **Шаг 8: батч-компиляция.** Ожидается `exit=0`, без `error CS`.

- [ ] **Шаг 9: собрать песочницу батчем.** Редактор этого проекта закрыт.

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
"/c/Program Files/Unity/Hub/Editor/6000.3.28f1/Editor/Unity.exe" -batchmode -nographics -quit \
  -projectPath "C:/!!!Work/CodeCraft_Character3D" -executeMethod Game.EditorTools.CharacterSandboxBuilder.BuildBatch \
  -logFile "C:/!!!Work/CodeCraft_Character3D/Logs/batch-build.log"; echo "exit=$?"
grep -E "error CS|Exception|\[CharacterSandboxBuilder\]" Logs/batch-build.log
ls Assets/Game/Scenes Assets/Game/Prefabs/Character Assets/Game/Configs Assets/Game/Input
```

Ожидается:
- `exit=0`;
- в логе `[CharacterSandboxBuilder] Built Assets/Game/Scenes/CharacterSandbox.unity.`, исключений нет;
- файлы `CharacterSandbox.unity`, `Character_01.prefab`, `HeroMotorConfig.asset`, `HeroCameraConfig.asset`, `PlayerControls.inputactions` на месте.

- [ ] **Шаг 10: открыть редактор для пользователя** — обычным окном: в нём играет пользователь. В PowerShell:

```powershell
Start-Process -FilePath "C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe" -ArgumentList '-projectPath "C:\!!!Work\CodeCraft_Character3D" -logFile "C:\!!!Work\CodeCraft_Character3D\Logs\Editor.log"'
```

Дождаться строки с `CodeCraft_Character3D` в `unity status`, состояние ready. Потом открыть сцену:

```bash
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Game/Scenes/CharacterSandbox.unity"); return "opened";'
```

- [ ] **Шаг 11: проверка числами в Play.** Пользователь ещё не играет, Play запускаю сам. Войти в Play:

```bash
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'UnityEditor.EditorApplication.isPlaying = true; return "entering";'
```

Через несколько секунд, когда Play идёт, прочитать состояние одним скриптом. Если ответ `not playing yet`, повторить:

```bash
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'if (!UnityEditor.EditorApplication.isPlaying || UnityEngine.Time.timeSinceLevelLoad < 2f) return "not playing yet"; var c = UnityEngine.Object.FindFirstObjectByType<Game.CharacterInstaller>(); var e = c.GetComponent<Atomic.Entities.MonoEntity>(); var cam = UnityEngine.Object.FindFirstObjectByType<Game.ThirdPersonCameraInstaller>().transform; var pivot = Game.CharacterAPI.GetCameraPivot(e); return $"grounded={Game.CharacterAPI.GetIsGrounded(e).Value} y={c.transform.position.y:F3} cameraDistance={(cam.position - pivot.position).magnitude:F2} platforms={UnityEngine.Object.FindObjectsByType<Game.MovingPlatformInstaller>(UnityEngine.FindObjectsSortMode.None).Length}";'
```

Ожидается `grounded=True`, `y` около `0.02`, `cameraDistance` около `4.0` (немного больше из-за плеча), `platforms=2`. Затем прочитать консоль: ошибок и пропавших скриптов нет.

```bash
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" console get
```

Выйти из Play:

```bash
unity cmd --project-path "C:/!!!Work/CodeCraft_Character3D" script eval --code 'UnityEditor.EditorApplication.isPlaying = false; return "stopped";'
```

- [ ] **Шаг 12: коммит** — код строителя и всё, что он создал.

```bash
cd "/c/!!!Work/CodeCraft_Character3D"
git status --short
git add Assets/Game/Scripts/Editor.meta Assets/Game/Scripts/Editor Assets/Game/Configs.meta Assets/Game/Configs Assets/Game/Input.meta Assets/Game/Input Assets/Game/Materials.meta Assets/Game/Materials Assets/Game/Prefabs.meta Assets/Game/Prefabs Assets/Game/Scenes.meta Assets/Game/Scenes ProjectSettings/EditorBuildSettings.asset
git commit -m "прототип: песочница персонажа — строитель, префабы, конфиги, ввод, сцена из коробок

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

Если `git status` показывает другие изменённые файлы `ProjectSettings` или `Assets/Settings`, переписанные редактором, сначала посмотреть их `git diff`. В коммит берём только то, что относится к задаче.

- [ ] **Шаг 13: передать пользователю.** Редактор открыт на `CharacterSandbox`. Сказать, что попробовать:
  - мышь — камера; WASD, Shift, Ctrl, Space;
  - рампы: на 55° персонаж соскальзывает;
  - лестницы: на 0.5 м нужен прыжок;
  - проход: внутри встать нельзя;
  - пропасти 2, 3, 4 м: 4 м — только со спринтом;
  - челнок и карусель;
  - ящики 10, 50 и 500 кг.

  Настройки правятся в `Assets/Game/Configs/HeroMotorConfig.asset` и `HeroCameraConfig.asset` прямо в Play. Дальше — итерации по словам пользователя (`Project.md` §0).

---

## Проверка плана по спецификации

| Спецификация | Где |
|---|---|
| §3.1 сборки, папки | задачи 1, 2–7 |
| §3.2 ключи персонажа, камеры, платформы; мост | задачи 2, 4, 5, 6 |
| §3.3 шаг мотора, пп. 1–10 | задача 2: `CharacterMotorUseCase.Step` и `CapsuleMotionUseCase`; задача 3: `CharacterMotorBehaviour` |
| §3.3 присед, разворот | задача 3: `CrouchUseCase`; разворот — последний шаг `Step` |
| §3.4 камера | задача 4 |
| §3.5 настройки по умолчанию | задача 2, шаг 1; задача 4, шаг 2 |
| §3.6 ввод | задача 7, шаг 4 |
| §4 песочница | задача 7, шаги 5–7 |
| §5 проверка | задача 7, шаги 9–13 |
