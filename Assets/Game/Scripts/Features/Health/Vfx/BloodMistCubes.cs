using UnityEngine;

namespace Game
{
    /// <summary>
    /// The cubes of the blood mist (BloodMistView owns one, BloodMistUseCase moves them): position, velocity, age, life
    /// and full edge of each, the first <see cref="Count"/> live. Fixed capacity: a puff into a full buffer takes the
    /// place of random old cubes.
    /// </summary>
    public sealed class BloodMistCubes
    {
        public readonly Vector3[] Position;
        public readonly Vector3[] Velocity;
        public readonly float[] Age;
        public readonly float[] Life;
        public readonly float[] Size;
        public int Count;

        public BloodMistCubes(int capacity)
        {
            Position = new Vector3[capacity];
            Velocity = new Vector3[capacity];
            Age = new float[capacity];
            Life = new float[capacity];
            Size = new float[capacity];
        }

        public int Capacity => Position.Length;
    }
}
