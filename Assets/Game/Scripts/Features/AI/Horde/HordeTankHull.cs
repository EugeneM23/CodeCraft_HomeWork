using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The player's vehicle as the horde holds it (<see cref="HordeBehaviour"/>): its root, its body and its hull box in
    /// the root's space. A null <see cref="Root"/>: no vehicle.
    /// </summary>
    public readonly struct HordeTankHull
    {
        public readonly Transform Root;
        public readonly Rigidbody Body;
        /// <summary>Centre of the hull box in the root's space.</summary>
        public readonly Vector3 Center;
        /// <summary>Half extents of the hull box.</summary>
        public readonly Vector3 Half;

        public HordeTankHull(Transform root, Rigidbody body, Vector3 center, Vector3 half)
        {
            Root = root;
            Body = body;
            Center = center;
            Half = half;
        }
    }
}
