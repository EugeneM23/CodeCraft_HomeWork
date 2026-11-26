using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The lamps of a tank that is not the player's (TankLamps is their shell): where the head and tail lamps sit on the
    /// hull, when the brake lights burn, how bright everything is under the wiring's faults, and where an ally's
    /// searchlight on the turret's roof looks.
    /// </summary>
    public static class TankLampsUseCase
    {
        public const float HEAD_INTENSITY = 12f;
        public const float HEAD_RANGE = 28f;
        /// <summary>The player's headlights (SandboxAtmosphere at night) burn brighter and reach further.</summary>
        public const float PLAYER_HEAD_INTENSITY = 16f;
        public const float PLAYER_HEAD_RANGE = 32f;
        private const float PLAYER_BRAKE_RATE = 8f; // 1/s the player's brake lights flare and fade
        public const float BRAKE_DIM = 1.2f;
        public const float BRAKE_BRIGHT = 6f;
        public const float SEARCH_INTENSITY = 160f;
        public const float SEARCH_RANGE = 55f;
        public const float SEARCH_REACH = 22f;     // m ahead of the turret the spot lies on the ground
        public const float SEARCH_TURN = 10f;
        /// <summary>m over the turret's pivot the searchlight sits until the roof is known (and the roof when no part is drawn).</summary>
        public const float ROOF_FALLBACK = 2.2f;
        public static readonly Color HeadColor = new(1f, 0.93f, 0.8f);
        public static readonly Color BrakeColor = new(1f, 0.08f, 0.05f);
        public static readonly Color SearchColor = new(1f, 0.96f, 0.88f);
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>The hull's box and where the lamps go on it (local to the tank).</summary>
        public struct Hull
        {
            public Vector3 Center;
            public Vector3 Half;
            public float LampY;
            public float LampX;
        }

        /// <summary>How bright the lamps burn this frame.</summary>
        public struct Levels
        {
            public float Brake;
            public Color BrakeGlow;
            public float Head;
            public Color HeadGlow;
            public float Search;
        }

        /// <summary>
        /// The hull: the biggest solid box of <paramref name="boxes"/> (a default box without one), the lamps a bit
        /// over its middle, near its sides.
        /// </summary>
        public static Hull MeasureHull(BoxCollider[] boxes)
        {
            BoxCollider hull = null;
            float volume = 0f;
            foreach (BoxCollider box in boxes)
            {
                if (box.isTrigger)
                    continue;
                float v = box.size.x * box.size.y * box.size.z;
                if (v > volume)
                {
                    volume = v;
                    hull = box;
                }
            }
            Hull result;
            result.Center = hull != null ? hull.center : new Vector3(0f, 1f, 0f);
            result.Half = hull != null ? hull.size * 0.5f : new Vector3(1.6f, 0.6f, 3f);
            result.LampY = result.Center.y + result.Half.y * 0.35f;
            result.LampX = result.Half.x * 0.72f;
            return result;
        }

        /// <summary>A headlight's place on the hull's front, on <paramref name="side"/> (-1 left, 1 right).</summary>
        public static Vector3 HeadLampSpot(in Hull hull, float side) =>
            new(hull.Center.x + hull.LampX * side, hull.LampY, hull.Center.z + hull.Half.z + 0.12f);

        /// <summary>A brake light's place on the hull's back, on <paramref name="side"/> (-1 left, 1 right).</summary>
        public static Vector3 TailLampSpot(in Hull hull, float side) =>
            new(hull.Center.x + hull.LampX * side, hull.LampY, hull.Center.z - hull.Half.z - 0.12f);

        /// <summary>The tank's speed along its own forward (0 without a body).</summary>
        public static float ForwardSpeed(Rigidbody body, Vector3 forward) =>
            body != null ? Vector3.Dot(body.linearVelocity, forward) : 0f;

        /// <summary>
        /// Brake lights: on while slowing down or backing, eased in and out. <paramref name="lastSpeed"/> is last
        /// frame's speed, <paramref name="braking"/> the eased level (0..1); both are updated.
        /// </summary>
        public static void StepBrakes(float speed, float deltaTime, ref float lastSpeed, ref float braking)
        {
            bool slowing = speed < -0.3f || (speed > 0.3f && speed < lastSpeed - 2f * deltaTime);
            lastSpeed = speed;
            braking = LightFlickerUseCase.Fade(braking, slowing, deltaTime * 8f);
        }

        /// <summary>The lamps' brightness at brake level <paramref name="braking"/> and the wiring's share of light <paramref name="power"/>.</summary>
        public static Levels ComputeLevels(float braking, float power)
        {
            Levels levels;
            levels.Brake = Mathf.Lerp(BRAKE_DIM, BRAKE_BRIGHT, braking) * power;
            levels.BrakeGlow = BrakeColor * (Mathf.Lerp(1.5f, 7f, braking) * power);
            levels.Head = HEAD_INTENSITY * power;
            levels.HeadGlow = HeadColor * (6f * power);
            levels.Search = SEARCH_INTENSITY * power;
            return levels;
        }

        /// <summary>
        /// The roof over the turret's pivot (at <paramref name="pivotY"/>): the top of the drawn parts under
        /// <paramref name="turret"/>, leaving out particles and the lamps' own parts (<paramref name="lamps"/>,
        /// <paramref name="searchlight"/>), plus a little; <see cref="ROOF_FALLBACK"/> when nothing is drawn.
        /// </summary>
        public static float MeasureRoof(Transform turret, Transform lamps, Transform searchlight, float pivotY)
        {
            float top = float.MinValue;
            foreach (Renderer r in turret.GetComponentsInChildren<Renderer>())
                if (r.enabled && r is not ParticleSystemRenderer && !r.transform.IsChildOf(lamps) && (searchlight == null || !r.transform.IsChildOf(searchlight)))
                    top = Mathf.Max(top, r.bounds.max.y);
            return top > float.MinValue ? top - pivotY + 0.18f : ROOF_FALLBACK;
        }

        /// <summary>The height (local to <paramref name="mount"/>) of the world height <paramref name="roofY"/> straight over its middle.</summary>
        public static float RoofLocalY(Transform mount, float roofY) =>
            mount.InverseTransformPoint(new Vector3(mount.position.x, roofY, mount.position.z)).y;

        /// <summary>The turret's forward on the ground; <paramref name="fallback"/> when it points straight up or down.</summary>
        public static Vector3 FlatForward(Vector3 forward, Vector3 fallback)
        {
            forward.y = 0f;
            return forward.sqrMagnitude > 1e-4f ? forward.normalized : fallback;
        }

        /// <summary>
        /// Where the searchlight looks: where our shells go (the user: it backs the player up there), else what one of
        /// us heard (a whisper, crows), else <see cref="SEARCH_REACH"/> m ahead of its gun; wandering a little.
        /// </summary>
        public static Vector3 PickSpot(Vector3 turret, Vector3 flatForward, float time)
        {
            Vector3 spot = PlayerShots.TryRecent(3f, out Vector3 shot) ? shot
                : SearchlightCues.TryCurrent(out Vector3 cue) ? cue
                : turret + flatForward * SEARCH_REACH;
            return JitterSpot(spot, time);
        }

        /// <summary>The spot wandering up to 1.5 m each way on the ground with slow noise.</summary>
        public static Vector3 JitterSpot(Vector3 spot, float time) =>
            spot + new Vector3(Mathf.PerlinNoise(time * 2f, 1.3f) - 0.5f, 0f, Mathf.PerlinNoise(time * 2f, 8.1f) - 0.5f) * 3f;

        /// <summary>
        /// The searchlight at <paramref name="from"/> turned a step towards <paramref name="spot"/>, leaning with what
        /// it rides on (<paramref name="mountUp"/>).
        /// </summary>
        public static Quaternion AimSearchlight(Quaternion current, Vector3 mountUp, Vector3 from, Vector3 spot, float deltaTime)
        {
            Quaternion want = Quaternion.FromToRotation(Vector3.up, mountUp) * Quaternion.LookRotation(spot - from, Vector3.up);
            return Quaternion.Slerp(current, want, SpringUseCase.SmoothRate(deltaTime, SEARCH_TURN));
        }

        /// <summary>The player's tank brakes: the stick back, or let off while it still rolls on.</summary>
        public static bool IsPlayerBraking(float stick, float speed) => stick < -0.05f || (stick < 0.05f && speed > 0.6f);

        /// <summary>The player's brake lights' flare (0..1) a step on towards on or off.</summary>
        public static float StepPlayerBraking(float braking, bool on, float deltaTime) =>
            LightFlickerUseCase.Fade(braking, on, deltaTime * PLAYER_BRAKE_RATE);

        /// <summary>The headlights' beams at <paramref name="intensity"/> and their glass (<paramref name="glass"/>[0]) at <paramref name="power"/> of their light.</summary>
        public static void ShowHeadlights(List<Light> beams, List<Material> glass, float intensity, float power)
        {
            foreach (Light beam in beams)
                if (beam != null)
                    beam.intensity = intensity * power;
            if (glass.Count > 0 && glass[0] != null)
                glass[0].SetColor(EmissionColorId, HeadColor * (6f * power));
        }

        /// <summary>The brake lights and their glass (<paramref name="glass"/>[1..]) at <paramref name="braking"/> flare and <paramref name="power"/>.</summary>
        public static void ShowBrakes(List<Light> brakes, List<Material> glass, float braking, float power)
        {
            foreach (Light l in brakes)
                if (l != null)
                    l.intensity = Mathf.Lerp(BRAKE_DIM, BRAKE_BRIGHT, braking) * power;
            for (int i = 1; i < glass.Count; i++)
                glass[i].SetColor(EmissionColorId, BrakeColor * (Mathf.Lerp(1.5f, 7f, braking) * power));
        }
    }
}
