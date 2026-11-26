using UnityEngine;

namespace Game
{
    /// <summary>
    /// A searchlight riding on a turret's roof, for any tank (the player's at night, SandboxAtmosphere; an ally's,
    /// TankLamps): how high the roof is, where on the mount the light sits, and the light turned a step towards where
    /// it should look, leaning with its mount.
    /// </summary>
    public static class SearchlightUseCase
    {
        /// <summary>m over the turret's pivot the roof is taken to be when nothing drawn is there to measure.</summary>
        public const float ROOF_FALLBACK = 2.2f;

        /// <summary>m the light sits over the roof's top.</summary>
        public const float ROOF_GAP = 0.18f;

        /// <summary>
        /// The roof over the turret's pivot (at <paramref name="pivotY"/>): the top of the drawn parts under
        /// <paramref name="turret"/>, leaving out particles and the lamps' own parts (<paramref name="lamps"/>,
        /// <paramref name="light"/>; null: nothing left out), plus <see cref="ROOF_GAP"/>; <see cref="ROOF_FALLBACK"/>
        /// when nothing is drawn.
        /// </summary>
        public static float MeasureRoof(Transform turret, Transform lamps, Transform light, float pivotY)
        {
            float top = float.MinValue;
            foreach (Renderer r in turret.GetComponentsInChildren<Renderer>())
                if (r.enabled && r is not ParticleSystemRenderer && (lamps == null || !r.transform.IsChildOf(lamps))
                    && (light == null || !r.transform.IsChildOf(light)))
                    top = Mathf.Max(top, r.bounds.max.y);
            return top > float.MinValue ? top - pivotY + ROOF_GAP : ROOF_FALLBACK;
        }

        /// <summary>The height (local to <paramref name="mount"/>) of the world height <paramref name="roofY"/> straight over its middle.</summary>
        public static float RoofLocalY(Transform mount, float roofY) =>
            mount.InverseTransformPoint(new Vector3(mount.position.x, roofY, mount.position.z)).y;

        /// <summary>
        /// The light's rotation turned from <paramref name="current"/> towards <paramref name="direction"/> at
        /// <paramref name="turnRate"/> (1/s), leaning with what it rides on (<paramref name="mountUp"/>). The direction
        /// goes in as the caller has it (normalised or not), so each light keeps its own numbers.
        /// </summary>
        public static Quaternion Aim(Quaternion current, Vector3 mountUp, Vector3 direction, float turnRate, float deltaTime)
        {
            Quaternion want = Quaternion.FromToRotation(Vector3.up, mountUp) * Quaternion.LookRotation(direction, Vector3.up);
            return Quaternion.Slerp(current, want, SpringUseCase.SmoothRate(deltaTime, turnRate));
        }
    }
}
