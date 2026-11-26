# 4. Стек толпы: орда зомби и тараканов

> **Сверяется с учебником** [AI_Handbook.md](../Platformer/AI_Handbook.md) — главным источником знаний по ИИ
> ([README](README.md)): §26 толпа — отдельная подсистема ([стр. 3073](../Platformer/AI_Handbook.md#L3073)) · §12.6 волна и
> Dijkstra ([1780](../Platformer/AI_Handbook.md#L1780)) · §14 steering ([1946](../Platformer/AI_Handbook.md#L1946)) · §18.3
> кольца ([2186](../Platformer/AI_Handbook.md#L2186)) · §25а волны ([2968](../Platformer/AI_Handbook.md#L2968)) · §30а джобы
> ([3369](../Platformer/AI_Handbook.md#L3369)) · A.7 1000 NPC при 60 FPS ([3809](../Platformer/AI_Handbook.md#L3809)).

Сверено с кодом `game/develop` (`b47add295`), 2026-11-24. Ссылки вида `файл:строка` — на этот коммит.

Орда — отдельная система «тысячи монстров без объекта на монстра»: данные в `NativeArray`, логика в Burst-задачах,
отрисовка — один indirect-вызов на вид с запечённой в текстуру анимацией (VAT). AI Kit она не использует (§4.9).

---

## 4.1. Где что лежит

| Сборка | Папка | Ссылки | Что |
|---|---|---|---|
| `Game.Horde` | `Assets/Game/Horde/Runtime` | **только** `Unity.Burst`, `Unity.Collections`, `Unity.Mathematics` | симуляция, задачи, сетка, поле потока, A*, отрисовка, трупы |
| `Game.Horde.Editor` | `Assets/Game/Horde/Editor` | `Game.Horde` | запекатели VAT, атлас зомби |
| `Game.Horde.Tests` | `Assets/Game/Horde/Tests` | | 13 файлов: симуляция, сетка, поле, A*, кольцо, виды, езда, VAT таракана |
| `Game.AIKit.Adapters` | `Assets/Game/Scripts/Features/AI/Horde` | `Game.Horde`, Atomic, игра | мост в игру: сущность орды, виды, всадники, урон, спавны песочницы |
| — | `Assets/Game/Horde/Shaders` | | `HordeVAT.shader` (`Game/HordeVAT`), `HordeVATCommon.hlsl` |
| — | `Assets/Game/Horde/Art` | | `HordeArtConfig` Regax / Zombie / Roach, меши, VAT-текстуры, палитра таракана |

Ключевые файлы рантайма: `HordeSimulation.cs` (912 строк, + `HordeSimulation.Riding.cs`), `HordeJobs.cs`
(2018 строк — все задачи), `HordeSlotJob.cs` + `HordeHullRing.cs` (места у корпуса), `HordeTypes.cs` (типы и
пресеты), `HordeNavGrid.cs`, `HordeFlowField.cs`, `HordePathfinder.cs`, `HordeRenderer.cs`, `HordeCorpses.cs`,
`HordeObstacles.cs`, `HordeRiding.cs`, `HordeRiderEvents.cs`, `HordeArtConfig.cs`.

## 4.2. Данные: монстр — строка в массивах

`HordeSimulation` держит фиксированные слоты (SoA, `Allocator.Persistent`, после конструктора — без управляемых
аллокаций) и список свободных:

| Группа | Массивы |
|---|---|
| движение | `_position` / `_nextPosition` (двойной буфер), `_velocity` (float2), `_heading`, `_speedScale`, `_crawl`, `_pitch` |
| жизнь | `_health`, `_maxHealth`, `_damageScale`, `_attackDamage`, `_state` (byte `HordeState`), `_kind` (byte), `_stateTime`, `_cooldown` |
| вид | `_animTime`, `_torn*` (разрыв снарядом) |
| места у корпуса | `_slot`, `_slotOwner` (до 96) |
| хэш | `_cellStart`, `_cursor`, `_cellIndex`, `_sorted` |
| снимок для запросов | `_snapPosition`, `_snapLive`, `_version` |
| очереди | `_hits`, `_areas` (двойной `NativeList`), `_deathQueue`, `_shotQueue`, `_projectiles`, `_visibleAll` |

Состояния (`HordeState`): `Free`, `Walk`, `Attack`, `Dying`, `Emerging`, `Riding`, `Knocked`, `Dropping`.
Константы (`HordeSimulation.cs:29-46`): `MAX_DELTA_TIME = 0.05`, `HASH_CELL = 1.5` м, `MAX_KINDS = 4`,
`MAX_PROJECTILES = 256`, пачка задач — 128. Ёмкость — `HordeOptions.capacity`: 8192 по умолчанию и на
`Chapter1_Arena`, 32768 в песочнице (`SandboxHordeConfig.asset`), 4096 у тараканов.

## 4.3. Кадр: Burst-задачи

Контракт кадра: `Schedule` — в кадре, `Complete` — в начале следующего (освобождает мёртвых); урон можно ставить в
очередь когда угодно, он ляжет в следующий шаг; запросы читают снимок, сделанный в `Complete`.

```mermaid
flowchart LR
  subgraph Main["Главный поток (HordeBehaviour.Tick)"]
    P["хиты → слоты<br/>виды → _kinds<br/>сетка + поле → HordeGridView<br/>кольцо, препятствия"]
  end
  P --> H["HordeHashJob<br/>IJob"]
  P --> S["HordeSlotJob<br/>IJob"]
  H --> ST["HordeSteerJob<br/>IJobParallelForBatch ×128"]
  S --> ST
  ST --> C["HordeContactJob<br/>IJobParallelForBatch ×128"]
  C --> PR["HordeProjectileJob<br/>IJob"] --> T["HordeTotalsJob<br/>IJob"]
  C --> R["HordeRenderJob<br/>IJobParallelForBatch ×128"] --> PA["HordePartitionJob<br/>IJob"]
  T --> E(["Complete в EarlyUpdate<br/>следующего кадра"])
  PA --> E
```

Все задачи — `[BurstCompile(CompileSynchronously = true)]` (14 штук в `HordeJobs.cs`): без синхронной компиляции
редактор гонял бы первые вызовы как обычный C#.

| Задача | Читает | Пишет |
|---|---|---|
| `HordeHashJob` | позиции, состояния | `CellStart`, `Cursor`, `CellIndex`, `Sorted` (сортировка подсчётом) |
| `HordeSlotJob` | позиции, состояния, виды, препятствия | `Slot`, `Owner` — места на кольце у корпуса |
| `HordeSteerJob` | всё выше + сетка, поле потока | `NextPosition`, `Velocity`, `Heading`, `AnimTime`, `Pitch` |
| `HordeContactJob` | следующие позиции, здоровье, кулдауны | урон, взрывы с отбросом, давка, укусы/удары, очередь смертей и выстрелов |
| `HordeProjectileJob` | снаряды (кислота) | полёт с g = 9,81, попадание в корпус → урон танку |
| `HordeTotalsJob` | | сумма укусов, число рядом, ближайший кусающий |
| `HordeRenderJob` | позиции, анимация | отсечение по 6 плоскостям камеры, кадр клипа, `_visibleAll` |
| `HordePartitionJob` | видимые | сортировка по виду (одна отрисовка на вид) |

**Когда что идёт.** `HordeBehaviour.Tick` (Atomic `IEntityTick`; `TickableManager` Atomic выключен, его зовёт
`AtomicTickBridge` из `GameLoopRunner.Update`): дорисовать и завершить прошлый шаг → танк → всадники → смерти,
давка трупов, урон танку → спавны и волны → звук → **отрисовка** → поле потока (не чаще 5 Гц) → плоскости камеры →
`_simulation.Schedule`. `LevelAIEarlyUpdate` вставляет свою систему первой в `EarlyUpdate` PlayerLoop: завершает
шаги всех орд и их поля, и только потом применяет лучи сетки (`LevelNav.CompleteUpdate`), потому что шаги читают
высоты на рабочих потоках. **Задачи идут через весь кадр, рендер включительно.**

Маркеры профайлера: `Horde.Simulate`, `Horde.Complete`, `Horde.Job.Hash/Steer/Slots/Contact/Shots/Render`; в игре —
`Horde.Tick`, `Horde.Deaths`, `Horde.FlowField`, `Horde.Path`, `Horde.Render`.

### Руление (`HordeSteerJob`, `HordeJobs.cs:919-1174`)

Желание ближнего бойца — первое сработавшее из цепочки:

1. лазун без места, который «идёт поверху» (Overrun, §4.6), — прямо на танк;
2. у корпуса, есть место, атакует — стоит;
3. рядом с корпусом, есть место — к своему месту на кольце;
4. места нет — ждать на ряд дальше;
5. иначе — по полю потока (ближе 3 м к корпусу или где поле ≈ 0 — прямо на танк).

Дальний (плевун) отходит ближе `BackOff`, стоит в `StopDistance` при линии видимости, иначе — по полю. Затем
разведение и жёсткий контакт по хэшу, препятствия (`HordeObstacles`, до 64 тел вне толпы — скелетные зомби),
змейка; скорость `v = lerp(v, wish, 1 − e^(−Acceleration·dt))`; поворот ограничен; шаг — по правилу ступени
сетки со скольжением вдоль стены; ноги — на высоту сетки.

## 4.4. Пространственный хэш

- Ячейка `HASH_CELL = 1,5` м — не меньше радиуса разведения, поэтому все соседи — в одном кольце ячеек (игра
  обрезает `SeparationRadius` до 1,5 м). Покрывает площадь сетки навигации.
- Строится одной задачей сортировкой подсчётом: счёт по ячейкам → префиксная сумма в `CellStart` → раскладка в
  `Sorted`. Мёртвые и всадники — индекс −1.
- Запрос в рулении — кольцами от своей ячейки, `max(1, ceil(max(SeparationRadius, TouchRange) / 1,5))` колец
  (`TouchRange` — два радиуса крупнейшего вида: громила с радиусом 1,2 м добавляет кольцо); не больше
  `MaxNeighbours` = 10 соседей. Разведение — `(1 − d/r) × SeparationStrength` (3), контакт — `(touch − d)·0,5 ×
  ContactStiffness` (0,6).

## 4.5. Сетка навигации и поле потока

**Сетка — `HordeNavGrid`.** Карта высот на XZ: одна высота на клетку, `NaN` — земли нет. Соседи связаны, если
перепад ≤ `MaxStep`; 8-связность, диагональ — только если обе боковые клетки связаны. По умолчанию клетка 0,5 м,
ступень 0,6 м, слои Ground + Default; карта −40…40 м (`LevelNavOptions`) — 160×160 клеток.

**Сетка читает мир лучами, а не вокселями:** `HordeBuildRaysJob` строит `RaycastCommand` вниз на каждую грязную
клетку, `RaycastCommand.ScheduleBatch`, `HordeReadHitsJob` превращает попадания в высоты. Дома — высокие блоки
(лучи бьют в крыши). Почему так — спец `2026-11-17-ai-and-horde.md` §3.1: у `VoxelBody` нет сетки наружу, а
коллайдер чанка уже отражает раскопки.

**Одна сетка на уровень — `LevelNav`** (`Features/AI/Common/LevelNav.cs`, значение `LevelNavigation` сущности
`[LevelAI]`). Строится при первом обращении; слушает `VoxelWorld.ChunkCollidersChanged` и перечитывает изменённый
прямоугольник ещё раз через `REREAD_DELAY = 0,5` с (отвалившийся кусок стены в кадре разрушения ещё стоит). Её же
используют скелетные зомби: A* `HordePathfinder` через `LevelPathService` и `VoxelGridNavigator`.

**Поле потока — `HordeFlowField`** (одна цель — танк):

```
 HordeEdgeMaskJob (IJobParallelFor)  — маска проходимости 8 бит на клетку; только если сменилась версия сетки
        ↓
 HordeFlowDistanceJob (IJob)         — Дейкстра с очередью Диала (15 корзин, O(1) на шаг); стоимость 10 / 14 (диагональ)
                                        семена — проходимые клетки в радиусе полуширины корпуса от танка
        ↓
 HordeFlowDirectionJob (IJobParallelFor) — на клетку: единичный вектор к самому дешёвому соседу
```

Двойной буфер: задачи пишут задний, `Complete` меняет местами. Перестраивается не чаще раза в 0,2 с
(`FLOW_INTERVAL`) и только если поля нет, танк сменил клетку или сменилась версия сетки. Монстр читает направление
своей клетки без интерполяции.

## 4.6. Поведение: виды, лазание, змейка, всадники, дома

**Виды.** Строка `HordeKind` (`HordeTypes.cs`) на вид; в игре — `HordeKindOptions`, ряды `HordeKinds`:
`CRAWLER = 0`, `SPITTER = 1`, `BRUTE = 2`.

| Вид | Скорость | Радиус | Здоровье | Атака | Давка |
|---|---|---|---|---|---|
| Ползун (`Crawler`) | 3,55 м/с | 0,35 | 20 | укус 6 урона/с | да |
| Плевун (`Spitter`) | | | | кислота 15 раз в 3 с, до 20 м; стоит в 17 м, отходит ближе 9 м | да |
| Громила (`Brute`) | 6 м/с | 1,2 | 1800 | удар 40 раз в 1,2 с | при здоровье ≤ 25 % |

Прочие поля вида: `RenderScale`, `EmergeDepth`, `Tactic`, `Jerk`, `ClimbSpeed`, `Overrun`, `Weave`. Общие числа —
`HordeSettings` (разброс скорости, разведение, поворот, ускорение, скорость давки, кольцо мест у корпуса, доля
ползущих `CrawlShare` = 0,3).

**Зомби и тараканы — две разные орды, а не два вида.** Тараканы — вторая орда `SandboxRoaches`
(`Sandbox/SandboxRoaches.cs:42-74`) со своим артом и своим рядом ползуна: скорость 6, радиус 0,28, здоровье 12,
укус 3, `ClimbSpeed` 4,5, `Overrun` 0,85, `Weave` 0,4, ёмкость 4096, всадники включены (`alwaysLeap`).

**Лазание и Overrun** (`HordeJobs.cs:1191-1404`). `Overruns()`: доля вида (`Overrun`) без места у корпуса, дальше
зоны ожидания + 3 м, идёт прямо на танк, если уже на стене/крыше или впереди на прямой (16 м) подъём выше 1,2 м.
`Climb()` без состояния: стена впереди — подъём со скоростью `ClimbSpeed`, тангаж +90°; наверху — шаг на крышу;
за краем — вниз по стене, −90°; в клетку без земли — никогда. «Горы тел» нет: Overrun — это поверх домов, а не по
головам.

**Змейка (Weave)** (`:1068-1079`): доля вида качает желаемое направление на ±0,8–1,1 рад с частотой 0,22–0,4 Гц,
только на земле и дальше 8 м от танка. **Рывки (Jerk)**: «стой-иди» ×1,45 / ×0,08 на слот (у тараканов 0).

**Всадники** (`Features/AI/Horde/HordeRiders.cs`, 996 строк; арифметика — `HordeRiding.cs`, события —
`HordeRiderEvents.cs`): монстр рядом с корпусом прыгает на броню, держится в точке хвата, бьёт, слетает от поворотов,
скорости, толчков и попаданий. **В игре выключено с 2026-11-20** (`HordeRiderOptions.LeapOntoTank = false`), кроме
тараканов песочницы. Подробно — [Docs/Game/HordeRiders.md](../../Game/HordeRiders.md).

**Выпуск из домов.** `HouseZombies` держит запас комнаты (число, не объекты); пролом (`VoxelSignals.Carved`)
выпускает ползунов потоком 20/с через дыру прыжком (`SpawnDropping`, состояние `Dropping` — полёт под
гравитацией). Тараканы из комнат — до 6, 6/с; `SandboxHouseRoaches` выпускает их через окна и дыры в крыше.
Арена и поддержание численности — с подъёмом из земли (`Emerging`, 1 с).

**Давка и смерть** (`HordeContactJob`): танк быстрее `CrushSpeed` (берётся каждый кадр из
`TankCrushBehaviour.MinSpeed` танка игрока) и монстр в зоне давки на ведущей стороне → `Knocked`; накрыт корпусом —
`Crushed`, иначе встаёт через 3 с. Причины смерти: `Crushed`, `Explosion`, `Killed`, `Damaged`, `Fell`. Трупы —
кольцо `HordeCorpses`; прямое попадание снаряда рвёт тело (`Tear`).

**Урон по орде** — только через `HordeTargets` (`IEnemyTargetSource`: `Damage`, `Tear`, `DamageArea`) — ляжет в
следующий шаг. `ExplosionEvents.Exploded` — только отброс. **Урон по танку** — сумма из `HordeTotalsJob` →
`DamageUseCase.TakeDamage`. **Цель** — всегда танк игрока (`GameContext → PlayerContext → Character`), коробка
корпуса — по рендерерам корпуса без башни.

## 4.7. VAT-анимация и отрисовка

**Запекание** (`Horde/Editor/HordeVatBaker.cs`, меню *Tools → Horde → Bake Regax VAT / Bake Zombie VAT*;
`RoachVatBaker.cs` — *Bake Roach VAT*):

- лёгкая копия меша через Unity Mesh LOD (до 2000 треугольников);
- клипы семплируются с частотой 30 кадров/с: generic — через `PlayableGraph` + `SkinnedMeshRenderer.BakeMesh`,
  humanoid — `clip.SampleAnimation` с вычитанием root motion по бёдрам;
- порядок клипов в текстуре: бег, атака, покой, затем ползание и падение (падение не зациклено);
- текстура `Texture2D(вершины, кадры × 2, RGBAHalf, без мипов, linear)`, фильтр Point: верхняя половина —
  позиции, нижняя — нормали; номер вершины — в `UV1.x` меша;
- меш трупа — последний кадр клипа смерти; пишутся материал `MT_Horde*` и `HordeArtConfig` (клипы, масштаб тела,
  скорость клипа бега по замеренному root motion);
- таракан строится из коробок кодом, кадры процедурные (бег 12, атака 14, покой 24, падение 14), палитра 8 цветов.

| Арт | Вершин | Кадров | VAT | Треугольников |
|---|---|---|---|---|
| Regax | 1120 | 140 | 1120×280 | 1150 (из 17 154) |
| Zombie | 3957 | 358 | 3957×716 | 1862 |
| Roach | 2568 | 64 | 2568×128 | 1284 |

**Шейдер.** `HordeVAT.shader` (`Game/HordeVAT`): URP-проходы ForwardLit (`UniversalFragmentPBR`, как у скелетного
`MT_Zombie`), ShadowCaster, DepthOnly, DepthNormals + запасной SubShader Built-in. Общая часть —
`HordeVATCommon.hlsl` (126 строк):

- `StructuredBuffer<HordeInstance> _HordeInstances` (32 байта: `PositionHeading` и `Animation` = ряд a, ряд b,
  смешивание, вид + сид); индекс — `GetIndirectInstanceID` из `UnityIndirect.cginc`;
- путь толпы: два `Load` позиций (ряды a и b) и два — нормалей, `lerp` по смешиванию. Кадр и смешивание считает CPU
  в `HordeRenderJob` (`HordeClip.Sample`); фильтрации текстуры нет;
- тангаж лазуна упакован в `PositionHeading.w` (рыскание + 1000 × шаг, 64 шага на четверть оборота), тело
  наклоняется вокруг ступней до рыскания;
- размер на экземпляр ±`_HordeSizeRange` от сида, оттенок (`HordeTint`: сдвиг тона и насыщенности);
- путь трупа (`_HordeCorpse = 1`): статичный меш из кольцевого буфера, тонет со временем.

**Инстансинг.** `HordeRenderer`: `Graphics.RenderMeshIndirect` с одной записью `IndirectDrawIndexedArgs`,
экземпляры — в структурированном `GraphicsBuffer` (`SetData(NativeArray)`), без матриц (только два `float4` на
экземпляр). Тени выключены (`HordeOptions.castShadows = false`). На орду: по одной отрисовке толпы и кольца трупов
на вид (3 вида), кислота, свои рендереры всадников.

## 4.8. Как орда попадает в игру

```
 Chapter1_Arena.unity: [Horde] MonoEntity + HordeInstaller (арт Zombie, ёмкость 8192, численность 0)
 VoxelSandbox / VoxelSandbox_Level / VillageBlockout: [SandboxHorde] и [SandboxRoaches] создаются кодом
   (SandboxHorde.cs, SandboxRoaches.cs; конфиг Resources/SandboxHordeConfig.asset — группы по 200, респаун через 12 с)

 HordeInstaller ─► ключи Horde, HordeAlive, HordeKills, HordePopulation, HordeMonsterKilled, HordeAudio
               └► HordeBehaviour (IEntityInit/Tick/Dispose, IArenaHorde)
                    Init: LevelAI.Ensure() → LevelNav (общая сетка), SetLevelHorde (для режиссёра арены)
 ArenaDirector (на [LevelAI]) ─► IArenaHorde.Spawn(kind, at, сила, сила)
```

Отладка — вкладка «Враги» панели отладки (`HordeDebugCommands.cs`).

## 4.9. Почему толпа сегодня не на AI Kit

1. **Сборка не может.** `Game.Horde` ссылается только на Burst, Collections и Mathematics — ни AI Kit, ни Atomic.
   Мост `Features/AI/Horde` лежит в сборке, которая видит AI Kit, но использует только Atomic (ни одного
   `using AIKit`).
2. **Бюджет.** Граф AI Kit — управляемые объекты, ≈ 3 мкс на шаг агента (дымовой тест модуля:
   3,15–3,53 мкс на агента у нас, `PORTING.md`). 8000 монстров × 3 мкс ≈ 24 мс на главном потоке. Вся орда сегодня —
   0,2–0,3 мс главного потока (две орды под нагрузкой, `Docs/Reports/2026-11-23-perf-150-pass2.md`).
3. **Модель данных.** Монстр — не сущность и не объект, а индекс в массивах; агенту AI Kit нужен `AICharacter`
   (`MonoBehaviour`) с доской, памятью нод, восприятием.
4. **История решений.** Пользователь 2026-11-18: «Не делайте умных AI… Пускай делают рой — толпу мяса»
   (спец `2026-11-18-ai-milestone-1.md` §0). Орду строили как Burst-тело с решениями цепочкой `if` в
   `HordeSteerJob`; решение «не трогаем орду» записано в `AIKit_Atomic.md` §3, §7.

**Что будет.** План [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) (**в работе**, команда `aikit-all`, ветка
`claude/aikit-all`): сущность «Толпа» на орду, сущности «Группа» на стаю/отряд/дом с графом `Group Brain`, монстр
остаётся строкой Burst; его решения — «правила толпы»: урезанный граф AI Kit, компилируемый в таблицу и
исполняемый задачей `CrowdThinkJob` перед `HordeSteerJob`. Запекание VAT и отрисовка уходят в сборку
`AIKit.Crowd`. Тело (руление, лазание, поле, места у корпуса) остаётся в `Game.Horde`.

## 4.10. Числа

| Источник | Сценарий | Что намерено |
|---|---|---|
| `Docs/Reports/2026-11-23-perf-150.md`, `-pass2.md` | нагрузка: 200 зомби + 2 стаи тараканов + 2 союзных танка | `Horde.Tick` двух орд — ~0,17 мс (первый проход), 0,2–0,3 мс (второй) |
| `Docs/Reports/2026-11-22-perf-fix-old-debt.md` | зомби выходят из домов | скрипты под `Horde.Tick` 1,3 → 1,9 мс в house/crater |
| `Docs/Reports/2026-11-22-perf-check-prototype.md` | воронка | всплеск 33–42 мс и 343 КБ внутри `Horde.Tick` — включение TMP-интерфейса в тике, не сама орда |
| `Docs/Reports/2026-11-18-perf-game-ai-m1.md` | веха 1 | вызовов отрисовки орды 2 → 5 (2 вида, 2 кольца трупов, кислота); новых аллокаций в тике нет |
| заметка команды `ai`, 2026-11-17 (вне репозитория; VoxelSandbox, ещё Built-in) | 6000 / 8000 / 16000 монстров | главный поток 0,12 / 0,11 / 0,17 мс; задачи суммарно 3,5 / 4,3 / 10,6 мс по рабочим потокам; GPU 3,6 / 4,2 / 4,8 мс. Упирается в GPU: ≈ +0,35 мс на 1000 видимых, тени толпы +0,5 мс при 8000 |
| бюджет спеки `2026-11-17-ai-and-horde.md` | | PlayerLoop ≤ 5 мс, GPU ≤ 4 мс, N от 250 до 8000 |

> Числа из заметки 2026-11-17 сняты до перехода на URP и до вида «громила»; свежего замера на 8000 в URP нет.
