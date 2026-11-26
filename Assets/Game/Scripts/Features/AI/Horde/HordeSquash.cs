using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Where the moving tank's tracks run corpses over this frame (<see cref="HordeCorpseUseCase.TryGetSquash"/>): a band
    /// round the hull's bottom, and what the squashed goo is thrown with.
    /// </summary>
    public readonly struct HordeSquash
    {
        /// <summary>Centre of the hull box, world.</summary>
        public readonly Vector3 Centre;
        /// <summary>Middle of the hull's bottom, world: the band's centre.</summary>
        public readonly Vector3 Bottom;
        public readonly Quaternion Rotation;
        /// <summary>Half extents of the band.</summary>
        public readonly float3 Band;
        /// <summary>The hull's right, world: a squashed corpse's goo is thrown out to the side it lies on.</summary>
        public readonly Vector3 Right;
        /// <summary>The tank's velocity.</summary>
        public readonly Vector3 Velocity;

        public HordeSquash(Vector3 centre, Vector3 bottom, Quaternion rotation, float3 band, Vector3 right, Vector3 velocity)
        {
            Centre = centre;
            Bottom = bottom;
            Rotation = rotation;
            Band = band;
            Right = right;
            Velocity = velocity;
        }
    }
}
