using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// A bullet's flight between physics steps (<see cref="BulletMoveBehaviour"/>): what its step does to voxel water
    /// and smoke, which horde monsters on it it hits or goes through, and when it drops out of the sky.
    /// Stateless: the behaviour keeps the pierced monster and the flight flags and passes them in.
    /// </summary>
    public static class BulletFlightUseCase
    {
        /// <summary>Radius (m) of the tunnel a bullet clears through voxel smoke, as in CS2.</summary>
        public const float BULLET_SMOKE_TUNNEL = 0.5f;

        /// <summary>Radius (m) of the tunnel an explosive shell clears through voxel smoke.</summary>
        public const float SHELL_SMOKE_TUNNEL = 1f;

        /// <summary>Radius (m) and push (m/s) of a bullet's tunnel through the small voxel clouds (muzzle smoke).</summary>
        public const float BULLET_PUFF_TUNNEL = 1.2f;
        public const float SHELL_PUFF_TUNNEL = 2f;
        public const float BULLET_PUFF_PUSH = 0.8f;

        /// <summary>Prototype: a bullet's splash in voxel water against a shell's (1).</summary>
        public const float WATER_BULLET_SPLASH = 0.08f;

        /// <summary>Radius (m) of the ball a bullet is taken for against horde monsters.</summary>
        public const float ENEMY_HIT_RADIUS = 0.3f;

        /// <summary>A piercing shell looks for the next monster this far (m) past the one it went through.</summary>
        public const float PIERCE_SKIP = 1.3f;

        /// <summary>Most monsters one step of a piercing shell goes through.</summary>
        public const int MAX_HITS_PER_STEP = 4;

        /// <summary>m/s² a projectile is pulled down once it falls.</summary>
        public const float FALL_GRAVITY = 300f;

        /// <summary>The screen's edge counts a little inside the screen: it drops before it is off.</summary>
        public const float VIEW_MARGIN = -0.08f;

        /// <summary>m it flies straight at most (the user: not far over the map).</summary>
        public const float MAX_STRAIGHT = 18f;

        /// <summary>The tunnel it clears through voxel smoke: a shell tears a wider hole than a bullet.</summary>
        public static float SmokeTunnel(bool explosive) => explosive ? SHELL_SMOKE_TUNNEL : BULLET_SMOKE_TUNNEL;

        /// <summary>A plain bullet (the machine gun), not a shell.</summary>
        public static bool IsPlain(float smokeTunnel) => smokeTunnel < SHELL_SMOKE_TUNNEL;

        /// <summary>Prototype: through the surface of voxel water (a pond) it splashes - a shell a tall column, a bullet a spurt.</summary>
        public static void Splash(Vector3 from, Vector3 to, float smokeTunnel)
        {
            if (VoxelWater.All.Count > 0)
                VoxelWater.Cross(from, to, IsPlain(smokeTunnel) ? WATER_BULLET_SPLASH : 1f);
        }

        /// <summary>
        /// The step's tunnel through voxel smoke (it closes in about a second) and through the small voxel clouds
        /// (muzzle smoke, exhaust), except the smoke of its own shot (the weapon that fired it marks it). A plain
        /// bullet shoves the small clouds harder and wider than its tunnel through a smoke screen.
        /// </summary>
        public static void CutSmoke(IEntity bullet, Vector3 from, Vector3 to, float smokeTunnel)
        {
            if (VoxelSmoke.Active.Count > 0)
                VoxelSmoke.Cut(from, to, smokeTunnel);
            object weapon = bullet.TryGetBulletWeapon(out IVariable<IEntity> holder) ? holder.Value : null;
            bool plain = IsPlain(smokeTunnel);
            VoxelPuffField.Cut(from, to, plain ? BULLET_PUFF_TUNNEL : SHELL_PUFF_TUNNEL, weapon,
                plain ? BULLET_PUFF_PUSH : 0f);
        }

        /// <summary>
        /// The horde monsters on the step from <paramref name="from"/> to <paramref name="to"/>: each is hit
        /// (<see cref="BulletEnemyHitUseCase"/>) once; a piercing shell goes on through up to
        /// <see cref="MAX_HITS_PER_STEP"/> of them, remembering the last in <paramref name="pierced"/>.
        /// True when the bullet was spent on a monster (already back in the pool).
        /// </summary>
        public static bool HitEnemies(IGameContext context, IEntity bullet, EnemyTargets targets, GameFactory factory, CombatConfig combat,
            TankAmmoConfig ammo, VoxelSparks sparks, Vector3 from, Vector3 to, ref EnemyRef pierced)
        {
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length < 0.0001f)
                return false;
            Vector3 direction = path / length;

            Vector3 start = from;
            for (int i = 0; i < MAX_HITS_PER_STEP; i++)
            {
                if (!targets.RaycastNonPhysical(start, to, ENEMY_HIT_RADIUS, out EnemyRef target, out Vector3 point))
                    return false;

                if (!SameEnemy(target, pierced))
                {
                    if (BulletEnemyHitUseCase.Hit(context, bullet, targets, target, point, factory, combat, ammo, sparks))
                        return true;
                    pierced = target;
                }

                // Through it: look on past the monster for the rest of the step.
                start = point + direction * PIERCE_SKIP;
                if (Vector3.Dot(to - start, direction) <= 0f)
                    return false;
            }

            return false;
        }

        /// <summary>The same monster: same source, slot and life.</summary>
        public static bool SameEnemy(in EnemyRef a, in EnemyRef b) =>
            a.Source == b.Source && a.Index == b.Index && a.Version == b.Version;

        /// <summary>It has flown as far straight as it may from where it was fired.</summary>
        public static bool IsPastStraight(Vector3 position, Vector3 start) =>
            (position - start).sqrMagnitude > MAX_STRAIGHT * MAX_STRAIGHT;

        /// <summary>
        /// Out of sight, down (the user): one that has been on screen (<paramref name="seen"/>) and is off it now
        /// starts to fall. One fired from off screen flies straight until it has been seen.
        /// </summary>
        /// <param name="view">Its viewport point (Camera.WorldToViewportPoint).</param>
        public static bool LeavesView(ref bool seen, Vector3 view)
        {
            bool inside = view.z > 0f && view.x > -VIEW_MARGIN && view.x < 1f + VIEW_MARGIN
                          && view.y > -VIEW_MARGIN && view.y < 1f + VIEW_MARGIN;
            if (inside)
            {
                seen = true;
                return false;
            }

            return seen;
        }

        /// <summary>
        /// One step of the fall: the direction bends down under <see cref="FALL_GRAVITY"/>, and the projectile turns
        /// nose down along its path (the shell model and its trail turn as it falls). A read-only direction is left.
        /// </summary>
        public static void Fall(IValue<Vector3> direction, float speed, Transform transform, float deltaTime)
        {
            if (direction is not IVariable<Vector3> variable)
                return;
            Vector3 velocity = variable.Value * Mathf.Max(speed, 1f) + Vector3.down * (FALL_GRAVITY * deltaTime);
            variable.Value = velocity.normalized;
            transform.rotation = Quaternion.LookRotation(variable.Value);
        }
    }
}
