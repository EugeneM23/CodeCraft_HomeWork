using System;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The bits of meat a monster's death and an HE hit throw up and to the sides (<see cref="MeatChunkUseCase"/>, the user
    /// 2026-11-26): blood-coloured physics cubes that fly, fall, roll and lie where they stop for good, the oldest going
    /// when there are more than <see cref="lying"/>. Tuned on the debug panel's «Враги» tab.
    /// </summary>
    [Serializable]
    public sealed class MeatLook
    {
        [Tooltip("Meat instead of the drops that fly up and to the sides; off: the drops as before.")]
        public bool on = true;

        [Tooltip("Bits a whole burst throws (the death's upward one; each side throws half).")]
        [Range(0, 40)] public int pieces = 8;

        [Tooltip("Edge of a bit (m), about; each is 0.7..1.3 of it.")]
        [Range(0.02f, 0.5f)] public float size = 0.12f;

        [Tooltip("Launch speed (m/s), about; each takes 0.6..1.2 of it.")]
        [Range(0f, 20f)] public float speed = 6f;

        [Tooltip("How far a bit strays from the burst's way: 0 a jet, 1 a wide cone.")]
        [Range(0f, 1.5f)] public float spread = 0.6f;

        [Tooltip("Bits lying on the ground at most: past it the oldest go.")]
        [Range(0, MeatChunks.MAX_LYING)] public int lying = 800;
    }
}
