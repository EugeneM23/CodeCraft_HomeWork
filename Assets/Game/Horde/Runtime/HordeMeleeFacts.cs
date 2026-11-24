using AIKit.Crowd;

namespace Game.Horde
{
    /// <summary>The facts of one melee monster in the steering job (<see cref="HordeFacts"/>).</summary>
    internal struct HordeMeleeFacts : ICrowdFacts
    {
        public bool Climber;
        public bool HasPlace;
        public bool Attacking;
        public bool Ringed;
        public float Hull;
        public bool NearPlace;
        public bool NearWaitRow;
        public bool Overruns;

        public float Get(int fact) => fact switch
        {
            HordeFacts.CLIMBER => Climber ? 1f : 0f,
            HordeFacts.HAS_PLACE => HasPlace ? 1f : 0f,
            HordeFacts.ATTACKING => Attacking ? 1f : 0f,
            HordeFacts.RINGED => Ringed ? 1f : 0f,
            HordeFacts.HULL => Hull,
            HordeFacts.NEAR_PLACE => NearPlace ? 1f : 0f,
            HordeFacts.NEAR_WAIT_ROW => NearWaitRow ? 1f : 0f,
            HordeFacts.OVERRUNS => Overruns ? 1f : 0f,
            _ => 0f
        };
    }
}
