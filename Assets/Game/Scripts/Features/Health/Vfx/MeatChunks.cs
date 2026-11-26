using UnityEngine;

namespace Game
{
    /// <summary>
    /// The bits of meat (<see cref="MeatChunkUseCase"/> throws, settles and lays them; MeatChunksView owns and draws them):
    /// a pool of physics cubes in flight (a Rigidbody and a box collider each, drawn by instancing, no renderer) and a ring
    /// of the ones that stopped, now only a matrix and a colour, drawn by instancing too: no body, no collider, no object.
    /// </summary>
    public sealed class MeatChunks
    {
        /// <summary>Bits in flight at most: a throw past it is cut short.</summary>
        public const int MAX_FLYING = 160;

        /// <summary>The ring's size: the most the lying limit (MeatLook.lying) can be set to.</summary>
        public const int MAX_LYING = 4000;

        public readonly Rigidbody[] Bodies = new Rigidbody[MAX_FLYING];
        public readonly Vector4[] FlyingColors = new Vector4[MAX_FLYING];
        public readonly float[] Sizes = new float[MAX_FLYING];
        public readonly float[] Ages = new float[MAX_FLYING];
        public readonly float[] Still = new float[MAX_FLYING];
        public readonly bool[] Busy = new bool[MAX_FLYING];

        /// <summary>Bits in flight now (Busy ones).</summary>
        public int Flying;

        public readonly Matrix4x4[] Lying = new Matrix4x4[MAX_LYING];
        public readonly Vector4[] LyingColors = new Vector4[MAX_LYING];

        /// <summary>The oldest lying bit's slot and how many lie.</summary>
        public int Head;
        public int LyingCount;
    }
}
