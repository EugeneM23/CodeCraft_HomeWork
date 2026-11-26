using System.Collections.Generic;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// A tank just put down made an AI tank (<see cref="TankAIUseCase.Equip{T}"/>, <see cref="TankAIUseCase.Paint"/>): lamps
    /// and brain for all, green paint for an enemy.
    /// </summary>
    public sealed class TankAIEquipTests
    {
        // VoxelizedModel lives in Game.Voxels, which this test assembly does not reference: reached by name.
        private static readonly System.Type ModelType = System.Type.GetType("Game.Voxels.VoxelizedModel, Game.Voxels");

        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _created)
                if (created != null)
                    Object.DestroyImmediate(created);
            _created.Clear();
        }

        private static float Hue(Component model) => (float)ModelType.GetProperty("RepaintHue").GetValue(model);

        private MonoEntity Tank(bool skinActive)
        {
            MonoEntity tank = new GameObject("Tank").AddComponent<MonoEntity>();
            _created.Add(tank.gameObject);
            var skin = new GameObject("Skin");
            skin.transform.SetParent(tank.transform, false);
            skin.AddComponent(ModelType);
            skin.SetActive(skinActive);
            return tank;
        }

        [Test]
        public void Equip_Ally_LampsAndBrain_NotPainted()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            AllyTankBrain brain = TankAIUseCase.Equip<AllyTankBrain>(Tank(true));
            Assert.That(brain.GetComponent<TankLamps>(), Is.Not.Null);
            Assert.That(brain.GetComponent<MonoEntity>(), Is.Not.Null);
            Assert.That(Hue(brain.GetComponentInChildren(ModelType, true)), Is.LessThan(0f), "allies keep the steel blue-grey");
        }

        [Test]
        public void Equip_Enemy_PaintedGreen()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            EnemyTankBrain brain = TankAIUseCase.Equip<EnemyTankBrain>(Tank(false));
            Assert.That(brain.GetComponent<TankLamps>(), Is.Not.Null);
            Assert.That(Hue(brain.GetComponentInChildren(ModelType, true)), Is.EqualTo(TankAIUseCase.ENEMY_HUE), "inactive models too");
        }

        [Test]
        public void Paint_RepaintsEveryModel()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            MonoEntity tank = new GameObject("Tank").AddComponent<MonoEntity>();
            _created.Add(tank.gameObject);
            var hull = new GameObject("Hull");
            hull.transform.SetParent(tank.transform, false);
            Component a = hull.AddComponent(ModelType);
            var turret = new GameObject("Turret");
            turret.transform.SetParent(hull.transform, false);
            Component b = turret.AddComponent(ModelType);

            TankAIUseCase.Paint(tank, 0.5f);

            Assert.That(Hue(a), Is.EqualTo(0.5f));
            Assert.That(Hue(b), Is.EqualTo(0.5f));
        }
    }
}
