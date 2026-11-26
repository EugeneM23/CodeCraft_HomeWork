using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The air strike's rules (VoxelAirStrike): when a bomb falls and where, how it comes in on a slant and falls,
    /// where it lands, the fireballs round the blast, the flash's fade, how far the camera shakes, the shove the
    /// tank gets, and the damage to the level's enemy targets.
    /// </summary>
    public static class AirStrikeUseCase
    {
        /// <summary>Seconds the blast's flash takes to fade out.</summary>
        public const float FLASH_TIME = 0.35f;

        /// <summary>A shake weaker than this share of the full one is not felt.</summary>
        public const float MIN_SHAKE_SHARE = 0.05f;

        /// <summary>A bomb that falls below this height without hitting anything goes off there.</summary>
        public const float FLOOR = -50f;

        /// <summary>Flips the bombs on or off; back on, the next bomb a moment later, not at once and not a whole interval on. Returns whether they are on now.</summary>
        public static bool ToggleStrikes(ref bool on, ref float next, float now, float resumeDelay)
        {
            on = !on;
            if (on)
                next = now + resumeDelay;
            return on;
        }

        /// <summary>Whether the prototype's own timer drops a bomb now (on, not held by the skill, with a target); restarts it if so.</summary>
        public static bool TryFireTimer(ref float next, float now, float interval, bool on, bool suppressed, bool hasTarget) =>
            on && !suppressed && hasTarget && TimerUseCase.TryFire(ref next, now, interval);

        /// <summary>The prototype's own bomb: somewhere round the target, between the distances, not on it.</summary>
        public static Vector3 PickDropPoint(Vector3 target, float minDistance, float maxDistance) =>
            ScatterOnRing(target, minDistance, maxDistance);

        /// <summary>
        /// A bomb aimed at <paramref name="aim"/> comes in on a slant from a random side, so it is seen falling: it
        /// appears <paramref name="height"/> up and <paramref name="slant"/> to the side, already going
        /// <paramref name="startSpeed"/> straight at the aim.
        /// </summary>
        public static void AimBomb(Vector3 aim, float slant, float height, float startSpeed, out Vector3 start,
            out Vector3 velocity)
        {
            Vector2 side = Random.insideUnitCircle.normalized * slant;
            start = aim + new Vector3(side.x, height, side.y);
            velocity = (aim - start).normalized * startSpeed;
        }

        /// <summary>
        /// One step of a falling bomb from <paramref name="from"/>: gravity on its velocity, and whether it hits
        /// anything on the way (or has fallen below <see cref="FLOOR"/>). Landed, <paramref name="landing"/> is the
        /// hit, or where it was; else <paramref name="next"/> is where it is now.
        /// </summary>
        public static bool StepBomb(Vector3 from, ref Vector3 velocity, float deltaTime, out Vector3 next,
            out Vector3 landing) =>
            TryStepFall(from, ref velocity, deltaTime, ~0, FLOOR, out next, out landing);

        /// <summary>The bomb's turn along its flight: nose (−Y) first.</summary>
        public static Quaternion OrientBomb(Vector3 velocity) =>
            Quaternion.LookRotation(velocity.normalized) * Quaternion.Euler(-90f, 0f, 0f);

        /// <summary>
        /// Where fireball <paramref name="index"/> of the cluster goes off the blast: one in the middle, the rest round
        /// it and climbing: one fireball the size of the crater.
        /// </summary>
        public static Vector3 PickFireballOffset(int index, float blastRadius) =>
            index == 0
                ? Vector3.zero
                : new Vector3(Random.Range(-1f, 1f) * blastRadius * 0.6f, Random.Range(0.5f, 3.5f),
                    Random.Range(-1f, 1f) * blastRadius * 0.6f);

        /// <summary>The flash's light this frame: <paramref name="peak"/> fading out over <see cref="FLASH_TIME"/> (square of the linear fade).</summary>
        public static float FadeFlash(ref float flashTime, float deltaTime, float peak)
        {
            float fade = StepFade(ref flashTime, deltaTime, FLASH_TIME);
            return peak * fade * fade;
        }

        /// <summary>How hard the camera <paramref name="distance"/> away shakes, as a share fading to nothing at <paramref name="reach"/>. False: too weak to shake.</summary>
        public static bool TryShakeShare(float distance, float reach, out float share)
        {
            share = ComputeFalloff(distance, 0f, reach);
            return share > MIN_SHAKE_SHARE;
        }

        /// <summary>
        /// The speed change the blast gives a body: <paramref name="shove"/> at the crater's edge, fading to nothing at
        /// <paramref name="shoveReach"/>; away from the blast and at least half as much up as out. A push only, no
        /// spin: a random twist yanked the hull, and the camera with it. False: out of reach.
        /// </summary>
        public static bool TryComputeShove(Vector3 centreOfMass, Vector3 point, float blastRadius, float shoveReach,
            float shove, out Vector3 velocityChange)
        {
            velocityChange = Vector3.zero;
            Vector3 away = centreOfMass - point;
            float distance = away.magnitude;
            float share = ComputeFalloff(distance, blastRadius, shoveReach);
            if (share <= 0f)
                return false;

            away.y = Mathf.Max(away.y, distance * 0.5f);
            velocityChange = away.normalized * (shove * share);
            return true;
        }

        /// <summary>Every enemy target of the level (entities and the horde) within the radius takes the damage, down to <paramref name="minFactor"/> of it at the edge.</summary>
        public static void DamageTargets(Vector3 point, float damage, float radius, float minFactor)
        {
            if (GameContext.TryGetInstance(out GameContext context) && context.TryGetEnemyTargets(out IEnemyTargets targets))
                targets.DamageArea(point, radius, damage, minFactor);
        }

        /// <summary>Whether the HUD's line must be rebuilt: none yet, the bombs switched, or the refresh time (a rebound key) is up.</summary>
        public static bool NeedsHudRefresh(string text, bool shownOn, bool on, float now, float refreshTime) =>
            text == null || shownOn != on || now >= refreshTime;

        /// <summary>The sandbox HUD's line: the key and whether the bombs are on.</summary>
        public static string FormatHudLine(string key, bool on) => $"{key} — air strikes on / off (now {(on ? "on" : "off")})";

        #region Generic

        /// <summary>A random point on the ground round <paramref name="centre"/>, in a random direction, between the distances.</summary>
        public static Vector3 ScatterOnRing(Vector3 centre, float minDistance, float maxDistance)
        {
            Vector2 ring = Random.insideUnitCircle.normalized * Random.Range(minDistance, maxDistance);
            return centre + new Vector3(ring.x, 0f, ring.y);
        }

        /// <summary>A random turn round the vertical.</summary>
        public static Quaternion PickRandomYaw() => Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        /// <summary>
        /// One step of a body falling under gravity from <paramref name="from"/>: true when it hits a collider on
        /// <paramref name="mask"/> along the step (<paramref name="landing"/> the hit point) or is below
        /// <paramref name="minY"/> (<paramref name="landing"/> where it was); else <paramref name="next"/> is its new spot.
        /// </summary>
        public static bool TryStepFall(Vector3 from, ref Vector3 velocity, float deltaTime, int mask, float minY,
            out Vector3 next, out Vector3 landing)
        {
            velocity += Physics.gravity * deltaTime;
            Vector3 step = velocity * deltaTime;
            next = from + step;
            landing = from;

            if (Physics.Raycast(from, step, out RaycastHit hit, step.magnitude + 0.1f, mask,
                    QueryTriggerInteraction.Ignore) || from.y < minY)
            {
                landing = hit.collider != null ? hit.point : from;
                return true;
            }

            return false;
        }

        /// <summary>A linear fade over <paramref name="duration"/>: advances <paramref name="time"/> (as a share, 1 = done) and returns what is left, 1..0.</summary>
        public static float StepFade(ref float time, float deltaTime, float duration)
        {
            time += deltaTime / duration;
            return 1f - Mathf.Clamp01(time);
        }

        /// <summary>1 up to <paramref name="near"/>, falling linearly to 0 at <paramref name="far"/>.</summary>
        public static float ComputeFalloff(float distance, float near, float far) =>
            1f - Mathf.Clamp01((distance - near) / (far - near));

        #endregion
    }
}
