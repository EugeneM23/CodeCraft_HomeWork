using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A slab heaved up beside the worm's rift (<see cref="WormShardsUseCase.PlanSlab"/>): hinged on its far edge in the
    /// ground, its near edge, at the rift, lifted.
    /// </summary>
    public struct WormSlab
    {
        /// <summary>Out from the rift to its side.</summary>
        public Vector3 Across;

        /// <summary>m across the rift.</summary>
        public float Width;

        /// <summary>m along the rift.</summary>
        public float Length;

        /// <summary>Its rotation as it lay flat in the ground.</summary>
        public Quaternion Flat;

        /// <summary>Its rotation heaved up.</summary>
        public Quaternion Lifted;

        /// <summary>The axis it swings up about (along it).</summary>
        public Vector3 Axis;

        /// <summary>Its far edge, in the ground.</summary>
        public Vector3 Hinge;

        /// <summary>Its middle as it lay flat.</summary>
        public Vector3 FlatCentre;
    }
}
