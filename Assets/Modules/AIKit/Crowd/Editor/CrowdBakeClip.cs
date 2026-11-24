using System;
using UnityEngine;

namespace AIKit.Crowd.EditorTools
{
    /// <summary>One animation of a crowd bake: its own run of rows in the vertex animation texture, in list order.</summary>
    [Serializable]
    public sealed class CrowdBakeClip
    {
        [Tooltip("Name the game finds the rows by (run, attack, idle...).")]
        public string name;

        public AnimationClip clip;

        [Tooltip("Played as a loop: the last frame equals the first and is not stored. Off: played once, its last frame kept.")]
        public bool loop = true;

        [Tooltip("Every frame put on the ground: its lowest point at y 0 (a crawl, a fall).")]
        public bool grounded;

        [Tooltip("Measure the clip's horizontal root speed (m/s at render scale 1) into its row.")]
        public bool measureRootSpeed;
    }
}
