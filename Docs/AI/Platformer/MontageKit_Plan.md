# MontageKit — план реализации

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development (recommended) or
> superpowers:executing-plans. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** плагин монтажей в духе Unreal для Unity 6 по спеку [MontageKit](MontageKit.md): этап 1 (ядро) подробно,
этапы 2–5 — задачами, которые детализируются в начале своего этапа.

**Ход работ (15.11.2026, «делай всё до конца»):** задачи 1–9 этапа 1 и этапы 2–5 сделаны в один заход, кроме
перечисленного в спеке («Не сделано»). Задача 2 (опыты) показала, что наложение на этом humanoid тоже не дёргается, но
слот с маской поверх родного графа через `PreviousInputs` не держит ноги контроллера — обёртка оставлена. Найдено и
исправлено по ходу: свежий `AnimatorControllerPlayable` не отдаёт параметры до первого расчёта графа (AI Animator через
лицо их не находил и не писал скорость) — граф считается раз сразу после смены контроллера (тест
`Player_TheControllersParameters_CanBeReadRightAfterABuild_AndAfterAControllerSwap`).

**Architecture:** чистая логика (`MontageRunner`: часы, секции, веса, события, исходы, root motion по траектории) +
проигрыватель (`MontagePlayer`: свой `PlayableGraph`, контроллер во входе 0, слоты — входы слоевого микшера) +
редакторные инструменты (замер траектории корня, окно монтажа).

**Tech Stack:** Unity 6000.5.6f1, C#, Playables (`AnimationLayerMixerPlayable`, `AnimatorControllerPlayable`,
`AnimationMixerPlayable`, `AnimationClipPlayable`), UI Toolkit (окно), NUnit (Unity Test Framework).

## Global Constraints

- Пакет `com.eugenem23.montage-kit`, папка `Assets/Game/Scripts/Modules/MontageKit`, namespace `MontageKit`.
- `MontageKit` не ссылается на AIKit; AIKit не ссылается на `MontageKit`; мост — отдельная сборка (этап 3).
- Стиль: Allman, 4 пробела, `_camelCase` приватных полей, `[SerializeField] private` у компонентов, публичные поля у
  данных, `UPPER_CASE` констант; все имена, комментарии и сообщения — по-английски.
- Время только через `dt`; в рантайме ни одной аллокации на кадр (`Step`, `Dispatch`, запись в граф).
- Тесты: `Класс_Ситуация_Ожидание`; ожидания считаются из настроек.
- Реальный стенд (`Projects/AIKitLab`) открыт у пользователя: пакет подключается к нему **только в конце этапа**, когда
  он собирается и тесты зелёные на копии `C:\!!!Work\Platformer-AIKit-ChkM`. Сборки стенда для монтажей — с
  `versionDefines` → `MONTAGEKIT` и `defineConstraints`.
- Коммитов нет: правило проекта — только по слову пользователя.

## Проверка

- Копия стенда: `C:\!!!Work\Platformer-AIKit-ChkM` (клон `Chk6` с `Library`), манифест — AIKit и MontageKit по
  абсолютным путям, оба в `testables`. Скрипт `run-montage.ps1 -Platform EditMode|PlayMode -Assembly X [-Filter Y]`
  зеркалит `Assets` стенда (как `run-lane.ps1`), гоняет batchmode и печатает итоги и ошибки.
- Быстрая компиляция без Unity — `compile-montage.sh` (Roslyn Unity по шаблонам `.rsp` из `Library/Bee` копии).

## Файлы этапа 1

```
Assets/Game/Scripts/Modules/MontageKit/
  package.json, README.md
  Runtime/MontageKit.asmdef
  Runtime/Data/      MontageAsset, MontageTrack, MontageSegment, MontageSection, MontageTime, MontageBlend,
                     MontageSlots, RootPath
  Runtime/Events/    MontageEvent, MontageMoment, MontageWindow, MontageEventArgs, IMontageHost,
                     NamedMoment, NamedWindow, NoRootMotion, PlaySound, SpawnEffect
  Runtime/Logic/     MontageTimeline, MontageRun, MontageRunner, MontageVoice, MontageHandle, MontageTypes
                     (исходы, события, состояние, опции, делегаты), RootMotionDelta
  Runtime/Player/    MontagePlayer, MontageGraph, IRootMotionTaker
  Editor/MontageKit.Editor.asmdef, RootPathBaker, MontageAssetEditor, MontagePlayerEditor
  Tests/Editor/MontageKit.Tests.asmdef, TestMontages, *Tests
Projects/AIKitLab/Assets/Scripts/Montage/Tests/AIKitLab.Montage.Tests.asmdef, WrapSpikeTests, SwordsmanMontageTests
```

## Этап 1 — ядро

### Task 1: копия стенда и скелет пакета

**Files:** create `package.json`, `README.md`, три `.asmdef` с `.meta`; `ChkM\run-montage.ps1`,
`ChkM\compile-montage.sh`; манифест копии.

