using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The body of <see cref="CentipedeBoss"/>: each segment where the head was, its distance down the track, and a wave
    /// of bending running down it (the user: a snake, not a toy train); the soft ring between two segments; the taper
    /// towards the tail.
    /// </summary>
    public static class CentipedeBodyUseCase
    {
        public const int SEGMENTS = 14;           // the user: shorter...
        public const float SIZE = 1.7f;           // ...and bigger: the whole beast at this scale (its cubes, legs, gaps, height)
        public const float GAP = 0.55f;           // m between two segments along the track
        public const float HEIGHT = 0.5f;         // m, the body over the surface it walks on

        public const float WAVE = 0.6f;           // m (× SIZE) the body swings out to each side (the user: more of a wave)
        public const float WAVE_RATE = 1.8f;      // radians a second (the user: not so frequent)
        public const float WAVE_LAG = 0.3f;       // radians from one segment to the next: a long wave, about two thirds of one down the body

        /// <summary>
        /// The point <paramref name="want"/> m down the track (newest first) and the up and forward there: walks on from the
        /// sample pair <paramref name="k"/> (<paramref name="walked"/> m down so far) to the pair it falls between.
        /// </summary>
        internal static void TrackPoint(List<CentipedeBoss.Sample> track, float want, ref int k, ref float walked, out Vector3 pos, out Vector3 up,
            out Vector3 along)
        {
            while (k < track.Count - 2 && walked + Vector3.Distance(track[k].Position, track[k + 1].Position) < want)
            {
                walked += Vector3.Distance(track[k].Position, track[k + 1].Position);
                k++;
            }
            CentipedeBoss.Sample a = track[k], b = track[Mathf.Min(k + 1, track.Count - 1)];
            float span = Vector3.Distance(a.Position, b.Position);
            float f = span > 1e-4f ? Mathf.Clamp01((want - walked) / span) : 0f;
            pos = Vector3.Lerp(a.Position, b.Position, f);
            up = Vector3.Slerp(a.Up, b.Up, f).normalized;
            along = Vector3.Slerp(a.Forward, b.Forward, f);
        }

        /// <summary>The travelling wave's push on segment <paramref name="segment"/> at time <paramref name="t"/>: out to the side, more towards the tail.</summary>
        public static Vector3 Wave(Vector3 up, Vector3 along, int segment, float t)
        {
            Vector3 side = Vector3.Cross(up, along).normalized;
            float reach = WAVE * SIZE * Mathf.Lerp(0.55f, 1f, segment / (float)(SEGMENTS - 1));
            return side * (Mathf.Sin(t * WAVE_RATE - segment * WAVE_LAG) * reach);
        }

        /// <summary>Facing the segment ahead of it (the head for the first): the chain bends smoothly. Unnormalised.</summary>
        public static Vector3 Facing(Vector3 front, Vector3 pos, Vector3 up, Vector3 along)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(front - pos, up);
            if (fwd.sqrMagnitude < 1e-4f)
                fwd = along;
            return fwd;
        }

        /// <summary>The soft ring halfway to the one ahead: the body is one, no gaps at the bends.</summary>
        public static void LinkPose(Vector3 pos, Vector3 front, Vector3 fwd, Vector3 up, out Vector3 at, out Quaternion rotation)
        {
            Vector3 toFront = front - pos;
            at = pos + toFront * 0.5f;
            rotation = Quaternion.LookRotation(toFront.sqrMagnitude > 1e-4f ? toFront.normalized : fwd.normalized, up);
        }

        /// <summary>How much a segment's plates are narrowed towards the tail.</summary>
        public static float Taper(int segment) => Mathf.Lerp(1f, 0.6f, Mathf.Pow(segment / (float)(SEGMENTS - 1), 1.6f));

        /// <summary>How much a segment's legs are shortened towards the tail.</summary>
        public static float LegTaper(int segment) => Mathf.Lerp(1f, 0.65f, segment / (float)(SEGMENTS - 1));
    }
}
