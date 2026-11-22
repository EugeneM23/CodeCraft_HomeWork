# Проверка производительности и порядка: прототип песочницы (Silent Hill, вороны, дождь, музыка, тараканы, сколопендра)

**Дата:** 2026-11-22
**Коммит:** рабочая копия `game/develop`. Всё, что было не закоммичено поверх `f895acd65`, во время проверки (05:12) закоммичено как `cbc9cbf9c` («Sandbox: prototype checkpoint…»). Замерен тот же код. Вне проверки остались локальные файлы пользователя: `XpOrb*`, `XpSettings`, шрифты, `MT_TigerI_*`, `orange.mat`, `SaveSystemSettings`, `bullet_wall_hit.mp3.meta`. Тесты, которые параллельная сессия пишет прямо сейчас (12 файлов, ещё без `.meta`), тоже не проверялись.
**База:** `f895acd65`.
**Редактор:** основной, Unity 6000.3.28f1, URP, качество **Ultra**. Экран 2333×1313. Зачётный прогон 2 — с Maximize On Play, Scene view скрыт. Прогон 1 шёл с открытым Scene view, поэтому его Main Thread — со Scene view. Burst включён. Загрузка CPU перед замером 10–20 %, другие процессы Unity простаивали. С 05:19 GPU делили Chrome (видео YouTube), оверлей Epic и Steam.

## Итог

**Нельзя вливать как есть.**

Что блокирует со стороны этой работы:
- мусор в каждом кадре простоя и езды: `SandboxCrows`, `SandboxHouseRoaches`, `SandboxAlarm`;
- пики 18–55 мс на синхронной загрузке звука: `SandboxMusic` и `SandboxHouseSounds`;
- 10 новых `Update`/`LateUpdate` в обход GameLoop;
- 2 прожектора с мягкими тенями и дальностью до 72 м.

Кроме того, по замеру PlayerLoop вышел за бюджет в airstrike, crush, mg и house. Это рост против последнего замера кода develop (2026-11-18). Большая часть роста пришла не с этой работой: воксели и GC событий уже были в `f895acd65`. Новые системы добавляют примерно 0.5 мс CPU и 0.5 мс GPU в простое.

## Замер

### Прогоны

| Прогон | Время | Что | Годен |
|---|---|---|---|
| 1 | 05:11 | все 7 сценариев, Scene view открыт | да, разброс для p95 и худшего кадра |
| **2** | 05:15 | все 7 сценариев, Maximize On Play | **да, зачётный** |
| A/B/A | 05:18 | idle, системы выключаются по очереди в одном Play | да, для цены систем |
| 3, 4, 5 | 05:20–05:24 | 3 и 4 — с выключенным настроением; 5 — всё включено | **нет**: GPU 7–32 мс против 1.6–3.3 мс в прогоне 2, кадры ждут Present. Во всех трёх одинаково, при настроении и без, так что причина — нагрузка на GPU извне. Годны только времена CPU (воксели, скрипты, GC) для сравнения между собой |
| HZ-off | 05:26 | airstrike, mg, house с `HouseZombies.Enabled = false` | только воксели, CPU |

В прогоне 3 настроение тоже было выключено: первая неудачная попытка `eval` успела выставить `SandboxAtmosphere.On = false`. Прогоны 3 и 4 поэтому — «настроение выключено», 5 — «включено».

### Сравнение

Значения из прогона 2. Для p95 и худшего кадра взят лучший из прогонов 1 и 2, в скобках — второй прогон.

Отсчёт:
- **L10** — последняя строка `game/develop` (`2faa7b274`, 2026-11-17, Built-in). В ней нет mg, house и crater.
- **L31** — `aa2d5d942`, 2026-11-18, URP. Последний замер кода, который сейчас в develop. Вердикты ставлю по нему, L10 даю для справки.

Между `aa2d5d942` и `f895acd65` 270 коммитов, и их никто не замерял. Поэтому рост против L31 делится на две части: эта работа и уже влитое. Что от чего — в колонке «Причина».

