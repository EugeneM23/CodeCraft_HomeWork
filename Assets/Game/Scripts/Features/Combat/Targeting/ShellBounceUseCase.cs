using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The ricochet skill (GDD §3): after a cannon shell's blast, while its tank's
    /// <see cref="CombatModifiers.RicochetBounces"/> is above the bounces the shell has made, a new shell of the same
    /// prefab and damage leaves the blast 0.5 m up towards the nearest enemy within the range (WeaponSettings.ricochetRange, given by the caller) that stands
    /// outside the blast radius. The new shell carries the bounce count, so the chain stops at the skill's level.
    /// The shooter is known through the shell's <c>BulletWeapon</c> and the weapon's <c>WeaponOwner</c>.
    /// </summary>
    public static class ShellBounceUseCase
    {
        private const float LIFT = 0.5f;

        /// <param name="range">Search range (m) of the bounce: WeaponSettings.ricochetRange.</param>
        public static void TryBounce(IEntity shell, Vector3 point, float radius, float range, GameFactory factory,
            TankAmmoConfig ammo, bool randomWhenAlone = false)
        {
            if (shell == null || factory == null)
                return;
            if (!shell.TryGetBulletWeapon(out IVariable<IEntity> weaponHolder) || weaponHolder.Value == null)
                return;

            IEntity weapon = weaponHolder.Value;
            if (!weapon.TryGetWeaponOwner(out IEntity tank) || tank == null ||
                !tank.TryGetCombatModifiers(out CombatModifiers modifiers) || modifiers == null)
                return;

            int done = shell.TryGetShellBounces(out IVariable<int> bounces) ? bounces.Value : 0;
            if (!ShouldBounce(modifiers.RicochetBounces, done))
                return;

            if (!GameContext.TryGetInstance(out GameContext context) ||
                !context.TryGetEnemyTargets(out IEnemyTargets targets) || targets is not EnemyTargets enemyTargets)
                return;

            Vector3 start = point + Vector3.up * LIFT;
            // No enemy near: off to a random side when randomWhenAlone (DeathFxConfig.ricochetRandomWhenAlone, the user, 2026-11-25).
            Vector3 aim = default;
            bool found = enemyTargets.TryFindNearestBeyond(start, radius, range, out _, out aim);
            if (!PickWay(found, found ? aim - start : Vector3.zero, randomWhenAlone,
                    RandomWay(), out Vector3 direction))
                return;
            if (!weapon.TryGetBulletPrefab(out MonoEntity prefab) || prefab == null)
                return;

            IEntity next = factory.Create(prefab);
            if (shell.TryGetDamage(out IReactiveVariable<int> damage))
                next.SetDamage(damage);
            next.GetTransform().SetPositionAndRotation(start, Quaternion.LookRotation(direction));
            next.GetMoveDirection().Value = direction;
            // A plain int key, kept boxed: written only when it is not 0 already, so as not to box a new one per shot.
            if (next.HasRicochetCount() && next.GetRicochetCount() != 0)
                next.SetRicochetCount(0);

            SpawnUseCase.PassThroughShooter(next, weapon);
            BulletShotUseCase.Prepare(next, weapon, done + 1, ammo);
        }

        /// <summary>How far round the struck monster (m) a machine-gun bullet's bounce looks past it for the next.</summary>
        private const float BULLET_SKIP = 1.5f;

        /// <summary>How far (m) out of the struck monster the bounced bullet starts, so it does not strike it again.</summary>
        private const float BULLET_CLEAR = 0.8f;

        /// <summary>How a random bounce rises (y of its way before it is normalized), lowest and highest.</summary>
        private const float RANDOM_RISE_MIN = 0.05f;
        private const float RANDOM_RISE_MAX = 0.3f;

        /// <summary>A random way to bounce off to: round the horizon, a little up (see <see cref="BounceWay"/>).</summary>
        private static Vector3 RandomWay() =>
            BounceWay(Random.insideUnitCircle, Random.Range(RANDOM_RISE_MIN, RANDOM_RISE_MAX));

        /// <summary>
        /// A way round the horizon along <paramref name="flat"/> (x, z; any length, zero: +x), lifted by
        /// <paramref name="rise"/>, normalized.
        /// </summary>
        public static Vector3 BounceWay(Vector2 flat, float rise)
        {
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.right;
            return new Vector3(flat.x, rise, flat.y).normalized;
        }

        /// <summary>
        /// Where a bounce goes (normalized): at the enemy found (<paramref name="toTarget"/>, from the bounce's start), or,
        /// with none found, <paramref name="random"/> when <paramref name="randomWhenAlone"/> (the user, 2026-11-25).
        /// False: no bounce (none found and no random one, or no way to go).
        /// </summary>
        public static bool PickWay(bool found, Vector3 toTarget, bool randomWhenAlone, Vector3 random, out Vector3 way)
        {
            way = found ? toTarget : randomWhenAlone ? random : Vector3.zero;
            if (way.sqrMagnitude < 0.0001f)
                return false;
            way.Normalize();
            return true;
        }

        /// <summary>
        /// The ricochet skill on a machine-gun bullet that struck a monster at <paramref name="point"/>: while its tank's
        /// bounces are above those it made, the bullet turns from there towards the nearest other enemy within
        /// <paramref name="range"/>, or a random side with none when <paramref name="randomWhenAlone"/>, and flies on; only with
        /// <paramref name="machineGun"/> on (DeathFxConfig.ricochetMachineGun, read by the caller). True when it turned (its step
        /// ends here).
        /// </summary>
        public static bool TryRedirect(IEntity bullet, Vector3 point, float range, bool machineGun, bool randomWhenAlone)
        {
            if (!machineGun || bullet == null)
                return false;
            if (!bullet.TryGetBulletWeapon(out IVariable<IEntity> weaponHolder) || weaponHolder.Value == null)
                return false;
            if (!weaponHolder.Value.TryGetWeaponOwner(out IEntity tank) || tank == null ||
                !tank.TryGetCombatModifiers(out CombatModifiers modifiers) || modifiers == null)
                return false;

            bool counted = bullet.TryGetShellBounces(out IVariable<int> bounces);
            int done = counted ? bounces.Value : 0;
            if (!ShouldBounce(modifiers.RicochetBounces, done))
                return false;

            Vector3 aim = default;
            bool found = GameContext.TryGetInstance(out GameContext context) &&
                         context.TryGetEnemyTargets(out IEnemyTargets targets) && targets is EnemyTargets enemyTargets &&
                         enemyTargets.TryFindNearestBeyond(point, BULLET_SKIP, range, out _, out aim);
            Vector3 toTarget = found ? aim - point : Vector3.zero;
            if (!PickWay(found, toTarget, randomWhenAlone, RandomWay(), out Vector3 direction))
                return false;

            Transform transform = bullet.GetTransform();
            transform.SetPositionAndRotation(point + direction * BULLET_CLEAR, Quaternion.LookRotation(direction));
            bullet.GetMoveDirection().Value = direction;
            if (counted)
                bounces.Value = done + 1;
            else
                bullet.AddValue(TargetingAPI.ShellBounces, new Variable<int>(1));
            return true;
        }

        /// <summary>The rule alone: bounces are left while the skill allows more than were made.</summary>
        public static bool ShouldBounce(int allowed, int done) => allowed > done;
    }
}