- [ ] Клонировать `Chk6` → `ChkM` (с `Library`), манифест копии = манифест стенда с абсолютными путями AIKit и MontageKit,
  `testables` — оба.
- [ ] Пакет: `package.json` (`unity: 6000.0`, зависимости `com.unity.modules.animation`, `com.unity.modules.audio`),
  `MontageKit.asmdef` (без ссылок), `MontageKit.Editor.asmdef` (Editor, ссылка `MontageKit`),
  `MontageKit.Tests.asmdef` (Editor, `UNITY_INCLUDE_TESTS`, `nunit.framework.dll`, `MontageKit`, `MontageKit.Editor`,
  `UnityEngine.TestRunner`, `UnityEditor.TestRunner`).
- [ ] Batchmode-импорт в копии: компиляция без ошибок; `.rsp` для `compile-montage.sh` появились.

### Task 2: опыты обёртки на мечнике (PlayMode, стенд)

**Files:** `Projects/AIKitLab/Assets/Scripts/Montage/Tests/AIKitLab.Montage.Tests.asmdef`, `WrapSpikeTests.cs`.
Чистые Playables, без типов MontageKit (ассемблер — с `defineConstraints` `MONTAGEKIT`, чтобы жить рядом с пакетом).

- [ ] `Wrap_ControllerInsideOwnGraph_TheSwordsmanWalksAsWithTheAnimator` — мечник (`GreatSwordAgent.controller` в ACP
  входа 0, у `Animator` поле пусто): параметр `Speed` через ACP двигает позу как родной контроллер.
- [ ] `Wrap_AClipFadesInOverTheController_TheHipsMoveSmoothly_NoJump` — клип удара слоем 1, вес 0 → 1 за 0,25 с:
  скачок позиции кистей между кадрами меньше порога (сравнение с соседними кадрами без смешивания).
- [ ] `Overlay_ASecondOutputOverTheAnimator_OnAHumanoid_JumpsOrBlends` — опыт B для записи: вывод в лог, без ассерта.
- [ ] `Wrap_OnAnimatorMove_ComesWithTheOwnGraph_DeltaFollowsTheClip` — `OnAnimatorMove` вызывается, `deltaPosition`
  при клипе с root motion ненулевая.
- [ ] `Wrap_ThirtySwordsmen_StartAClipEachInOneFrame_TakesUnderAMillisecondEach` — цена подключения голоса.
- [ ] Итог опытов — в раздел «Опыты» спека.

### Task 3: данные и шкала

**Interfaces (Produces):** `MontageAsset` (поля §3.1 спека, `Timeline`, `MarkChanged()`, `Validate(List<string>)`),
`MontageTimeline.Compile(MontageAsset)`, `Length`, `SectionAt(float)`, `SectionIndex(string)`, `SectionStart(int)`,
`SectionEnd(int)`, `NextOf(int)`, `ClipTimeAt(int track, float time, out int segment, out float clipTime)`,
`Resolve(MontageTime)`; `MontageBlend.Evaluate(float t01)`; `MontageSlots.Find(string, out int)`.

- [ ] Тесты `TimelineTests`: длина сегмента и монтажа (скорость, повторы, подрезка), время клипа на шкале (петли
  сегмента, конец короткой дорожки держит последний кадр), секции (начало, конец, «по шкале до следующей»,
  неотсортированные), время с привязкой к сегменту едет за перестановкой, кривые входа (концы 0 и 1, монотонность).
- [ ] Реализация; тесты зелёные.

### Task 4: запуски, группы, исходы

**Interfaces:** `MontageRunner(MontageSlots, IMontageHost)`, `Play`, `Stop`, `StopGroup`, `StopAll`, `CancelAll`,
`Pause`, `Resume`, `SetRate`, `JumpToSection`, `SetNextSection`, `SetPosition`, `MovePosition`, `GetState`,
`IsPlaying`, `SlotWeight`, `Step(dt)`, `Dispatch()`, событие `Changed`; `MontageHandle`, `MontageOutcome`,
`MontageLifecycle`, `MontageState`, `MontagePlayOptions`.

- [ ] Тесты `RunnerTests`: вес растёт за `BlendIn` по кривой; авто-выход кончается ровно с монтажом (`BlendOutAt < 0`)
  и за N секунд (`BlendOutAt ≥ 0`); `HoldLastPose` держит вес 1 до `Stop` → `Stopped`; ссылки секций, петля, конец
  цепочки не протекает в следующую секцию; `SetNextSection` на лету; `JumpToSection` (и `false` при уходе); пауза
  останавливает время, не вес; вытеснение в группе → `Interrupted` за время входа пришедшего; монтажи разных групп играют
  вместе; повторный запуск того же; ровно один `Ended` на запуск при любом пути; `FailedToPlay` (пустой, нет слота, разные
  группы) с одним предупреждением; ручка старого запуска после переиспользования объекта не путается; веса слота и
  нормировка голосов; `CancelAll` → `Cancelled`.