| Сценарий | PlayerLoop avg / p95 / max, мс | Main, мс | GC игры | Воксели | Физика | Скрипты | Рендер | GPU | Batches | Shadow casters |
|---|---|---|---|---|---|---|---|---|---|---|
| бюджет / ориентир | 5.0 / 6.5 / 16 | — | 0 Б (событие ≤ 4 КБ) | 1.0 | 0.75 | 0.75 | 2.0 | 4.0 | 1000 | 500 |
| **idle** | **3.45** / 4.24 / 12.8 (23.1) | 4.61 | **111 Б/кадр, 815 из 815 кадров**, max 2.9 КБ | 0.14 | 0.04 | 0.62 | **2.13** | 1.61 | **1245** | **533** |
| L31 / L10 | 3.37 / 4.23 / 4.89 · 3.91 / 5.03 / 11.8 | 4.75 | 2 Б, 9 кадров, max 0.6 КБ | 0.10 | 0.14 | 0.45 | 1.67 | 1.04 | 734 | 262 |
| **drive** | 4.69 / 5.82 / **31.0** (32.2) | 6.04 | **327 Б/кадр, 1234 из 1234**, max 175 КБ | 0.32 | 0.10 | 0.80 | 3.01 | 1.93 | 2124 | 966 |
| L31 / L10 | 4.54 / 6.99 / 25.5 · 3.72 / 4.77 / 29.6 | 6.10 | 190 Б, 62 кадра, max 69 КБ | 0.32 | 0.25 | 0.67 | 2.09 | 1.51 | 874 | 331 |
| **airstrike** | **6.83 / 8.28 / 16.6** (8.77 / 32.2) | 8.26 | событие max 199 КБ | **1.70** | 0.09 | 0.85 | 3.59 | 2.79 | 2689 | 1357 |
| L31 / L10 | 4.71 / 5.80 / 15.9 · 4.65 / 5.87 / 15.6 | 6.33 | max 191 КБ | 0.34 | 0.21 | 0.57 | 2.57 | 2.65 | 981 | 369 |
| **crush** * | **6.43 / 7.53** / 13.9 (7.87 / 23.1) | 7.95 | событие max 23 КБ | **1.13** | 0.21 | 0.98 | 3.55 | 2.40 | 2395 | 1043 |
| L31 / L10 | 4.82 / 6.63 / 23.4 · 5.77 / 7.45 / 16.9 | 6.43 | max 168 КБ | 0.35 | 0.36 | 0.67 | 2.42 | 2.24 | 994 | 369 |
| **mg** | **6.35** / 9.42 / **61.1** (61.5) | 7.87 | событие **max 140 КБ** | 0.55 | 0.23 | **1.91** | 2.65 | 2.29 | 1364 | 558 |
| L31 | 5.31 / 9.84 / 14.6 | 6.87 | max 11 КБ | 0.50 | 0.28 | 1.22 | 2.05 | 1.75 | 815 | 291 |
| **house** | **7.14 / 9.73** / 14.4 (28.5) | 8.61 | событие **max 167 КБ** | **1.44** | 0.12 | **1.82** | 2.72 | 3.29 | 1354 | 547 |
| L31 | 5.80 / 7.49 / 15.9 | 7.47 | max 30 КБ | 0.45 | 0.28 | 1.54 | 2.44 | 3.04 | 899 | 330 |
| **crater** ** | 4.49 / 5.58 / **41.9** (48.4) | 5.76 | событие **max 541 КБ** | 0.24 | 0.02 | 1.41 | 2.28 | 1.92 | 1153 | 617 |
| L31 | 4.81 / 5.96 / 19.4 | 6.41 | max 1 КБ | 0.31 | 0.19 | 1.10 | 2.11 | 1.66 | 909 | 353 |

\* crush недействителен как давка: «no Regax in the scene». Сценарий свёлся к езде вперёд после авиаудара.
\*\* crater: «the plough never bit» в обоих прогонах. Для плуга прогон недействителен.

Отладочный IMGUI-HUD считается отдельно и в бюджет не входит: **2382 Б/кадр** в каждом сценарии, в L31 было 0. Это `GUI.Repaint`, `EnemyTankSpawner.OnGUI` (около 1.2 КБ/кадр), `SandboxHordeCounter.OnGUI` и `VoxelSandboxOrbit.OnGUI`. Это долг уже влитого кода. Эта работа добавила в `EnemyTankSpawner.OnGUI` две кнопки.

У счётчиков рендера в стенде есть особенность: примерно половина кадров не рендерится, и они дают нулевые выборки. Средние Batches и Shadow casters поэтому занижены примерно вдвое. Сравнение с L31 честное — метод тот же. По A/B, на отрисованный кадр в idle приходится около 2900–3200 batches и 1500–1800 shadow casters.

### Вердикты

Вердикт — против L31; где L10 даёт другой вывод, это сказано.

