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
    }
}
