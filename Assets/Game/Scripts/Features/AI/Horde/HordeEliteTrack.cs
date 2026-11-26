namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's big ones as the HUD's bar follows them (<see cref="HordeEliteUseCase"/>; the behaviour keeps it): the one
    /// the bar shows, how many live, the share last reported.
    /// </summary>
    public struct HordeEliteTrack
    {
        /// <summary>The big one the HUD bar follows (-1: none); a second one alive at the same time is not shown.</summary>
        public int Slot;
        public int Version;
        /// <summary>Big ones alive: the HUD hears Appeared for the first and Died when the last one dies.</summary>
        public int Count;
        public float Share;
        public float Timer;

        /// <summary>The level whose HUD hears the bar (EliteStatusUseCase); null: nobody.</summary>
        public IGameContext Hud;

        /// <summary>No big one yet: the bar follows none.</summary>
        public static HordeEliteTrack None => new() { Slot = -1 };
    }
}
