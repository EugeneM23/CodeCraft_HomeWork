using System.Collections.ObjectModel;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// How body parts the tank drives over burst from under its tracks (TankSquashBehaviour): the band under the hull
    /// they are looked for in, which side the goo flies to, how many drops a piece gives and how far they reach.
    /// </summary>
    public static class TankSquashUseCase
    {
        /// <summary>Below this speed (m/s) nothing is run over.</summary>
        public const float MIN_SPEED = 0.4f;

        /// <summary>The band under the hull, from this far below its bottom to this far above it (m).</summary>
        public const float BELOW = 0.4f;
        public const float ABOVE = 0.9f;

        /// <summary>The band reaches this far (m) past the hull's front and back: what the tracks roll onto.</summary>
        public const float AHEAD = 0.3f;

        /// <summary>Drops of goo per m³ of a squashed piece, and the fewest and most a piece gives.</summary>
        public const float DROPS_PER_VOLUME = 60f;
        public const int MIN_DROPS = 42;
        public const int MAX_DROPS = 90;

        public const float GOO_SPEED = 6f;
        public const float GOO_SIZE = 0.1f;

        /// <summary>Volume (m³) of a part that splatters the tank's side at the most.</summary>
        public const float HEAVY_VOLUME = 0.25f;

        /// <summary>Share of the tank's velocity the goo carries.</summary>
        public const float INHERIT = 0.25f;

        /// <summary>Fewest cubes of a crushed piece of gore (VoxelDebris.FleshBurst) that bursts into goo: a lone drop just goes.</summary>
        public const int MIN_BURST_CUBES = 4;

        /// <summary>Blood, meat and a little green skin: what a burst body part is. Handed to VoxelSpray here only.</summary>
        private static readonly Color32[] GooPalette =
        {
            new Color(0.62f, 0.04f, 0.03f), new Color(0.45f, 0.03f, 0.02f), new Color(0.62f, 0.04f, 0.03f),
            new Color(0.55f, 0.12f, 0.12f), new Color(0.70f, 0.28f, 0.28f), new Color(0.36f, 0.55f, 0.24f)
        };

        /// <summary>The goo's colours, read-only.</summary>
        public static readonly ReadOnlyCollection<Color32> Goo = System.Array.AsReadOnly(GooPalette);

        /// <summary>
        /// A piece of voxel flesh the tracks ran over: a splash of goo out to the side of the hull it lay on, and blood on
        /// the track that ran over it, which leaves red prints for a while.
        /// </summary>
        /// <param name="piece">The piece's bounds (VoxelCorpses.Squash).</param>
        /// <param name="hullCentre">The hull box's centre in the world.</param>
        /// <param name="right">The hull's right.</param>
        public static void SquashPiece(Bounds piece, Vector3 hullCentre, Vector3 right, Vector3 tankVelocity)
        {
            Vector3 side = Side(piece.center, hullCentre, right);
            Vector3 size = piece.size;
            float volume = size.x * size.y * size.z;
            VoxelSpray.Goo(piece.center, Vector3.up + side * 0.7f, Drops(volume), GOO_SPEED, 0.45f, GooPalette, GOO_SIZE,
                tankVelocity * INHERIT, Mathf.Min(0.3f, piece.extents.magnitude * 0.5f));
            TankBloodStains.Squash(new Vector3(piece.center.x, piece.min.y, piece.center.z), Stain(volume));
        }

        /// <summary>
        /// A piece of gore lying as debris that a road wheel crushed (VoxelDebris.FleshBurst): goo out to the side it was
        /// on, and the blood on that track, as for a piece of flesh (<see cref="SquashPiece"/>).
        /// </summary>
        public static void BurstPiece(Vector3 centre, float volume, Vector3 hullCentre, Vector3 right, Vector3 tankVelocity)
        {
            Vector3 side = Side(centre, hullCentre, right);
            float reach = BurstReach(volume);
            VoxelSpray.Goo(centre + Vector3.up * 0.1f, Vector3.up + side * 0.7f, Drops(volume), GOO_SPEED, 0.45f, GooPalette,
                GOO_SIZE, tankVelocity * INHERIT, reach);
            TankBloodStains.Squash(centre - Vector3.up * reach, Mathf.Max(Stain(volume), 0.3f));
        }

        /// <summary>The tank runs things over only while it moves at least <see cref="MIN_SPEED"/>.</summary>
        public static bool IsRunningOver(Vector3 velocity) => !(velocity.sqrMagnitude < MIN_SPEED * MIN_SPEED);

        /// <summary>A crushed piece of gore lying as debris bursts into goo once it has <see cref="MIN_BURST_CUBES"/>.</summary>
        public static bool Bursts(int cubes) => cubes >= MIN_BURST_CUBES;

        /// <summary>
        /// The low band under the hull the tracks crush flesh in: from <see cref="BELOW"/> under the hull's bottom to
        /// <see cref="ABOVE"/> over it, and <see cref="AHEAD"/> past its front and back.
        /// </summary>
        /// <param name="centre">The hull box's centre in the world.</param>
        /// <param name="half">The hull box's half size in the world.</param>
        /// <param name="up">The hull's up.</param>
        public static void Band(Vector3 centre, Vector3 half, Vector3 up, out Vector3 bandCentre, out Vector3 bandHalf)
        {
            Vector3 bottom = centre - up * half.y;
            bandHalf = new Vector3(half.x, (BELOW + ABOVE) * 0.5f, half.z + AHEAD);
            bandCentre = bottom + up * ((ABOVE - BELOW) * 0.5f);
        }

        /// <summary>The hull's side the piece at <paramref name="piece"/> lies on: the goo flies out that way.</summary>
        public static Vector3 Side(Vector3 piece, Vector3 hullCentre, Vector3 right) =>
            right * Mathf.Sign(Vector3.Dot(piece - hullCentre, right));

        /// <summary>Drops of goo a piece of <paramref name="volume"/> m³ gives, within <see cref="MIN_DROPS"/>..<see cref="MAX_DROPS"/>.</summary>
        public static int Drops(float volume) =>
            Mathf.Clamp(Mathf.RoundToInt(volume * DROPS_PER_VOLUME), MIN_DROPS, MAX_DROPS);

        /// <summary>How far (m) the goo of a piece of gore lying as debris starts from its middle: half its size, at most 0.3.</summary>
        public static float BurstReach(float volume) =>
            Mathf.Min(0.3f, Mathf.Pow(Mathf.Max(volume, 1e-6f), 1f / 3f) * 0.5f);

        /// <summary>How much blood the track that ran over a piece of <paramref name="volume"/> m³ takes (TankBloodStains.Squash).</summary>
        public static float Stain(float volume) => volume / HEAVY_VOLUME;
    }
}
