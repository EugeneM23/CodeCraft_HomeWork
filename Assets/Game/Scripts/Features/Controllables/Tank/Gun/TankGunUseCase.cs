using Atomic.Entities;

namespace Game
{
    /// <summary>When the tank's guns fire: each gun is a weapon entity of its own, and the tank decides when it may shoot.</summary>
    public static class TankGunUseCase
    {
        /// <summary>
        /// The tank fires <paramref name="weapon"/> only while its hull is intact and somebody drives it, and then only
        /// when the weapon itself is ready (its own FireCondition: ammo, cooldown). A disposed tank (no health) fires nothing.
        /// </summary>
        public static bool CanFire(IEntity tank, IEntity weapon) =>
            tank.TryGetHealth(out Health health) && health.Exists() &&
            tank.GetDriver().Value != null &&
            weapon.GetFireCondition().Invoke();
    }
}
