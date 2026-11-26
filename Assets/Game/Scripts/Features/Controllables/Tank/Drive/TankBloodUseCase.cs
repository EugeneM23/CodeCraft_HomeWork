using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the tank's blood (TankBloodBehaviour): how the waiting stains join and queue, how many are laid a
    /// physics step, which skin parts a squash bloodies, which colour a stain takes, and the box goo is caught in.
    /// Stateless: the queue and its head and count belong to the behaviour and come in as parameters.
    /// </summary>
    public static class TankBloodUseCase
    {
        /// <summary>
        /// Stains laid a physics step at most. A Paint itself is cheap, but every skin chunk it touches is rebuilt that
        /// frame: three keep a crush burst under the horde benchmark's p95; a squash's stains go on over a few tenths of a second.
        /// </summary>
        public const int STAINS_PER_STEP = 3;

        /// <summary>
        /// Past <see cref="STAINS_PER_STEP"/>, one more a step for every this many waiting (up to <see cref="MAX_STAINS_PER_STEP"/>):
        /// a squash fountain landing on the deck in half a second (hundreds of drops) is laid in a few tenths, not lost.
        /// </summary>
        public const int BACKLOG_PER_STAIN = 12;
        public const int MAX_STAINS_PER_STEP = 8;

        /// <summary>A splat this close (m, in the tank's frame) to one still waiting joins it (a bigger splat) instead of queueing.</summary>
        public const float MERGE_DISTANCE = 0.2f;
        /// <summary>How many of the newest waiting stains a splat looks at to join.</summary>
        public const int MERGE_LOOK = 64;
        public const float MAX_MERGED_RADIUS = 0.2f;

        /// <summary>Squashes (track stains) laid a step at most, and how near (m) two under one track join.</summary>
        public const int TRACK_STAINS_PER_STEP = 2;
        public const float TRACK_MERGE_DISTANCE = 1f;

        /// <summary>Share of the voxels in a stain's sphere that take the blood: a speckled splat, not a ball.</summary>
        public const float PAINT_CHANCE = 0.55f;
        public const float CLOT_CHANCE = 0.3f;

        /// <summary>How far (m) past the skin's bounds goo is caught: what the hull would meet a step later.</summary>
        public const float CATCH_PAD = 0.15f;

        /// <summary>Dark reds: fresh, darker, almost black. Few, as every colour takes a palette slot of a skin part.</summary>
        public static readonly Color32[] Blood =
        {
            new Color(0.34f, 0.025f, 0.02f), new Color(0.24f, 0.015f, 0.012f), new Color(0.15f, 0.01f, 0.008f)
        };

        /// <summary>A stain waiting to be laid, in the tank's frame.</summary>
        public struct LocalStain
        {
            public Vector3 Local;
            public float Radius;
            public bool Clots;
            public bool Track;
            public float Amount;
            public bool Slime;
        }

        /// <summary>A stain taken from the shared list, its point already in the tank's frame.</summary>
        public static LocalStain ToLocal(in TankBloodStains.Stain stain, Vector3 local) => new()
        {
            Local = local, Radius = stain.Radius, Clots = stain.Clots, Track = stain.Track, Amount = stain.Amount, Slime = stain.Slime
        };

        /// <summary>Stains to lay this step for <paramref name="waiting"/> in the queue.</summary>
        public static int StepBudget(int waiting) => Mathf.Min(MAX_STAINS_PER_STEP, STAINS_PER_STEP + waiting / BACKLOG_PER_STAIN);

        /// <summary>
        /// Puts a stain into the ring queue. A splat right by one still waiting joins it (a fountain's drops land in clumps,
        /// and each costs a skin repaint); squashes under one track a metre apart join (the track is as bloody, its parts
        /// painted once). A full queue drops its oldest.
        /// </summary>
        public static void Enqueue(LocalStain[] queue, ref int head, ref int count, in LocalStain stain)
        {
            if (!stain.Track)
            {
                for (int k = 0; k < MERGE_LOOK && k < count; k++)
                {
                    int j = (head + count - 1 - k) % queue.Length;
                    LocalStain other = queue[j];
                    if (other.Track || (other.Local - stain.Local).sqrMagnitude > MERGE_DISTANCE * MERGE_DISTANCE)
                        continue;
                    other.Radius = Mathf.Min(MAX_MERGED_RADIUS, Mathf.Max(other.Radius, stain.Radius) * 1.08f);
                    other.Clots |= stain.Clots;
                    queue[j] = other;
                    return;
                }
            }
            else
            {
                for (int k = 0; k < MERGE_LOOK && k < count; k++)
                {
                    int j = (head + count - 1 - k) % queue.Length;
                    LocalStain other = queue[j];
                    if (!other.Track || Mathf.Sign(other.Local.x) != Mathf.Sign(stain.Local.x) ||
                        (other.Local - stain.Local).sqrMagnitude > TRACK_MERGE_DISTANCE * TRACK_MERGE_DISTANCE)
                        continue;
                    other.Amount = Mathf.Min(1f, Mathf.Max(other.Amount, stain.Amount) + 0.1f);
                    queue[j] = other;
                    return;
                }
            }

            if (count == queue.Length)
            {
                head = (head + 1) % queue.Length;
                count--;
            }

            queue[(head + count) % queue.Length] = stain;
            count++;
        }

        /// <summary>
        /// Takes the oldest stain, unless it is a squash and <see cref="TRACK_STAINS_PER_STEP"/> were laid this step already
        /// (a squash paints a big sphere of the track's parts: the rest wait their turn).
        /// </summary>
        public static bool TryDequeue(LocalStain[] queue, ref int head, ref int count, ref int tracks, out LocalStain stain)
        {
            stain = default;
            if (count == 0)
                return false;
            LocalStain next = queue[head];
            if (next.Track && tracks >= TRACK_STAINS_PER_STEP)
                return false;
            if (next.Track)
                tracks++;
            head = (head + 1) % queue.Length;
            count--;
            stain = next;
            return true;
        }

        /// <summary>Whether a skin part belongs to a track (its parent is named Track*): the only parts a squash bloodies.</summary>
        public static bool IsTrackPart(string parentName) => parentName != null && parentName.StartsWith("Track");

        /// <summary>A blood colour for a stain.</summary>
        public static Color32 PickBlood() => Blood[Random.Range(0, Blood.Length)];

        /// <summary>Whether a part whose bounds lie <paramref name="sqrDistance"/> from a stain is inside its sphere.</summary>
        public static bool Reaches(float sqrDistance, float radius) => sqrDistance <= radius * radius;

        /// <summary>
        /// One step toward the tank's middle, for a stain that found no skin under it (goo thrown at the side): 0.8 of its
        /// radius a step.
        /// </summary>
        public static Vector3 MarchStep(Vector3 point, Vector3 middle, float radius)
        {
            Vector3 toMiddle = middle - point;
            float distance = toMiddle.magnitude;
            return distance > 1e-3f ? toMiddle / distance * (radius * 0.8f) : Vector3.zero;
        }

        /// <summary>Corner <paramref name="k"/> (0..7) of a box.</summary>
        public static Vector3 Corner(Bounds box, int k)
        {
            Vector3 c = box.center;
            Vector3 e = box.extents;
            return c + new Vector3((k & 1) != 0 ? e.x : -e.x, (k & 2) != 0 ? e.y : -e.y, (k & 4) != 0 ? e.z : -e.z);
        }

        /// <summary>Grows the catch box by a point (the first point starts it).</summary>
        public static void Grow(ref Bounds box, ref bool any, Vector3 local)
        {
            if (!any)
            {
                box = new Bounds(local, Vector3.zero);
                any = true;
            }
            else
            {
                box.Encapsulate(local);
            }
        }

        /// <summary>The skin's box padded by <see cref="CATCH_PAD"/> on every side: the box goo is caught in.</summary>
        public static Bounds Pad(Bounds box)
        {
            box.Expand(CATCH_PAD * 2f);
            return box;
        }
    }
}