| Сценарий | Метрика | Вердикт | Причина | Чья |
|---|---|---|---|---|
| idle | PlayerLoop avg, p95, max | ОК | | |
| idle | GPU | ОК, ВНИМАНИЕ (+55 %) | 2 прожектора с тенями, 25 точечных фонарей, 78 коробок фонарей с тенью, пост (зерно, виньетка, цвет), шум тумана в `Voxel.shader` | эта работа |
| idle | GC игры | **БЛОК** | новые источники в каждом кадре: `SandboxCrows.Update` 96 Б/кадр, `SandboxHouseRoaches.Update` около 0.7 КБ каждые 0.5 с, `SandboxAtmosphere.Update` (через `SandboxAlarm`) 40 Б каждые 0.25 с | эта работа |
| idle | рендер, скрипты, batches, shadow casters | ВНИМАНИЕ | рендер 2.13 > 2.0; скрипты +38 %; batches +70 %; shadow casters ×2 и больше 500 | эта работа |
| drive | PlayerLoop avg | ОК (по L10 ВНИМАНИЕ: +26 %) | | |
| drive | PlayerLoop p95 | ОК | лучше L31 | |
| drive | PlayerLoop max | **БЛОК** (долг +22 %) | 31 мс в обоих прогонах. `VoxelRammer.OnCollisionEnter → Voxels.Carve/Split` около 10 мс (старое) и `GC.Collect` 18 мс. Сборщик кормит в том числе новый мусор каждого кадра | воксели; эта работа (мусор) |
| drive | GC игры | **БЛОК** | `SandboxCrows.Update` в каждом кадре | эта работа |
| airstrike | PlayerLoop avg 6.83, p95 8.28, max 16.6 | **БЛОК** (в L31 всё в бюджете) | воксели 1.70 против 0.34 мс. С настроением, без него и без `HouseZombies` одинаково (1.8–2.3 мс CPU), то есть не эта работа. Рендер на главном потоке +1.0 мс, новые скрипты около +0.3 мс. Худший кадр — взрыв: `OnBeforeRender → VoxelAirStrike.Explode` 10.8 мс | воксели; рендер; эта работа (около 0.5 мс) |
| airstrike | GC события 199 КБ | ДОЛГ (+4 %) | `VoxelBlastSmoke..ctor` 166 КБ на каждый взрыв: компонент создаётся заново, без пула | воксели |
| crush | avg 6.43, p95 7.53 | **БЛОК** (avg был в бюджете; p95 — долг +14 %) | после авиаудара воксели 1.13 мс, рендер 3.55 мс. Сценарий без Regax | воксели; рендер |
| crush | max, GC события | ОК / ДОЛГ (лучше L31) | | |
| mg | avg 6.35 | **БЛОК** (долг +20 %) | скрипты 1.91 против 1.22 мс: `Combat.AutoGun`, `Horde.Tick`, новые `Sandbox*` около 0.3 мс | бой, AI, эта работа |
| mg | p95 | ДОЛГ (лучше L31) | | |
| mg | max 61 мс | **БЛОК** (был 14.6) | `SandboxMusic.Update → SoundManager.LoadFMODSound` 55 мс. Музыка драки (`SandboxFight.mp3`, 1.5 МБ) — Decompress On Load без предзагрузки, распаковывается в кадре первого `_fight.Play()` | эта работа |
| mg | GC события 140 КБ | **БЛОК** (долг ×12) | `Combat.AutoGun → AddComponent<VoxelMuzzleFire>` 120 КБ и `BulletHotSpots` 15 КБ — ленивое создание на первом выстреле. Есть и до этой работы | бой |
| house | avg 7.14, p95 9.73 | **БЛОК** (долг +23 % и +30 %) | воксели 1.44 против 0.45 мс (не эта работа, см. airstrike); скрипты +0.3 мс | воксели; эта работа |
| house | GC события 167 КБ | **БЛОК** (было 30 КБ) | `VoxelBlastSmoke..ctor` 166 КБ на взрыв | воксели |
| crater | avg, p95 | ОК | | |
| crater | max 41.9 мс | **БЛОК** (долг ×2.2) | `Horde.Tick` 33–42 мс и 343 КБ: включение UI с TMP (`TextMeshProUGUI.Awake` 65 КБ) внутри тика орды. Похоже на первое показ карточки навыка или элиты после убийства. Есть во всех прогонах, с настроением и без | AI, меню |
| crater | GC события 541 КБ | **БЛОК** | то же | AI, меню |
| все | GPU avg | ОК (≤ 3.3 мс); ВНИМАНИЕ: idle, drive, mg, crater +16…55 % | свет и пост настроения | рендер, эта работа |
| все | ориентиры: рендер, скрипты, batches, shadow casters | ВНИМАНИЕ (выход за ориентир или рост > 10 % от уже превышенного) | | |

### Цена новых систем

Источник — A/B/A в одном Play, idle, танк стоит. Каждая фаза 3 с, между фазами вернул всё обратно.

Время на главном потоке, среднее за кадр со всем включённым:

