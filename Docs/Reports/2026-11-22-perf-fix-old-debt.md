# Перерасходы бюджета: дым в Burst, пулы — 2026-11-22

Продолжение `2026-11-22-perf-check-prototype.md`. Ветка `game/develop`, после `0a212d062`.
Замер — `Tools/PerfCheck/Bench/perf_bench.cs` в редакторе пользователя, VoxelSandbox, Maximize On Play (Scene view не рисуется), свежий Play на каждый прогон, Burst прогрет.

## Что было на самом деле

«Воксели» в бенчмарке — это все маркеры с `Voxel` в имени. В airstrike и house 1,1–1,4 мс из 1,7–1,9 давал не разрушитель вокселей, а **`VoxelBlastSmoke.Update`**: дым авиабомбы, 900 кубов на облако, форма (синусы, экспоненты) и цвет каждого куба в C# в каждом кадре, 3–4 облака разом. Плюс 166 КБ мусора на каждый взрыв: облако создавалось заново (15 массивов).

В mg — `Smoke.Muzzle` (дым из ствола, до 4092 кубов, тот же C#-цикл) 0,6 мс и 120 КБ на первом выстреле: пулы вспышки, искр и горячих точек создавались лениво.

## Что сделано

| Изменение | Файлы |
|---|---|
| Облако авиабомбы: шаг кубов и отрисовочные данные в Burst | `Voxels/Runtime/Smoke/VoxelBlastSmokeStepJob.cs`, `VoxelBlastSmokeDrawJob.cs`, `VoxelBlastSmoke.cs` |
| Облака из пула, 6 штук прогреваются при старте уровня | `VoxelBlastSmoke.Warm`, `CombatPoolPrewarm` |
| Дым из ствола: шаг кубов в Burst | `Voxels/Runtime/Smoke/VoxelMuzzleSmokeStepJob.cs`, `TankVoxelMuzzleSmokeBehaviour.cs` |
| Прогрев пулов вспышки, искр, горячих точек | `VoxelMuzzleFire.Warm`, `VoxelSparks.Warm`, `BulletHotSpots.Warm`, `CombatPoolPrewarm` |

**Ловушка Burst.** Задание из сборки с Burst (`Game.Voxels`), запущенное `.Run()` из сборки без Burst (`Game`), Burst не находит («not a known Burst entry point»), и оно молча работает как обычный C# — медленнее, чем было. Поэтому у заданий есть `RunNow()`, который запускает их изнутри `Game.Voxels`.

Тесты: `Game/Tests/Features/Voxels/VoxelBlastSmokeTests.cs` (пул, форма облака, время жизни), `Game/Voxels/Tests/Smoke/VoxelMuzzleSmokeStepJobTests.cs` (струя, подъём, удаление мёртвых кубов).

## Замеры, PlayerLoop мс (avg / p95 / max), бюджет 5 / 6.5 / 16

| Сценарий | До (06:20) | После, полный прогон | После, отдельный прогон |
|---|---|---|---|
| idle | 2.69 / 3.38 / 6.4 | 3.24 / 4.10 / 7.0 | |
| drive | 3.41 / 4.58 / **32.5** | 3.48 / 4.80 / **24.6** | |
| airstrike | **5.47 / 7.19 / 17.5** | 4.45 / 5.83 / **18.1** | |
| crush | 4.95 / **7.69 / 33.3** | 4.29 / 6.10 / **17.2** | |
| mg | **5.50 / 8.53 / 20.5** | **6.03 / 10.19** / 38.0 | **5.23 / 8.32** / 40.5 |
| house | **6.16 / 8.32 / 48.9** | **5.88 / 8.05** / 17.9 | |
| crater | 3.77 / 4.67 / 15.5 | 4.82 / 5.88 / 30.8 | |

Воксели (мс avg): airstrike 1.88 → 0.72, house 1.74 → 0.74, crush 1.15 → 0.56. GC события: airstrike 199 КБ → 52 КБ, house 166 КБ → 9 КБ, mg 147 КБ → 21 КБ.

Разброс между прогонами большой: в полном прогоне после исправлений из домов полезли зомби (`Horde.Tick`: скрипты house и crater 1.3 → 1.9 мс). Худшие кадры 25–40 мс в idle/mg/crater — полная сборка мусора `GC.Collect` 16–18 мс внутри `WaitForLastPresentation`: куча Mono редактора 1.1 ГБ, в ней сотни сборок от `script_eval`. В игре этого нет.

## Что осталось за бюджетом

- **mg** avg 5.2–6.0, p95 8.3–10: скрипты 1.3–1.6 мс — `Combat.AutoGun` (`FindDensest` 0.14 мс), `Horde.Tick` (+ мусор 250 Б/кадр), `Smoke.PuffField` 0.2 мс (335 лучей за кадр, уже через кадр на куб — следующий шаг `RaycastCommand`).
- **house** avg 5.2–5.9, p95 7.0–8.0: скрипты (орда из домов) и рендер 2.3 мс, GPU 3.2–3.6 мс.
- **drive / crush max**: `VoxelRammer.OnCollisionEnter → Voxels.Carve → Split` 10–15 мс в кадре удара; `ApplyBoxes` создаёт `BoxCollider` новым кускам (`AddComponent`, до 56 КБ). Нужен пул тел-обломков для домов, как у трупов (`PieceFactory`).
- **airstrike max 18 мс**: кадр взрыва `OnBeforeRender → VoxelAirStrike.Explode`.
