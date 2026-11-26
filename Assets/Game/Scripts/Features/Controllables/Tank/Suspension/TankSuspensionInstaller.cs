using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank's suspension (TankInstaller hands it its fields): the road wheels' springs as a value, and the
    /// behaviour that casts them every physics step. Values and behaviour are installed apart, so the tank keeps
    /// its order of values and of ticks.
    /// </summary>
    public sealed class TankSuspensionInstaller
    {
        public Transform[] Mounts { get; set; }
        public Transform[] Visuals { get; set; }
        public float WheelRadius { get; set; }
        public float MaxLength { get; set; }
        public float MinLength { get; set; }
        public float StaticSag { get; set; }
        public float DampingRatio { get; set; }

        public void InstallValues(IEntity entity) =>
            entity.AddSuspension(new TankSuspension(Mounts, Visuals, WheelRadius, MaxLength, MinLength, StaticSag, DampingRatio));

        /// <summary>The springs: first of the physics step, the drive reads what they found under the wheels.</summary>
        public void InstallBehaviours(IEntity entity) => entity.AddBehaviour<TankSuspensionBehaviour>();
    }
}
