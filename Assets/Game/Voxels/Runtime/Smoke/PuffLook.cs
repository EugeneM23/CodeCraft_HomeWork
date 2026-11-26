using System;
using UnityEngine;

namespace Game.Voxels
{
    /// <summary>
    /// How a puff cloud of see-through cubes looks and moves (PuffCloudUseCase): the blood mist, the exhaust, the
    /// cannon's smoke. Blittable (numbers and colours only), so a Burst job can take it.
    /// </summary>
    [Serializable]
    public struct PuffLook
    {
        [Tooltip("Cubes in a puff of amount 1.")]
        public int cubes;

        [Tooltip("Edge (m) of a cube at its fullest.")]
        public float size;

        [Tooltip("How long (s) a cube lives, about.")]
        public float life;

        [Tooltip("0 not seen, 1 solid.")]
        [Range(0f, 1f)] public float opacity;

        [Tooltip("Puff speed (m/s) out of where it starts.")]
        public float speed;

        [Tooltip("How far round (m) the puff starts.")]
        public float radius;

        [Tooltip("Air brake (1/s): the speed eases to nothing with time constant 1 / drag.")]
        public float drag;

        [Tooltip("Steady drift (m/s²): below 0 it settles, above it rises.")]
        public float settle;

        [Tooltip("Cubes snap to this grid (m): the voxel look; 0 — smooth.")]
        public float grid;

        [Tooltip("Colour at birth and at the end of its life (rgb; alpha unused).")]
        public Color colour;

        public Color fadeColour;
    }
}
