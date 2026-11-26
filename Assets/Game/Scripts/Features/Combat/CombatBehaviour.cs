using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Puts the combat systems into the level: the services in the GameContext at init, and the tank's part
    /// (loadout, skills, auto weapons, special module) on the player's tank whenever the player gets one.
    /// Added by <see cref="GameContextInstaller"/>. Each area owns its own setup:
    /// <see cref="TankModulesSetup"/> (loadout, stun, smoke), <see cref="ProgressionSetup"/> (experience,
    /// skills), <see cref="TargetingSetup"/> (auto guns, turrets, air strike, horde targets).
    /// </summary>
    public sealed class CombatBehaviour : IGameContextInit, IGameContextDispose
    {
        private readonly CombatConfig _config;
        private readonly TargetingSetup _targeting = new();
        private readonly TankModulesSetup _modules = new();
        private readonly ProgressionSetup _progression = new();

        private IGameContext _context;
        private Subscription<IEntity> _characterSubscription;
        private bool _subscribed;
        private IEntity _tank;

        /// <param name="config">The combat numbers; the installer gives them (GameContextInstaller).</param>
        public CombatBehaviour(CombatConfig config) => _config = config;

        public void Init(IGameContext context)
        {
            _context = context;

            _targeting.InstallContext(_context, _config);
            _modules.InstallContext(_context, _config);
            _progression.InstallContext(_context, _config);

            if (_context.TryGetPlayerContext(out PlayerContext player) && player != null)
            {
                _characterSubscription = player.GetCharacter().Observe(OnCharacterChanged);
                _subscribed = true;
            }
            else
            {
                Debug.LogWarning("[CombatBehaviour] No PlayerContext: combat stays without a tank.");
            }
        }

        public void Dispose(IGameContext context)
        {
            if (_subscribed)
                _characterSubscription.Dispose();
            _subscribed = false;

            Detach();

            _progression.UninstallContext(_context);
            _modules.UninstallContext(_context);
            _targeting.UninstallContext(_context);
        }

        private void OnCharacterChanged(IEntity character)
        {
            if (ReferenceEquals(character, _tank))
                return;

            Detach();

            if (character == null || !character.HasVehicleTag())
                return;

            _tank = character;
            _modules.AttachTank(_context, _tank, _config);
            _progression.AttachTank(_context, _tank, _config);
            _targeting.AttachTank(_context, _tank, _config);
        }

        /// <summary>
        /// The level's run came after the tank was attached (the core's RunBootstrap wakes after the context): the
        /// tank's run-bound parts (skill effects, defeat on death) are made again with it.
        /// </summary>
        public void RebindRun()
        {
            if (_tank == null)
                return;
            _progression.DetachTank(_context, _tank);
            _progression.AttachTank(_context, _tank, _config);
        }

        private void Detach()
        {
            if (_tank == null)
                return;

            _targeting.DetachTank(_context, _tank);
            _progression.DetachTank(_context, _tank);
            _modules.DetachTank(_context, _tank);
            _tank = null;
        }
    }
}
