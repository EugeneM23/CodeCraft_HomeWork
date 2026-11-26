using UnityEngine;

namespace Game
{
    /// <summary>
    /// A level played without the app made its own combat numbers (CombatConfig with the code defaults): this destroys
    /// them with the level's context. Added by <see cref="GameContextInstaller"/> only then; the app's are the app's.
    /// </summary>
    public sealed class CombatConfigOwnerBehaviour : IGameContextDispose
    {
        private CombatConfig _config;

        public CombatConfigOwnerBehaviour(CombatConfig config) => _config = config;

        public void Dispose(IGameContext context)
        {
            if (_config == null)
                return;
            if (Application.isPlaying)
                Object.Destroy(_config);
            else
                Object.DestroyImmediate(_config);
            _config = null;
        }
    }
}
