using UnityEngine;

namespace AIKit
{
    /// <summary>A turret or a head that aims apart from the body (a tank's gun): where it points is its own channel.</summary>
    public interface IAimActuator
    {
        /// <summary>Turns the aim to <paramref name="point"/> (world).</summary>
        void AimAt(Vector3 point);

        /// <summary>Turns the aim along <paramref name="direction"/> (world).</summary>
        void AimAlong(Vector3 direction);

        /// <summary>The point to aim at on <paramref name="target"/> (the middle of a hull, not its root).</summary>
        Vector3 AimPointOf(Transform target);
    }
}
