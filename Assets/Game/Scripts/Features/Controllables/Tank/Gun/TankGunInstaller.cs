using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The tank's turret and guns (TankInstaller hands it its fields): the aim, the cannon and the machine gun as weapons
    /// it fires only while somebody drives it and the hull is intact, the kick, the barrel's recoil and sway, the muzzle's
    /// smoke and fire, and the smoke launcher on the hull. Values and behaviours are installed apart, so the tank keeps
    /// its order of values and of ticks.
    /// </summary>
    public sealed class TankGunInstaller
    {
        public Transform TurretPivot { get; set; }
        /// <summary>Optional: the turret's visible meshes.</summary>
        public Transform TurretVisual { get; set; }
        public float TurretSpeed { get; set; }
        public MonoEntity Cannon { get; set; }
        /// <summary>Optional: the turret machine gun.</summary>
        public MonoEntity MachineGun { get; set; }

        public float RecoilImpulse { get; set; }
        /// <summary>Optional: the visible barrel group; none — no recoil or sway drawn.</summary>
        public Transform GunVisual { get; set; }
        public float GunRecoilDistance { get; set; }
        public float GunKickTime { get; set; }
        public float GunHoldTime { get; set; }
        public float GunReturnTime { get; set; }
        /// <summary>0: the gun does not sway.</summary>
        public float GunSwayLimit { get; set; }
        public float GunSwayFrequency { get; set; }
        public float GunSwayDamping { get; set; }
        public float GunSwayInertia { get; set; }
        public float GunSwayHeave { get; set; }
        public float GunSwaySurge { get; set; }
        public float GunSwayShotKick { get; set; }
        public MonoEntity MuzzleSmoke { get; set; }
        public ParticleSystem MuzzleWisp { get; set; }
        public VoxelMuzzleSmokeSettings VoxelMuzzleSmoke { get; set; }
        /// <summary>Optional: the hull's box the smoke launcher sits on.</summary>
        public BoxCollider Hull { get; set; }
        public Rigidbody Body { get; set; }

        /// <param name="forward">Where the turret aims at first: the tank's forward.</param>
        public void InstallValues(IEntity entity, Vector3 forward)
        {
            entity.AddRotateDirection(new ReactiveVariable<Vector3>(forward));
            entity.AddTurretPivot(TurretPivot);
            if (TurretVisual != null)
                entity.AddTurretVisual(TurretVisual);
            // A variable, not a constant: the loadout (LoadoutApplyUseCase) sets it.
            entity.AddTurretRotationSpeed(new ReactiveFloat(TurretSpeed));

            // The cannon is a weapon entity of its own; the tank fires it only while somebody drives it and the hull is intact.
            MonoEntity cannon = Cannon;
            entity.AddWeapon(new ReactiveVariable<IEntity>(cannon));
            entity.AddFireCondition(new AndExpression(
                new ExpressionMember<bool>(entity.GetHealth().Exists),
                new ExpressionMember<bool>(() => entity.GetDriver().Value != null),
                new ExpressionMember<bool>(() => cannon.GetFireCondition().Invoke())
            ));
            entity.AddFireAction(new InlineAction(() => cannon.GetFireAction().Invoke()));

            MonoEntity machineGun = MachineGun;
            if (machineGun != null)
            {
                entity.AddSecondaryWeapon(new ReactiveVariable<IEntity>(machineGun));
                entity.AddSecondaryFireCondition(new AndExpression(
                    new ExpressionMember<bool>(entity.GetHealth().Exists),
                    new ExpressionMember<bool>(() => entity.GetDriver().Value != null),
                    new ExpressionMember<bool>(() => machineGun.GetFireCondition().Invoke())
                ));
                entity.AddSecondaryFireAction(new InlineAction(() => machineGun.GetFireAction().Invoke()));
            }
        }

        public void InstallBehaviours(IEntity entity, GameContext gameContext)
        {
            entity.AddBehaviour<TurretAimBehaviour>();
            entity.AddBehaviour(new TankRecoilBehaviour(RecoilImpulse));
            if (GunVisual != null)
            {
                entity.AddBehaviour(new GunRecoilBehaviour(GunVisual, GunRecoilDistance, GunKickTime, GunHoldTime, GunReturnTime));
                // The gun nods on its trunnion with the hull's rocking (visual only; the fire point stays level).
                if (GunSwayLimit > 0f)
                    entity.AddBehaviour(new TankGunSwayBehaviour(GunVisual, GunSwayLimit, GunSwayFrequency, GunSwayDamping,
                        GunSwayInertia, GunSwayHeave, GunSwaySurge, GunSwayShotKick));
            }
            entity.AddBehaviour(new TankMuzzleSmokeBehaviour(gameContext, MuzzleSmoke, MuzzleWisp, VoxelMuzzleSmoke));
            entity.AddBehaviour(new TankVoxelMuzzleSmokeBehaviour(VoxelMuzzleSmoke));
            // Voxel flame, sparks and a flash at the muzzle on every shot, in front of the voxel smoke.
            entity.AddBehaviour(new MuzzleFireBehaviour(true));
            if (Hull != null)
                entity.AddBehaviour(new TankSmokeHullBehaviour(Hull, Body));
        }
    }
}
