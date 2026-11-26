using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The laser sight's line and dot, the player's tank and its muzzle, and the emitter's mount (Cast and MountPoint:
    /// <see cref="TankLaserSightTests"/>).
    /// </summary>
    public sealed class TankLaserSightUseCaseTests
    {
        [Test]
        public void ShapeBeam_NearHit_FadesHalfway_WithTheDot()
        {
            TankLaserSightUseCase.Beam beam = TankLaserSightUseCase.ShapeBeam(Vector3.zero, new Vector3(0f, 0f, 7f), true, Vector3.right);

            Assert.IsTrue(beam.Visible);
            Assert.AreEqual(7f, beam.To.z, 1e-5f, "the line reaches the hit");
            Assert.AreEqual(0.25f, beam.EndAlpha, 1e-5f, "half of SHOW left, squared");
            Assert.IsTrue(beam.DotVisible);
            Assert.AreEqual(-0.08f, beam.DotFrom.x, 1e-5f);
            Assert.AreEqual(0.08f, beam.DotTo.x, 1e-5f);
            Assert.AreEqual(6.97f, beam.DotFrom.z, 1e-5f, "a little out from the surface");
            Assert.AreEqual(0.675f, beam.DotAlpha, 1e-5f);
        }

        [Test]
        public void ShapeBeam_FarHit_LineStopsAtShow_NoDot()
        {
            TankLaserSightUseCase.Beam beam = TankLaserSightUseCase.ShapeBeam(Vector3.zero, new Vector3(0f, 0f, 20f), true, Vector3.right);

            Assert.IsTrue(beam.Visible);
            Assert.AreEqual(14f, beam.To.z, 1e-5f);
            Assert.AreEqual(0f, beam.EndAlpha, 1e-6f);
            Assert.IsFalse(beam.DotVisible);
        }

        [Test]
        public void ShapeBeam_NothingMet_NoDot_AtTheEmitter_NoLine()
        {
            Assert.IsFalse(TankLaserSightUseCase.ShapeBeam(Vector3.zero, new Vector3(0f, 0f, 5f), false, Vector3.right).DotVisible);
            Assert.IsFalse(TankLaserSightUseCase.ShapeBeam(Vector3.one, Vector3.one, true, Vector3.right).Visible);
        }

        [Test]
        public void WithoutAGame_NoTankAndNoMonster()
        {
            Assume.That(Object.FindAnyObjectByType<GameContext>() == null, "no game context in the open scene");
            Assert.IsNull(TankLaserSightUseCase.FindPlayerTank());
            Assert.IsFalse(TankLaserSightUseCase.TryStopOnMonster(Vector3.zero, new Vector3(0f, 0f, 10f), out Vector3 monster));
            Assert.AreEqual(10f, monster.z, 1e-6f, "the end as it was");
        }

        [Test]
        public void FindMuzzle_TheTanksTransform_NoMuzzleWithoutACannon()
        {
            var body = new GameObject("Tank");
            try
            {
                TankLaserSightUseCase.FindMuzzle(null, out Transform none, out Transform noMuzzle);
                Assert.IsNull(none);
                Assert.IsNull(noMuzzle);

                var tank = new Entity("Tank");
                tank.AddTransform(body.transform);
                TankLaserSightUseCase.FindMuzzle(tank, out Transform root, out Transform muzzle);
                Assert.AreSame(body.transform, root);
                Assert.IsNull(muzzle);
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        [Test]
        public void PickMount_ThePivot_ElseTheRoot()
        {
            var body = new GameObject("Tank");
            var pivot = new GameObject("Pivot");
            try
            {
                var bare = new Entity("Bare");
                Assert.IsTrue(TankLaserSightUseCase.PickMount(bare, body.transform, out Transform middle, out Transform ride));
                Assert.AreSame(body.transform, middle, "no turret: the tank's root");
                Assert.AreSame(body.transform, ride);
                Assert.IsFalse(TankLaserSightUseCase.PickMount(bare, null, out _, out _), "nothing to go on");

                var tank = new Entity("Tank");
                tank.AddTurretPivot(pivot.transform);
                Assert.IsTrue(TankLaserSightUseCase.PickMount(tank, body.transform, out middle, out ride));
                Assert.AreSame(pivot.transform, middle);
                Assert.AreSame(pivot.transform, ride, "no visible turret: rides the pivot");
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(pivot);
            }
        }
    }
}
