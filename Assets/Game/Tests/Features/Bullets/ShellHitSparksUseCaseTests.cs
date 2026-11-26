using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Which projectiles throw the HE burst (ShellHitSparksUseCase.IsHighExplosive), and the burst on a monster
    /// (EmitFlesh). The gore needs the voxel world, made only in Play Mode: in Edit Mode it throws nothing, so only
    /// that it takes any normal and power without failing is checked here.
    /// </summary>
    public sealed class ShellHitSparksUseCaseTests
    {
        private static IEntity Typed(ShellKind kind)
        {
            IEntity shell = new Entity();
            shell.AddShellAmmoKind(new Variable<ShellKind>(kind));
            return shell;
        }

        // ---------- IsHighExplosive ----------

        [Test]
        public void IsHighExplosive_ATypedHeShell()
        {
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(Typed(ShellKind.HighExplosive)), Is.True);
        }

        [Test]
        public void IsHighExplosive_NotAnApShell()
        {
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(Typed(ShellKind.ArmourPiercing)), Is.False);
        }

        [Test]
        public void IsHighExplosive_NotAnUntypedProjectile_NorNull()
        {
            IEntity rocket = new Entity();
            rocket.AddExplosionRadius(5f);
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(rocket), Is.False, "an untyped explosive (a rocket, a bomb)");
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(new Entity()), Is.False);
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(null), Is.False);
        }

        [Test]
        public void IsHighExplosive_FollowsAPooledShellsType()
        {
            IEntity shell = Typed(ShellKind.ArmourPiercing);
            shell.GetShellAmmoKind().Value = ShellKind.HighExplosive;
            Assert.That(ShellHitSparksUseCase.IsHighExplosive(shell), Is.True);
        }

        // ---------- EmitFlesh ----------

        [Test]
        public void EmitFlesh_AnyNormalAndPower_DoesNotFail()
        {
            Vector3 point = new(-2700f, 900f, 2700f);
            Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(point, Vector3.right));
            Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(point, Vector3.zero), "zero: up");
            Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(point, Vector3.down * 5f, 2.5f));
            Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(point, Vector3.up, 0f));
            Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(point, Vector3.up, -1f));
        }

        [Test]
        public void EmitFlesh_ThrowsNoSparks()
        {
            VoxelSparks sparks = VoxelSparks.Create();
            try
            {
                ShellHitSparksUseCase.EmitFlesh(new Vector3(-2700f, 900f, 2700f), Vector3.up);
                Assert.That(sparks.Alive, Is.Zero, "blood, not sparks: the level's sparks stay dark");
            }
            finally
            {
                Object.DestroyImmediate(sparks.gameObject);
            }
        }

        [Test]
        public void EmitFlesh_WithAConfig_DoesNotFail()
        {
            var fx = ScriptableObject.CreateInstance<DeathFxConfig>();
            try
            {
                fx.fleshAway = false;
                Assert.DoesNotThrow(() => ShellHitSparksUseCase.EmitFlesh(new Vector3(-2700f, 900f, 2700f), Vector3.back, 1f, fx));
            }
            finally
            {
                Object.DestroyImmediate(fx);
            }
        }

        // ---------- FleshFan ----------

        [Test]
        public void FleshFan_Away_GoesOnAlongTheShot_NotBackAtTheTank()
        {
            // The struck surface faces back at the tank (−z); the shot flew along +z.
            Vector3 fan = ShellHitSparksUseCase.FleshFan(Vector3.back, true, 1.4f);

            Assert.That(fan.z, Is.GreaterThan(0f));
            Assert.That(fan.y, Is.GreaterThan(fan.z), "more up than out");
            Assert.That(fan.magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void FleshFan_NotAway_GoesBackAtTheTank()
        {
            Assert.That(ShellHitSparksUseCase.FleshFan(Vector3.back, false, 0.35f).z, Is.LessThan(0f));
        }

        [Test]
        public void FleshFan_NoNormal_GoesUp()
        {
            Assert.That(ShellHitSparksUseCase.FleshFan(Vector3.zero, false, 0f), Is.EqualTo(Vector3.up));
        }
    }
}
