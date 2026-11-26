using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the tracks in mud (TankTrackMarksBehaviour): how fast a track runs over the ground, how many clumps
    /// it throws and shoves aside, where they leave and how they fly, and how much dirt cakes onto the tank. Stateless:
    /// the clumps owed belong to each side and come in by ref. The ruts' geometry is <see cref="TrackMarkMath"/>.
    /// </summary>
    public static class TankTrackMarksUseCase
    {
        /// <summary>Share of the mud one pass presses away.</summary>
        public const float PASS_DEPTH = 0.5f;

        /// <summary>Slowest (m/s) a track counts as rolling onto fresh ground; slower is a jitter.</summary>
        public const float MIN_SPEED = 0.05f;

        /// <summary>
        /// Furthest (m) a lead may get past its frontier at once and still be swept rather than
        /// jumped. More than a wheel's spacing (≈ 0.5 m): the end wheel landing again moves the
        /// lead that far in one frame.
        /// </summary>
        public const float MAX_STEP = 1.5f;

        /// <summary>Track width (m) if the rig has no links to read it from.</summary>
        public const float DEFAULT_WIDTH = 0.5f;

        /// <summary>Clumps a track throws per metre it rolls over the mud.</summary>
        public const float CLUMPS_PER_METRE = 0.8f;

        /// <summary>Fewest clumps a second a rolling track throws, however slowly it creeps.</summary>
        public const float MIN_CLUMPS_PER_SECOND = 0.5f;

        /// <summary>Share of the track's speed a clump leaves the trailing end with, backwards.</summary>
        public const float CLUMP_BACK = 0.15f;

        /// <summary>Backward speed (m/s) a clump gets on top of that: they fly back even when crawling.</summary>
        public const float THROW_BACK_MIN = 0.3f;
        public const float THROW_BACK_MAX = 0.9f;

        /// <summary>Share of thrown clumps that drop back into the rut instead of past it.</summary>
        public const float INTO_RUT_SHARE = 0.5f;

        /// <summary>Outward speed (m/s) of a thrown clump: enough to land past the rut's berm, not far beyond.</summary>
        public const float THROW_SIDE_MIN = 0.9f;
        public const float THROW_SIDE_MAX = 1.4f;

        /// <summary>Upward speed (m/s) of a thrown clump: a short, low arc: heavy wet mud drops close by.</summary>
        public const float THROW_UP_MIN = 1.4f;
        public const float THROW_UP_MAX = 2f;

        /// <summary>Slowest yaw rate (rad/s) at which the ends of a track slide sideways.</summary>
        public const float MIN_YAW_RATE = 0.05f;

        /// <summary>
        /// Clumps an end of a track shoves aside per metre it slides sideways in a turn. Sliding
        /// ploughs far more mud than rolling.
        /// </summary>
        public const float SCRAPE_PER_METRE = 1.2f;

        /// <summary>Share of the slide's speed a scraped clump leaves with, outwards.</summary>
        public const float SCRAPE_OUT = 0.25f;

        /// <summary>
        /// Sideways speed (m/s) range a chunk leaves the track's outer edge with: enough to clear the
        /// rut and its berm (≈ 0.5–1 m out) instead of dropping back onto it.
        /// </summary>
        public const float CLUMP_OUT_MIN = 0.8f;
        public const float CLUMP_OUT_MAX = 1.4f;

        /// <summary>Random spread (m/s) on a chunk's velocity.</summary>
        public const float CLUMP_SPREAD = 0.2f;

        /// <summary>Dirt (TankDirtBehaviour; 1 = most spots) per metre a track rolls on mud.</summary>
        public const float DIRT_PER_ROLLED_METRE = 0.012f;

        /// <summary>Dirt per metre a track end slides sideways on mud.</summary>
        public const float DIRT_PER_SLID_METRE = 0.045f;

        /// <summary>
        /// How fast a track runs over the ground: a point on the left track moves forward faster in a right turn, and
        /// the reverse. Below <see cref="MIN_SPEED"/> it is a jitter: 0.
        /// </summary>
        public static float TrackSpeed(float speed, int sign, float yawRate, float halfTrack)
        {
            float trackSpeed = speed - sign * yawRate * halfTrack;
            return Mathf.Abs(trackSpeed) < MIN_SPEED ? 0f : trackSpeed;
        }

        /// <summary>Clumps a rolling track throws this frame: per metre rolled, and a trickle however slowly it creeps.</summary>
        public static int ClumpsToThrow(ref float owed, float trackSpeed, float deltaTime)
        {
            float rolled = Mathf.Abs(trackSpeed) * deltaTime;
            return TimerUseCase.TakeWhole(ref owed, Mathf.Max(rolled * CLUMPS_PER_METRE, MIN_CLUMPS_PER_SECOND * deltaTime));
        }

        /// <summary>The way out past the track's outer edge, for side <paramref name="sign"/> (-1 left, 1 right).</summary>
        public static Vector3 Outward(Vector3 up, Vector3 forward, int sign) => Vector3.Cross(up, forward) * sign;

        /// <summary>
        /// One clump flung off the trailing end: most from the track's outer edge, out past the rut and its berm; some
        /// drop straight back into the rut behind. A little back, up in a short heavy arc.
        /// </summary>
        public static void ThrownClump(Vector3 trailing, Vector3 up, Vector3 outward, Vector3 back, float speed, float width,
            out Vector3 at, out Vector3 velocity)
        {
            bool intoRut = Random.value < INTO_RUT_SHARE;
            at = trailing + up * 0.15f + outward * (width * (intoRut ? Random.Range(-0.3f, 0.3f) : Random.Range(0.5f, 0.8f)));
            float sideways = intoRut ? Random.Range(-0.15f, 0.15f) : Random.Range(THROW_SIDE_MIN, THROW_SIDE_MAX);
            velocity = back * (speed * CLUMP_BACK + Random.Range(THROW_BACK_MIN, THROW_BACK_MAX))
                       + outward * sideways
                       + up * (Random.Range(THROW_UP_MIN, THROW_UP_MAX) + speed * 0.05f);
        }

        /// <summary>Whether the tank turns fast enough for the track ends to slide.</summary>
        public static bool Slides(float yawRate) => Mathf.Abs(yawRate) >= MIN_YAW_RATE;

        /// <summary>The sideways velocity of a track end at <paramref name="at"/> as the hull spins round <paramref name="pivot"/>.</summary>
        public static Vector3 EndSlide(Vector3 at, Vector3 pivot, Vector3 up, float yawRate)
        {
            Vector3 slide = Vector3.Cross(up * yawRate, at - pivot);
            return slide - up * Vector3.Dot(slide, up);
        }

        /// <summary>Clumps an end shoves aside after sliding <paramref name="distance"/> metres.</summary>
        public static int ClumpsToScrape(ref float owed, float distance)
        {
            return TimerUseCase.TakeWhole(ref owed, distance * SCRAPE_PER_METRE);
        }

        /// <summary>One chunk shoved aside by a sliding end: out past the outer edge, ahead or behind the way it slides.</summary>
        public static void ScrapedClump(Vector3 at, Vector3 slide, float speed, Vector3 up, Vector3 forward, Vector3 outward,
            float width, out Vector3 from, out Vector3 velocity)
        {
            Vector3 along = forward * (Vector3.Dot(slide, forward) * 0.5f);
            velocity = outward * (speed * SCRAPE_OUT + Random.Range(CLUMP_OUT_MIN, CLUMP_OUT_MAX)) + along + up * (1.2f + speed * 0.15f);
            from = at + up * 0.12f + outward * (width * Random.Range(0.4f, 0.7f));
        }

        /// <summary>Dirt caked onto the tank by a side this frame: by the metres rolled and slid on mud.</summary>
        public static float Dirt(float trackSpeed, float deltaTime, float slid) =>
            Mathf.Abs(trackSpeed) * deltaTime * DIRT_PER_ROLLED_METRE + slid * DIRT_PER_SLID_METRE;
    }
}
