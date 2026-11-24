namespace Game.Horde
{
    /// <summary>What a melee monster of the horde does this step, by intent number (its crowd rules decide, the steering job does it).</summary>
    public static class HordeIntents
    {
        public const byte CHASE = 0;      // along the flow field, straight in near the hull
        public const byte OVERRUN = 1;    // straight at the tank, over the houses
        public const byte STAND = 2;      // stands and bites at its place, the hull may turn under it
        public const byte TO_PLACE = 3;   // to its place on the hull ring
        public const byte WAIT_ROW = 4;   // waits a body further out, where it stands round the hull

        public static readonly string[] Names = { "Chase", "Overrun", "Stand", "To Place", "Wait Row" };
    }
}
