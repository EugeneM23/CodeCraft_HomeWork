using System.Collections.Generic;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The head of <see cref="CentipedeBoss"/>: it walks any surface the spider's way (rays under it, ahead of it and round
    /// an edge, its up turning to the mean normal), winding from side to side like a snake, and leaves the track the body
    /// follows.
    /// </summary>
    public static class CentipedeHeadUseCase
    {
        public const float SPEED = 5f;             // m/s
        public const float TURN_SPEED = 150f;      // deg/s
        public const float WIND = 42f;             // deg the head swings from side to side
        public const float UP_RATE = 6f;
        public const float HEIGHT_RATE = 10f;
        public const float PROBE_AHEAD = 1.4f;
        public const float PROBE_FORWARD = 1f;
        public const float GRAVITY = 18f;

        /// <summary>
        /// Turns the forward towards <paramref name="want"/>, swayed from side to side (the user: a snake's head, not a toy -
        /// a sway that is never quite even, its own drift on a slow sway, in step with the body's wave one beat ahead of
        /// the first segment, so the bend runs head to tail as one); then kept on the plane of <paramref name="up"/>.
        /// </summary>
        public static void Steer(ref Vector3 forward, Vector3 up, Vector3 want, float t, float dt)
        {
            if (want.sqrMagnitude > 1e-4f)
            {
                float sway = Mathf.Cos(t * CentipedeBodyUseCase.WAVE_RATE + CentipedeBodyUseCase.WAVE_LAG) * 1f + (Mathf.PerlinNoise(t * 0.5f, 3.1f) - 0.5f) * 0.8f;
                want = Quaternion.AngleAxis(sway * WIND, up) * want;
                forward = Vector3.RotateTowards(forward, want, TURN_SPEED * Mathf.Deg2Rad * dt, 0f);
            }
            forward = Vector3.ProjectOnPlane(forward, up).normalized;
        }

        /// <summary>
        /// The surface round the head at <paramref name="p"/>: the sum of the normals its up should turn to, the point
        /// under it (<paramref name="hasSurface"/>), how far a wall ahead is (<paramref name="ahead"/>).
        /// </summary>
        public static Vector3 Sense(RaycastHit[] hits, Vector3 p, Vector3 up, Vector3 forward, out bool hasSurface, out Vector3 surface, out float ahead)
        {
            const float size = CentipedeBodyUseCase.SIZE, height = CentipedeBodyUseCase.HEIGHT;
            Vector3 normals = Vector3.zero;
            hasSurface = false;
            surface = default;
            ahead = float.MaxValue;
            if (SpiderSurfaceUseCase.Cast(hits, p + up * 0.4f, -up, height * size * 3f, out RaycastHit hit))
            {
                normals += hit.normal;
                surface = hit.point;
                hasSurface = true;
            }
            if (SpiderSurfaceUseCase.Cast(hits, p, forward, PROBE_AHEAD * size, out hit))
            {
                ahead = hit.distance;
                normals += hit.normal * ((1f - hit.distance / (PROBE_AHEAD * size)) * 3f);
            }
            if (ahead > PROBE_FORWARD * size)
            {
                Vector3 front = p + forward * (PROBE_FORWARD * size);
                if (SpiderSurfaceUseCase.Cast(hits, front + up * 0.4f, -up, height * size * 3f, out hit))
                {
                    normals += hit.normal * 0.7f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
                else if (SpiderSurfaceUseCase.Cast(hits, front - up * (height * size + 0.5f), -forward, PROBE_FORWARD * size * 2f, out hit))
                {
                    normals += hit.normal * 1.5f;
                    if (!hasSurface)
                    {
                        surface = hit.point;
                        hasSurface = true;
                    }
                }
            }
            return normals;
        }

        /// <summary>
        /// Moves the head this frame: on a surface its up turns to <paramref name="normals"/>, it goes on along its forward
        /// (unless a wall is right ahead) and eases to its height over the surface; with nothing under it it falls.
        /// </summary>
        public static void Move(ref Vector3 p, ref Vector3 up, ref Vector3 forward, ref Vector3 fall, Vector3 normals, bool hasSurface,
            Vector3 surface, float ahead, float dt)
        {
            const float size = CentipedeBodyUseCase.SIZE, height = CentipedeBodyUseCase.HEIGHT;
            if (hasSurface && normals.sqrMagnitude > 1e-4f)
            {
                fall = Vector3.zero;
                SpiderBodyUseCase.Turn(ref up, ref forward, normals.normalized, 1f - Mathf.Exp(-UP_RATE * dt));
                if (ahead > height * size * 0.8f)
                    p += forward * (SPEED * dt); // smooth: no dashes (the user)
                p = Vector3.Lerp(p, surface + up * (height * size), 1f - Mathf.Exp(-HEIGHT_RATE * dt));
            }
            else
            {
                fall += Vector3.down * (GRAVITY * dt);
                p += fall * dt;
                SpiderBodyUseCase.Turn(ref up, ref forward, Vector3.up, 1f - Mathf.Exp(-3f * dt));
            }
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
                if (length > (CentipedeBodyUseCase.SEGMENTS + 2) * CentipedeBodyUseCase.GAP * CentipedeBodyUseCase.SIZE)
                {
                    track.RemoveRange(i + 1, track.Count - i - 1);
                    break;
                }
            }
        }
    }
}