| Маркер | мс/кадр | GC | Заметка |
|---|---|---|---|
| `SandboxHouseRoaches.Update` | 0.085 | 8 Б/кадр (0.7 КБ раз в 0.5 с) | `FindObjectsByType<Light>` раз в 0.5 с; `Graphics.DrawMesh` на каждого таракана |
| `VoxelRain.LateUpdate` (`SandboxRain`) | 0.070 | 0 | старый `VoxelRain`, теперь включён всегда; `Camera.main` в каждом кадре — долг |
| `SandboxAtmosphere.Update` | 0.056 | 1 Б/кадр (40 Б раз в 0.25 с) | мерцание, туман, прожектор; изредка `Combat.FindDensest` до 1.2 мс, когда вокруг толпа |
| `SandboxCrows.Update` | 0.040 | **81–96 Б в каждом кадре** | `foreach` по `IReadOnlyList` в `Disturbed` |
| `VoxelSparks.Update` (искры фонарей) | 0.02 | 0 | |
| `SandboxRoaches`, `SandboxMusic`, `SandboxRain`, `SandboxHouseSounds` | < 0.005 каждая | — | `SandboxHouseSounds` даёт пики **5–29 мс** при загрузке клипа шёпота; `SandboxMusic` — 55 мс на первой драке |
| **итого скрипты** | **около 0.28** | | |

Свет:
- В сцене 32 источника: 28 точечных (25 фонарей, 2 стоп-сигнала, красное окно), 3 прожектора и солнце.
- Тень отбрасывают три: солнце, прожектор на башне (Soft, дальность 72 м) и правая фара (Soft, 32 м).
- 78 коробок фонарей отбрасывают тень.
- Выключение фонарей, фар и прожектора: PlayerLoop 4.37 → 4.16 мс (около −0.2 мс), batches 3199 → 2714 (−485), shadow casters 1768 → 1318 (−450) на отрисованный кадр.

Настроение целиком (`SandboxAtmosphere.On = false`):
- На PlayerLoop разница в пределах шума: 4.62 против 4.37 и 4.68 мс. Туман и пост работают на потоке рендера и GPU.
- GPU в этой фазе A/B не снизился: 3.26 против 2.87 и 2.98 мс, камера всё время ходит по кругу.
- По сравнению с L31 в idle: GPU +0.57 мс, рендер на главном потоке +0.46 мс. Это верхняя оценка цены света и поста. Точнее при круговой камере не разделить.

Дождь: `VoxelRain.LateUpdate` 0.07 мс. Разница PlayerLoop с дождём и без утонула в шуме.

Не замерены — в стандартных сценариях их нет:
- `CentipedeBoss`, `SpiderBoss` (шерсть), `WormPrototype` появляются по клавишам I и P;
- `TankLamps` нужен союзный или вражеский танк, а на замере его не было.

Шерсть паука — это 6 × 46 × 3 = **828 отдельных кубов** и 276 трансформов, которые переставляются в каждом кадре (`SwayHair`). Нужен отдельный замер с пауком.

### Худшие кадры (> 16 мс) и где выделяется память

| Кадр | Горячий путь | Чья |
|---|---|---|
| mg 61 мс | `SandboxMusic.Update → SoundManager.LoadFMODSound` 55 мс | эта работа (звук) |
| crater 42–48 мс | `GameLoopRunner.Update → AtomicTickBridge → Horde.Tick` 33–42 мс, включение UI с TMP | AI, меню |
| drive 31–32 мс | `VoxelRammer.OnCollisionEnter → Voxels.Carve → Voxels.Split` около 10 мс; `GarbageCollector.CollectIncremental` 18 мс | воксели; GC |
| idle 23 мс (прогон 2), house 28 мс (прогон 1) | `GarbageCollector.CollectIncremental` 18–19 мс | мусор каждого кадра (эта работа) и событий |
| airstrike 32 мс (прогон 2), crush 23 мс | `Camera → DrawOpaqueObjects → StdRender.ApplyShader` 22–25 мс | рендер (первая отрисовка новых материалов или вариантов?) |
| idle 23.6 мс (прогон 3), crush 54 мс (прогон 4), airstrike 39 мс (HZ-off) | `SandboxHouseSounds.Update → LoadFMODSound` 18–29 мс | эта работа (звук) |

GC игры в кадр:
- idle и drive: каждый кадр — `SandboxCrows` (`SandboxCrows.cs:547`);
- раз в 0.5 с — `SandboxHouseRoaches` (`:162`);
- раз в 0.25 с — `SandboxAlarm` (`:69`), виден как `SandboxAtmosphere.Update`;
- изредка `HudScreen.Update` 74 Б (старое).

GC событий:
- `VoxelBlastSmoke..ctor` 166 КБ на взрыв;
- `VoxelMuzzleFire..ctor` 120 КБ и `BulletHotSpots..ctor` 15 КБ на первом выстреле;
- `VoxelSparks..ctor` 136 КБ на первом попадании;
- `Horde.Tick` 343 КБ в crater;
- `Voxels.ApplyBoxes` и `VoxelBody..ctor` 10–50 КБ при разломе.

## Статическая проверка

