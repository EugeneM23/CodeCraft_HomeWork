namespace Game.Horde
{
    /// <summary>
    /// What a melee monster of the horde knows each step, by fact number, for its crowd rules (AI Kit, Docs/AI/AIKit_AllMonsters.md
    /// §2): the steering job fills them (<see cref="HordeMeleeFacts"/>), the rules graph names them (<see cref="Names"/>).
    /// Yes-or-no facts are 1 / 0.
    /// </summary>
    public static class HordeFacts
    {
        public const int CLIMBER = 0;        // its kind climbs walls
        public const int HAS_PLACE = 1;      // it holds a place on the hull ring
        public const int ATTACKING = 2;      // it is at the hull, biting
        public const int RINGED = 3;         // the hull ring is on and its body fits it
        public const int HULL = 4;           // its distance from the hull, m
        public const int NEAR_PLACE = 5;     // near enough the hull to walk to its place
        public const int NEAR_WAIT_ROW = 6;  // near enough the hull to wait a body further out
        public const int OVERRUNS = 7;       // a wall or a rise ahead to climb over to the tank (known only for a climber with no place, not biting)

        public static readonly string[] Names =
        {
            "Climber", "Has Place", "Attacking", "Ringed", "Hull Distance", "Near Place", "Near Wait Row", "Overruns"
        };
    }
}
