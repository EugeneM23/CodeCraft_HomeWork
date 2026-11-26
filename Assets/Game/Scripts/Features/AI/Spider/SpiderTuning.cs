namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Prototype (the user tunes the spider's walk by driving it himself): the spider's main walking numbers, live — the
    /// debug panel's «Паук» tab has a slider for each (<see cref="SpiderPilot"/>), and every spider reads them every
    /// frame. <see cref="Reset"/> puts them back to these defaults.
    /// </summary>
    public static class SpiderTuning
    {
        // ---- The body ----
        public static float BodyHeight = 1.45f;  // m, body centre above the surface it walks on (long legs, high knees)
        public static float Speed = 6.8f;        // m/s at a run (the user: twice as fast, was 3.4)
        public static float WalkPace = 0.5f;     // share of Speed it walks at when piloted without Shift
        public static float ReversePace = 0.6f;  // share of its walking or running pace backing up
        public static float TurnSpeed = 80f;     // deg/s (at 110 its 9 m span swept the feet faster than they could step)
        public static float TurnAccel = 180f;    // deg/s² it speeds its turning up or down
        public static float TiltPace = 0.8f;     // share of Speed left while tilting fast onto a wall or over a ridge
        public static float WallPace = 0.85f;    // share of Speed up a wall
        public static float TurnPace = 0.35f;    // share of Speed left turning hard
        public static float EdgePace = 0.75f;     // share of Speed left for the moment it rolls over an edge (ground → wall, wall → roof): the feet get round it (the user allowed it)
        public static float UpRate = 4f;         // how fast the body's up follows the surface, 1/s
        public static float HeightRate = 8f;     // how fast it keeps its height over the surface, 1/s
        public static float FeetLean = 1.2f;     // how much the plane of the planted feet tilts the body, against the rays' 1
        public static float FeetHeight = 0.35f;  // share of its height the body takes from its feet

        // ---- The legs ----
        public static float StepMin = 0.22f;     // s, the quickest step: at 60 fps a shorter swing of the stride at a run jumps (a pop past 0.12 m a frame)
        public static float StepMax = 0.28f;     // s, the slowest
        public static float StepHeight = 0.35f;  // m, the arc of a full stride (shorter steps lower; onto a wall more, SpiderLeg.CORNER_LIFT)
        public static float SideArc = 0.25f;     // m the swing bows out to the side
        public static float Hold = 0.9f;         // m a planted foot may fall behind its rest spot before it lifts (short strides at a run: the feet keep their order)
        public static float LandAhead = 0.8f;    // m ahead of its rest spot a foot lands
        public static float FootSpeed = 13f;     // m/s a foot swings
        public static float Astray = 14f;        // deg off its rest bearing a planted foot holds at most (turning on the spot at a run it crossed its neighbour at 20)
        public static int MaxOff = 4;            // feet off the surface at most, as a rule (quicker short strides at a run: 3 left feet lagging)

        private static readonly float[] s_defaults = Snapshot();

        private static float[] Snapshot() => new[]
        {
            BodyHeight, Speed, WalkPace, ReversePace, TurnSpeed, TurnAccel, TiltPace, WallPace, TurnPace, UpRate, HeightRate, FeetLean,
            FeetHeight, StepMin, StepMax, StepHeight, SideArc, Hold, LandAhead, FootSpeed, Astray, MaxOff, EdgePace
        };

        /// <summary>Every number back to its default.</summary>
        public static void Reset()
        {
            float[] d = s_defaults;
            int i = 0;
            BodyHeight = d[i++]; Speed = d[i++]; WalkPace = d[i++]; ReversePace = d[i++]; TurnSpeed = d[i++]; TurnAccel = d[i++]; TiltPace = d[i++];
            WallPace = d[i++]; TurnPace = d[i++]; UpRate = d[i++]; HeightRate = d[i++]; FeetLean = d[i++]; FeetHeight = d[i++];
            StepMin = d[i++]; StepMax = d[i++]; StepHeight = d[i++]; SideArc = d[i++]; Hold = d[i++]; LandAhead = d[i++];
            FootSpeed = d[i++]; Astray = d[i++]; MaxOff = (int)d[i++]; EdgePace = d[i];
        }

        /// <summary>The numbers that differ from the defaults, one per line (for the user's notes).</summary>
        public static string Changes()
        {
            float[] now = Snapshot();
            string[] names =
            {
                "BodyHeight", "Speed", "WalkPace", "ReversePace", "TurnSpeed", "TurnAccel", "TiltPace", "WallPace", "TurnPace", "UpRate",
                "HeightRate", "FeetLean", "FeetHeight", "StepMin", "StepMax", "StepHeight", "SideArc", "Hold", "LandAhead",
                "FootSpeed", "Astray", "MaxOff", "EdgePace"
            };
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < now.Length; i++)
                if (UnityEngine.Mathf.Abs(now[i] - s_defaults[i]) > 1e-4f)
                    text.Append(names[i]).Append(' ').Append(s_defaults[i].ToString("0.###")).Append(" → ")
                        .Append(now[i].ToString("0.###")).Append('\n');
            return text.Length > 0 ? text.ToString() : "всё по умолчанию";
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Reset();
    }
}