Скрипт: `Tools/PerfCheck/static_check.sh --base f895acd65` на `cbc9cbf9c`. Скрипт насчитал **28 NEW**:
- 16 по коду;
- 12 по `.meta` — это тестовые файлы, которые сейчас пишет параллельная сессия. Unity создаст им `.meta` при следующем Refresh вне Play. Нарушением это станет, только если их так закоммитят.

### Новые нарушения в строках этой работы — блокируют

**Тик в обход GameLoop** (Performance.md §5 «Тик»). Модуль GameLoop влит (`GameLoopRunner` в профайлере), так что правило действует:

| Где | Что сделать |
|---|---|
| `Assets/Game/Scripts/Features/Voxels/SandboxAtmosphere.cs:72` `Update` | тикать через `IGameLoop`. Клавишу O — в отладочную панель или Input System |
| `Assets/Game/Scripts/Features/Voxels/SandboxCrows.cs:123` `Update` | `IGameLoop` |
| `Assets/Game/Scripts/Features/Voxels/SandboxRain.cs:30` `Update` | только клавиша N: убрать `Update`, переключать из отладочной панели (`DebugPanelRegistry`, как `HouseZombies.Enabled`) |
| `Assets/Game/Scripts/Features/Voxels/TankLamps.cs:115` `LateUpdate` | `IGameLoop` (late-фаза) |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/SandboxHouseRoaches.cs:142` `Update` | `IGameLoop` |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/SandboxRoaches.cs:74` `Update` | `IGameLoop` |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/SandboxHouseSounds.cs:82` `Update` | `IGameLoop`: шёпот — игровое событие, в паузе ему делать нечего |
| `Assets/Game/Scripts/Features/AI/Spider/CentipedeBoss.cs:307` `Update`, `:424` `LateUpdate` | `IGameLoop`, как у паука (у `SpiderBoss` то же самое — долг) |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/SandboxMusic.cs:56` `Update` | музыке можно идти в паузе: пометить `// perf-ok: ticks during pause (music fade)`. Причина правдоподобна, фейд на `unscaledDeltaTime` |

**Аллокации в тике** (§5 «Аллокации»). Скрипт их не видит, найдены вручную и подтверждены профайлером:

| Где | Что | Что сделать |
|---|---|---|
| `Assets/Game/Scripts/Features/Voxels/SandboxCrows.cs:547` | `foreach` по `SearchlightTargets.Bosses` (`IReadOnlyList<Transform>`) боксит перечислитель: 40 Б на стаю в каждом кадре | цикл `for` по индексу или публичный `List<Transform>` |
| `Assets/Game/Scripts/Features/Voxels/SandboxCrows.cs:146` | `FindObjectsByType<TankInstaller>` раз в 0.5 с — новый массив | реестр танков (статический список в `TankInstaller` или событие спавна) |
| `Assets/Game/Scripts/Features/Voxels/SandboxAlarm.cs:69` | `foreach` по `SearchlightCues.Ears` (`IReadOnlyList`) раз в 0.25 с, 40 Б | `for` по индексу |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/SandboxHouseRoaches.cs:162` | `FindObjectsByType<Light>` раз в 0.5 с с `// perf-ok: twice a second`. **Причина не принимается**: это аллокация в простое (0.7 КБ), а бюджет простоя — 0 Б | реестр лучей: `SandboxAtmosphere` и `TankLamps` регистрируют свои прожекторы и фары |
| `Assets/Game/Scripts/Features/AI/EnemyTank/AllyTankBrain.cs:250` | `foreach` по `EnemyTankBrain.All` (`IReadOnlyList`) в `FindEnemy`, который вызывается из тика (`:158`) | `for` по индексу |

**Загрузка в кадре** (§5 «Пулы»: прогрев при загрузке уровня; Project.md §3 «Импорт»):

| Где | Что сделать |
|---|---|
| `Assets/Game/Resources/Music/SandboxFight.mp3`, `SandboxHorror.mp3`: `loadType: 0` (Decompress On Load), `preloadAudioData: 0` → 55 мс на `SandboxMusic.cs:80` | музыка — **Streaming** (Project.md §3), либо `LoadAudioData()` в `Start` |
| `Assets/Game/Resources/Sounds/House/*.mp3`, `Sounds/Crows/*.mp3`, `Sounds/ZombieScream/*.wav`: `preloadAudioData: 0` → 5–29 мс на `SandboxHouseSounds.cs:160`, `SandboxCrows.cs:449` | включить Preload Audio Data (или `LoadAudioData()` после `Resources.LoadAll` в `Start`); короткие клипы — Decompress On Load, длинные шёпоты (`house_04`, 324 КБ) — Compressed In Memory |
| `Assets/Game/Scripts/Features/AI/Horde/Sandbox/HouseZombies.cs:119` — `Resources.LoadAll<AudioClip>` и создание источников лениво, на первом крике, внутри тика орды | загружать в `Init` |

