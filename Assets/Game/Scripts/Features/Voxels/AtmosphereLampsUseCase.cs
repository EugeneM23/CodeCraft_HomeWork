using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The night's street lamps (SandboxAtmosphere): where they stand on the map (on the bare ground, off the houses), the
    /// light in the town's own lamps (TownProp), and the horror-film lamps that flicker. Also the generic light steps
    /// (fade, noise swell and dip, blink, timed fits, smoothing, tremor) the rest of the night uses.
    /// </summary>
    public static class AtmosphereLampsUseCase
    {
        public const float LAMP_STEP = 14f;                   // m between lamps, about
        public const float LAMP_HEIGHT = 3.6f;
        public static readonly Color SODIUM = new(1f, 0.72f, 0.42f);
        public const float LAMP_INTENSITY = 6f;
        public const float LAMP_RANGE = 10f;

        // The town's own lamps (TownProp): street lamps on 4.5 m posts, park lamps on 3.3 m ones.
        private const float TOWN_LAMP_INTENSITY = 45f;
        private const float TOWN_LAMP_RANGE = 28f;
        private const float TOWN_PARK_LAMP_INTENSITY = 20f;
        private const float TOWN_PARK_LAMP_RANGE = 18f;
        public const float TOWN_SIGNAL_INTENSITY = 4f;
        public const float TOWN_SIGNAL_RANGE = 7f;
        private const float FLICKER_SHARE = 0.25f;
        private const float LAMP_CLEAR = 2.5f; // m a lamp stands off the houses
        private const float LAMP_JITTER = 4f;  // m a lamp strays off its grid point
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // ---- A horror-film lamp (the user): steady, then now and then a fit - it stutters, dies, flares, sparks fly.
        // Each its own way (how long and how often its fits, how hard it snaps, how bright it flares, its hum), and some
        // after a fit go out and stay dark a while before they come back. ----

        public sealed class SickLamp
        {
            public Light Light;
            public Material Glass;
            public LampPost Post;
            public Vector3 Head;
            public float NextFit;
            public float FitUntil;
            public float DeadUntil;
            public float Level = 1f;

            // Its own character.
            public float FitMin, FitMax, GapMin, GapMax, Snap, Flare, Hum, HumDepth, Die;
        }

        /// <summary>
        /// A lamp for the grid point (<paramref name="x"/>, <paramref name="z"/>): strayed a little, on the bare ground,
        /// turned any way. False: no ground there, or a house stands on it or hard by.
        /// </summary>
        public static bool TryPlaceLamp(float x, float z, RaycastHit[] hits, Collider[] near, out Vector3 foot, out float yaw)
        {
            yaw = 0f;
            Vector3 at = new(x + Random.Range(-LAMP_JITTER, LAMP_JITTER), 0f, z + Random.Range(-LAMP_JITTER, LAMP_JITTER));
            if (!FindGround(at, hits, near, out foot))
                return false;
            yaw = Random.value * 360f;
            return true;
        }

        /// <summary>The voxel ground under a point, with no house or wall standing on it.</summary>
        public static bool FindGround(Vector3 at, RaycastHit[] hits, Collider[] near, out Vector3 point)
        {
            point = at;
            // Shared buffers: the lamps are set out in one frame, dozens of calls (no array per call).
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, 60f, at.z), Vector3.down, hits, 120f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                VoxelBody body = hit.collider.GetComponentInParent<VoxelBody>();
                if (body != null && body.IsTerrain && hit.distance < best)
                {
                    best = hit.distance;
                    point = hit.point;
                }
            }
            if (best == float.MaxValue)
                return false;
            // Something solid standing over the ground there (a house): no lamp. The bedrock under the ground does not count.
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.distance >= best || (hit.rigidbody != null && !hit.rigidbody.isKinematic))
                    continue;
                VoxelBody body = hit.collider.GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            // Not hard against a house (the user): nothing but the ground within a couple of metres round it.
            int nearCount = Physics.OverlapSphereNonAlloc(point + Vector3.up * 1.5f, LAMP_CLEAR, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < nearCount; i++)
            {
                Collider collider = near[i];
                if (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic)
                    continue;
                VoxelBody body = collider.GetComponentInParent<VoxelBody>();
                if (body == null || !body.IsTerrain)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// The light in a town lamp's glass: amid its <paramref name="heads"/>, a little under them (lamp-local), and how
        /// strong and far it reaches.
        /// </summary>
        public static void PlanTownLamp(Vector3[] heads, out Vector3 local, out float intensity, out float range)
        {
            Vector3 head = Vector3.zero;
            foreach (Vector3 h in heads)
                head += h;
            head /= heads.Length;
            local = head + Vector3.down * 0.3f;
            // The user: much stronger and much further — pools of light that meet between neighbouring lamps (street
            // lamps stand 24-26 m apart). Forward+ lights them in clusters, no per-object limit; no shadows.
            bool street = heads.Length > 1;
            intensity = street ? TOWN_LAMP_INTENSITY : TOWN_PARK_LAMP_INTENSITY;
            range = street ? TOWN_LAMP_RANGE : TOWN_PARK_LAMP_RANGE;
        }

        /// <summary>Whether a new street lamp is one of the sick ones.</summary>
        public static bool RollFlicker() => Random.value < FLICKER_SHARE;

        /// <summary>A sick lamp with its own character, its first fit a little after <paramref name="now"/>.</summary>
        public static SickLamp MakeSickLamp(Light light, Material glass, LampPost post, Vector3 head, float now) => new()
        {
            Light = light,
            Glass = glass,
            Post = post,
            Head = head,
            NextFit = now + Random.Range(0.5f, 6f),
            FitMin = Random.Range(0.3f, 0.9f),
            FitMax = Random.Range(1f, 2.4f),
            GapMin = Random.Range(1.5f, 4f),
            GapMax = Random.Range(5f, 14f),
            Snap = Random.Range(0.15f, 0.5f),
            Flare = Random.Range(1.1f, 1.9f),
            Hum = Random.Range(1.5f, 6f),
            HumDepth = Random.Range(0.05f, 0.25f),
            Die = Random.Range(0f, 0.6f)
        };

        /// <summary>The sick lamp's level at <paramref name="t"/>: dead, in a fit, or humming between fits.</summary>
        public static void StepFlicker(SickLamp lamp, float t)
        {
            if (t < lamp.DeadUntil)
            {
                lamp.Level = 0f; // gone out; it comes back on its own later
                return;
            }

            if (LightFlickerUseCase.TryStartFit(t, ref lamp.NextFit, ref lamp.FitUntil, lamp.FitMin, lamp.FitMax, lamp.GapMin, lamp.GapMax))
            {
                // Some fits end in the dark: it dies and stays out a while.
                if (Random.value < lamp.Die)
                {
                    lamp.DeadUntil = lamp.FitUntil + Random.Range(8f, 25f);
                    lamp.NextFit = lamp.DeadUntil + Random.Range(0.5f, 3f);
                }
            }

            if (t < lamp.FitUntil)
            {
                // Snaps between dead, a brownout and a flare; sparks off the head as it does.
                if (Random.value < lamp.Snap)
                {
                    float roll = Random.value;
                    lamp.Level = roll < 0.45f ? 0f : roll < 0.75f ? Random.Range(0.15f, 0.4f) : Random.Range(1.05f, lamp.Flare);
                    if (lamp.Level > 1f || Random.value < 0.25f)
                        VoxelSparks.Emit(lamp.Head, Vector3.down, Vector3.down + Random.insideUnitSphere * 0.6f,
                            Random.Range(5, 12), 0.5f);
                }
            }
            else
            {
                // Between fits: on, with its own hum in it.
                lamp.Level = LightFlickerUseCase.HumLevel(lamp.HumDepth, lamp.Head.x * 3.1f, t, lamp.Hum);
            }
        }

        /// <summary>Every sick lamp still standing a step on at <paramref name="t"/>: its light and its glass with it.</summary>
        public static void FlickerAll(List<SickLamp> lamps, float t)
        {
            foreach (SickLamp lamp in lamps)
            {
                if (lamp.Light == null || (lamp.Post != null && lamp.Post.Broken))
                    continue;
                StepFlicker(lamp, t);
                lamp.Light.intensity = LAMP_INTENSITY * lamp.Level;
                lamp.Glass.SetColor(EmissionColorId, SODIUM * (3f * lamp.Level));
            }
        }

        #region Generic
        // Generic light steps, parameterised by arguments (to move to Shared once the lead approves).

        /// <summary>The share to close in on a target this frame, closing at <paramref name="rate"/> per second (frame-rate free).</summary>
        public static float Follow(float rate, float deltaTime) => 1f - Mathf.Exp(-rate * deltaTime);

        #endregion
    }
}
