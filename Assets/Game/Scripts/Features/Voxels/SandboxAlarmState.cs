using Atomic.Entities;

namespace Game
{
    /// <summary>What the sandbox's alarm watches: the player's tank and its health, and until when the alarm holds.</summary>
    public sealed class SandboxAlarmState
    {
        public IEntity Entity;
        public Health Health;
        public int Last;
        public float Until;
        public int Frame = -1;
        public float NearAt;
    }
}
