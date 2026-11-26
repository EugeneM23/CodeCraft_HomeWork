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

        // ---- The head walks any surface the spider's way (SurfaceWalkUseCase), winding like a snake ----

        public const float TURN_SPEED = 150f;      // deg/s
        public const float WIND = 42f;             // deg the head swings from side to side

        /// <summary>How the head feels and moves (SurfaceWalkUseCase), at its scale.</summary>
        public static readonly SurfaceWalker WALKER = new()
        {
            probeAhead = 1.4f * SIZE, probeForward = 1f * SIZE, height = HEIGHT * SIZE, speed = 5f, upRate = 6f, heightRate = 10f, gravity = 18f
        };

        /// <summary>Its legs' gait (LegGaitUseCase.Step): quick short steps rippling down the body.</summary>
        public static readonly LegStride STRIDE = new()
        {
            stepTime = 0.16f, stepDistance = 0.45f, stepHeight = 0.3f, spread = 1.05f, height = HEIGHT, hipOut = 0.45f, kneeRise = 0.35f,
            kneeOut = 0.1f, size = SIZE
        };

        /// <summary>
        /// Turns the head's forward towards <paramref name="want"/>, swayed from side to side (the user: a snake's head, not a
        /// toy - a sway that is never quite even, its own drift on a slow sway, in step with the body's wave one beat ahead of
        /// the first segment, so the bend runs head to tail as one); then kept on the plane of <paramref name="up"/>.
        /// </summary>
        public static void Steer(ref Vector3 forward, Vector3 up, Vector3 want, float t, float dt)
        {
            if (want.sqrMagnitude > 1e-4f)
            {
                float sway = Mathf.Cos(t * WAVE_RATE + WAVE_LAG) * 1f + (Mathf.PerlinNoise(t * 0.5f, 3.1f) - 0.5f) * 0.8f;
                want = Quaternion.AngleAxis(sway * WIND, up) * want;
                forward = Vector3.RotateTowards(forward, want, TURN_SPEED * Mathf.Deg2Rad * dt, 0f);
            }
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
        }

        /// <summary>
        /// The head's track (newest first): a point every few centimetres, as long as the body and a little; a head that
        /// hardly moved only turns its newest point.
        /// </summary>
        internal static void Record(List<CentipedeBoss.Sample> track, Vector3 p, Vector3 up, Vector3 forward)
        {
            if (track.Count > 0 && (p - track[0].Position).sqrMagnitude < 0.05f * 0.05f)
            {
                track[0] = new CentipedeBoss.Sample { Position = track[0].Position, Up = up, Forward = forward };
                return;
            }
            track.Insert(0, new CentipedeBoss.Sample { Position = p, Up = up, Forward = forward });
            // Keep just what the body needs (and a little).
            float length = 0f;
            for (int i = 1; i < track.Count; i++)
            {
                length += Vector3.Distance(track[i - 1].Position, track[i].Position);
                if (length > (SEGMENTS + 2) * GAP * SIZE)
                {
                    track.RemoveRange(i + 1, track.Count - i - 1);
                    break;
                }
            }
        }

        // ---- One frame of the whole beast (CentipedeHeadBehaviour, CentipedeBodyBehaviour) ----

        /// <summary>
        /// The head's frame: its up handed to its agent, the agent's goal taken (<paramref name="goal"/>, null: it keeps
        /// its own), then towards it on the plane it is on, winding from side to side, over any surface (the spider's
        /// way, <see cref="SurfaceWalkUseCase"/>); where it went is recorded on the track.
        /// </summary>
        public static void Walk(CentipedeBodyState c, Atomic.Elements.IValue<Vector3> goal, Vector2 mapMin, Vector2 mapMax,
            float time, float dt)
        {
            if (dt <= 0f)
                return;
            if (c.agentUp.Value != c.up)
                c.agentUp.Value = c.up;
            if (goal != null)
                c.goal = goal.Value;
            Vector3 p = c.head.position;

            Vector3 want = SurfaceWalkUseCase.Toward(c.goal, p, c.up, mapMin, mapMax);
            Steer(ref c.forward, c.up, want, time, dt);
            Vector3 normals = SurfaceWalkUseCase.Sense(c.hits, WALKER, p, c.up, c.forward, out bool hasSurface, out Vector3 surface, out float ahead);
            SurfaceWalkUseCase.Move(WALKER, ref p, ref c.up, ref c.forward, ref c.fall, normals, hasSurface, surface, ahead, dt);

            c.head.SetPositionAndRotation(p, Quaternion.LookRotation(c.forward, c.up));
            Record(c.track, p, c.up, c.forward);
        }

        /// <summary>
        /// The body's frame: each segment where the head was, its distance down the track, with a wave of bending running
        /// down it (the user: a snake, not a toy train), the soft links between them, then each segment's pair of legs
        /// stepping (<see cref="LegGaitUseCase.Step"/>, a ripple from the head to the tail).
        /// </summary>
        public static void Follow(CentipedeBodyState c, float time, float dt)
        {
            if (c.segments == null || c.track.Count < 2)
                return;
            int k = 0;
            float walked = 0f;
            for (int s = 0; s < SEGMENTS; s++)
            {
                TrackPoint(c.track, (s + 1) * GAP * SIZE, ref k, ref walked, out Vector3 pos, out Vector3 up, out Vector3 along);
                pos += Wave(up, along, s, time);

                Vector3 front = s == 0 ? c.head.position : c.segments[s - 1].Root.position;
                Vector3 fwd = Facing(front, pos, up, along);
                CentipedeBoss.Segment seg = c.segments[s];
                Vector3 last = seg.Root.position;
                seg.Root.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, up));
                seg.Velocity = dt > 0f ? (pos - last) / dt : Vector3.zero;
                LinkPose(pos, front, fwd, up, out Vector3 linkAt, out Quaternion linkTurn);
                seg.Link.SetPositionAndRotation(linkAt, linkTurn);
            }

            for (int s = 0; s < SEGMENTS; s++)
                Legs(c, s, dt);
        }

        // A segment's legs: real steps, each put as two pieces hip - knee - foot.
        private static void Legs(CentipedeBodyState c, int index, float dt)
        {
            CentipedeBoss.Segment seg = c.segments[index];
            Transform root = seg.Root;
            float taper = LegTaper(index);
            Vector3 up = root.up;
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                SteppingFoot[] feet = seg.Legs;
                LegGaitUseCase.Step(c.hits, STRIDE, feet[side], feet[1 - side],
                    index == 0 ? null : c.segments[index - 1].Legs[side], index == SEGMENTS - 1 ? null : c.segments[index + 1].Legs[side],
                    root, seg.Velocity, sx, taper, dt);
                Vector3 foot = seg.Legs[side].Foot;
                LegGaitUseCase.Joints(STRIDE, root, sx, taper, foot, out Vector3 hip, out Vector3 knee);
                Place(seg.Upper[side], hip, knee, up);
                Place(seg.Lower[side], knee, foot, up);
            }
        }

        // A leg piece from a to b (its box runs one unit along its local z, scaled to the length).
        private static void Place(Transform part, Vector3 a, Vector3 b, Vector3 up)
        {
            if (!LegGaitUseCase.PartPose(a, b, up, part.parent.lossyScale.z, out Quaternion rotation, out float scaleZ))
                return;
            part.SetPositionAndRotation(a, rotation);
            part.localScale = new Vector3(1f, 1f, scaleZ); // the beast is scaled (SIZE)
        }

        /// <summary>The body laid out straight behind the head at <paramref name="at"/> along <paramref name="forward"/> (a new centipede).</summary>
        public static void LayOut(System.Collections.Generic.List<CentipedeBoss.Sample> track, Vector3 at, Vector3 forward)
        {
            for (int i = 0; i <= SEGMENTS + 2; i++)
                track.Add(new CentipedeBoss.Sample { Position = at - forward * (i * GAP * SIZE), Up = Vector3.up, Forward = forward });
        }
    }
}
