using Atomic.Entities;

namespace Game
{
    /// <summary>GameContext keys of the sandbox.</summary>
    [EntityExtensionsAPI]
    public static partial class SandboxContextAPI
    {
        /// <summary>The sandbox's alarm: the player is under attack (<see cref="Game.SandboxAlarm"/>).</summary>
        public static readonly ValueKey<IGameContext, SandboxAlarmState> SandboxAlarm = new(nameof(SandboxAlarm));
    }
}
