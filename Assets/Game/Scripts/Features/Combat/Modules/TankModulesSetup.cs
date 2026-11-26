using System.Collections.Generic;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Loadout stats, stun, special module and smoke screen: what <see cref="CombatBehaviour"/> installs.
    ///
    /// The level gets a <see cref="SmokeScreen"/> (GameContext key SmokeScreen). The player's tank gets its
    /// CombatModifiers (made here if the tank has none, before the other areas attach), its TankStun, the loadout
    /// from the save (<see cref="TankStatsUseCase"/>; the standard modules at level 1 without a save or an app) applied
    /// through a <see cref="TankStatsApplier"/>, the screens' plates when ArmorSkirts is in, the smoke launchers as its
    /// SpecialModule and E to fire them. The loadout is applied again when a run starts (IRunService.RunStarted), if the
    /// level has a run.
    ///
    /// One per level, owned by <see cref="CombatBehaviour"/>: what it holds (the tank, its applier, the launchers kept
    /// across re-entering) dies with the level's context.
    /// </summary>
    public sealed class TankModulesSetup
    {
        private readonly List<ModuleLevel> _loadout = new(TankConfig.SLOT_COUNT);

        /// <summary>
        /// Each tank's smoke launchers, kept across leaving and re-entering it: a launcher made anew would be ready at
        /// once, a free reload. Forgotten when the level's combat is uninstalled.
        /// </summary>
        private readonly Dictionary<IEntity, SmokeLauncherModule> _launchers = new();

        private IGameContext _context;
        private CombatConfig _config;
        private SmokeScreen _smokeScreen;
        private IRunService _run;

        private IEntity _tank;
        private TankStatsApplier _applier;
        private TankSkirtsView _skirts;
        private SpecialModuleInputBehaviour _input;
        private SmokeLauncherModule _smoke;

        public void InstallContext(IGameContext context, CombatConfig config)
        {
            _context = context;
            _config = config;
            _smokeScreen = new SmokeScreen();
            if (context.HasSmokeScreen())
                context.SetSmokeScreen(_smokeScreen);
            else
                context.AddSmokeScreen(_smokeScreen);

            SubscribeRun(context);
        }

        public void UninstallContext(IGameContext context)
        {
            UnsubscribeRun();

            if (context != null && context.TryGetSmokeScreen(out ISmokeScreen screen) &&
                ReferenceEquals(screen, _smokeScreen))
                context.DelSmokeScreen();

            _launchers.Clear();
            _smokeScreen = null;
            _context = null;
            _config = null;
        }

        public void AttachTank(IGameContext context, IEntity tank, CombatConfig config)
        {
            if (tank == null)
                return;

            _context = context;
            _config = config;
            _tank = tank;
            SubscribeRun(context);

            if (!tank.TryGetCombatModifiers(out CombatModifiers modifiers) || modifiers == null)
            {
                modifiers = new CombatModifiers();
                if (tank.HasCombatModifiers())
                    tank.SetCombatModifiers(modifiers);
                else
                    tank.AddCombatModifiers(modifiers);
            }

            if (!tank.HasTankStun())
                tank.AddTankStun(new TankStun());

            TankCombatStats stats = ComputeStats(config);
            UpdateSpecial(tank, stats);
            UpdateSkirts(tank);
            _applier = new TankStatsApplier(tank, modifiers, stats);

            PlayerContext player = null;
            if (context != null)
                context.TryGetPlayerContext(out player);
            _input = new SpecialModuleInputBehaviour(player);
            tank.AddBehaviour(_input);
        }

        public void DetachTank(IGameContext context, IEntity tank)
        {
            if (tank == null || !ReferenceEquals(tank, _tank))
                return;

            _applier?.Dispose();
            _applier = null;

            if (_input != null)
                tank.DelBehaviour(_input);
            _input = null;

            if (tank.TryGetSpecialModule(out ISpecialModule special) &&
                ((_smoke != null && ReferenceEquals(special, _smoke)) ||
                 (_barrage != null && ReferenceEquals(special, _barrage))))
                tank.DelSpecialModule();
            _smoke = null;

            _skirts?.Hide();
            _skirts = null;

            _tank = null;
        }

        /// <summary>Where the player points: the nearest thing under the pointer (not the tank itself), or the pointer
        /// on the tank's ground level.</summary>
        private bool AimAtPointer(out Vector3 point)
        {
            point = default;
            if (_context == null || !_context.TryGetPlayerContext(out PlayerContext player) || player == null ||
                !player.TryGetPlayerInput(out IPlayerInput input) || input == null)
                return false;
            Camera camera = Camera.main;
            if (camera == null)
                return false;

            Vector2 screen = CursorUseCase.ScreenPoint(input.Pointer);
            Transform root = _tank != null && _tank.TryGetTransform(out Transform t) ? t : null;
            Ray ray = camera.ScreenPointToRay(screen);
            int count = Physics.RaycastNonAlloc(ray, _aimHits, 500f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _aimHits[i];
                if (hit.distance >= best || (root != null && hit.transform.IsChildOf(root)))
                    continue;
                best = hit.distance;
                point = hit.point;
            }

            if (best < float.MaxValue)
                return true;
            return CursorUseCase.TryProjectOnPlane(camera, screen, root != null ? root.position.y : 0f, out point);
        }

        /// <summary>The selected tank's loadout from the save, its stats; the standard loadout without an app.</summary>
        private TankCombatStats ComputeStats(CombatConfig config)
        {
            GameCatalog catalog = null;
            IMetaProgress progress = null;
            if (AppContext.TryGet(out AppContext app) && app != null)
            {
                app.TryGetGameCatalog(out catalog);
                app.TryGetMetaProgress(out progress);
            }

            TankId id = progress != null ? progress.SelectedTank : TankIds.Tiger;
            TankConfig tank = catalog != null ? catalog.FindTank(id) : null;
            TankStatsUseCase.ResolveLoadout(tank, progress, _loadout);
            return TankStatsUseCase.Compute(tank, _loadout, config != null ? config.Tiger : null,
                config != null ? config.Modules : null);
        }

        /// <summary>The special module on E for now: an air strike of 10 bombs on the aim point (the user's call),
        /// in place of the smoke launchers.</summary>
        private const bool AIR_STRIKE_ON_E = true; // the user: the air strike barrage back on E

        /// <summary>The E air strike's recharge, s: none for now (the user's call).</summary>
        private const float BARRAGE_COOLDOWN = 0f;

        private AirStrikeBarrageModule _barrage;
        private readonly RaycastHit[] _aimHits = new RaycastHit[16];

        /// <summary>Smoke launchers as the SpecialModule when the loadout has them; none otherwise. With
        /// <see cref="AIR_STRIKE_ON_E"/>, the air strike barrage instead.</summary>
        private void UpdateSpecial(IEntity tank, TankCombatStats stats)
        {
            if (AIR_STRIKE_ON_E)
            {
                _barrage ??= new AirStrikeBarrageModule(AimAtPointer, BARRAGE_COOLDOWN, _config.Weapons);
                _barrage.Cooldown = BARRAGE_COOLDOWN;
                if (tank.HasSpecialModule())
                    tank.SetSpecialModule(_barrage);
                else
                    tank.AddSpecialModule(_barrage);
                return;
            }

            bool smoke = TankStatsUseCase.Contains(_loadout, ModuleIds.SpecialSmoke);
            if (smoke && _smoke == null && tank.TryGetTransform(out Transform transform))
            {
                _smoke = GetOrCreateLauncher(tank, transform, _smokeScreen, stats.SpecialDuration,
                    stats.SpecialCooldown);
                if (tank.HasSpecialModule())
                    tank.SetSpecialModule(_smoke);
                else
                    tank.AddSpecialModule(_smoke);
            }
            else if (!smoke && _smoke != null)
            {
                if (tank.TryGetSpecialModule(out ISpecialModule special) && ReferenceEquals(special, _smoke))
                    tank.DelSpecialModule();
                _smoke = null;
            }
        }

        /// <summary>
        /// The tank's launcher kept from an earlier attach (its reload goes on; the loadout's duration and cooldown
        /// are written again), or a new one, remembered for the tank. One kept for another smoke screen (a reinstalled
        /// level) is replaced.
        /// </summary>
        public SmokeLauncherModule GetOrCreateLauncher(IEntity tank, Transform transform, SmokeScreen screen,
            float duration, float cooldown)
        {
            if (_launchers.TryGetValue(tank, out SmokeLauncherModule launcher) && launcher != null &&
                ReferenceEquals(launcher.Screen, screen))
            {
                launcher.Duration = duration;
                launcher.Cooldown = cooldown;
                return launcher;
            }

            launcher = new SmokeLauncherModule(transform, screen, duration, cooldown, _context);
            _launchers[tank] = launcher;
            return launcher;
        }

        /// <summary>The screens' plates on the hull while ArmorSkirts is in the loadout.</summary>
        private void UpdateSkirts(IEntity tank)
        {
            bool skirts = TankStatsUseCase.Contains(_loadout, ModuleIds.ArmorSkirts);
            if (skirts)
            {
                _skirts ??= new TankSkirtsView();
                _skirts.Show(tank);
            }
            else
            {
                _skirts?.Hide();
                _skirts = null;
            }
        }

        /// <summary>A run began: its loadout may differ from the one the tank came with.</summary>
        private void OnRunStarted()
        {
            if (_tank == null || _applier == null)
                return;

            TankCombatStats stats = ComputeStats(_config);
            UpdateSpecial(_tank, stats);
            UpdateSkirts(_tank);
            _applier.SetStats(stats);
        }

        private void SubscribeRun(IGameContext context)
        {
            if (_run != null || context == null)
                return;
            if (context.TryGetRun(out IRunService run) && run != null)
            {
                _run = run;
                _run.RunStarted += OnRunStarted;
            }
        }

        private void UnsubscribeRun()
        {
            if (_run != null)
                _run.RunStarted -= OnRunStarted;
            _run = null;
        }
    }
}
