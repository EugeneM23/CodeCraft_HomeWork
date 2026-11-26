using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// What the tank's running gear shows (TankInstaller hands it its fields): the tracks spinning on the gas, the tracks
    /// and wheels drawn, the dirt and ruts they leave, the mud off the muzzle and the exhaust smoke.
    /// </summary>
    public sealed class TankVfxInstaller
    {
        public float BoostMultiplier { get; set; }
        public float Acceleration { get; set; }
        public TankTrackRig LeftTrack { get; set; }
        public TankTrackRig RightTrack { get; set; }
        /// <summary>Optional: emitters at the exhaust pipes' mouths; none — no exhaust.</summary>
        public ParticleSystem[] Exhaust { get; set; }
        public VoxelExhaustSettings VoxelExhaust { get; set; }

        /// <param name="engine">The tank's engine: the exhaust's constructor still takes it (TankExhaustBehaviour).</param>
        public void Install(IEntity entity, TankEngine engine)
        {
            // Shift on the gas: the tracks spin and throw earth back; full gas rams harder.
            TankWheelSpinBehaviour wheelSpin = new(BoostMultiplier);
            entity.AddBehaviour(wheelSpin);
            entity.AddBehaviour(new TankTrackView(LeftTrack, RightTrack, wheelSpin));
            // After the view: the ruts go where the wheels were just drawn.
            TankDirtBehaviour dirt = new();
            entity.AddBehaviour(dirt);
            entity.AddBehaviour(new TankTrackMarksBehaviour(LeftTrack, RightTrack, dirt));
            entity.AddBehaviour(new TankMuzzleMudBehaviour(dirt));
            if (Exhaust != null && Exhaust.Length > 0)
                entity.AddBehaviour(new TankExhaustBehaviour(Exhaust, engine, Acceleration, BoostMultiplier, VoxelExhaust));
        }
    }
}