**Свет** (§5 «Рендер»: новые источники в бою — без теней и с ограниченной `range`):

| Где | Что сделать |
|---|---|
| `Assets/Game/Scripts/Features/Voxels/SandboxAtmosphere.cs:684` — прожектор, `LightShadows.Soft`, `range` 72 м | тени выключить или Hard с низким разрешением; дальность до 30–40 м. Либо исключение от пользователя с датой в отчёте |
| `Assets/Game/Scripts/Features/Voxels/SandboxAtmosphere.cs:589` — правая фара, `LightShadows.Soft`, `range` 32 м | то же |
| `Assets/Game/Scripts/Features/Voxels/SandboxAtmosphere.cs:296-304` — `Box()` не выключает тень: 3 коробки × 25 фонарей = 78 теневых объектов, кронштейн и плафон мелкие («мелкие и плоские объекты не отбрасывают тень») | `shadowCastingMode = Off` хотя бы у кронштейна и плафона; лучше собрать фонарь в один меш, плафоны — один материал с `MaterialPropertyBlock` вместо `new Material` на каждый (`:276`) |

**Имена полей** (Project.md §2: приватное статическое поле — `s_camelCase`). Скрипт ловит только поля экземпляра:
- `Assets/Game/Scripts/Features/Voxels/SearchlightCues.cs:16-18` — `_point`, `_follow`, `_until`;
- `Assets/Game/Scripts/Features/Voxels/SandboxAlarm.cs:15-19, 79` — `_entity`, `_health`, `_last`, `_until`, `_frame`, `_nearAt`;
- `Assets/Game/Scripts/Features/Voxels/PlayerShots.cs:17-24` — `_entity`, `_cannonFire`, `_mgFire`, `_muzzle`, `_mgMuzzle`, `_root`, `_point`, `_frame`.

Что сделать: переименовать в `s_…`.

### Ложные срабатывания скрипта

Не блокируют, но поправить стоит:
- `SandboxAtmosphere.cs:134` `Camera.main` и `:206` `FindObjectsByType<Light>` — в `Apply()`, один раз при включении настроения, не в тике. Пометить `// perf-ok: once on toggle`.
- `SandboxAtmosphere.cs:1002` `RaycastAll`, `:1025` `OverlapSphere` — в `Ground()` при расстановке фонарей, один раз через 1.5 с после старта. Не тик, но кадр расстановки аллоцирует: лучше `RaycastNonAlloc` и `OverlapSphereNonAlloc` с общим буфером.
- `SandboxHouseRoaches.cs:599` `RaycastAll` — в `Measure()` при постройке, один раз. То же: NonAlloc.
- `meta` × 12 — тесты параллельной сессии ещё не импортированы. См. выше.

`// perf-ok: once per gap, seconds apart` у `SandboxHouseSounds.cs:116` (`FindObjectsByType<AllyTankBrain>`) принимаю: раз в паузу между шёпотами, десятки секунд. Лучше заменить реестром.

### Долг в файлах, которые эта работа трогала

Старые строки, не блокируют:
- `EnemyTankSpawner.cs:60` `Update`, `:119` `Instantiate` в бою, `:161` `OnGUI`;
- `HordeBehaviour.cs:404` `Camera.main`;
- `HouseZombies.cs:235` `FindObjectsByType<VoxelStructure>`;
- `SandboxHorde.cs:77` `FindFirstObjectByType`;
- `SpiderBoss.cs:387` `Update`, `:504` `LateUpdate`;
- `VoxelMuzzleFire.cs:210` `Update`;
- `VoxelAirStrike.cs:372` `Camera.main`;
- `VoxelSandboxOrbit.cs:144`, `:166` `Camera.main`, `:225` `LateUpdate`, `:235` `Update`, `:435` `OnGUI`;
- `VoxelRain.cs:155` `FindObjectsByType<Light>`, `:185`, `:221` `Camera.main`.

`SandboxRain` теперь держит `VoxelRain` включённым всегда, так что его `Camera.main` выполняется в каждом кадре.

### Долг по правилам: было → стало

Было — последняя строка `static` в истории (`claude/ai-m1-tails`, 2026-11-19), стало — сейчас:

| Правило | Было | Стало |
|---|---|---|
| `unity-update` | 6 | **15** |
| `find` | 11 | **22** |
| `camera-main` | 10 | **15** |
| `instantiate` | 14 | **21** |
| `debug-log` | 1 | **3** |
| `ongui` | 1 | **6** |
| `file-type-name` | 9 | **14** |
| `field-naming` | 22 | **33** |
| `asset-chars` | 8 | **11** |
| `asset-prefix` | 32 | **75** |
| `unused-assets` | 19 | **20** |
| остальные | без изменений | без изменений |
| **Итого** | **152** | **254** |

