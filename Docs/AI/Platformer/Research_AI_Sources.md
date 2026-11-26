# Исследование: библиография, первоисточники и глоссарий

Карта материала по игровому ИИ: что читать, в каком порядке, где лежит и как называется по-английски.
Галочкой ✔ отмечено то, что прочитано в первоисточнике при подготовке этой серии документов
(остальное — проверенные ссылки «куда идти за деталями»).

Справочник «как делать» — **[AI_Handbook](AI_Handbook.md)**; сводный вход в тему — **[AI](AI.md)** (принципы, архитектура, трассируемость, состояние).

Часть серии: [Research_AI](Research_AI.md) · [Research_AI_Games](Research_AI_Games.md) ·
[Research_AI_Genres](Research_AI_Genres.md) · [Research_AI_Tools](Research_AI_Tools.md) ·
[Research_AI_Unity](Research_AI_Unity.md) · **Research_AI_Sources**.

---

## 1. Game AI Pro — главный бесплатный источник

Четыре сборника, **158 глав в свободном доступе** на [gameaipro.com](http://www.gameaipro.com/), написаны
практиками (Bungie, Naughty Dog, Square Enix, Crytek, Guerrilla, Epic, Valve, ArenaNet…). Шаблон ссылки:

```
http://www.gameaipro.com/GameAIPro/GameAIPro_ChapterNN_Title.pdf                  — Game AI Pro (2013)
http://www.gameaipro.com/GameAIPro2/GameAIPro2_ChapterNN_Title.pdf                — Game AI Pro 2 (2015)
http://www.gameaipro.com/GameAIPro3/GameAIPro3_ChapterNN_Title.pdf                — Game AI Pro 3 (2017)
http://www.gameaipro.com/GameAIProOnlineEdition2021/...ChapterNN_Title.pdf        — Online Edition (2021)
```

Пробелы в названиях — подчёркивания, пунктуация выброшена. PDF удобно читать локально через `pdftotext -layout`.

### 1.1 Архитектура решений

| Глава | О чём |
|---|---|
| GAIP ch.4 [Behavior Selection Algorithms](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter04_Behavior_Selection_Algorithms.pdf) | обзор всех семейств: FSM, BT, utility, планировщики |
| GAIP ch.5 [Structural Architecture: Common Tricks of the Trade](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter05_Structural_Architecture_Common_Tricks_of_the_Trade.pdf) | как вообще устроены слои ИИ в проектах |
| GAIP ch.6 [The Behavior Tree Starter Kit](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter06_The_Behavior_Tree_Starter_Kit.pdf) | каноническая реализация BT с разбором компромиссов |
| GAIP ch.7 [Real-World Behavior Trees in Script](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter07_Real-World_Behavior_Trees_in_Script.pdf) | BT, описанные скриптом, а не графом |
| GAIP ch.8 [Simulating Behavior Trees (BT/planner hybrid)](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter08_Simulating_Behavior_Trees.pdf) | гибрид дерева и планировщика |
| GAIP ch.9 [An Introduction to Utility Theory](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter09_An_Introduction_to_Utility_Theory.pdf) | utility с нуля |
| GAIP ch.10 [Building Utility Decisions into Your Existing Behavior Tree](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter10_Building_Utility_Decisions_into_Your_Existing_Behavior_Tree.pdf) | utility-селектор внутри BT — наш случай |
| GAIP ch.11 [Reactivity and Deliberation in Decision-Making Systems](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter11_Reactivity_and_Deliberation_in_Decision-Making_Systems.pdf) | баланс «реагировать» и «планировать» |
| GAIP ch.12 [Exploring HTN Planners through Example](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter12_Exploring_HTN_Planners_through_Example.pdf) | HTN по шагам (Killzone/Transformers) |
| GAIP2 ch.3 [Dual-Utility Reasoning](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter03_Dual-Utility_Reasoning.pdf) | приоритет + вес: как не смешивать «важно» и «уместно» |
| GAIP2 ch.9 [Production Systems: New Techniques in AAA Games](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter09_Production_Systems_New_Techniques_in_AAA_Games.pdf) | правиловые системы в проде |
| GAIP2 ch.10 [Hinted-Execution Behavior Trees](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter10_Building_a_Risk-Free_Environment_to_Enhance_Prototyping.pdf) | «подсказки» дереву для безопасного прототипирования |
| GAIP2 ch.13 [Optimizing Practical Planning for Game AI](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter13_Optimizing_Practical_Planning_for_Game_AI.pdf) | сколько реально стоит GOAP в играх |
| GAIP3 ch.8 [Modular AI](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter08_Modular_AI.pdf) ✔ | один модуль — одна возможность, строгая инкапсуляция, reasoner/options/considerations/actions |
| GAIP3 ch.9 [Overcoming Pitfalls in Behavior Tree Design](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter09_Overcoming_Pitfalls_in_Behavior_Tree_Design.pdf) ✔ | «It's Tasks, All the Way Down», не делать язык узлов рано, не тащить всё через blackboard |
| GAIP3 ch.11 [FINAL FANTASY XV: BT + FSM](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter11_A_Character_Decision-Making_System_for_FINAL_FANTASY_XV_by_Combining_Behavior_Trees_and_State_Machines.pdf) ✔ | AI Graph, trays, оверрайды, отладчик, meta-AI |
| GAIP3 ch.12 [A Reusable, Light-Weight Finite-State Machine](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter12_A_Reusable_Light-Weight_Finite-State_Machine.pdf) | минимальная переносимая FSM |
| GAIP3 ch.13 [Choosing Effective Utility-Based Considerations](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter13_Choosing_Effective_Utility-Based_Considerations.pdf) ✔ | DSE, кривые runtime/cooldown, 100+ готовых наборов (Guild Wars 2) |
| GAIP3 ch.29 [Petri Nets and AI Arbitration](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter29_Petri_Nets_and_AI_Arbitration.pdf) | арбитраж ресурсов поведения сетями Петри |
| GAIP3 ch.31 [Dragon Age Inquisition: Utility Scoring Architecture](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter31_Behavior_Decision_System_Dragon_Age_Inquisition%E2%80%99s_Utility_Scoring_Architecture.pdf) | шипнутая utility-архитектура целиком |
| OE21 ch.13 [Template Tricks for Data-Driven Behavior Trees](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter13_Template_Tricks_for_Data-Driven_Behavior_Trees.pdf) ✔ | фабрика узлов, одна строка регистрации, формат данных вместо XML |

### 1.2 Восприятие, знание, память

| Глава | О чём |
|---|---|
| GAIP ch.31 [Crytek's Target Tracks Perception System](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter31_Crytek's_Target_Tracks_Perception_System.pdf) | канон «треков» целей с уверенностью |
| GAIP ch.32 [How to Catch a Ninja: NPC Awareness in a 2D Stealth Platformer](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter32_How_to_Catch_a_Ninja_NPC_Awareness_in_a_2D_Stealth_Platformer.pdf) ✔ | 60 типов источников интереса, роли от стимула, звук по проходимости (Mark of the Ninja) |
| GAIP ch.33 [Asking the Environment Smart Questions](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter33_Asking_the_Environment_Smart_Questions.pdf) | запросы к окружению как отдельная система |
| GAIP ch.34 [A Simple and Robust Knowledge Representation System](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter34_A_Simple_and_Robust_Knowledge_Representation_System.pdf) | «что агент знает» как данные |
| GAIP2 ch.4 [Vision Zones and Object Identification Certainty](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter04_Vision_Zones_and_Object_Identification_Certainty.pdf) | зоны зрения и степень узнавания |
| GAIP2 ch.5 [Agent Reaction Time: How Fast Should an AI React?](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter05_Agent_Reaction_Time_How_Fast_Should_An_AI_React.pdf) ✔ | 0.2 с простая реакция, 0.4 с с распознаванием |
| GAIP2 ch.27 [Looking for Trouble: Making NPCs Search Realistically](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter27_Looking_for_Trouble_Making_NPCs_Search_Realistically.pdf) | правдоподобный поиск потерянной цели |
| GAIP2 ch.28 [Splinter Cell Blacklist: Perception and Awareness](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter28_Modeling_Perception_and_Awareness_in_Tom_Clancy's_Splinter_Cell_Blacklist.pdf) | стелс-восприятие в шипнутой игре |
| GAIP3 ch.4 [Player Perception of AI Opponents](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter04_Player_Perception_of_AI_Opponents.pdf) | что игрок **думает** про ИИ (а не что тот делает) |
| OE21 ch.4 [Knowledge is Power: AI Knowledge Representation](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter04_Knowledge_is_Power_an_Overview_of_AI_Knowledge_Representation_in_Games.pdf) | обзор способов хранить знание агента |
| OE21 ch.11 [You had me at 'AAAAHHH': the importance of reactions](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter11_You_had_me_at_AAAAHHH_On_the_importance_of_reactions_in_game_AI.pdf) | реакции как главный канал «он живой» |

### 1.3 Движение, навигация, поиск пути

| Глава | О чём |
|---|---|
| GAIP ch.17 [Pathfinding Architecture Optimizations](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter17_Pathfinding_Architecture_Optimizations.pdf) | бюджеты, очереди, амортизация поиска |
| GAIP ch.18 [Choosing a Search Space Representation](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter18_Choosing_a_Search_Space_Representation.pdf) | сетка / навмеш / точки — чем платишь |
| GAIP ch.21 [Formation Movement Using Steering Circles](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter21_Techniques_for_Formation_Movement_Using_Steering_Circles.pdf) | строй без «рельсов» |
| GAIP ch.22 [Collision Avoidance for Preplanned Locomotion](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter22_Collision_Avoidance_for_Preplanned_Locomotion.pdf) | уклонение, когда движение задано анимацией |
| GAIP ch.23 [Crowd Pathfinding and Steering Using Flow Field Tiles](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter23_Crowd_Pathfinding_and_Steering_Using_Flow_Field_Tiles.pdf) | flow field плитками (Fieldrunners 2) |
| GAIP ch.24 [Efficient Crowd Simulation for Mobile Games](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter24_Efficient_Crowd_Simulation_for_Mobile_Games.pdf) | толпа при мобильном бюджете |
| GAIP ch.25 [Animation-Driven Locomotion with Locomotion Planning](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter25_Animation-Driven_Locomotion_with_Locomotion_Planning.pdf) | когда движение диктует анимация |
| GAIP2 ch.14 [JPS+](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter14_JPS_Plus_An_Extreme_A_Star_Speed_Optimization_for_Static_Uniform_Cost_Grids.pdf) | A\* на статичных сетках в 100+ раз быстрее |
| GAIP2 ch.15 [Subgoal Graphs](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter15_Subgoal_Graphs_for_Fast_Optimal_Pathfinding.pdf) | предрасчёт подцелей |
| GAIP2 ch.16 [Theta\* for Any-Angle Pathfinding](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter16_Theta_Star_for_Any-Angle_Pathfinding.pdf) | пути без «ступенек» |
| GAIP2 ch.17 [Advanced Techniques for Robust, Efficient Crowds](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter17_Advanced_Techniques_for_Robust_Efficient_Crowds.pdf) | устойчивая толпа |
| GAIP2 ch.18 [Context Steering](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter18_Context_Steering_Behavior-Driven_Steering_at_the_Macro_Scale.pdf) ✔ | карты интереса/опасности (F1 2011) |
| GAIP2 ch.19 [Guide to Anticipatory Collision Avoidance](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter19_Guide_to_Anticipatory_Collision_Avoidance.pdf) | уклонение «с предсказанием» |
| GAIP2 ch.20 [Hierarchical Architecture for Group Navigation](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter20_Hierarchical_Architecture_for_Group_Navigation_Behaviors.pdf) | навигация группы по уровням |
| GAIP3 ch.18 [A Unified Theory of Locomotion](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter18_A_Unified_Theory_of_Locomotion.pdf) | единая модель перемещения |
| GAIP3 ch.19 [RVO and ORCA: How They Really Work](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter19_RVO_and_ORCA_How_They_Really_Work.pdf) | честное объяснение взаимного уклонения |
| GAIP3 ch.20 [Optimization for Smooth Paths](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter20_Optimization_for_Smooth_Paths.pdf) | сглаживание путей |
| GAIP3 ch.21 [3D Flight Navigation Using Sparse Voxel Octrees](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter21_3D_Flight_Navigation_Using_Sparse_Voxel_Octrees.pdf) | навигация летающих в объёме |
| GAIP3 ch.22–23 [Faster A\* with Goal Bounding](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter22_Faster_A_Star_with_Goal_Bounding.pdf), [Faster Dijkstra on Uniform Grids](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter23_Faster_Dijkstra_Search_on_Uniform_Cost_Grids.pdf) | ускорения поиска предрасчётом |
| OE21 ch.9 [Obstacle avoidance for robots of multiple sizes in Horizon Zero Dawn](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter09_Obstacle_avoidance_for_robots_of_multiple_sizes_and_forms_in_Horizon_Zero_Dawn.pdf) | уклонение для разных по форме и размеру тел |
| OE21 ch.14 [Planning Movement on Player-Modifiable Maps](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter14_Planning_Movement_on_Player-Modifiable_Maps.pdf) | когда игрок перестраивает мир |

### 1.4 Тактика, пространство, группы

| Глава | О чём |
|---|---|
| GAIP ch.26 [Tactical Position Selection](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter26_Tactical_Position_Selection.pdf) ✔ | язык запросов позиций (Crysis 2) |
| GAIP ch.27 [Tactical Pathfinding on a NavMesh](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter27_Tactical_Pathfinding_on_a_NavMesh.pdf) | путь с учётом опасности |
| GAIP ch.28 [Beyond the Kung-Fu Circle](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter28_Beyond_the_Kung-Fu_Circle_A_Flexible_System_for_Managing_NPC_Attacks.pdf) ✔ | ёмкости и веса атак (Kingdoms of Amalur) |
| GAIP ch.29 [Hierarchical AI for Multiplayer Bots in Killzone 3](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter29_Hierarchical_AI_for_Multiplayer_Bots_in_Killzone_3.pdf) | уровни «отряд → боец» |
| GAIP2 ch.29 [Escaping the Grid: Infinite-Resolution Influence Mapping](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter29_Escaping_the_Grid_Infinite-Resolution_Influence_Mapping.pdf) | карты влияния без сетки |
| GAIP2 ch.30 [Modular Tactical Influence Maps](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter30_Modular_Tactical_Influence_Maps.pdf) | слои влияния, штампы, затухание |
| GAIP2 ch.31 [Spatial Reasoning for Strategic Decision Making](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter31_Spatial_Reasoning_for_Strategic_Decision_Making.pdf) | пространственные выводы на уровне стратегии |
| GAIP3 ch.24 [Telling Paragon Bots Where to Go](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter24_Being_Where_It_Counts_Telling_Paragon_Bots_Where_to_Go.pdf) | позиционирование ботов MOBA |
| GAIP3 ch.26 [Auto-Generated Spatial Queries](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter26_Guide_to_Effective_Auto-Generated_Spatial_Queries.pdf) | генерация точек-кандидатов |
| GAIP3 ch.27 [The Role of Time in Spatio-Temporal Reasoning](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter27_The_Role_of_Time_in_Spatio-Temporal_Reasoning.pdf) | «где он будет», а не «где он сейчас» |
| OE21 ch.5 [Taming Spatial Queries](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter05_Taming_Spatial_Queries_Tips_for_Natural_Position_Selection.pdf) | как сделать выбор позиции «естественным» |
| OE21 ch.6 [Flooding the Influence Map for Chase in Dishonored 2](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter06_Flooding_the_Influence_Map_for_Chase_in_Dishonored_2.pdf) | погоня по разливу влияния |
| OE21 ch.12 [Squad Coordination in Days Gone](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter12_Squad_Coordination_in_Days_Gone.pdf) ✔ | уверенность, фронт, полосы, разметка уровня |

### 1.5 Бой, сложность, «иллюзия интеллекта»

| Глава | О чём |
|---|---|
| GAIP3 ch.1 [The Illusion of Intelligence](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter01_The_Illusion_of_Intelligence.pdf) | из чего складывается ощущение «он думает» |
| GAIP2 ch.2 [Combat Dialogue in F.E.A.R.](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter02_Combat_Dialogue_in_FEAR_The_Illusion_of_Communication.pdf) | реплики как «иллюзия общения» |
| GAIP3 ch.33 [Using Your Combat AI Accuracy to Balance Difficulty](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter33_Using_Your_Combat_AI_Accuracy_to_Balance_Difficulty.pdf) | сложность через точность, а не через HP |
| GAIP3 ch.32 [Paragon Bots: A Bag of Tricks](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter32_Paragon_Bots_A_Bag_of_Tricks.pdf) | набор приёмов «чтобы бот играл похоже на человека» |
| GAIP2 ch.34–35 [Human Enemy AI](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter34_Human_Enemy_AI_in_The_Last_of_Us.pdf) ✔ / [Ellie: Buddy AI](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter35_Ellie_Buddy_AI_in_The_Last_of_Us.pdf) | враги и напарница в The Last of Us |
| GAIP2 ch.33 [Infected AI in The Last of Us](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter33_Infected_AI_in_The_Last_of_Us.pdf) | «звериный» ИИ по слуху |
| GAIP2 ch.36 [Realizing NPCs: Animation and Behavior Control](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter36_Realizing_NPCs_Animation_and_Behavior_Control_for_Believable_Characters.pdf) | связка поведения и анимации |
| GAIP2 ch.12 [Separation of Concerns Architecture for AI and Animation](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter12_Separation_of_Concerns_Architecture_for_AI_and_Animation.pdf) | как не склеить ИИ с анимацией |
| GAIP2 ch.6 [Preventing Animation Twinning Using a Simple Blackboard](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter06_Preventing_Animation_Twinning_Using_a_Simple_Blackboard.pdf) | чтобы двое не играли одно и то же синхронно |
| GAIP3 ch.10 [A Reactive AI Architecture for Networked FPS](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter10_A_Reactive_AI_Architecture_for_Networked_First-Person_Shooter_Games.pdf) | поведение → анимация в сетевой игре |
| OE21 ch.16 [Open-world Enemy AI in Mafia III](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter16_Open-world_Enemy_AI_in_Mafia_III.pdf) | враги открытого мира |

### 1.6 Производительность, LOD, инструменты, тестирование

| Глава | О чём |
|---|---|
| GAIP ch.14 [Phenomenal AI Level-of-Detail Control with the LOD Trader](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter14_Phenomenal_AI_Level-of-Detail_Control_with_the_LOD_Trader.pdf) ✔ | LOD как задача о рюкзаке: criticality × audacity / cost |
| GAIP ch.15 [Runtime Compiled C++ for Rapid AI Development](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter15_Runtime_Compiled_C++_for_Rapid_AI_Development.pdf) | скорость итерации как фича |
| GAIP ch.16 [Plumbing the Forbidden Depths: Scripting and AI](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter16_Plumbing_the_Forbidden_Depths_Scripting_and_AI.pdf) | где скрипт, где код |
| GAIP3 ch.3 [Logging Visualization in FINAL FANTASY XV](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter03_Logging_Visualization_in_FINAL_FANTASY_XV.pdf) | визуализация логов решений |
| GAIP3 ch.5 [Six Factory System Tricks for Extensibility and Library Reuse](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter05_Six_Factory_System_Tricks_for_Extensibility_and_Library_Reuse.pdf) | фабрики и расширяемость |
| GAIP3 ch.6 [Debugging AI with Instant In-Game Scrubbing](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter06_Debugging_AI_with_Instant_In-Game_Scrubbing.pdf) | перемотка истории решений в игре |
| GAIP3 ch.7 [How to Build Robust AI for Your Game](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter07_How_to_Build_Robust_AI_for_Your_Game.pdf) | «но у меня работало»: устойчивость |
| GAIP3 ch.34 [1000 NPCs at 60 FPS](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter34_1000_NPCs_at_60_FPS.pdf) ✔ | дешёвое решение + open-loop + упрощение модели пути |
| GAIP3 ch.42 [Building Custom Static Checkers Using Declarative Programming](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter42_Building_Custom_Static_Checkers_Using_Declarative_Programming.pdf) | статическая проверка данных ИИ |
| OE21 ch.1 [Automated AI Testing](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter01_Automated_AI_Testing_Simple_tests_will_save_you_time.pdf) ✔ | два персонажа, таймауты вместо ассертов, pause/cancel/restart/repeat |
| OE21 ch.2 [Efficient, Event-Based Simulations](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter02_Efficient_Event_Based_Simulations.pdf) | событийная симуляция вместо тиков |
| OE21 ch.10 [AI-Driven Autoplay Agents for Prelaunch Game Tuning](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter10_AI-Driven_Autoplay_Agents_for_Prelaunch_Game_Tuning.pdf) | боты, которые балансируют игру |
| OE21 ch.17 [Game Balancing using Genetic Algorithms](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter17_Game_Balancing_using_Genetic_Algorithms_to_Generate_Player_Agents.pdf) | генетика для баланса |

### 1.7 Темп, «живой мир», социальное

| Глава | О чём |
|---|---|
| GAIP ch.36 [Breathing Life into Your Background Characters](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter36_Breathing_Life_into_Your_Background_Characters.pdf) | фоновые персонажи дешёво |
| GAIP ch.37 [Alibi Generation: Fooling All the Players All the Time](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter37_Alibi_Generation_Fooling_All_the_Players_All_the_Time.pdf) | «алиби» вместо честной симуляции |
| GAIP ch.35 [A Simple and Practical Social Dynamics System](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter35_A_Simple_and_Practical_Social_Dynamics_System.pdf) | отношения между NPC |
| GAIP ch.43 [An Architecture for Character-Rich Social Simulation](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter43_An_Architecture_for_Character-Rich_Social_Simulation.pdf) | социальная симуляция |
| GAIP ch.44 [A Control-Based Architecture for Animal Behavior](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter44_A_Control-Based_Architecture_for_Animal_Behavior.pdf) | звери, а не люди |
| GAIP2 ch.7 [Possibility Maps for Opportunistic AI and Believable Worlds](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter07_Possibility_Maps_for_Opportunistic_AI_and_Believable_Worlds.pdf) | карты возможностей |
| GAIP2 ch.11 [Smart Zones to Create the Ambience of Life](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter11_Smart_Zones_to_Create_the_Ambience_of_Life.pdf) | «умные зоны» как источник поведения |
| GAIP2 ch.41 [Simulation Principles from Dwarf Fortress](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter41_Simulation_Principles_from_Dwarf_Fortress.pdf) | принципы глубокой симуляции |
| GAIP3 ch.35 [Ambient Interactions: Rule-Based AI](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter35_Ambient_Interactions_Improving_Believability_by_Leveraging_Rule-Based_AI.pdf) | бытовые взаимодействия правилами |
| OE21 ch.7 [Managing Pacing in Procedural Levels in Warframe](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter07_Managing_Pacing_in_Procedural_Levels_in_Warframe.pdf) | управление темпом в процедурных уровнях |
| OE21 ch.8 [Cinematic Gameplay in Watch Dogs 2](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter08_Cinematic_Gameplay_in_Watchdogs_2_Pose_Matching_and_AI_Coordination.pdf) | синхронные пары анимаций и координация |

### 1.8 Поиск в играх с ходами, обучение, прочее

| Глава | О чём |
|---|---|
| GAIP2 ch.22 [Introduction to Search for Games](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter22_Introduction_to_Search_for_Games.pdf) | минимакс и компания с нуля |
| GAIP2 ch.24 [Interest Search: A Faster Minimax](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter24_Interest_Search_A_Faster_Minimax.pdf) | ускоренный минимакс |
| GAIP2 ch.25 [Monte Carlo Tree Search and Related Algorithms](http://www.gameaipro.com/GameAIPro2/GameAIPro2_Chapter25_Monte_Carlo_Tree_Search_and_Related_Algorithms_for_Games.pdf) | MCTS |
| GAIP3 ch.28 [Pitfalls and Solutions When Using MCTS for Strategy and Tactical Games](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter28_Pitfalls_and_Solutions_When_Using_Monte_Carlo_Tree_Search_for_Strategy_and_Tactical_Games.pdf) | где MCTS ломается на практике |
| GAIP3 ch.14 [Combining Scripted Behavior with Game Tree Search](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter14_Combining_Scripted_Behavior_with_Game_Tree_Search_for_Stronger_More_Robust_Game_AI.pdf) | скрипты + поиск |
| GAIP ch.30 [Using Neural Networks to Control Agent Threat Response](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter30_Using_Neural_Networks_to_Control_Agent_Threat_Response.pdf) | сеть как один узел решения |
| GAIP ch.3 [Advanced Randomness Techniques for Game AI](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter03_Advanced_Randomness_Techniques_for_Game_AI.pdf) | как правильно рандомить |
| GAIP3 ch.2 [Creating the Past, Present and Future with Random Walks](http://www.gameaipro.com/GameAIPro3/GameAIPro3_Chapter02_Creating_the_Past_Present_and_Future_with_Random_Walks.pdf) | случайные блуждания как инструмент |
| GAIP ch.38–42 (гонки) | [архитектура ИИ гонок](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter38_An_Architecture_Overview_for_AI_in_Racing_Games.pdf), [представление трассы](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter39_Representing_and_Driving_a_Race_Track_for_AI_Controlled_Vehicles.pdf), [PID-регуляторы](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter40_Racing_Vehicle_Control_Systems_using_PID_Controllers.pdf), [heat vision](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter41_The_Heat_Vision_System_for_Racing_AI.pdf), [rubber-banding](http://www.gameaipro.com/GameAIPro/GameAIPro_Chapter42_A_Rubber-Banding_System_for_Gameplay_and_Race_Management.pdf) |
| OE21 ch.3 [Simultaneous AI Actions in Gears Tactics](http://www.gameaipro.com/GameAIProOnlineEdition2021/GameAIProOnlineEdition2021_Chapter03_Gearing_the_Tactics_Genre_Simultaneous_AI_Actions_in_Gears_Tactics.pdf) | тактика с одновременными действиями |

---

## 2. Книги

- **Steve Rabin (ред.), «Game AI Pro» 1–3 + Online Edition** — то же, что выше, бумажной версией; есть
  тематические сборники «Game AI Pro 360» (по темам: tactics and strategy, character behavior, architecture…).
- **Ian Millington, «AI for Games», 3-е изд.** — самый полный учебник: поиск пути, steering, принятие решений,
  тактика, обучение. Первое, что читать целиком.
- **Dave Mark, «Behavioral Mathematics for Game AI»** — utility: как превратить дизайнерские «хочу, чтобы он…»
  в числа и кривые.
- **Mat Buckland, «Programming Game AI by Example»** — классика с кодом: FSM, steering, стрелялка-полигон.
- **Steve Rabin (ред.), «AI Game Programming Wisdom» 1–4** — предшественник Game AI Pro, много до сих пор
  актуального (особенно по архитектуре и восприятию).
- **«Artificial Intelligence and Games» (Yannakakis, Togelius)** — академический взгляд: обучение, PCG,
  моделирование игрока; свободно доступна на сайте авторов.
- **Michael Dawson / Game Programming Gems** — отдельные главы (например, «Needs-Based AI» Зубека в Gems 8).

---

## 3. Доклады и слайды

- **Damian Isla, «Handling Complexity in the Halo 2 AI» (GDC 2005)** — доклад, с которого behavior trees вошли
  в индустрию; [материалы](https://gamedeveloper.com/programming/gdc-2005-proceeding-handling-complexity-in-the-i-halo-2-i-ai).
- **Mike Booth, «The AI Systems of Left 4 Dead» (Valve, слайды PDF)** —
  [cdn.fastly.steamstatic.com](https://cdn.fastly.steamstatic.com/apps/valve/2009/ai_systems_of_l4d_mike_booth.pdf)
  (ссылка из поиска; из нашей среды CDN Valve не открывается — если не работает, искать по названию доклада).
- **Damian Isla, «Building a Better Battle: HALO 3 Objective Trees» (GDC 2008)** — распределение задач по
  дереву отрядов ([конспект-лекция, PDF](https://web.cs.wpi.edu/~rich/courses/imgd4000-d11/lectures/halo3.pdf)).
- **Andrew Fray, «Context Steering» (GDC AI Summit 2013/2015)** — первоисточник §8 разборов; глава в GAIP2
  выше.
- **Dave Mark & Kevin Dill, «Improving AI Decision Modeling Through Utility Theory» (GDC 2010)** и серия
  докладов по IAUS (GDC 2012–2015).
- **Jeff Orkin, «Three States and a Plan: The AI of F.E.A.R.» (GDC 2006)** — GOAP в шипнутом шутере;
  [PDF](https://www.gamedevs.org/uploads/three-states-plan-ai-of-fear.pdf) (сайт автора на MIT уже не отвечает).
- **Guerrilla: «Killzone's AI: Dynamic Procedural Tactics»** и доклады по HTN.
- **CEDEC/Square Enix: материалы по FFXV AI** — [публикации Square Enix](http://www.jp.square-enix.com/tech/publications.html).
- **GDC AI Summit** целиком (каждый год) и **AI and Games** (YouTube, Tommy Thompson) — разборы конкретных игр
  с привязкой к первоисточникам.

---

## 4. Открытый код: что читать как реализацию

| Тема | Проект | Чем полезен |
|---|---|---|
| BT + редактор в Unity | [thekiwicoder0/UnityBehaviourTreeEditor](https://github.com/thekiwicoder0/UnityBehaviourTreeEditor) | компактный GraphView-редактор: `NodeView` по `guid`, панели, подсветка статусов |
| BT + редактор | [AkiBT](https://github.com/unitycoder/AkiBT) | цвет узла по статусу, сериализация, инспекторы |
| BT (C++) | [BehaviorTree.CPP](https://github.com/BehaviorTree/BehaviorTree.CPP) | строгая семантика reactive-композитов, Groot-редактор, логирование |
| BT (Python/ROS) | [py_trees](https://github.com/splintered-reality/py_trees) | очень аккуратная документация семантики и «висящих» состояний |
| BT (Godot) | [LimboAI](https://github.com/limbonaut/limboai) | эталонный отладчик: активные деревья живого проекта, blackboard по областям, отстёгиваемое окно |
| GOAP (Unity) | [crashkonijn/GOAP](https://github.com/crashkonijn/GOAP) | Capabilities (модульные наборы goals/actions/sensors), раздельные «решение» и «исполнение», Node Viewer |
| GOAP (C#) | [luxkun/ReGoap](https://github.com/luxkun/ReGoap) | планировщик A\* по действиям, Unity/Godot-адаптеры |
| HTN (C#) | [ptrefall/fluid-hierarchical-task-network](https://github.com/ptrefall/fluid-hierarchical-task-network) | Domain Builder, слоты поддоменов; [пример](https://github.com/ptrefall/fluid-troll-bridge) |
| Utility (Unity) | [sinbad/SUSS](https://github.com/sinbad/SUSS), [NWagter/Utility_AI_Unity](https://github.com/NWagter/Utility_AI_Unity) | как считать и отлаживать оценки |
| Кривые отклика | [apoch/curvature](https://www.github.com/apoch/curvature) | инструмент для авторинга кривых IAUS |
| IAUS в Unreal | [ProjectBorealis/IAUS](https://github.com/ProjectBorealis/IAUS) | utility внутри движкового BT |
| Поиск пути | [recastnavigation](https://github.com/recastnavigation/recastnavigation) | индустриальный стандарт генерации navmesh (Detour — рантайм) |
| Уклонение | [snape/RVO2](https://github.com/snape/RVO2) | референсная реализация ORCA |
| 2D navmesh в Unity | [h8man/NavMeshPlus](https://github.com/h8man/NavMeshPlus) | коллекторы источников из tilemap/спрайтов/коллайдеров |
| 2D-платформер | [BrunoSilvaFreire/ShiroiUnity2DPathfinding](https://github.com/BrunoSilvaFreire/ShiroiUnity2DPathfinding) | граф с прыжковыми рёбрами |
| Flow field | [nathanrun1/NativeFlowField](https://github.com/nathanrun1/NativeFlowField) | поле на compute shader |
| Восприятие | [ntk4/UnitySensorySystem](https://github.com/ntk4/UnitySensorySystem) | конусы, слух, затухание на препятствиях |
| ML | [Unity-Technologies/ml-agents](https://github.com/Unity-Technologies/ml-agents) | PPO/SAC/MA-POCA, GAIL и behavioral cloning, Apache 2.0 |

---

## 5. Блоги, люди, сообщества

- **Dave Mark** — [IntrinsicAlgorithm](http://intrinsicalgorithm.com/) (utility, IAUS).
- **Kevin Dill** — модульный ИИ (GAIA), главы в Game AI Pro.
- **Bobby Anguelov** — [takinginitiative.wordpress.com](https://takinginitiative.wordpress.com/) (анимация и ИИ,
  критика «BT как всё»).
- **Alex Champandard** — AiGameDev / nucl.ai: сайт уже не отвечает, материалы искать в
  [веб-архиве](https://web.archive.org/web/2016*/aigamedev.com) и в его главах Game AI Pro (BT Starter Kit).
- **Tommy Thompson, «AI and Games»** — YouTube/[сайт](https://www.aiandgames.com/): разборы Alien: Isolation,
  F.E.A.R., Halo, Shadow of Mordor и десятков других.
- **Game AI Pro / gameaipro.com** — ещё и список авторов: удобная карта «кто про что знает».
- **Сообщества:** GDC AI Summit, канал #ai в Unity Discord, r/gameai, [GameDev.net AI forum](https://gamedev.net/forums/forum/9-artificial-intelligence/).

### 5.1 Внутренние источники (не публикации)

Документы других проектов на этой машине. Читаем только — ничего не правим и не копируем код.

| Источник | Что внутри | Разбор у нас |
|---|---|---|
| `C:\!!!Work\Perforce\Atone\Docs\Plans\AI\AI-Architecture-Guide.md` (1993 строки) | архитектурное руководство ИИ живого проекта на Unreal 5: четыре слоя, 10 инвариантов, координатор боя (роли, цели, жетоны тремя пулами), директор интенсивности, три системы навигации и поле потока, арбитр движения, реакции боя, цепочка приоритетов сложности, LOD и сон, три яруса тестов, полный справочник настроек и **названный технический долг** | [Research_AI_Games §12](Research_AI_Games.md) + вставки в [Research_AI](Research_AI.md) §5–§7, §9, §11, §13 и [AIKit](AIKit.md) §1.4, §4.2, §6, §8, §12 |
| `C:\!!!Work\Perforce\Atone\Docs\Plans\AI\` (84 документа) | спеки отдельных фич, планы, QA-чеклисты, разборы трасс производительности | по мере нужды |
| `C:\Users\MY PC\Downloads\Extracted 2026-10-31` (10 проектов Unity) | **код** учебного AI-фреймворка: UtilityAI (кривые IAUS, стратегии, вето), GOAP (обратный A*, композитные действия, 1200 строк тестов), HTN (план-буфер, подмена домена), BehaviourTree (жизненный цикл узла, аборты), FSM (машина как состояние, переходы с приоритетом), Blackboard (int-ключи, кодогенерация API), TeamAI (намерения, отряды, роли), Navigation (сетка, A*/JPS/Dijkstra/волна + 1000 строк тестов), InfluenceMap (NativeArray + Burst-джобы, штампы) | [Research_AI_Code](Research_AI_Code.md) + вставки в [Research_AI](Research_AI.md) §2–3, §5, §7, §9, §11–13 и [AIKit](AIKit.md) §3–4, §6–8, §12, §14 |

Самое ценное в таком источнике — то, чего нет в публикациях: не «как бывает», а какие числа шипнуты, какие
решения откатили и почему. Числа оттуда не копируем (другой масштаб и жанр) — переносим устройство и причины.

### 5.2 Соулс-лайки: ИИ монстров (сбор 13.11.2026)

Поиск в интернете для [AI_Handbook §20б.4](AI_Handbook.md). GDC-доклада FromSoftware про ИИ врагов не нашлось;
ниже статьи и разборы, часть — любительские, их считать наводкой, а не первоисточником.

- [The design lessons designers fail to learn from Dark Souls](https://www.gamedeveloper.com/design/the-design-lessons-designers-fail-to-learn-from-dark-souls)
  и [The impact of Dark Souls on boss design](https://gamedeveloper.com/design/the-impact-of-dark-souls-on-boss-design) —
  выбор атаки по дистанции и по недавно сделанным, несколько пулов атак по условиям.
- [Weight based battle AI](https://mpewsey.github.io/2021/10/01/weight-based-battle-ai.html) — рулетка с весами.
- [AI Roulette (TV Tropes)](https://tvtropes.org/pmwiki/pmwiki.php/Main/AIRoulette) — «взвешенный случайный из
  лучших» против чистого случая.
- [NPCs vs DS3](https://github.com/TuriansNotBad/NPCs_vs_DS3) — моддинг Dark Souls III: вся логика решений ИИ — в
  Lua-скриптах.
- [How Elden Ring uses simple scripting for enemy AI](https://feedbagel.com/post/the-low-tech-ai-of-elden-ring) —
  простые машины состояний, приоритеты, скрипты (вторичный источник).
- [How does enemy attack timing work](https://signalsandlight.substack.com/p/how-does-enemy-attack-timing-work) —
  тайминги и случайные паузы с min / max.
- [Phantom Blade Zero: AI from fighting games](https://www.gamesradar.com/games/action/phantom-blade-zero-bosses-might-normally-have-soulslike-elements-but-on-harder-difficulties-their-ai-borrows-from-fighting-games-he-will-analyze-the-situation) —
  фиксированные комбо, которые игрок заучивает.

---

## 6. Глоссарий (RU → EN)

| Русский | English | Пояснение |
|---|---|---|
| агент | agent | сущность с восприятием, решением и действием |
| актуатор, «виртуальный геймпад» | actuator | единственный канал от ИИ к телу |
| арбитраж | arbitration | выбор одного действия из нескольких желающих |
| воспринимаемая угроза, уверенность | confidence | число, объясняющее наступление/отход (Days Gone) |
| восприятие | perception / senses | зрение, слух, память, стимулы |
| выбор действия | action selection | «что делать сейчас» |
| дерево поведения | behavior tree (BT) | композиты, декораторы, листья; статусы Running/Success/Failure |
| декоратор | decorator | узел с одним ребёнком, меняющий его результат |
| директор, мета-ИИ | director / meta-AI | слой над агентами, управляющий темпом |
| жетон атаки | attack token / slot | право бить цель (ёмкость и веса) |
| зона обзора, конус зрения | vision cone / vision zone | форма области видимости |
| интерес (зацепка) | interest / point of interest | то, что агент идёт проверить |
| карта влияния | influence map | слой «кто где силён/опасно» |
| карта простреливаемости | exposure map | где агента видно (TLoU) |
| карта контекста | context map | interest/danger по направлениям (Fray) |
| классная доска | blackboard | типизированное хранилище фактов агента/группы/мира |
| кривая отклика | response curve | преобразование нормализованного входа в оценку |
| линия фронта | frontline | пространственное отношение группы и врага (Days Gone) |
| машина состояний | finite-state machine (FSM) | состояния и переходы |
| намерение | intent | «что хочу», без того, как это сделать телом |
| ось оценки | consideration | одна составляющая utility-оценки |
| планировщик | planner | GOAP (действия с пред/постусловиями), HTN (декомпозиция задач) |
| поиск пути | pathfinding | A\*, Dijkstra, flow field, HPA\* |
| полоса (сектор фронта) | lane | личный сектор агента на фронте |
| прерывание | abort / interrupt | насильственное прекращение текущего поведения |
| пространственный запрос | spatial query (EQS/TPS) | «найди точку, откуда…» |
| реакция (время реакции) | reaction time | 0.2 с простая, 0.4 с с распознаванием |
| роль | role | под-поведение, выданное координатором |
| рулевое поведение | steering behavior | seek/flee/arrive/separation… |
| сенсор | sensor | источник фактов для blackboard |
| сигнал, крик | signal / bark | сообщение между агентами (и игроку) |
| слой тела | body layer | состояние тела, ограничивающее действия (FFXV) |
| стадия/распределитель позиций | stage manager | центральный распределитель слотов вокруг цели |
| телеграф (замах) | telegraph / wind-up | предупреждающая фаза атаки |
| толпа | crowd | масса агентов с общим полем и LOD |
| уровень детализации ИИ | AI LOD | частота решений и упрощение поведения по важности |
| умение | ability / skill | действие с кулдауном, дистанцией и весом |
| умный объект | smart object | объект мира, предлагающий агенту взаимодействие |
| утилитарный ИИ | utility AI | оценка вариантов числом и выбор лучшего |
| фланкирование | flanking | обход цели сбоку/с тыла |
| шина событий | event / signal bus | рассылка стимулов по фракции/радиусу |
