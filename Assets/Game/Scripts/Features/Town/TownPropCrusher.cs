using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Fences, hedges, bushes, poles, signs, bins, benches and the like do not hold the tank up at all (the user,
    /// 2026-11-24: «Заборы, кусты и столбы не должны задерживать танк вообще»). They stand on the Flimsy layer, which
    /// the tank's hull does not collide with; this cuts out of each of them whatever the moving hull passes through
    /// (VoxelBody.RamBox: the voxels thrown on ahead as debris, the Carved signal for the sound), so a fence opens
    /// where the tank goes, a lamp post snaps at its foot and its top falls (what is left without a hold on the
    /// ground breaks away). Shells and the horde still hit them as before.
    /// </summary>
    public sealed class TownPropCrusher : MonoBehaviour
    {
        /// <summary>Slowest the hull may move (m/s) and still break what it passes through; slower, it just stands in it.</summary>
        private const float MIN_SPEED = 0.3f;

        /// <summary>How often (s) one prop may be bitten again while the hull is in it.</summary>
        private const float BITE_EVERY = 0.05f;

        /// <summary>Margin (m) round the hull's box, and how many physics steps ahead along its velocity it reaches.</summary>
        private const float MARGIN = 0.2f;
        private const float STEPS_AHEAD = 3f;

        private const int DEBRIS = 24;

        /// <summary>Seconds between two looks for vehicles that ram (VoxelRammer).</summary>
        private const float FIND_EVERY = 2f;

        private static readonly List<TownProp> s_props = new();
        private static TownPropCrusher s_live;

        private readonly Dictionary<TownProp, float> _next = new();
        private readonly List<(Rigidbody body, VoxelBody[] parts)> _vehicles = new();
        private float _findAt;

        public static void Add(TownProp prop)
        {
            s_props.Add(prop);
            if (s_live == null)
                s_live = new GameObject("[TownPropCrusher]").AddComponent<TownPropCrusher>();
        }

        public static void Remove(TownProp prop) => s_props.Remove(prop);

        private void OnDestroy()
        {
            if (s_live == this)
                s_live = null;
        }

        private void FixedUpdate() // perf-ok: prototype; one box test per small prop per step, a bite only where the hull is
        {
            if (Time.time >= _findAt)
                FindVehicles();

            float now = Time.time;
            foreach ((Rigidbody body, VoxelBody[] parts) in _vehicles)
            {
                if (body == null)
                    continue;
                Vector3 velocity = body.linearVelocity;
                if (new Vector2(velocity.x, velocity.z).magnitude < MIN_SPEED)
                    continue;
                if (!Hull(parts, out Bounds hull))
                    continue;
                hull.Expand(MARGIN * 2f);
                Bounds ahead = hull;
                ahead.center += velocity * (Time.fixedDeltaTime * STEPS_AHEAD);
                hull.Encapsulate(ahead);

                for (int i = s_props.Count - 1; i >= 0; i--)
                {
                    TownProp prop = s_props[i];
                    if (prop == null)
                    {
                        s_props.RemoveAt(i);
                        continue;
                    }

                    VoxelBody voxels = prop.Body;
                    if (voxels == null || voxels.SolidCount == 0)
                        continue;
                    Bounds own = voxels.WorldBounds;
                    if (!own.Intersects(hull))
                        continue;
                    if (_next.TryGetValue(prop, out float next) && now < next)
                        continue;
                    _next[prop] = now + BITE_EVERY;

                    Vector3 min = Vector3.Max(own.min, hull.min), max = Vector3.Min(own.max, hull.max);
                    Vector3 centre = (min + max) * 0.5f, half = (max - min) * 0.5f + Vector3.one * 0.05f;
                    Vector3 throwVelocity = velocity * 0.7f + Vector3.up * 1.5f;
                    int broke = voxels.RamBox(centre, Quaternion.identity, half, throwVelocity, true, DEBRIS);
                    if (broke > 0)
                        VoxelSignals.RaiseCarved(centre, half.magnitude, broke);
                }
            }
        }

        private void FindVehicles()
        {
            _findAt = Time.time + FIND_EVERY;
            _vehicles.Clear();
            foreach (VoxelRammer rammer in FindObjectsByType<VoxelRammer>(FindObjectsSortMode.None)) // perf-ok: every 2 s
            {
                var body = rammer.GetComponent<Rigidbody>();
                if (body != null)
                    _vehicles.Add((body, rammer.GetComponentsInChildren<VoxelBody>(true)));
            }
        }

        /// <summary>
        /// The world box round what one sees of the vehicle (its voxel skin: hull, tracks, turret, gun): its
        /// colliders are narrower than its tracks, and a lamp it brushes with a track must go.
        /// </summary>
        private static bool Hull(VoxelBody[] parts, out Bounds hull)
        {
            hull = default;
            bool any = false;
            foreach (VoxelBody c in parts)
            {
                if (c == null || !c.IsCreated || c.SolidCount == 0 || !c.gameObject.activeInHierarchy)
                    continue;
                if (!any)
                {
                    hull = c.WorldBounds;
                    any = true;
                }
                else
                    hull.Encapsulate(c.WorldBounds);
            }

            return any;
        }
    }
}
