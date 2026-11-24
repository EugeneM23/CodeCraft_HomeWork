# Документы ИИ из Platformer-AIKit (копии)

**Откуда:** `C:\!!!Work\Platformer-AIKit\Assets\AI\Docs`, ветка `feature/aikit-lab`, последний коммит папки `db28b1f3`
(2026-11-17). Все документы ИИ этой папки скопированы без правок, только для чтения: правят их в том проекте, сюда —
копируют заново. Первые семь скопированы 2026-11-20, остальные — 2026-11-24. Документы, удалённые там из папки, взяты из
истории git и лежат в [Archive/](Archive).

Ссылки внутри файлов указывают на соседние документы того проекта (теперь почти все они лежат здесь же) и на пути
`Assets/Game/Scripts/Modules/AIKit` и `../CLAUDE.md` того проекта. Модуль у нас лежит в `Assets/Modules/AIKit`
(см. его `PORTING.md`).

Не скопированы документы той же папки не про ИИ (`Research_Bootstrap`, `Research_Pause`, `Research_SaveSystems`,
`Research_UI`, `Research_DeadCellsArt`, `Research_SlimePerformance*`, `SaveSystem*`, `Stage1–3,5,6` и др.).

## С чего начать

1. [AI_Handbook.md](AI_Handbook.md) — **учебник**, справочник «как делать ИИ НИП» (в документах модуля его зовут «учебник»).
2. [Research_AI.md](Research_AI.md) — **главное исследование**, база знаний перед написанием модуля.
3. [AI.md](AI.md) — вход в тему: свод принципов, архитектура, трассируемость.
4. [AIKit.md](AIKit.md) — спецификация модуля; [AIKit_Flow.md](AIKit_Flow.md) — журнал всех шагов.

## Исследование

| Файл | Строк | Что это |
|---|---|---|
| [Research_AI.md](Research_AI.md) | 1865 | ИИ неигровых персонажей в играх и как из этого сделать плагин: модели решений, восприятие, движение, бой, что берём |
| [Research_AI_Games.md](Research_AI_Games.md) | 650 | как ИИ сделан в конкретных играх (главы Game AI Pro) + §12 — архитектура ИИ живого проекта на Unreal |
| [Research_AI_Genres.md](Research_AI_Genres.md) | 269 | поведение по жанрам, роли врагов, темп и честность |
| [Research_AI_Code.md](Research_AI_Code.md) | 953 | разбор учебного кода курса (`Downloads\Extracted 2026-10-31`): Utility, GOAP, HTN, BT, FSM, Blackboard, Team AI, навигация, карты влияния |
| [Research_AI_Unity.md](Research_AI_Unity.md) | 219 | ИИ в Unity на практике: API, дыры, грабли (Unity 6000.5) |
| [Research_AI_Tools.md](Research_AI_Tools.md) | 191 | инструменты игрового ИИ на рынке: движки, пакеты Unity, ассеты, библиотеки |
| [Research_AI_Sources.md](Research_AI_Sources.md) | 338 | библиография, первоисточники, глоссарий |
| [Research_Montages.md](Research_Montages.md) | 311 | монтажи анимации Unreal и их перенос в Unity (основа MontageKit) |

## Учебник и свод

| Файл | Строк | Что это |
|---|---|---|
| [AI_Handbook.md](AI_Handbook.md) | 4314 | справочник: 52 раздела и 6 приложений, теория → код → правила → грабли; §26 толпа, §26а транспорт, §27 LOD |
| [AI.md](AI.md) | 305 | вход в тему (31.10.2026) |

## Модуль AIKit: спеки, планы, шаги

| Файл | Строк | Что это |
|---|---|---|
| [AIKit.md](AIKit.md) | 1105 | спецификация модуля |
| [AIKit_Plan.md](AIKit_Plan.md) | 980 | план работ модуля (этапы 1–10) |
| [AIKit_Flow.md](AIKit_Flow.md) | 4018 | журнал шагов: граф «от персонажа» в духе PlayMaker, решения по каждому шагу |
| [AIKit_Audit.md](AIKit_Audit.md) | 99 | сверка модуля с учебником (13.11.2026) |
| [AIKit_Character.md](AIKit_Character.md), [_Plan](AIKit_Character_Plan.md) | 219 + 1241 | персонаж одним компонентом `AICharacter` |
| [AIKit_Reactions_Plan.md](AIKit_Reactions_Plan.md) | 1758 | реакции поверх мозга, правый клик полотна (шаг 79) |
| [AIKit_Weapons.md](AIKit_Weapons.md), [_Plan](AIKit_Weapons_Plan.md) | 173 + 38 | оружие, шаг 84 (частично отменён шагом 86) |
| [AIKit_WeaponSets.md](AIKit_WeaponSets.md) | 155 | оружие как данные, шаг 86 |
| [AIKit_BrainOnly.md](AIKit_BrainOnly.md) | 116 | шаг 89: «полотно — это программа», только мозг |
| [AIKit_Refactor.md](AIKit_Refactor.md) | 662 | шаг 90: рефактор редактора и компонента |
| [AIKit_TryGetComponent.md](AIKit_TryGetComponent.md) | 92 | шаг 91: `Try Get Component` — данные любого компонента |
| [MontageKit.md](MontageKit.md), [_Plan](MontageKit_Plan.md) | 462 + 186 | плагин монтажей анимации (к нам не перенесён) |

## Archive — удалённые в том проекте

| Файл | Откуда | Что это |
|---|---|---|
| [Archive/Research_PlayMaker.md](Archive/Research_PlayMaker.md) | `26385ec5^` | разбор PlayMaker как образца графа |
| [Archive/Research_Blueprint.md](Archive/Research_Blueprint.md) | `26385ec5^` | разбор Unreal Blueprint как образца полотна |
| [Archive/AIKit_Reasoners_Plan.md](Archive/AIKit_Reasoners_Plan.md) | `26385ec5^` | шаг 67: мозг из ризонеров |
| [Archive/AIKit_Cast.md](Archive/AIKit_Cast.md) | `579b6fe8^` | шаг 91, первый вариант (`Cast`), заменён `AIKit_TryGetComponent` |
| [Archive/Stage4_EnemyAI.md](Archive/Stage4_EnemyAI.md), [_Plan](Archive/Stage4_EnemyAI_Plan.md) | ветка `feature/aikit` | этап 4 платформера: ИИ врагов на машине состояний — до AIKit |

Наши документы: справочник [../Handbook/README.md](../Handbook/README.md), переход на Atomic —
[../AIKit_Atomic.md](../AIKit_Atomic.md), все монстры на AI Kit — [../AIKit_AllMonsters.md](../AIKit_AllMonsters.md).
