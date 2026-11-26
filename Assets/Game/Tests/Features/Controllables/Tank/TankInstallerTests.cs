using System;
using System.Collections.Generic;
using System.Reflection;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Tests
{
    /// <summary>
    /// The tank put together from its part installers (TankInstaller and TankDrive/Suspension/Gun/Vfx/AudioInstaller):
    /// every behaviour goes on, in the order they tick in.
    /// </summary>
    public sealed class TankInstallerTests
    {
        private readonly List<Object> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in _objects)
                if (item != null)
                    Object.DestroyImmediate(item);
            _objects.Clear();
        }

        private GameObject Make(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        private static void Set(TankInstaller installer, string field, object value)
        {
            FieldInfo info = typeof(TankInstaller).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(info, $"TankInstaller.{field} (renamed?)");
            info.SetValue(installer, value);
        }

        private static Type[] Behaviours(IEntity entity)
        {
            var types = new Type[entity.BehaviourCount];
            for (int i = 0; i < types.Length; i++)
                types[i] = entity.GetBehaviourAt(i).GetType();
            return types;
        }

        /// <summary>A tank with every optional part: hull box and plough preset, contacts, gun visual, exhaust.</summary>
        private TankInstaller FullTank()
        {
            // The installer hands the game context to the muzzle smoke and the wreck.
            Make("GameContext").AddComponent<GameContext>();
            GameObject root = Make("Tank");
            var installer = root.AddComponent<TankInstaller>();
            var preset = ScriptableObject.CreateInstance<TankPloughConfig>();
            _objects.Add(preset);
            Set(installer, "_rigidbody", root.AddComponent<Rigidbody>());
            Set(installer, "_hullCollider", root.AddComponent<BoxCollider>());
            Set(installer, "_ploughPresets", new[] { preset });
            Set(installer, "_ploughPreset", 0);
            Set(installer, "_contacts", root.AddComponent<CollisionContactReceiver>());
            Set(installer, "_gunVisual", Make("Gun").transform);
            Set(installer, "_exhaust", new[] { Make("Exhaust").AddComponent<ParticleSystem>() });
            Set(installer, "_wheelMounts", new Transform[0]);
            Set(installer, "_wheelVisuals", new Transform[0]);
            Set(installer, "_turretPivot", Make("TurretPivot").transform);
            Set(installer, "_cameraPoint", Make("CameraPoint").transform);
            Set(installer, "_hullVisual", Make("HullVisual").transform);
            return installer;
        }

        [Test]
        public void Install_EveryBehaviour_InTheOrderTheyTick()
        {
            var entity = new Entity();

            FullTank().Install(entity);

            Assert.That(Behaviours(entity), Is.EqualTo(new[]
            {
                typeof(TankEngine), typeof(TankSuspensionBehaviour), typeof(TankDriveBehaviour), typeof(TankPloughBehaviour),
                typeof(TankCrushBehaviour), typeof(PassThroughLoosePiecesBehaviour), typeof(TankSquashBehaviour),
                typeof(TankBloodBehaviour), typeof(TurretAimBehaviour), typeof(TankRecoilBehaviour), typeof(GunRecoilBehaviour),
                typeof(TankGunSwayBehaviour), typeof(TankMuzzleSmokeBehaviour), typeof(TankVoxelMuzzleSmokeBehaviour),
                typeof(MuzzleFireBehaviour), typeof(TankSmokeHullBehaviour), typeof(TankWheelSpinBehaviour), typeof(TankTrackView),
                typeof(TankDirtBehaviour), typeof(TankTrackMarksBehaviour), typeof(TankMuzzleMudBehaviour),
                typeof(TankExhaustBehaviour), typeof(TankDestroyBehaviour), typeof(DriverAudioListenerBehaviour)
            }));
        }

        [Test]
        public void Install_TheEngineIsAValue_ThePloughIsKept()
        {
            var entity = new Entity();
            TankInstaller installer = FullTank();

            installer.Install(entity);

            Assert.IsTrue(entity.TryGetTankEngine(out TankEngine engine));
            Assert.That(entity.GetBehaviourAt(0), Is.SameAs(engine));
            Assert.IsTrue(entity.TryGetBehaviour(out TankPloughBehaviour plough));
            Assert.That(plough, Is.SameAs(entity.GetBehaviourAt(3)));
            Assert.IsTrue(entity.HasSuspension());
            Assert.IsTrue(entity.HasDriveInput());
            Assert.IsTrue(entity.HasFireCondition());
            Assert.IsFalse(entity.HasSecondaryWeapon(), "no machine gun");
        }

        [Test]
        public void Install_WhatOthersRead_IsOnTheEntity()
        {
            var entity = new Entity();
            TankInstaller installer = FullTank();
            var smoke = Make("Smoke").AddComponent<MonoEntity>();
            var blast = Make("Blast").AddComponent<MonoEntity>();
            var cannon = Make("Cannon").AddComponent<MonoEntity>();
            Set(installer, "_muzzleSmoke", smoke);
            Set(installer, "_explosionVfx", blast);
            Set(installer, "_cannon", cannon);
            var switches = new VoxelMuzzleSmokeSettings { ParticleBurst = true };
            Set(installer, "_voxelMuzzleSmoke", switches);

            installer.Install(entity);

            Assert.That(entity.GetCannon().Value, Is.SameAs(cannon));
            Assert.That(entity.GetWreckBlastPrefab().Value, Is.SameAs(blast));
            Assert.That(entity.GetMuzzleSmokePrefab().Invoke(), Is.SameAs(smoke));
            switches.ParticleBurst = false;
            Assert.That(entity.GetMuzzleSmokePrefab().Invoke(), Is.Null, "asked when needed: the voxel smoke turned it off");
            Assert.That(entity.GetTurretCentre().Invoke(), Is.EqualTo(Vector3.zero), "the pivot's spot: no turret meshes");
            Assert.That(TankPloughUseCase.Preset(entity), Is.Not.Null);
        }

        [Test]
        public void PloughPresets_RoundAndRound_ThePloughFollows()
        {
            var entity = new Entity();
            TankInstaller installer = FullTank();
            var other = ScriptableObject.CreateInstance<TankPloughConfig>();
            _objects.Add(other);
            TankPloughConfig first = ((TankPloughConfig[])typeof(TankInstaller)
                .GetField("_ploughPresets", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(installer))[0];
            Set(installer, "_ploughPresets", new[] { first, other });
            installer.Install(entity);
            entity.TryGetBehaviour(out TankPloughBehaviour plough);

            Assert.That(TankPloughUseCase.Preset(entity), Is.SameAs(first));
            TankPloughUseCase.NextPreset(entity);
            Assert.That(TankPloughUseCase.Preset(entity), Is.SameAs(other));
            Assert.That(plough.Config, Is.SameAs(other));
            TankPloughUseCase.NextPreset(entity);
            Assert.That(TankPloughUseCase.Preset(entity), Is.SameAs(first));
        }

        [Test]
        public void PloughPresets_NoneWithoutPresets()
        {
            var entity = new Entity();

            Assert.IsNull(TankPloughUseCase.Preset(entity));
            Assert.DoesNotThrow(() => TankPloughUseCase.NextPreset(entity));
        }

        [Test]
        public void SuspensionInstaller_TheSpringsAsAValue_ThenTheirBehaviour()
        {
            var entity = new Entity();
            var suspension = new TankSuspensionInstaller
            {
                Mounts = new Transform[0], Visuals = new Transform[0], WheelRadius = 0.2f, MaxLength = 0.4f, MinLength = 0.2f,
                StaticSag = 0.5f, DampingRatio = 0.4f
            };

            suspension.InstallValues(entity);
            Assert.That(entity.GetSuspension().MaxLength, Is.EqualTo(0.4f));
            Assert.That(entity.BehaviourCount, Is.EqualTo(0));

            suspension.InstallBehaviours(entity);
            Assert.That(entity.GetBehaviourAt(0), Is.TypeOf<TankSuspensionBehaviour>());
        }

        [Test]
        public void DriveInstaller_WithoutHullOrContacts_NoPloughNoCrush()
        {
            var entity = new Entity();
            var drive = new TankDriveInstaller { MoveSpeed = 6f, TurnSpeed = 78f, Crush = new TankCrushConfig() };

            drive.InstallValues(entity);
            TankEngine engine = drive.InstallEngine(entity);
            TankPloughBehaviour plough = drive.InstallBehaviours(entity);

            Assert.That(entity.GetMoveSpeed().Value, Is.EqualTo(6f));
            Assert.That(entity.GetTankEngine(), Is.SameAs(engine));
            Assert.IsNull(plough);
            Assert.That(Behaviours(entity), Is.EqualTo(new[]
            {
                typeof(TankEngine), typeof(TankDriveBehaviour), typeof(PassThroughLoosePiecesBehaviour),
                typeof(TankSquashBehaviour), typeof(TankBloodBehaviour)
            }));
        }

        [Test]
        public void GunInstaller_WithoutGunVisualOrHull_TheAimTheKickAndTheMuzzle()
        {
            var entity = new Entity();
            HealthUseCase.AddHealthWithEvents(entity, 10);
            var gun = new TankGunInstaller { TurretPivot = Make("Pivot").transform, TurretSpeed = 90f, GunSwayLimit = 12f };

            gun.InstallValues(entity, Vector3.forward);
            gun.InstallBehaviours(entity, null);

            Assert.That(entity.GetRotateDirection().Value, Is.EqualTo(Vector3.forward));
            Assert.IsFalse(entity.HasTurretVisual());
            Assert.IsFalse(entity.HasSecondaryWeapon());
            Assert.That(Behaviours(entity), Is.EqualTo(new[]
            {
                typeof(TurretAimBehaviour), typeof(TankRecoilBehaviour), typeof(TankMuzzleSmokeBehaviour),
                typeof(TankVoxelMuzzleSmokeBehaviour), typeof(MuzzleFireBehaviour)
            }));
        }

        [Test]
        public void VfxInstaller_WithoutExhaust_TheTracksAndTheirDirt()
        {
            var entity = new Entity();

            new TankVfxInstaller { BoostMultiplier = 1.8f }.Install(entity, null);

            Assert.That(Behaviours(entity), Is.EqualTo(new[]
            {
                typeof(TankWheelSpinBehaviour), typeof(TankTrackView), typeof(TankDirtBehaviour),
                typeof(TankTrackMarksBehaviour), typeof(TankMuzzleMudBehaviour)
            }));
        }

        [Test]
        public void AudioInstaller_TheListenerRidesWithTheDriver()
        {
            var entity = new Entity();

            TankAudioInstaller.Install(entity);

            Assert.That(entity.GetBehaviourAt(0), Is.TypeOf<DriverAudioListenerBehaviour>());
        }
    }
}
