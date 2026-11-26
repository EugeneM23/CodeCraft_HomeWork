using UnityEngine;

namespace Game
{
    /// <summary>Where the tank's turret is, for whoever looks at it (the third-person camera orbits it).</summary>
    public static class TankTurretUseCase
    {
        /// <summary>
        /// The middle of the turret's own meshes (not the gun's), in <paramref name="tank"/>'s frame. The meshes, not the
        /// renderers: a renderer switched off (the voxel skin replaces them) has empty bounds. The turret's own spot when
        /// it has no meshes; 2 m up without a turret at all.
        /// </summary>
        /// <param name="turretVisual">The turret's visible meshes; none: <paramref name="turretPivot"/> stands for it.</param>
        /// <param name="gunVisual">The gun's group, left out; optional.</param>
        public static Vector3 CentreLocal(Transform tank, Transform turretVisual, Transform turretPivot, Transform gunVisual)
        {
            Transform turret = turretVisual != null ? turretVisual : turretPivot;
            if (turret == null)
                return Vector3.up * 2f;
            Bounds bounds = default;
            bool any = false;
            foreach (MeshFilter filter in turret.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || (gunVisual != null && filter.transform.IsChildOf(gunVisual)))
                    continue;
                Bounds local = filter.sharedMesh.bounds;
                Vector3 c = local.center;
                Vector3 e = local.extents;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = filter.transform.TransformPoint(c + new Vector3(
                        (i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                    if (!any)
                    {
                        bounds = new Bounds(corner, Vector3.zero);
                        any = true;
                    }
                    else
                        bounds.Encapsulate(corner);
                }
            }
            return tank.InverseTransformPoint(any ? bounds.center : turret.position);
        }
    }
}
