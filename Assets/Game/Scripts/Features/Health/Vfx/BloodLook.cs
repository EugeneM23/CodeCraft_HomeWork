using System;
using Game.Voxels;
using UnityEngine;

namespace Game
{
    /// <summary>What a body's blood looks like as voxel drops. The defaults are a saturated red.</summary>
    [Serializable]
    public sealed class BloodLook
    {
        // Was `colors` (Regax's green). Renamed without FormerlySerializedAs on purpose: the green
        // saved in prefabs and kept by open scenes must give way to the red defaults.
        [Tooltip("Blood colours (sRGB): drops, splats, veins in the meat, stains on the tank.")]
        public Color[] palette = { new(0.80f, 0.03f, 0.02f), new(0.50f, 0.02f, 0.01f) };

        [Tooltip("0 dry, 1 soaking: glossier and darker in the Game/Voxel shader.")]
        [Range(0f, 1f)] public float wetness = 0.9f;

        [Tooltip("Edge of one drop, m: three quarters of a 5 cm voxel.")]
        public float dropSize = 0.0375f;

        /// <summary>Every blood and goo colour this much darker (the user: darker and glossy, like water).</summary>
        public const float DARKEN = 0.7f;

        /// <summary>The least wetness any blood or goo voxel has (the user: glossy like water).</summary>
        public const float MIN_WETNESS = 1f;

        public Color32[] ToVoxels()
        {
            var voxels = new Color32[palette.Length];
            for (int i = 0; i < palette.Length; i++)
                voxels[i] = Voxel(palette[i], wetness);
            return voxels;
        }

        /// <summary>A blood or goo colour (sRGB) as a voxel: darkened and wet (glossy) like the rest.</summary>
        public static Color32 Voxel(Color color, float wetness = MIN_WETNESS)
        {
            Color dark = color * DARKEN;
            dark.a = 1f;
            return MeshVoxelizer.WithWetness(MeshVoxelizer.ToVertexColor(dark), Mathf.Max(wetness, MIN_WETNESS));
        }
    }
}
