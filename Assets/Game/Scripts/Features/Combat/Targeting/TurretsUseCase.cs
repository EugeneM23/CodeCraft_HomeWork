using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game
{
    /// <summary>
    /// The turret skill's rules (<see cref="TurretsBehaviour"/>, GDD §3): how many boxes show and how hard they hit,
    /// when they may fire and when each fires next, where on the deck each box stands, and how a box and its weapon
    /// are made. Stateless: the behaviour keeps the boxes and their timers and passes them in.
    /// </summary>
    public static class TurretsUseCase
    {
        /// <summary>Boxes on a hull: rear left, rear right, roof rear.</summary>
        public const int MAX_TURRETS = 3;

        /// <summary>The turrets fire while the hull is intact, somebody drives and the tank is not stunned.</summary>
        public static bool CanFire(Health health, IReactiveVariable<IEntity> driver, IEntity tank) =>
            (health == null || health.Exists()) && (driver == null || driver.Value != null) &&
            !TankStunUseCase.IsStunned(tank);

        /// <summary>How many boxes the skill shows.</summary>
        public static int ShownCount(int turretCount) => Mathf.Clamp(turretCount, 0, MAX_TURRETS);

        /// <summary>A turret bullet's damage: the settings' times the skill's factor, at least 1.</summary>
        public static int Damage(float turretDamage, float factor) => Mathf.Max(1, Mathf.RoundToInt(turretDamage * factor));

        /// <summary>When a box just shown fires first: the boxes' shots spread over one interval.</summary>
        public static float FirstShot(float now, float interval, int index) => now + interval * (index + 1) / MAX_TURRETS;

        /// <summary>True when a box is due to fire at <paramref name="now"/>; its next shot is then an interval on.</summary>
        public static bool TryFire(ref float nextShot, float now, float interval)
        {
            if (now < nextShot)
                return false;
            nextShot = now + interval;
            return true;
        }

        /// <summary>Turns the box at the aim point, within the gun's pitch.</summary>
        public static void Aim(Transform mount, Vector3 muzzle, Vector3 aim, float maxPitch)
        {
            if (TargetGeometry.TryAim(muzzle, aim, maxPitch, out Quaternion rotation))
                mount.rotation = rotation;
        }

        /// <summary>Experiment: a casing out of the box's right side, behind the muzzle. No field — none.</summary>
        public static void EjectCasing(CasingField casings, Transform mount, Vector3 size, Rigidbody body)
        {
            if (casings == null)
                return;
            Vector3 at = mount.position + mount.right * (size.x * 0.5f + 0.02f);
            casings.Eject(at, mount.rotation, body != null ? body.linearVelocity : Vector3.zero);
        }

        /// <summary>
        /// Where box <paramref name="index"/> stands on the engine deck behind the main turret (x, z in the tank's
        /// space): the side boxes against the hull's edges (clear of the antenna and the turret's sweep), the centre one
        /// against the rear edge.
        /// </summary>
        public static Vector3 Footprint(int index, Bounds hull, Vector3 size)
        {
            float rearZ = hull.min.z + size.z * 0.5f + 0.05f;
            return index switch
            {
                0 => new Vector3(hull.min.x + size.x * 0.5f + 0.02f, 0f, rearZ + 0.1f), // rear left
                1 => new Vector3(hull.max.x - size.x * 0.5f - 0.02f, 0f, rearZ + 0.1f), // rear right
                _ => new Vector3(hull.center.x, 0f, rearZ) // roof rear, centre
            };
        }

        /// <summary>
        /// Box <paramref name="index"/>, hidden, flush on the deck under <paramref name="parent"/> (it rocks with the
        /// hull), with its muzzle at its front.
        /// </summary>
        public static GameObject SpawnMount(int index, Transform root, Transform parent, Transform turretVisual,
            Bounds hull, Vector3 size, Material material, out Transform muzzle)
        {
            Vector3 footprint = Footprint(index, hull, size);
            float deck = DeckTop(root, parent, turretVisual, hull.max.y, footprint, size);
            Vector3 local = new Vector3(footprint.x, deck + size.y * 0.5f, footprint.z);

            var mount = new GameObject($"CombatTurret_{index}");
            mount.transform.SetParent(parent, false);
            mount.transform.position = root.TransformPoint(local);
            mount.transform.rotation = root.rotation;

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Box";
            // At once: a deferred Destroy leaves the box's collider in the hull until the frame ends.
            Object.DestroyImmediate(box.GetComponent<Collider>());
            box.transform.SetParent(mount.transform, false);
            box.transform.localScale = size;
            if (material != null)
                box.GetComponent<MeshRenderer>().sharedMaterial = material;

            muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(mount.transform, false);
            muzzle.localPosition = new Vector3(0f, 0f, size.z * 0.5f + 0.05f);

            mount.SetActive(false);
            return mount;
        }

        /// <summary>
        /// A box's weapon: the given bullet at the shared damage and the turrets' spread, fired from its muzzle; its
        /// bullets fly through the tank's hull.
        /// </summary>
        public static IEntity MakeWeapon(IEntity tank, Transform mount, Transform muzzle, MonoEntity bullet,
            IReactiveVariable<int> damage, float spread, Collider[] hullColliders)
        {
            IEntity weapon = new Entity();
            weapon.AddBulletPrefab(bullet);
            weapon.AddDamage(damage);
            weapon.AddSpread(new Const<float>(spread));
            weapon.AddFirePoint(muzzle);
            weapon.AddTransform(mount);
            weapon.AddWeaponOwner(tank);
            if (hullColliders.Length > 0)
                weapon.AddShooterColliders(hullColliders);
            return weapon;
        }

        /// <summary>The machine gun's bullet; without a machine gun, the cannon's.</summary>
        public static MonoEntity FindBulletPrefab(IEntity tank)
        {
            if (tank.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> mg) && mg.Value != null &&
                mg.Value.TryGetBulletPrefab(out MonoEntity bullet) && bullet != null)
                return bullet;
            if (tank.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null &&
                cannon.Value.TryGetBulletPrefab(out MonoEntity shell) && shell != null)
                return shell;
            return null;
        }

        /// <summary>
        /// The hull's solid colliders on the tank's body: turret and machine-gun bullets fly through them
        /// (the weapon's ShooterColliders, SpawnUseCase.PassThroughShooter).
        /// </summary>
        public static Collider[] HullColliders(Transform root)
        {
            var result = new List<Collider>();
            Rigidbody body = root.GetComponentInParent<Rigidbody>();
            foreach (Collider collider in root.GetComponentsInChildren<Collider>())
            {
                if (collider.isTrigger || !collider.enabled)
                    continue;
                if (body != null && collider.attachedRigidbody != body)
                    continue;
                result.Add(collider);
            }

            return result.ToArray();
        }

        /// <summary>
        /// The hull's box in the tank's local space: the largest solid BoxCollider of the tank's body (the hull; the
        /// smaller one is the turret), else the Tiger's hull. Not the renderers: under the hull visual sit the main
        /// turret and its gun, the antenna, the exhaust smoke (a world-space particle system whose bounds follow the
        /// trail), the skirts and the voxel skin, and their union is far bigger than the deck.
        /// </summary>
        public static Bounds HullBounds(Transform root)
        {
            var best = new Bounds(new Vector3(0f, 0.645f, 0f), new Vector3(2.025f, 0.39f, 2.775f));
            float bestVolume = 0f;
            Rigidbody body = root.GetComponentInParent<Rigidbody>();
            foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger || !box.enabled || (body != null && box.attachedRigidbody != body))
                    continue;
                Bounds local = ToRootSpace(root, box.transform, new Bounds(box.center, box.size));
                float volume = local.size.x * local.size.y * local.size.z;
                if (volume <= bestVolume)
                    continue;
                best = local;
                bestVolume = volume;
            }

            return best;
        }

        /// <summary>
        /// The top of the deck under a box at <paramref name="footprint"/> (x, z in the tank's space): the hull's top,
        /// raised by low deck details lying on it (grilles, fans, hatches), so the box sits flush on them; tall thin
        /// parts (the antenna) and the main turret are left out.
        /// </summary>
        public static float DeckTop(Transform root, Transform hullVisual, Transform turretVisual, float hullTop,
            Vector3 footprint, Vector3 size)
        {
            const float LIE_TOLERANCE = 0.05f;
            const float MAX_DETAIL = 0.15f;

            float top = hullTop;
            float minX = footprint.x - size.x * 0.5f, maxX = footprint.x + size.x * 0.5f;
            float minZ = footprint.z - size.z * 0.5f, maxZ = footprint.z + size.z * 0.5f;
            foreach (MeshFilter filter in hullVisual.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null)
                    continue;
                if (turretVisual != null && filter.transform.IsChildOf(turretVisual))
                    continue;
                Bounds b = ToRootSpace(root, filter.transform, filter.sharedMesh.bounds);
                if (b.max.x <= minX || b.min.x >= maxX || b.max.z <= minZ || b.min.z >= maxZ)
                    continue;
                if (Mathf.Abs(b.min.y - hullTop) > LIE_TOLERANCE || b.max.y > hullTop + MAX_DETAIL)
                    continue;
                top = Mathf.Max(top, b.max.y);
            }

            return top;
        }

        /// <summary>A material of the hull (or of any renderer on the tank), so the boxes match it.</summary>
        public static Material HullMaterial(IEntity tank, Transform root)
        {
            Transform from = tank.TryGetHullVisual(out Transform hull) && hull != null ? hull : root;
            foreach (Renderer renderer in from.GetComponentsInChildren<Renderer>())
                if (renderer is MeshRenderer && renderer.sharedMaterial != null)
                    return renderer.sharedMaterial;
            return null;
        }

        private static Bounds ToRootSpace(Transform root, Transform from, Bounds bounds)
        {
            Vector3 c = bounds.center;
            Vector3 e = bounds.extents;
            var result = new Bounds(root.InverseTransformPoint(from.TransformPoint(c - e)), Vector3.zero);
            for (int k = 1; k < 8; k++)
            {
                var corner = new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y,
                    (k & 4) == 0 ? -e.z : e.z);
                result.Encapsulate(root.InverseTransformPoint(from.TransformPoint(c + corner)));
            }

            return result;
        }
    }
}
