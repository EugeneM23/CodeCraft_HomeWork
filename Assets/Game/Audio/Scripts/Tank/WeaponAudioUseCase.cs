using Atomic.Entities;
using UnityEngine;

namespace Game.AudioEngine.Adapters
{
    /// <summary>
    /// The rules of the guns' sounds: where a shot is heard, which cooldown counts as a reload worth a clank and
    /// when that clank is due.
    /// </summary>
    public static class WeaponAudioUseCase
    {
        /// <summary>Cooldowns shorter than this (s) are a rate of fire, not a reload.</summary>
        public const float MIN_RELOAD = 0.5f;

        /// <summary>The gun's fire point, else its own transform, else null.</summary>
        public static Transform FindMuzzle(IEntity weapon)
        {
            if (weapon.TryGetFirePoint(out Transform firePoint) && firePoint != null)
                return firePoint;
            return weapon.TryGetTransform(out Transform transform) ? transform : null;
        }

        /// <summary>The gun's cooldown when it is long enough to be a reload; null for a rate of fire or none.</summary>
        public static CooldownTimer ReloadCooldown(IEntity weapon) =>
            weapon.TryGetWeaponCooldown(out CooldownTimer cooldown) && cooldown != null && cooldown.Duration >= MIN_RELOAD
                ? cooldown
                : null;

        /// <summary>A shot was fired and its reload has just run out: the clank is due.</summary>
        public static bool IsReloadDone(bool awaitingReload, CooldownTimer cooldown) =>
            awaitingReload && cooldown != null && cooldown.IsExpired();

        /// <summary>Where a shot is heard: the muzzle, or the hull without one.</summary>
        public static Vector3 SoundPoint(Transform muzzle, Transform hull) => muzzle != null ? muzzle.position : hull.position;
    }
}
