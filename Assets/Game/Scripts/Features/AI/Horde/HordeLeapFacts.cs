using AIKit.Crowd;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// What a horde monster knows when the riders look for a leap onto the tank (HordeRiders, 10 times a second), for the
    /// leap rules (<see cref="HordeCrowdRules.LeapGraph"/>). Yes-or-no facts are 1 / 0.
    /// </summary>
    public struct HordeLeapFacts : ICrowdFacts
    {
        public const int LEAPS = 0;          // its kind leaps onto the tank (the horde's options)
        public const int HEIGHT_OK = 1;      // it stands about the hull's height
        public const int IN_REACH = 2;       // the hull is within the leap's range
        public const int LUCKY = 3;          // its roll this scan came under the leap chance (rolled only when the three above hold)
        public const int FELL_RECENTLY = 4;  // it was shaken off a moment ago

        public const byte STAY = 0;
        public const byte LEAP = 1;

        public static readonly string[] Facts = { "Leaps", "Height OK", "In Reach", "Lucky", "Fell Recently" };
        public static readonly string[] Intents = { "Stay", "Leap" };

        public bool Leaps;
        public bool HeightOk;
        public bool InReach;
        public bool Lucky;
        public bool FellRecently;

        public float Get(int fact) => fact switch
        {
            LEAPS => Leaps ? 1f : 0f,
            HEIGHT_OK => HeightOk ? 1f : 0f,
            IN_REACH => InReach ? 1f : 0f,
            LUCKY => Lucky ? 1f : 0f,
            FELL_RECENTLY => FellRecently ? 1f : 0f,
            _ => 0f
        };
    }
}