- [ ] Реализация; тесты зелёные.

### Task 5: моменты и окна

**Interfaces:** события `Moment`, `WindowBegin`, `WindowEnd`; `IsWindowOpen`; `MontageMoment.OnFire`,
`MontageWindow.OnBegin/OnEnd`; `EventTiming`.

- [ ] Тесты `EventTests` (все случаи §5.3 спека): момент на шаге и на входе в секцию (старт, петля, прыжок); момент в
  конце монтажа; окно `Begin`/`End` с `reachedEnd`; окно, пройденное за шаг; петля через окно у шва; `dt = 0` и пауза —
  тишина; прерванный — окна закрыты `reachedEnd = false`, моменты молчат; уходящий сам — доигрывает; `SetPosition` молчит,
  `MovePosition` будит пройденное; `Exact` — в `Step`, `AfterPose` — в `Dispatch`; обработчик `Exact` меняет секцию — со
  следующего подшага; `End` старого раньше `Begin` нового; исключение обработчика не ломает шаг.
- [ ] Реализация; тесты зелёные.

### Task 6: root motion по траектории

**Interfaces:** `RootPath.Sample`, `MontageRunner.TakeRootMotion() → RootMotionDelta` (`Position`, `Rotation`,
`Active`), окно `NoRootMotion`.

- [ ] Тесты `RootMotionTests`: дельта шага по прямой траектории; через шов петли сегмента; через два сегмента; поворот
  корня (путь в системе корня); вес запуска масштабирует; `NoRootMotion` обнуляет; `SetPosition` не даёт дельты;
  humanoid-масштаб; `MovesBody = false` — нет дельты.
- [ ] Реализация; тесты зелёные.

### Task 7: проигрыватель и граф

**Interfaces:** `MontagePlayer` (§6 спека: `Build()`, `Shutdown()`, `Step(dt)`, `Evaluate(dt)`, `Controller`,
`SetController`, API раннера, `IRootMotionTaker`), `MontageGraph`.

- [ ] Тесты `PlayerTests` (EditMode, модель из кода: generic-кости, клипы и контроллер из кода, ручной режим): слой
  слота получает вес запуска, поза кости — смесь контроллера и клипа; маска слота не трогает исключённую кость;
  аддитивный слот; голос перестраивается при новом запуске и разбирается при снятии; выключение → `Cancelled`.
- [ ] PlayMode стенда `SwordsmanMontageTests`: монтаж удара поверх ходьбы на мечнике; траектория корня совпадает с
  `deltaPosition` того же клипа; снимок позы.
- [ ] Реализация; тесты зелёные.

### Task 8: встроенные события и замер траектории

- [ ] `NamedMoment`, `NamedWindow`, `NoRootMotion`, `PlaySound`, `SpawnEffect` (кость: имя `HumanBodyBones` или путь).
- [ ] `RootPathBaker.Bake(MontageAsset, GameObject model)`; кнопка в инспекторе ассета; тест: generic-клип с движением
  корня из кода → траектория совпадает с ожидаемой.
- [ ] Инспектор `MontageAsset`: проблемы `Validate`; `MontagePlayer`: перенос контроллера, запуски в Play.

### Task 9: подключение к стенду и документы

- [ ] Манифест стенда + `testables`; `Tools/module-docs.txt`; `Assets/AI/CLAUDE.md` — раздел MontageKit; README.
- [ ] Полный прогон `MontageKit.Tests` и `AIKitLab.Montage.Tests` на копии; `AIKit.Tests` не задеты.

## Этап 2 — окно монтажа (вариант А)

Задачи (детализируются в начале этапа): каркас окна и открытие ассета; шкала (линейка, масштаб, место проигрывания);
дорожки секций, слотов, моментов, окон, веса; перетаскивание клипов и подрезка; меню событий с поиском; панель свойств;
порядок секций; предпросмотр (`PreviewRenderUtility` + граф проигрывателя в ручном режиме); набор слотов с фигурой;
отладка в Play; пересчёт траектории при правке; тесты окна без окна (как полотно AIKit).

## Этап 3 — мост AIKit

Пакет `com.eugenem23.ai-kit-montage`; место записи параметров аниматора в AIKit (интерфейс, по умолчанию `Animator`);
ответы модели «момент действия» и «окно действия»; `AI Montage Animator` (таблица «действие → монтаж», ответы,
root motion → тело); монтажи мечника и пункт меню сборки; тесты моста и тест инвариантов AIKit.

## Этап 4 — подгонка к цели и ведомый монтаж

Окно `WarpToTarget`, цели (`SetWarpTarget`), модификатор дельты (поворот и растяжение оставшегося пути окна, поворот к
цели), `Follow`; тесты на траекториях из кода.

## Этап 5 — продвинутое смешивание

Растяжение времени (кривая и решатель скорости), инерциальный вход/выход (задание `AnimationScriptPlayable`, опыт на
humanoid), профили по костям, синхронизация шага на выходе; тесты.
