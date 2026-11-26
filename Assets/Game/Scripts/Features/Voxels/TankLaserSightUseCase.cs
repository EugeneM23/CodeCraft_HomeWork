using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The laser sight's rules (TankLaserSight is its shell): where the shell's way ends - the first thing on the
    /// barrel's straight way past the tank's own parts, or a horde monster - where the emitter sits on the turret, and
    /// how the line and its dot are drawn: the line fades out over <see cref="SHOW"/> m, the dot shows where it lands
    /// when that is within it.
    /// </summary>
    public static class TankLaserSightUseCase
    {
        public const float REACH = 45f;          // m the shell's way is looked along
        public const float SHOW = 14f;           // m the line fades out over
        public const float SHELL_RADIUS = 0.3f;  // m: a shell meets a horde monster this far off its line (BulletMoveBehaviour)
        public const float DOT = 0.16f;          // m: the dot
        public const float DOT_FAR = 0.35f;      // the dot's brightness at the far end of SHOW
        public const float DOT_OUT = 0.03f;      // m out from the surface the dot sits, towards the emitter
        // The emitter (the user: over the gun, on the turret): this far out from the turret's middle along the gun, this
        // far over the gun's axis.
        public const float MOUNT_OUT = 0.95f;
        public const float MOUNT_UP = 0.3f;

        /// <summary>How the line and the dot are drawn this frame.</summary>
        public struct Beam
        {
            public bool Visible;      // false: the end is right at the emitter, nothing to draw
            public Vector3 From;
            public Vector3 To;        // where the line stops: the end, or SHOW m out
            public float EndAlpha;    // what is left of it where the line stops
            public bool DotVisible;
            public Vector3 DotFrom;   // a short line across the view at the hit
            public Vector3 DotTo;
            public float DotAlpha;
        }

        /// <summary>
        /// The first hit along the way within REACH that is not part of <paramref name="own"/> (the tank itself), or
        /// the far end of the reach. True when it met something. <paramref name="hits"/> is the caller's buffer.
        /// </summary>
        public static bool Cast(Vector3 from, Vector3 way, Transform own, RaycastHit[] hits, out Vector3 end)
        {
            end = from + way * REACH;
            int n = Physics.RaycastNonAlloc(from, way, hits, REACH, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = REACH;
            bool hit = false;
            for (int i = 0; i < n; i++)
            {
                if (own != null && hits[i].transform.IsChildOf(own))
                    continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    end = hits[i].point;
                    hit = true;
                }
            }
            return hit;
        }

        /// <summary>
        /// The horde's monsters have no colliders (the user: stop on zombies and roaches too): the same swept test the
        /// shells use, along the way from <paramref name="muzzle"/> up to where physics stopped it. True with the
        /// monster's point when one is in the way.
        /// </summary>
        public static bool TryStopOnMonster(Vector3 muzzle, Vector3 end, out Vector3 monster)
        {
            monster = end;
            return GameContext.TryGetInstance(out GameContext game) && game.TryGetEnemyTargets(out IEnemyTargets targets)
                && targets is EnemyTargets all && all.AliveCount > 0
                && all.RaycastNonPhysical(muzzle, end, SHELL_RADIUS, out EnemyRef _, out monster);
        }

        /// <summary>The player's tank, or null when there is none.</summary>
        public static IEntity FindPlayerTank()
        {
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                return character.Value;
            return null;
        }

        /// <summary>The tank's own transform and its cannon's fire point (null when it has none).</summary>
        public static void FindMuzzle(IEntity tank, out Transform root, out Transform muzzle)
        {
            root = null;
            muzzle = null;
            if (tank == null)
                return;
            tank.TryGetTransform(out root);
            if (tank.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null)
                cannon.Value.TryGetFirePoint(out muzzle);
        }

        /// <summary>
        /// What the emitter goes on: the turret's pivot (else the tank's root) for its middle, and the visible turret
        /// (it rocks on the hull's springs) to ride on. False when there is neither.
        /// </summary>
        public static bool PickMount(IEntity tank, Transform root, out Transform pivot, out Transform turret)
        {
            pivot = tank.TryGetTurretPivot(out Transform p) && p != null ? p : root;
            turret = tank.TryGetTurretVisual(out Transform v) && v != null ? v : pivot;
            return pivot != null && turret != null;
        }

        /// <summary>
        /// Where the emitter sits: on the gun's axis <paramref name="out"/> m from the turret's middle (the pivot,
        /// at the gun's height), and <paramref name="up"/> m over it.
        /// </summary>
        public static Vector3 MountPoint(Vector3 pivot, Vector3 muzzle, Vector3 gunForward, Vector3 turretUp, float @out, float up)
        {
            Vector3 flat = new(gunForward.x, 0f, gunForward.z);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            Vector3 middle = new(pivot.x, muzzle.y, pivot.z);
            return middle + flat * @out + turretUp * up;
        }

        /// <summary>
        /// The line from the emitter at <paramref name="from"/> onto <paramref name="end"/>, fading out over SHOW; the
        /// dot (when it met something within SHOW) a short line across the view (<paramref name="viewRight"/>) at the hit.
        /// </summary>
        public static Beam ShapeBeam(Vector3 from, Vector3 end, bool onSomething, Vector3 viewRight)
        {
            Beam beam = default;
            Vector3 toEnd = end - from;
            float distance = toEnd.magnitude;
            if (distance < 1e-3f)
                return beam;
            Vector3 dir = toEnd / distance;
            float shown = Mathf.Min(distance, SHOW);
            float far = 1f - shown / SHOW; // what is left of it where the line stops
            beam.Visible = true;
            beam.From = from;
            beam.To = from + dir * shown;
            beam.EndAlpha = far * far;

            beam.DotVisible = onSomething && distance <= SHOW;
            if (beam.DotVisible)
            {
                // With View alignment and the dot shading it is a soft spot.
                Vector3 at = end - dir * DOT_OUT;
                beam.DotFrom = at - viewRight * (DOT * 0.5f);
                beam.DotTo = at + viewRight * (DOT * 0.5f);
                beam.DotAlpha = Mathf.Lerp(1f, DOT_FAR, distance / SHOW);
            }
            return beam;
        }
    }
}
