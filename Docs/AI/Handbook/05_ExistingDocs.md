# 5. Существующие документы по ИИ: аннотированный каталог

> **Главный документ каталога — учебник** [AI_Handbook.md](../Platformer/AI_Handbook.md) ([README](README.md)): остальное
> сверяется с ним. По учебнику: §0.3 указатель «мне нужно…» ([стр. 144](../Platformer/AI_Handbook.md#L144)) · E.1–E.3
> источники ([4159](../Platformer/AI_Handbook.md#L4159)) · E.4 внутренние источники ([4230](../Platformer/AI_Handbook.md#L4230)).

Состояние на `game/develop` `b47add295`, 2026-11-24. Статус — по сверке с кодом этого коммита:

- **актуален** — описывает то, что есть в коде сейчас;
- **частично** — основа верна, но части устарели (что именно — в строке);
- **история** — запись решений или шагов; читать как контекст, не как описание кода;
- **в работе** — план, по которому сейчас идёт работа;
- **внешний** — копия документа другого проекта.

---

## 5.1. `Docs/AI`

| Документ | О чём | Статус |
|---|---|---|
| [AIKit_Atomic.md](../AIKit_Atomic.md) | разбор курса ИИ на Atomic, карта «что Atomic, что нет», план и итог перевода AI Kit на Atomic (сборка `AIKit.Atomic`, 2026-11-20) | **актуален** в части `AIKit.Atomic` и правил; таблица клея игры (§2) и сборка элитного Regax (§4) — история: Regax удалён |
| [AIKit_AllMonsters.md](../AIKit_AllMonsters.md) | единый стандарт для всех монстров: носители «агент / группа / толпа», правила толпы в Burst, актуаторы танков и боссов, `AIKit.Crowd` с VAT, порядок и бюджет | **в работе** (фаза 1, команда `aikit-all`, ветка `claude/aikit-all`); на `game/develop` ничего из него нет. Описание «сегодня» в §3 совпадает с кодом |
| [Handbook/](README.md) | этот набор | актуален на дату выше |

## 5.2. `Docs/AI/Platformer` — копии из Platformer-AIKit

Все документы ИИ из `C:\!!!Work\Platformer-AIKit\Assets\AI\Docs` (ветка `feature/aikit-lab`, коммит папки
`db28b1f3`) скопированы без правок, удалённые там — из истории git в `Archive/`. Полная таблица — в
[README папки](../Platformer/README.md); здесь — статус относительно нашего кода.

| Документ | Строк | О чём | Статус |
|---|---|---|---|
| [README.md](../Platformer/README.md) | | откуда копии, что в каждом файле, с чего начать | актуален |
| [Research_AI.md](../Platformer/Research_AI.md) | 1865 | **главное исследование**: игровой ИИ НИП и как сделать из него плагин | внешний, актуален как источник |
| [Research_AI_Games.md](../Platformer/Research_AI_Games.md), [_Genres](../Platformer/Research_AI_Genres.md), [_Unity](../Platformer/Research_AI_Unity.md), [_Tools](../Platformer/Research_AI_Tools.md), [_Sources](../Platformer/Research_AI_Sources.md) | 650 / 269 / 219 / 191 / 338 | игры (Game AI Pro), жанры и роли врагов, Unity на практике, инструменты, библиография | внешний, актуален как источник |
| [Research_Montages.md](../Platformer/Research_Montages.md), [MontageKit.md](../Platformer/MontageKit.md), [_Plan](../Platformer/MontageKit_Plan.md) | 311 / 462 / 186 | монтажи анимации Unreal и плагин MontageKit | внешний; MontageKit к нам не перенесён |
| [AIKit_Plan.md](../Platformer/AIKit_Plan.md) | 980 | план этапов 1–10 модуля | история (модуль закрыт) |
| [AIKit_Audit.md](../Platformer/AIKit_Audit.md) | 99 | сверка модуля с учебником, 13.11 | история |
| [AIKit_Character.md](../Platformer/AIKit_Character.md), [_Plan](../Platformer/AIKit_Character_Plan.md) | 219 / 1241 | персонаж одним компонентом `AICharacter` | актуален как модель; план — история |
| [AIKit_Reactions_Plan.md](../Platformer/AIKit_Reactions_Plan.md) | 1758 | реакции поверх мозга (шаг 79) | история |
| [AIKit_Weapons.md](../Platformer/AIKit_Weapons.md), [_Plan](../Platformer/AIKit_Weapons_Plan.md), [AIKit_WeaponSets.md](../Platformer/AIKit_WeaponSets.md) | 173 / 38 / 155 | оружие: шаг 84 и заменивший его шаг 86 | `WeaponSets` актуален, шаг 84 частично отменён |
| [AIKit_TryGetComponent.md](../Platformer/AIKit_TryGetComponent.md) | 92 | шаг 91: `Try Get Component` | актуален (нода есть в коде) |
| [Archive/](../Platformer/Archive) | | `Research_PlayMaker`, `Research_Blueprint`, `AIKit_Reasoners_Plan`, `AIKit_Cast`, `Stage4_EnemyAI` (+ план) — удалены в том проекте | история |
| [AI_Handbook.md](../Platformer/AI_Handbook.md) | 4314 | справочник «как делать ИИ НИП»: модели решений, восприятие, движение, бой, группы, производительность, тесты; §26 — толпа, §26а — транспорт, §27 — LOD. В README модуля его зовут «учебник» | **внешний, актуален как теория**; на него ссылаются ноды и решения модуля |
| [Research_AI_Code.md](../Platformer/Research_AI_Code.md) | 953 | разбор кода курса (`Downloads\Extracted 2026-10-31`): Utility, GOAP, HTN, BT, FSM, Blackboard, Team AI, навигация, карты влияния | внешний, актуален как источник |
| [AIKit.md](../Platformer/AIKit.md) | 1105 | спецификация модуля | **частично**: сверху плашки «актуально с 13.11 / 15.11»; «архетип», `AIAgent`, провайдеры графа — история; 2D-адаптер `Platformer2D` у нас отсутствует |
| [AIKit_BrainOnly.md](../Platformer/AIKit_BrainOnly.md) | 116 | шаг 89: «полотно — это программа», мозг → решения → цепочки; старая модель удалена | **актуален**: это модель графа в нашем коде |
| [AIKit_Refactor.md](../Platformer/AIKit_Refactor.md) | 662 | шаг 90: рефактор редактора и `AI Character` (разделы, `AI Animator`, умения-ассеты, меню нод) | история, итог — в коде |
| [AIKit_Flow.md](../Platformer/AIKit_Flow.md) | 4018 | журнал шагов модуля «в духе PlayMaker» | история |
| [AI.md](../Platformer/AI.md) | 305 | вход в тему: принципы, архитектура, трассируемость (31.10.2026) | история: до графа на мозге и до переноса |

## 5.3. Модуль

| Документ | О чём | Статус |
|---|---|---|
| [Packages/com.eugenem23.ai-kit/README.md](https://github.com/EugeneM23/Platformer/blob/module/AIKit/README.md) | 527 строк: модель, состав, Atomic, граф, редактор, навигация, восприятие, бой, умения, отладка, перф, тесты | **частично**: раздел «Atomic» — наш и актуален; ссылки `../../../AI/Docs/*` не ведут никуда; `Demo/`, `Demo3D/` у нас нет; `CharacterKit`, `AgentLoopComponent`, `AIWorldLoop`, `ReactiveNavigator` — платформер; визард — `GameObject → AI Kit → Setup Agent`, а не *Tools* |
| [Documentation~/AIKit_Atomic.md](https://github.com/EugeneM23/Platformer/blob/module/AIKit/Documentation~/AIKit_Atomic.md) | сборка `AIKit.Atomic` в пакете: ключи, инсталлеры, актуаторы, define `AIKIT_ATOMIC` | **актуален** (`PORTING.md` удалён вместе с копией модуля) |

## 5.4. Игра: `Docs/Game`

| Документ | О чём | Статус |
|---|---|---|
| [ZombieChase.md](../../Game/ZombieChase.md) | погоня зомби, места у корпуса (`HordeHullRing`), толкотня — для орды и для `Zombie.prefab` (2026-11-20) | **актуален** |
| [HordeRiders.md](../../Game/HordeRiders.md) | всадники орды: прыжок на танк, точки хвата, срыв; как подключить анимации (2026-11-19) | **частично**: код на месте, но в игре выключено с 2026-11-20 (`LeapOntoTank = false`); включено только у тараканов песочницы |
| [GDD.md](../../Game/GDD.md) §5, §13 | враги и «требования к AI и орде» для команды AI: орда, плевун, взрывун, элитный Regax («умный AI»), босс, режиссёр арены | **частично**: орда, плевун и режиссёр сделаны; взрывуна, умного элитного Regax и босса нет (решение 2026-11-18, элитный удалён 2026-11-20) |
| [Village/README.md](../../Game/Village/README.md) | деревня: монстры как в песочнице (орда, дома с зомби и тараканами, танки J/K, пауки, черви) | актуален |

## 5.5. Спеки (`Docs/superpowers/specs`)

| Документ | О чём | Статус |
|---|---|---|
| [2026-11-17-ai-and-horde.md](../../superpowers/specs/2026-11-17-ai-and-horde.md) | перенос AI Kit, элитный Regax на AI Kit, навигация по вокселям (сетка и поле потока вместо NavMesh), орда на Jobs | **частично**: §3 (сетка, поле) и §5 (орда) — основа сегодняшнего кода; §4 (элитный Regax) — история, удалён |
| [2026-11-18-ai-milestone-1.md](../../superpowers/specs/2026-11-18-ai-milestone-1.md) | веха 1: решение «рой, а не умный ИИ», виды орды (ползун, плевун, громила), норы, режиссёр арены | **актуален** в части видов и режиссёра |
| [2026-11-18-arenas.md](../../superpowers/specs/2026-11-18-arenas.md) | арены главы 1, волны | актуален как контекст режиссёра |
| [2026-11-17-game-production-plan.md](../../superpowers/specs/2026-11-17-game-production-plan.md) | общий план: орда — Jobs + инстансинг + одна Atomic-сущность; ECS не вводим; папки AI | актуален как принципы |
| [2026-11-18-milestone-1.md](../../superpowers/specs/2026-11-18-milestone-1.md) | план команд вехи 1 (в т. ч. AI) | история |
| [2026-11-06-player-enemy-character.md](../../superpowers/specs/2026-11-06-player-enemy-character.md) | переименование в `PlayerCharacter` / `EnemyCharacter` | актуален (откуда `EnemyCharacterCoreInstaller`) |
| [2026-11-16-regax-voxel-death.md](../../superpowers/specs/2026-11-16-regax-voxel-death.md) | воксельная смерть скелетного Regax | смежный: смерть тела, не ИИ |

`2026-11-16-voxel-air-strike.md` попадает в поиск по «ai» только из-за слова «air» — это не ИИ.

## 5.6. Отчёты производительности (`Docs/Reports`)

| Отчёт | Что про ИИ |
|---|---|
| [2026-11-17-perf-game-ai.md](../../Reports/2026-11-17-perf-game-ai.md) | ветка `game/ai`: статика, `Game.Horde` ссылается только на Burst/Collections/Mathematics; сценарий 6000 монстров не снят |
| [2026-11-18-perf-game-ai-m1.md](../../Reports/2026-11-18-perf-game-ai-m1.md) | веха 1 ИИ: отрисовки орды 2 → 5, кадр начала арены (`LevelNav.Rebuild`, пересоздание симуляции), новых аллокаций в тике нет |
| [2026-11-19-perf-claude-ai-m1-tails.md](../../Reports/2026-11-19-perf-claude-ai-m1-tails.md) | хвосты вехи 1: статика без замера |
| [2026-11-22-perf-check-prototype.md](../../Reports/2026-11-22-perf-check-prototype.md) | всплеск 33–42 мс в `Horde.Tick` при воронке (TMP в тике) |
| [2026-11-22-perf-fix-old-debt.md](../../Reports/2026-11-22-perf-fix-old-debt.md) | `Horde.Tick` 1,3 → 1,9 мс со спавном из домов |
| [2026-11-23-perf-150.md](../../Reports/2026-11-23-perf-150.md), [-pass2](../../Reports/2026-11-23-perf-150-pass2.md) | нагрузка 200 зомби + 2 стаи + 2 союзных танка: `Horde.Tick` двух орд ~0,17 / 0,2–0,3 мс |
| [2026-11-18-combat-xporbs.md](../../Reports/2026-11-18-combat-xporbs.md) | боевой стенд: 60 ползунов, 23 убийства в секунду |

## 5.7. Правила и Atomic

| Документ | Что про ИИ |
|---|---|
| [Docs/Rules/Project.md](../../Rules/Project.md) | папки `Features/AI` и `Horde/`, сборки `Game.Horde*`, `Game.AIKit.Adapters*`, правило ключей сущностей, «сначала прототип» |
| [Docs/Rules/Performance.md](../../Rules/Performance.md) | бюджеты, сценарий `horde`, маркеры `<Подсистема>.<Шаг>` |
| [Docs/AtomicGuide/](../../AtomicGuide/00-README.md) | гайд по Atomic: поведения (10), инсталлеры (11), миры и фильтры (13), системы и гизмо (14), кодогенерация (15) |

## 5.8. Вне репозитория

| Где | Что |
|---|---|
| `C:\Users\MY PC\Downloads\Extracted 2026-10-31` | 10 учебных проектов курса (ИИ на Atomic); только чтение. Сводка — [02_Atomic.md §2.2](02_Atomic.md) |
| `C:\!!!Work\Platformer-AIKit` | исходный проект модуля и его документов |
| заметки сессий лида (`side-session-notes`, папки `ai`, `zombie-ai`, `zombie-horde`, `roach-nav`) | первые замеры орды, отчёты команд; числа из них приведены в [04_CrowdStack.md §4.10](04_CrowdStack.md) |
