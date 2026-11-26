using UnityEngine;

namespace Game
{
    /// <summary>Plain box geometry on Bounds the caller gives: its corners. Stateless; shared (the blood's catch box, the dirt's height range).</summary>
    public static class BoundsUseCase
    {
        /// <summary>
        /// Corner <paramref name="k"/> (0..7) of a box: bit 0 picks +x, bit 1 +y, bit 2 +z (clear: the minus side).
        /// </summary>
        public static Vector3 Corner(Bounds box, int k)
        {
            Vector3 c = box.center;
            Vector3 e = box.extents;
            return c + new Vector3((k & 1) != 0 ? e.x : -e.x, (k & 2) != 0 ? e.y : -e.y, (k & 4) != 0 ? e.z : -e.z);
        }

        /// <summary>
        /// A box in <paramref name="from"/>'s space taken into <paramref name="root"/>'s space: the box round its eight
        /// corners there (<see cref="Corner"/>, in that order).
        /// </summary>
        public static Bounds ToSpace(Transform root, Transform from, Bounds bounds)
        {
            var result = new Bounds();
            bool any = false;
            EncapsulateInSpace(ref result, ref any, root, from, bounds);
            return result;
        }

        /// <summary>
        /// <see cref="ToSpace"/> grown into <paramref name="into"/> corner by corner, for a box round several boxes:
        /// the first corner while <paramref name="any"/> is false starts it.
        /// </summary>
        public static void EncapsulateInSpace(ref Bounds into, ref bool any, Transform root, Transform from,
            Bounds bounds)
        {
            for (int k = 0; k < 8; k++)
            {
                Vector3 local = root.InverseTransformPoint(from.TransformPoint(Corner(bounds, k)));
                if (!any)
                {
                    into = new Bounds(local, Vector3.zero);
                    any = true;
                }
                else
                {
                    into.Encapsulate(local);
                }
            }
        }
    }
}
