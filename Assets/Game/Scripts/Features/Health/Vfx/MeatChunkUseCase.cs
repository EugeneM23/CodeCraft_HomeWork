using System.Collections.Generic;
using Game.Voxels;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game
{
    /// <summary>
    /// The bits of meat a death and an HE hit throw up and to the sides (the user, 2026-11-26: «квадратными физиками…
    /// цвета крови и оставлять их после падения»): physics cubes from a pool (<see cref="MeatChunks"/>) that fly, fall and
    /// roll; one that has lain still a moment leaves the physics and lies on as a drawn cube for good, the oldest going
    /// past the limit (<see cref="MeatLook.lying"/>). Stateless: the pool and the ring are the view's.
    /// </summary>
    public static class MeatChunkUseCase
    {
        /// <summary>A bit slower than these (m/s, rad/s) is still; still this long (s), it lies for good.</summary>
        public const float STILL_SPEED = 0.15f;
        public const float STILL_SPIN = 0.5f;
        public const float SETTLE_TIME = 0.35f;

        /// <summary>A bit in flight longer than this (s) lies where it is (one caught rocking on an edge).</summary>
        public const float MAX_FLIGHT = 8f;

        /// <summary>A bit fallen this low (off the world) goes, laid nowhere.</summary>
        public const float LOST_Y = -100f;

        /// <summary>How many bits a share of a burst throws (1: a whole one, <see cref="MeatLook.pieces"/>).</summary>
        public static int Pieces(float share, int pieces) => Mathf.Max(0, Mathf.RoundToInt(pieces * share));

        /// <summary>
        /// The colours the bits take: the creature's own when it bleeds slime (the cockroaches), else the blood palette
        /// (<see cref="TankBloodUseCase.Blood"/>).
        /// </summary>
        public static IReadOnlyList<Color32> Palette(IReadOnlyList<Color32> colors)
        {
            if (colors != null && colors.Count > 0)
            {
                Color32 c = colors[0];
                if (VoxelBlood.IsBlood(c) && VoxelBlood.ShadeOf(new float4(c.r, c.g, c.b, 255f) / 255f) >= VoxelBlood.SLIME)
                    return colors;
            }

            return TankBloodUseCase.Blood;
        }

        /// <summary>A cube's instance colour (_InstColor) from a palette colour, as the debris takes it.</summary>
        public static Vector4 InstanceColor(Color32 color)
        {
            Color c = color;
            return new Vector4(c.r, c.g, c.b, c.a);
        }

        /// <summary>
        /// Throws <paramref name="share"/> of a burst at <paramref name="at"/> along <paramref name="direction"/>.
        /// Returns how many flew (fewer when the pool is all in flight).
        /// </summary>
        public static int Throw(MeatChunks meat, Vector3 at, Vector3 direction, float share, IReadOnlyList<Color32> colors,
            MeatLook look)
        {
            int count = Pieces(share, look.pieces);
            IReadOnlyList<Color32> palette = Palette(colors);
            Vector3 aim = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            int thrown = 0;
            for (int i = 0; i < count; i++)
            {
                int slot = FreeSlot(meat);
                if (slot < 0)
                    break;
                Vector3 heading = (aim + Random.insideUnitSphere * look.spread).normalized;
                float size = look.size * Random.Range(0.7f, 1.3f);
                Launch(meat, slot, at + Random.insideUnitSphere * 0.15f, heading * (look.speed * Random.Range(0.6f, 1.2f)),
                    size, InstanceColor(palette[Random.Range(0, palette.Count)]));
                thrown++;
            }

            return thrown;
        }

        /// <summary>The first slot of the pool not in flight, -1 when all are.</summary>
        public static int FreeSlot(MeatChunks meat)
        {
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
                if (!meat.Busy[i] && meat.Bodies[i] != null)
                    return i;
            return -1;
        }

        private static void Launch(MeatChunks meat, int slot, Vector3 position, Vector3 velocity, float size, Vector4 color)
        {
            Rigidbody body = meat.Bodies[slot];
            Transform t = body.transform;
            t.SetPositionAndRotation(position, Random.rotationUniform);
            t.localScale = Vector3.one * size;
            body.position = position;
            body.rotation = t.rotation;
            body.gameObject.SetActive(true);
            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * 12f;
            meat.Busy[slot] = true;
            meat.Sizes[slot] = size;
            meat.Ages[slot] = 0f;
            meat.Still[slot] = 0f;
            meat.FlyingColors[slot] = color;
            meat.Flying++;
        }

        /// <summary>
        /// A bit's own gravity (m/s², down) at vertical speed <paramref name="verticalSpeed"/>: strong on the way up (a fast
        /// rise that stops sharply), weak round the top (it hangs), strongest on the way down (a heavy fall that speeds up).
        /// </summary>
        public static float Gravity(float verticalSpeed, MeatLook look)
        {
            float g = -Physics.gravity.y;
            if (Mathf.Abs(verticalSpeed) < look.hangSpeed)
                return g * look.hangGravity;
            return g * (verticalSpeed > 0f ? look.riseGravity : look.fallGravity);
        }

        /// <summary>A physics step of the bits in flight: each pulled down by its own <see cref="Gravity"/>.</summary>
        public static void Pull(MeatChunks meat, MeatLook look)
        {
            if (meat.Flying == 0)
                return;
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
            {
                Rigidbody body = meat.Bodies[i];
                if (!meat.Busy[i] || body == null)
                    continue;
                body.AddForce(Vector3.down * Gravity(body.linearVelocity.y, look), ForceMode.Acceleration);
            }
        }

        /// <summary>Whether a bit moving and turning this fast is still.</summary>
        public static bool IsStill(Vector3 velocity, Vector3 spin) =>
            velocity.sqrMagnitude < STILL_SPEED * STILL_SPEED && spin.sqrMagnitude < STILL_SPIN * STILL_SPIN;

        /// <summary>
        /// A frame of the bits in flight: one still for <see cref="SETTLE_TIME"/> (or asleep, or flying past
        /// <see cref="MAX_FLIGHT"/>) is laid where it is and its body goes back to the pool; one off the world just goes.
        /// The lying past the limit go, the oldest first.
        /// </summary>
        public static void Step(MeatChunks meat, float deltaTime, MeatLook look)
        {
            int limit = Mathf.Clamp(look.lying, 0, MeatChunks.MAX_LYING);
            Trim(meat, limit);
            if (meat.Flying == 0)
                return;
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
            {
                if (!meat.Busy[i])
                    continue;
                Rigidbody body = meat.Bodies[i];
                if (body == null)
                {
                    meat.Busy[i] = false;
                    meat.Flying--;
                    continue;
                }

                meat.Ages[i] += deltaTime;
                meat.Still[i] = IsStill(body.linearVelocity, body.angularVelocity) ? meat.Still[i] + deltaTime : 0f;
                Transform t = body.transform;
                bool lost = t.position.y < LOST_Y;
                if (!lost && meat.Still[i] < SETTLE_TIME && !body.IsSleeping() && meat.Ages[i] < MAX_FLIGHT)
                    continue;
                if (!lost)
                    Lay(meat, t.localToWorldMatrix, meat.FlyingColors[i], limit);
                Release(meat, i);
            }
        }

        /// <summary>Lays a bit for good: past <paramref name="limit"/> lying, the oldest gives its place.</summary>
        public static void Lay(MeatChunks meat, in Matrix4x4 matrix, Vector4 color, int limit)
        {
            if (limit <= 0)
                return;
            Trim(meat, limit - 1);
            int slot = (meat.Head + meat.LyingCount) % MeatChunks.MAX_LYING;
            meat.Lying[slot] = matrix;
            meat.LyingColors[slot] = color;
            meat.LyingCount++;
        }

        /// <summary>The oldest lying go until at most <paramref name="limit"/> lie.</summary>
        public static void Trim(MeatChunks meat, int limit)
        {
            limit = Mathf.Max(0, limit);
            while (meat.LyingCount > limit)
            {
                meat.Head = (meat.Head + 1) % MeatChunks.MAX_LYING;
                meat.LyingCount--;
            }

            if (meat.LyingCount == 0)
                meat.Head = 0;
        }

        /// <summary>The slot of the <paramref name="index"/>-th lying bit, oldest first.</summary>
        public static int LyingSlot(MeatChunks meat, int index) => (meat.Head + index) % MeatChunks.MAX_LYING;

        /// <summary>Every bit goes: those in flight back to the pool, the lying ones from the ground.</summary>
        public static void Clear(MeatChunks meat)
        {
            for (int i = 0; i < MeatChunks.MAX_FLYING; i++)
                if (meat.Busy[i])
                    Release(meat, i);
            meat.Head = 0;
            meat.LyingCount = 0;
        }

        private static void Release(MeatChunks meat, int slot)
        {
            Rigidbody body = meat.Bodies[slot];
            if (body != null)
                body.gameObject.SetActive(false);
            meat.Busy[slot] = false;
            meat.Flying--;
        }
    }
}
