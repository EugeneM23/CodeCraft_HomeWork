using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    public static class SpawnUseCase
    {
        public static void SpawnCollisionHit(Collision collision, GameFactory gameFactory, IEntity bullet)
        {
            ContactPoint contact = collision.GetContact(0);
            Vector3 position = contact.point;
            Vector3 normal = contact.normal;

            IEntity go = gameFactory.Create(bullet.GetBulletHitPrefab());
            Transform effectTransform = go.GetTransform();
            effectTransform.position = position;
            effectTransform.rotation = Quaternion.LookRotation(normal);
        }

        public static IEntity SpawnBullet(IEntity weapon, GameFactory gameFactory, Transform firePoint)
        {
            IEntity bullet = gameFactory.Create(weapon.GetBulletPrefab());

            // Bullets come from a pool, so a re-rented one already carries Damage. AddValue now
            // throws on a duplicate key instead of ignoring it, and SetValue upserts.
            bullet.SetDamage(weapon.GetDamage());
            Transform bulletTransform = bullet.GetTransform();
            bulletTransform.SetPositionAndRotation(firePoint.position, GetSpreadRotation(weapon, firePoint));
            bullet.GetMoveDirection().Value = bulletTransform.forward;

            // The body too: an interpolated body is drawn from its own pose, so a re-rented bullet showed up for a
            // frame where its last flight ended and streaked its trail from there, not from the muzzle.
            if (bullet.TryGetRiggedBody(out Rigidbody body) && body != null)
            {
                body.position = bulletTransform.position;
                body.rotation = bulletTransform.rotation;
            }

            // A pooled bullet keeps the bounces of its previous flight. RicochetCount is a plain int key: every
            // write boxes a new one (20 B a shot), so it is reset only when the last flight bounced.
            if (bullet.HasRicochetCount() && bullet.GetRicochetCount() != 0)
                bullet.SetRicochetCount(0);

            PassThroughShooter(bullet, weapon);
            return bullet;
        }

        private static readonly List<Collider> BulletColliders = new();

        /// <summary>
        /// Switches collisions off between the bullet and the colliders of whoever fired it
        /// (the weapon's ShooterColliders): a gun mounted on a vehicle that aims down or to the side
        /// through a wide spread would otherwise strike the vehicle's own hull. No gun sets it now.
        /// A bullet comes from a pool, so the pairs it was given by its previous shooter are put
        /// back first; a weapon without shooter colliders leaves the bullet hitting everything.
        ///
        /// Set on every shot, even by the same shooter: Unity forgets an ignored pair once one of
        /// the colliders is deactivated, and the pool deactivates the bullet between flights.
        /// </summary>
        public static void PassThroughShooter(IEntity bullet, IEntity weapon)
        {
            Collider[] previous = bullet.TryGetIgnoredColliders(out Collider[] p) ? p : null;
            Collider[] next = weapon.TryGetShooterColliders(out Collider[] s) ? s : null;

            if (previous == null && next == null)
                return;

            BulletColliders.Clear();
            bullet.GetGameObject().GetComponentsInChildren(false, BulletColliders);

            if (previous != next)
                SetIgnored(previous, false);
            SetIgnored(next, true);

            // An entity value cannot hold null: a bullet now fired by a plain gun drops the key.
            if (next != null)
                bullet.SetIgnoredColliders(next);
            else
                bullet.DelIgnoredColliders();
        }

        private static void SetIgnored(Collider[] shooter, bool ignore)
        {
            if (shooter == null)
                return;

            foreach (Collider own in BulletColliders)
            {
                // Once per bullet collider, not once per pair: three native calls each, and a
                // vehicle's hull can be many colliders, on every round.
                if (!IsLive(own))
                    continue;

                foreach (Collider other in shooter)
                    if (IsLive(other))
                        Physics.IgnoreCollision(own, other, ignore);
            }
        }

        // Unity refuses, with an error, to pair a collider that is switched off.
        private static bool IsLive(Collider collider) =>
            collider != null && collider.enabled && collider.gameObject.activeInHierarchy;

        // Spread turns the bullet about the world vertical, not the fire point's own up: the
        // weapon tilts with the fire animation, and a tilted axis would send bullets into the
        // floor or over a target's head. A weapon without Spread fires dead straight.
        /// <summary>The vertical spread as a share of the horizontal one.</summary>
        private const float VERTICAL_SPREAD = 0.6f;

        private static Quaternion GetSpreadRotation(IEntity weapon, Transform firePoint)
        {
            if (!weapon.TryGetSpread(out IValue<float> spread) || spread.Value <= 0f)
                return firePoint.rotation;

            float angle = Random.Range(-spread.Value, spread.Value);
            // And up and down, a little less: about the level axis across the shot (not the fire point's own, which
            // tilts with the fire animation).
            Vector3 forward = firePoint.forward;
            Vector3 across = Vector3.Cross(Vector3.up, new Vector3(forward.x, 0f, forward.z));
            float pitch = Random.Range(-spread.Value, spread.Value) * VERTICAL_SPREAD;
            Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);
            if (across.sqrMagnitude > 1e-6f)
                turn = Quaternion.AngleAxis(pitch, across.normalized) * turn;
            return turn * firePoint.rotation;
        }

        public static void SpawnShell(GameFactory gameFactory, IEntity weapon, Transform shellPoint, float impulse)
        {
            IEntity shell = gameFactory.Create(weapon.GetShellPrefab());
            shell.GetTransform().SetPositionAndRotation(shellPoint.position, shellPoint.rotation);

            // The body is placed too, not just the transform. An interpolated body — the tank's big
            // casing — is drawn from its own pose, so it went back to wherever the pool had left it
            // and fell out of the sky there. And a casing re-rented from the pool still carried the
            // velocity it had when it was put away.
            Rigidbody body = shell.GetRiggedBody();
            body.position = shellPoint.position;
            body.rotation = shellPoint.rotation;
            body.linearVelocity = Vector3.zero;
            body.AddForce((Vector3.up + shellPoint.right) * impulse, ForceMode.Impulse);

            // A casing that has a spin tumbles as it leaves; one without leaves still.
            float spin = shell.TryGetShellSpin(out float rate) ? rate : 0f;
            body.angularVelocity = EjectSpin(shellPoint.up, shellPoint.right, spin,
                Random.Range(0.7f, 1f), Random.Range(-0.5f, 0.5f));
        }

        /// <summary>
        /// Angular velocity (rad/s, magnitude <paramref name="spin"/>) for a casing leaving the
        /// ejection point. The casing lies along the point's forward, so it tumbles end over end —
        /// mostly about the point's up, with <paramref name="sideShare"/> of a flip about its right —
        /// and never spins about its own length, where turning would not show.
        /// </summary>
        public static Vector3 EjectSpin(Vector3 up, Vector3 right, float spin, float upShare, float sideShare)
        {
            if (spin <= 0f)
                return Vector3.zero;

            Vector3 axis = up * upShare + right * sideShare;
            return axis.sqrMagnitude > 1e-8f ? axis.normalized * spin : up * spin;
        }

        public static void UnSpawnEntity(in GameFactory factory, in IEntity entity) => factory.Destroy(entity);

        public static void SpawnCharacter(MonoEntity characterPrefab, Transform spawnPoint, IEntityWorld<IEntity> entityWorld,
            GameFactory gameFactory)
        {
            IEntity entity = gameFactory.Create(characterPrefab);
            entity.GetTransform().position = spawnPoint.position;
            entityWorld.Add(entity);
        }

        // ---- Waves and groups (the horde scenes pour and release crowds alike; how many are due: TimerUseCase.TakeWhole):
        // a random spot, ground under it. ----

        /// <summary>A random point (XZ) in the rect of <paramref name="size"/> centred on <paramref name="centre"/>.</summary>
        public static Unity.Mathematics.float2 PointInRect(ref Unity.Mathematics.Random random, Unity.Mathematics.float2 centre,
            Unity.Mathematics.float2 size) => centre + (random.NextFloat2() - 0.5f) * size;

        /// <summary>A random point (XZ) within <paramref name="radius"/> of <paramref name="centre"/>, even over the disc.</summary>
        public static Unity.Mathematics.float2 PointInDisc(ref Unity.Mathematics.Random random, Unity.Mathematics.float2 centre, float radius) =>
            centre + random.NextFloat2Direction() * (radius * Unity.Mathematics.math.sqrt(random.NextFloat()));

        /// <summary>
        /// Ground at <paramref name="height"/> is fit to come out on near <paramref name="baseHeight"/>: there is ground (not NaN), not
        /// over <paramref name="maxRise"/> higher (a roof, a ramp) nor <paramref name="maxDrop"/> lower (a pit).
        /// </summary>
        public static bool IsGroundSpot(float height, float baseHeight, float maxRise, float maxDrop) =>
            !float.IsNaN(height) && height <= baseHeight + maxRise && height >= baseHeight - maxDrop;

        /// <summary>
        /// The median of <paramref name="heights"/> (sorted here; the caller's buffer), <paramref name="fallback"/> when it is empty: the
        /// ground level round a spot that a house standing on it does not lift.
        /// </summary>
        public static float MedianOf(List<float> heights, float fallback)
        {
            if (heights.Count == 0)
                return fallback;
            heights.Sort();
            return heights[heights.Count / 2];
        }

        // ---- A spot on the ground to put something down (the sandbox's tanks and bosses) ----

        private const int SPOT_SIDES = 12;

        /// <summary>The area's corners moved <paramref name="inset"/> inside.</summary>
        public static void InsetArea(Vector2 areaMin, Vector2 areaMax, float inset, out Vector2 min, out Vector2 max)
        {
            min = areaMin + Vector2.one * inset;
            max = areaMax - Vector2.one * inset;
        }

        /// <summary>
        /// A spot round <paramref name="around"/> (none — round the world's origin), inside the area, <paramref name="lift"/>
        /// over the ground found from <paramref name="drop"/> m up. <paramref name="randomSide"/> — from a random side (one
        /// <c>Random.value</c>); otherwise behind it first. Twelve sides at <paramref name="distance"/>, then twelve at 0.6 of it.
        /// </summary>
        public static bool TryFindGroundSpot(Transform around, float distance, bool randomSide, Vector2 areaMin, Vector2 areaMax,
            float drop, float lift, out Vector3 at, out Vector3 center)
        {
            center = around != null ? around.position : Vector3.zero;
            Vector3 back = around != null ? -around.forward : Vector3.back;
            float behind = Mathf.Atan2(back.z, back.x);
            // Inside the area and over ground: off the map's edge it fell through the void.
            at = default;
            bool found = false;
            float start = randomSide ? Random.value * Mathf.PI * 2f : behind;
            for (int i = 0; i < SPOT_SIDES * 2 && !found; i++)
            {
                // Round from the start: a random side, or behind first.
                int step = (i % SPOT_SIDES + 1) / 2 * (i % 2 == 0 ? 1 : -1);
                float a = start + step * Mathf.PI * 2f / 12f;
                float d = i < SPOT_SIDES ? distance : distance * 0.6f;
                Vector3 p = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                if (p.x < areaMin.x || p.x > areaMax.x || p.z < areaMin.y || p.z > areaMax.y)
                    continue;
                if (!PhysicsQueryUseCase.TryGetGroundBelow(p, drop, drop * 2f, ~0, out RaycastHit ground))
                    continue;
                at = ground.point + Vector3.up * lift;
                found = true;
            }

            return found;
        }

        /// <summary>
        /// How a thing put at <paramref name="at"/> faces: <paramref name="towardCenter"/> — the centre; otherwise the way
        /// <paramref name="around"/> looks. Flat; none — world forward.
        /// </summary>
        public static Quaternion FacingFlat(bool towardCenter, Vector3 at, Vector3 center, Transform around)
        {
            Vector3 look = towardCenter ? center - at : (around != null ? around.forward : Vector3.forward);
            look.y = 0f;
            return Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward);
        }

        /// <summary>A spot found <paramref name="lift"/> over the ground, taken back down onto it.</summary>
        public static Vector3 OnGround(Vector3 at, float lift) => at - Vector3.up * lift;

        /// <summary>A copy of <paramref name="prefab"/> at a pose, named.</summary>
        public static T SpawnAt<T>(T prefab, Vector3 at, Quaternion rotation, string name) where T : Object
        {
            T copy = Object.Instantiate(prefab, at, rotation); // perf-ok: one-off spawns (the sandbox's hotkeys)
            copy.name = name;
            return copy;
        }
    }
}
