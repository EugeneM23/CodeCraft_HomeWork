using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The turret's middle (TankTurretUseCase) and the muzzle smoke's switch (TankMuzzleSmokeUseCase).</summary>
    public sealed class TankTurretUseCaseTests
    {
        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _objects.Clear();
        }

        private GameObject Cube(string name, Transform parent, Vector3 local)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _objects.Add(cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = local;
            return cube;
        }

        [Test]
        public void CentreLocal_TheMiddleOfTheTurretsMeshes_NotTheGuns()
        {
            var tank = new GameObject("Tank");
            _objects.Add(tank);
            tank.transform.position = new Vector3(10f, 0f, 0f);
            var turret = new GameObject("Turret");
            _objects.Add(turret);
            turret.transform.SetParent(tank.transform, false);
            Cube("Left", turret.transform, new Vector3(-1f, 2f, 0f));
            Cube("Right", turret.transform, new Vector3(1f, 2f, 0f));
            GameObject gun = Cube("Gun", turret.transform, new Vector3(0f, 2f, 5f));

            Vector3 centre = TankTurretUseCase.CentreLocal(tank.transform, turret.transform, null, gun.transform);

            Assert.That(Vector3.Distance(centre, new Vector3(0f, 2f, 0f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void CentreLocal_NoMeshes_ThePivotsSpot_NoTurret_TwoMetresUp()
        {
            var tank = new GameObject("Tank");
            _objects.Add(tank);
            var pivot = new GameObject("Pivot");
            _objects.Add(pivot);
            pivot.transform.SetParent(tank.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.5f, 0.3f);

            Assert.That(Vector3.Distance(TankTurretUseCase.CentreLocal(tank.transform, null, pivot.transform, null),
                new Vector3(0f, 1.5f, 0.3f)), Is.LessThan(1e-4f));
            Assert.That(TankTurretUseCase.CentreLocal(tank.transform, null, null, null), Is.EqualTo(Vector3.up * 2f));
        }

        [Test]
        public void UsesParticleBurst_UnlessTheVoxelSmokeTurnsItOff()
        {
            Assert.IsTrue(TankMuzzleSmokeUseCase.UsesParticleBurst(null));
            Assert.IsTrue(TankMuzzleSmokeUseCase.UsesParticleBurst(new VoxelMuzzleSmokeSettings { ParticleBurst = true }));
            Assert.IsFalse(TankMuzzleSmokeUseCase.UsesParticleBurst(new VoxelMuzzleSmokeSettings { ParticleBurst = false }));
        }
    }
}