**ВНИМАНИЕ:** долг вырос по 11 правилам. Весь этот долг — в строках, которые уже были в `f895acd65`, то есть пришёл с коммитами, влитыми в develop после 2026-11-19 (паук, червь, союзный танк, звук). Эта работа долг не увеличила: её нарушения посчитаны как NEW выше.

## Ручной обзор изменений

- **Тесты** (Project.md §4: новая фича приходит с тестами):
  - есть модульные тесты для `ElectricFault`, `HouseCrawlers`, `SearchlightCues`, `SearchlightTargets`, `RoachVatBaker`;
  - параллельная сессия пишет сценарные: тревога, союзный танк, сколопендра, тараканы в домах, рой, шерсть паука. В них пока нет ни одного `[Test]`/`[UnityTest]`, и они не импортированы;
  - **без тестов**: `SandboxAtmosphere` (туман, фонари, красные окна, прожектор), `SandboxCrows`, `SandboxRain`, `SandboxMusic`, `SandboxHouseSounds`, `TankLamps`, `LampPost`, `PlayerShots`, изменения `HouseZombies` (`BreakWall`, `Scream`, тараканьи дома), `WormPrototype` (свечение), `AutoGunBehaviour.Point`, `AppAudio.StopMusicNow`.
  - Нужен хотя бы тест «простой без мусора» для песочницы: `Is.Not.AllocatingGCMemory()` вокруг тиков `SandboxCrows`, `SandboxAtmosphere`, `SandboxHouseRoaches`, с контрольным тестом (Performance.md, раздел «Тесты без мусора»).
- **Папки** (Project.md §1):
  - `SandboxAtmosphere`, `SandboxCrows`, `SandboxRain`, `SandboxAlarm`, `LampPost`, `TankLamps`, `PlayerShots`, `SearchlightCues`, `SearchlightTargets`, `HouseCrawlers`, `ElectricFault` лежат в `Features/Voxels`, хотя к вокселям не относятся;
  - `SandboxMusic` и `SandboxHouseSounds` (звук) лежат в `Features/AI/Horde/Sandbox`, в сборке `Game.AIKit.Adapters`.
  - Предлагаю `Features/Sandbox/{Mood,Lamps,Audio,Crows}`. **ВНИМАНИЕ**, не блок: так уже лежат `VoxelSandboxOrbit` и `VoxelAirStrike`.
- **Один тип на файл**: соблюдено во всех новых файлах. Новых asmdef нет. `using UnityEditor` в рантайме нет. LINQ нет.
- **`HouseZombies.BreakWall`** (`HouseZombies.cs:88`): до 16 вызовов `VoxelDamage.Blast` с 80 обломками на каждую дыру, раз в 0.2–0.45 с.
  - Замер с `HouseZombies.Enabled = false` не изменил время вокселей в airstrike и house.
  - Но в этих сценариях дыры открываются только от бомб. Когда зомби пойдут потоком (бой с ордой), это 16 взрывов на дыру.
  - Ориентир: число укусов и обломков считать от общего бюджета, например не больше одного укуса в кадр на всю песочницу.
- **`SandboxAtmosphere`**:
  - `Material.SetColor("_EmissionColor", …)` по строке в каждом кадре — `:391`, `:535`, `:638` и `TankLamps.cs:136`, `:139`. Кэшировать `Shader.PropertyToID`. Это не правило, но дёшево.
  - `new Material(glow)` на каждый плафон (`:276`) — лучше `MaterialPropertyBlock`.
  - `SandboxAtmosphere.On` и `s_live` — статика, которую не сбрасывает `RuntimeInitializeOnLoadMethod`. Сейчас домен перезагружается на каждом Play (`EnterPlayModeOptions = 0`), так что безопасно. Если перезагрузку отключат, состояние переживёт Play.
- **`SpiderBoss`, шерсть** (`SpiderBoss.cs:~300-360`): 828 кубов-рендереров и 276 трансформов в каждом кадре. Это работа для `Graphics.RenderMeshInstanced` (§5 «Массовые вычисления»: тысячи одинаковых объектов — инстансингом). Пока паук появляется только по клавише, это ВНИМАНИЕ. Тень у кубов выключена — хорошо.
- **`SandboxHouseRoaches`**: `Graphics.DrawMesh` на каждого таракана, материал с `enableInstancing`, но без `RenderMeshInstanced`. При 2–4 на дом это нормально; если их станет много — инстансинг.
- **`WormPrototype.GlowOut`**: свет рифта создаётся и уничтожается на каждом выходе червя (`Destroy(_glow.gameObject)`). Это `Destroy` в бою. Держать один источник и выключать.
- **`VoxelMuzzleFire`**: `LIGHTS` 2 → 4, вспышка пушки 90 при дальности 20 м. Без теней — хорошо. GC первого выстрела (120 КБ) — старое ленивое создание, см. «Что сделать».
- **Шейдеры**:
  - `HordeVAT.shader` — новые параметры без ключевых слов, вариантов не прибавилось;
  - `Voxel.shader` — шум тумана в пикселе (2 × `Noise`) только при `_FogNoise > 0`, то есть с включённым настроением. Глобальные переменные вне `UnityPerMaterial` SRP Batcher не ломают.
