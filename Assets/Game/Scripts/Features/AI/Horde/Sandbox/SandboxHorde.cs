using Atomic.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Live zombies in the voxel sandbox (the user: «зомби в песочнице запрыгивали на танк»): when a sandbox scene loads,
    /// a <c>[SandboxHorde]</c> entity is made from <see cref="SandboxHordeConfig"/> (Resources) — the real VAT horde with
    /// its riders, plus <see cref="SandboxHordeBehaviour"/> (the group, its respawn, the grid over the map). The hand-placed
    /// Zombie.prefab statues stay as they are. The debug panel's «Враги» tab switches it and sets the group's size.
    /// A level that already has a horde (a test, a bench) gets none.
    /// </summary>
    public static class SandboxHorde
    {
        private static readonly string[] Scenes = { "VoxelSandbox", "VoxelSandbox_Level", "VillageBlockout", "TestTown" };
        private static readonly string[] Buttons = { "Группа сейчас", "Убрать всех" };

        private static SandboxHordeConfig s_config;
        private static int s_groupSize;

        /// <summary>Groups come (on: the user wants walking zombies in the sandbox; no leaping onto the tank while HordeRiderOptions.LeapOntoTank is off).
        /// Off clears the sandbox horde without deaths.</summary>
        // On (the user, 2026-11-21: back on after a while off); the panel's toggle switches them off.
        private const bool ON_AT_START = true;

        public static bool Enabled { get; set; } = ON_AT_START;

        /// <summary>A group comes on its own (first after SandboxHordeConfig.firstDelay, the next after the last is wiped
        /// out). Off by default (the user): a group comes on the H hotkey or the panel's «Группа сейчас».</summary>
        public static bool AutoGroups { get; set; }

        /// <summary>Crawlers in a group (the config's until set).</summary>
        public static int GroupSize
        {
            get => s_groupSize > 0 ? s_groupSize : s_config != null ? s_config.groupSize : 20;
            set => s_groupSize = Mathf.Clamp(value, 1, 32768);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            s_config = null;
            s_groupSize = 0;
            Enabled = ON_AT_START;
            AutoGroups = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A sandbox is up (this scene or one loaded before it), and its GameContext: the horde and what it adds
            // are given it. Play pressed in a sandbox scene with no context (VoxelSandbox_Level: GameFlow loads the rest
            // after it) waits for the scene that brings the context.
            if (!SandboxLoaded() || !GameContext.TryGetInstance(out GameContext game))
                return;
            if (game.TryGetSandboxHorde(out SandboxHordeBehaviour live) && live != null)
                return;
            if (Object.FindFirstObjectByType<HordeInstaller>() != null) // perf-ok: once per sandbox load
                return;
            Create(game);
        }

        // One of the sandbox scenes is loaded.
        private static bool SandboxLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (System.Array.IndexOf(Scenes, SceneManager.GetSceneAt(i).name) >= 0)
                    return true;
            return false;
        }

        /// <summary>
        /// Makes the sandbox horde now (once per loaded sandbox) in <paramref name="game"/>'s level (null: none). Null when
        /// the config or its art is missing.
        /// </summary>
        public static SandboxHordeBehaviour Create(GameContext game)
        {
            if (s_config == null)
                s_config = Resources.Load<SandboxHordeConfig>(SandboxHordeConfig.RESOURCE);
            if (s_config == null || s_config.art == null)
            {
                Debug.LogWarning("SandboxHorde: no Resources/SandboxHordeConfig with the horde art: no live zombies in the sandbox.");
                return null;
            }

            // A copy: the horde writes into its options at run time (damage scale, shadows), the asset must stay as it is.
            var options = JsonUtility.FromJson<HordeOptions>(JsonUtility.ToJson(s_config.horde ?? new HordeOptions()));
            HordeInstaller installer = HordeSpawn.CreateInScene(s_config.art, options);
            if (installer.Behaviour == null)
                return null;
            installer.gameObject.name = "[SandboxHorde]";
            var behaviour = new SandboxHordeBehaviour(s_config, installer.Behaviour, game);
            installer.gameObject.AddComponent<SandboxHordeCounter>().Init(behaviour);
            // Experiment (the user): a Silent Hill mood — fog at the edges, dim light, lamps; O toggles.
            installer.gameObject.AddComponent<SandboxAtmosphere>().Init(s_config.mapMin, s_config.mapMax, game);
            // Daytime instead of the night (the user); L switches.
            installer.gameObject.AddComponent<SandboxDaylight>();
            // Crows on the roofs that scatter when a house is hit (the user).
            installer.gameObject.AddComponent<SandboxCrows>().Init(s_config.mapMin, s_config.mapMax, game);
            // A light rain (the user); N toggles.
            installer.gameObject.AddComponent<SandboxRain>();
            // The user's horror track, looped, with the mood.
            installer.gameObject.AddComponent<SandboxMusic>().Init(game);
            // Now and then a sound from inside a house the tank goes by (the user).
            installer.gameObject.AddComponent<SandboxHouseSounds>().Init(game);
            var spawner = installer.gameObject.AddComponent<EnemyTankSpawner>();
            spawner.Init(s_config.enemyTank, s_config.mapMin, s_config.mapMax, game);
            // Cockroaches (the user): the same zombies with another look, a second horde; Y lets a swarm out.
            installer.gameObject.AddComponent<SandboxRoaches>().Init(s_config);
            // In the cockroach houses a few run about inside, from window to window (the user).
            installer.gameObject.AddComponent<SandboxHouseRoaches>().Init(behaviour);
            // A laser sight on the cannon, to see where we shoot (the user).
            installer.gameObject.AddComponent<TankLaserSight>();
            behaviour.Own(RegisterDebug(behaviour, spawner));
            installer.GetComponent<MonoEntity>().AddBehaviour(behaviour);
            return behaviour;
        }

        // The sandbox's lines on the «Враги» tab, bound to this sandbox's horde and spawner (taken off with the horde).
        private static DebugEntry[] RegisterDebug(SandboxHordeBehaviour h, EnemyTankSpawner spawner)
        {
            System.Func<bool> spawning = () => spawner != null && spawner.isActiveAndEnabled;
            return new[]
            {
                DebugPanelRegistry.AddInfo(WorldDebugCommands.ENEMIES, () => Status(h), 10),
                DebugPanelRegistry.AddToggle(WorldDebugCommands.ENEMIES, "Активные зомби в песочнице",
                    () => Enabled, v => Enabled = v, 11),
                DebugPanelRegistry.AddToggle(WorldDebugCommands.ENEMIES, "Зомби в домах",
                    () => HouseZombies.Enabled, v => HouseZombies.Enabled = v, 11),
                DebugPanelRegistry.AddInfo(WorldDebugCommands.ENEMIES, () => HousesStatus(h), 11),
                DebugPanelRegistry.AddToggle(WorldDebugCommands.ENEMIES, "Группы сами (иначе по H)",
                    () => AutoGroups, v => AutoGroups = v, 11),
                DebugPanelRegistry.AddSlider(WorldDebugCommands.ENEMIES, "Размер группы", 5f, 20000f,
                    () => GroupSize, v => GroupSize = Mathf.RoundToInt(v), 12),
                DebugPanelRegistry.AddButtons(WorldDebugCommands.ENEMIES, null, Buttons, button => Press(h, button), 13),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Вражеский танк (J)",
                    () => { if (spawning()) spawner.Spawn(); }, 14), spawning),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Свой танк (K)",
                    () => { if (spawning()) spawner.SpawnAlly(); }, 14), spawning),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Червь (U)", () => WormPrototype.Spawn(), 14), spawning),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Паук (P)",
                    () => { if (spawning()) spawner.SpawnSpider(); }, 15), spawning),
                // The on-screen buttons went into the panel (the user, 2026-11-23: off the screen, the hotkeys stay).
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Тараканы (Y)",
                    () => SandboxRoaches.Active?.Release(), 15), () => SandboxRoaches.Active != null),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Сколопендра (I)",
                    () => { if (spawning()) spawner.SpawnCentipede(); }, 15), spawning),
                Shown(DebugPanelRegistry.AddButton(WorldDebugCommands.ENEMIES, "Убрать пауков", SpiderBoss.KillAll, 15),
                    () => SpiderBoss.Alive > 0)
            };
        }

        private static DebugEntry Shown(DebugEntry entry, System.Func<bool> visible)
        {
            entry.Visible = visible;
            return entry;
        }

        private static string HousesStatus(SandboxHordeBehaviour h)
        {
            HouseZombies houses = h.Houses;
            return houses == null ? "" : $"В домах: {houses.ZombiesLeft} в {houses.RoomsLeft} комнатах (по {HouseZombies.PerRoom}), потоков {houses.Streams}";
        }

        private static string Status(SandboxHordeBehaviour h)
        {
            if (!Enabled)
                return "Песочная орда выключена.";
            float next = h.NextGroupIn;
            return next >= 0f
                ? $"Песочная орда: живых {h.Alive}, группа ×{GroupSize} через {next:0} с."
                : $"Песочная орда: живых {h.Alive}, группа ×{GroupSize}.";
        }

        private static void Press(SandboxHordeBehaviour h, int button)
        {
            if (button == 0)
                h.SpawnGroup();
            else
                h.Horde.KillAll();
        }
    }
}
