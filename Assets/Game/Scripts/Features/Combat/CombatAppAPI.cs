using Atomic.Entities;

namespace Game
{
    /// <summary>AppContext keys of the combat team.</summary>
    [EntityExtensionsAPI]
    public static partial class CombatAppAPI
    {
        /// <summary>
        /// The combat numbers for the whole app: one instance, put in by AppInstaller. Every level takes them from here
        /// (GameContextInstaller), and so does the hangar (AppServices).
        /// </summary>
        public static readonly ValueKey<IAppContext, CombatConfig> AppCombatConfig = new(nameof(AppCombatConfig));
    }
}