- **`HordeJobs`**: рывки тараканов (`Jerk`) и сглаживание поворота — внутри Burst-задачи, без аллокаций. Хорошо.
- **`AutoGunBehaviour.Point`**: делегат задаётся один раз при сборке союзника (`AllyTankBrain`), вызов в тике не аллоцирует. ОК.

## Что сделать

1. **Убрать мусор каждого кадра** (БЛОК, GC простоя и езды): `SandboxCrows.cs:547`, `SandboxAlarm.cs:69`, `AllyTankBrain.cs:250` — `for` вместо `foreach` по `IReadOnlyList`; `SandboxCrows.cs:146` и `SandboxHouseRoaches.cs:162` — реестры вместо `FindObjectsByType`. Владелец — автор прототипа (лид-сессия); `AllyTankBrain` — AI.
2. **Звук без загрузки в кадре** (БЛОК, mg max 61 мс; пики 5–29 мс): музыку `Resources/Music/*` перевести на Streaming; клипам `Resources/Sounds/**` включить Preload Audio Data; `HouseZombies.Scream` загружать в `Init`. Владелец — звук (`game/audio`) и автор прототипа.
3. **Тени и дальность прожекторов** (БЛОК по правилу «Рендер», ВНИМАНИЕ по GPU): прожектор `SandboxAtmosphere.cs:684` и фара `:589` — без мягких теней, дальность меньше. Либо пользователь даёт исключение и оно пишется в отчёт. Коробкам фонарей выключить тень. Владелец — рендер (`game/urp`) и автор прототипа.
4. **Перевести тики на GameLoop** (БЛОК, 10 `Update`/`LateUpdate`). `SandboxMusic` — пометить `perf-ok`. Владелец — автор прототипа; `CentipedeBoss` и `SpiderBoss` — AI.
5. **Переименовать статические поля** в `s_…`: `SearchlightCues`, `SandboxAlarm`, `PlayerShots`. Владелец — автор прототипа.
6. **Перф-долг в blast-сценариях**, не из этой работы, но формально БЛОК против L31:
   - воксели в airstrike, crush, house выросли в 3–5 раз против `aa2d5d942`;
   - `VoxelBlastSmoke` создаётся заново на каждый взрыв (166 КБ) — нужен пул.
   - Сначала замерить `f895acd65` без этой работы: тогда видно, какой коммит из 270 дал рост.
   - Владелец — воксели (`Game/Voxels`) и производительность (`game/perf`).
7. **GC первого выстрела и попадания**: `VoxelMuzzleFire`, `BulletHotSpots`, `VoxelSparks` (120 + 15 + 136 КБ) создавать при загрузке уровня. Владелец — бой (`claude/combat`).
8. **Пик crater 42 мс и 343 КБ**: выяснить, что `Horde.Tick` включает с TMP (карточка навыка или элиты) и прогреть это при загрузке. Владелец — AI (`game/ai`) и меню (`game/ui`).
9. **Тесты** на `SandboxAtmosphere`, `SandboxCrows`, `SandboxHouseSounds`, `SandboxMusic`, `TankLamps`, `LampPost`, `PlayerShots`, `HouseZombies.BreakWall/Scream` и тест «простой песочницы без мусора». Сценарные тесты параллельной сессии — довести, импортировать, закоммитить с `.meta`. Владелец — автор прототипа.
10. **Папки**: перенести файлы песочницы из `Features/Voxels` и `Features/AI/Horde/Sandbox` в `Features/Sandbox/…`. Владелец — автор прототипа с командой чистки.
11. **Шерсть паука** — `RenderMeshInstanced`; **`BreakWall`** — общий бюджет укусов; **`WormPrototype`** — один источник света вместо создания и удаления. Замерить паука и сколопендру отдельным сценарием. Владелец — AI.
12. **Стенд**:
    - crush не находит Regax в нынешней песочнице, crater — плуг ни разу не укусил. Оба сценария надо поправить, иначе давку и плуг не видно;
    - добавить сценарий с пауком и сколопендрой;
    - для счётчиков рендера считать только отрисованные кадры.
    - Владелец — производительность (`game/perf`).
13. **Повторить замер на тихой машине**, без видео и оверлеев на GPU. Прогоны 3–5 испорчены нагрузкой на GPU, так что разница «настроение вкл/выкл» по GPU не измерена надёжно. Владелец — производительность.
