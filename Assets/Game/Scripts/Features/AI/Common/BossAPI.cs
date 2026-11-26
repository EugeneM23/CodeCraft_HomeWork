using Atomic.Entities;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Entity keys of the bosses made in code (Docs/Rules/Project.md, «Ключи сущностей»): the spider
    /// (<see cref="SpiderInstaller"/>), the centipede (<see cref="CentipedeInstaller"/>) and the worm (<see cref="WormInstaller"/>).
    /// Where they go is their agent's (AI Kit's AgentGoal, AgentHalted); their tuning is the debug panel's (SpiderTuning).
    /// </summary>
    [EntityExtensionsAPI]
    public static partial class BossAPI
    {
        /// <summary>The spider's walking state: its frame and motion, what it sensed, its goal, the player's keys.</summary>
        public static readonly ValueKey<IEntity, SpiderBodyState> SpiderBody = new(nameof(SpiderBody));

        /// <summary>The spider's eight legs (L1 R1 L2 R2 L3 R3 L4 R4).</summary>
        public static readonly ValueKey<IEntity, SpiderLeg[]> SpiderLegs = new(nameof(SpiderLegs));

        /// <summary>What the spider's foot-hold search works with.</summary>
        public static readonly ValueKey<IEntity, SpiderFootholdSearch> SpiderFootholds = new(nameof(SpiderFootholds));

        /// <summary>The spider's look: the bobbing body, the fangs, its materials.</summary>
        public static readonly ValueKey<IEntity, SpiderLookParts> SpiderLook = new(nameof(SpiderLook));

        /// <summary>The centipede: its head's walk, the track its body follows, its segments and look.</summary>
        public static readonly ValueKey<IEntity, CentipedeBodyState> CentipedeBody = new(nameof(CentipedeBody));

        /// <summary>The worm: its phases and its body and rift light.</summary>
        public static readonly ValueKey<IEntity, WormState> Worm = new(nameof(Worm));
    }
}
