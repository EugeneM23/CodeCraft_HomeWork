using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank's drive (TankInstaller hands it its fields): the driver and the stick, the engine, the tracks' push,
    /// the nose ploughing, crushing what it runs over and the blood on the hull. Values, the engine and the
    /// behaviours are installed apart, so the tank keeps its order of values and of ticks.
    /// </summary>
    public sealed class TankDriveInstaller
    {
        public float MoveSpeed { get; set; }
        public float TurnSpeed { get; set; }
        public float Acceleration { get; set; }
        public float Braking { get; set; }
        public float TurnAcceleration { get; set; }
        public float PitchLean { get; set; }
        public float BoostMultiplier { get; set; }
        public float DriftSpeed { get; set; }
        public float SideGrip { get; set; }
        public Rigidbody Body { get; set; }
        /// <summary>The hull's box; none: no ploughing.</summary>
        public BoxCollider Hull { get; set; }
        /// <summary>The plough preset; none: no ploughing.</summary>
        public TankPloughConfig Plough { get; set; }
        /// <summary>The hull's contacts; none: nothing it drives into is crushed.</summary>
        public CollisionContactReceiver Contacts { get; set; }
        public TankCrushConfig Crush { get; set; }

        public void InstallValues(IEntity entity)
        {
            entity.AddDriver(new ReactiveVariable<IEntity>());
            entity.AddDriveInput(new ReactiveVariable<Vector2>());
            entity.AddDriveBoost(new ReactiveVariable<bool>());
            entity.AddMoveSpeed(new ReactiveFloat(MoveSpeed));
            entity.AddRotationSpeed(new Const<float>(TurnSpeed));
        }

        /// <summary>
        /// The engine cranks for two seconds after the tank gets a driver; the drive and the tracks wait for it
        /// (TankAPI.TankEngine).
        /// </summary>
        public TankEngine InstallEngine(IEntity entity)
        {
            TankEngine engine = new();
            entity.AddTankEngine(engine);
            entity.AddBehaviour(engine);
            return engine;
        }

        /// <returns>The nose's ploughing, or null without a hull box or a preset.</returns>
        public TankPloughBehaviour InstallBehaviours(IEntity entity)
        {
            entity.AddBehaviour(new TankDriveBehaviour(Acceleration, Braking, TurnAcceleration, PitchLean, BoostMultiplier,
                DriftSpeed, SideGrip));
            // After the drive: the nose rips a chunk out of ground it is about to hit, and the hull's
            // bounce off it is set here, over the drive's push.
            TankPloughBehaviour plough = null;
            if (Hull != null && Plough != null)
            {
                plough = new TankPloughBehaviour(Hull, Plough, new DebrisEarthThrow());
                entity.AddBehaviour(plough);
            }
            // Enemies it runs into fast enough die under it, in blood (TankCrushBehaviour).
            if (Contacts != null)
                entity.AddBehaviour(new TankCrushBehaviour(Contacts, Body, Crush));
            // Debris and voxel flesh on the ground no longer touch the hull.
            entity.AddBehaviour(new PassThroughLoosePiecesBehaviour());
            // Voxel flesh the tracks run over bursts into goo (TankSquashBehaviour).
            entity.AddBehaviour(new TankSquashBehaviour(Body));
            // Death goo and burst body parts bloody the skin where they hit (TankBloodBehaviour).
            entity.AddBehaviour(new TankBloodBehaviour(Body));
            return plough;
        }
    }
}
