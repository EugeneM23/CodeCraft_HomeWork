using System.Collections.Generic;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// Where and how the sandbox puts a tank or a boss down (<see cref="EnemyTankSpawnUseCase"/>): the map's inset, a spot
    /// on a ground box round the player (far over the scene), the facing, the boss's spot, and the spawned tank's name,
    /// lamps, brain and green paint for an enemy.
    /// </summary>
    public sealed class EnemyTankSpawnUseCaseTests
    {
        private const float EPS = 1e-3f;
        private const float DISTANCE = 20f;
        private static readonly Vector3 Far = new(500f, 200f, 500f);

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

        private T Track<T>(T component) where T : Component
        {
            _created.Add(component.gameObject);
            return component;
        }

        private Transform Player(Vector3 position, Vector3 forward)
        {
            var player = new GameObject("Player");
            _created.Add(player);
            player.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            return player.transform;
        }

        /// <summary>A flat ground box under <paramref name="center"/>, its top 10 m below it.</summary>
        private void Ground(Vector3 center)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _created.Add(ground);
            ground.transform.position = center - Vector3.up * 11f;
            ground.transform.localScale = new Vector3(200f, 2f, 200f);
            Physics.SyncTransforms();
        }

        private static float Hue(Component model) => (float)ModelType.GetProperty("RepaintHue").GetValue(model);

        [Test]
        public void InsetMap_MovesTheCornersInside()
        {
            EnemyTankSpawnUseCase.InsetMap(new Vector2(-40f, -30f), new Vector2(40f, 50f), out Vector2 min, out Vector2 max);
            Assert.That(min, Is.EqualTo(new Vector2(-36f, -26f)));
            Assert.That(max, Is.EqualTo(new Vector2(36f, 46f)));
        }

        [Test]
        public void TryFindSpot_Ally_BehindThePlayerFirst_OverTheGround()
        {
            Transform player = Player(Far, Vector3.forward);
            Ground(Far);
            Vector2 min = new(Far.x - 500f, Far.z - 500f), max = new(Far.x + 500f, Far.z + 500f);

            Assert.That(EnemyTankSpawnUseCase.TryFindSpot(player, DISTANCE, false, min, max, out Vector3 at, out Vector3 center),
                Is.True);
            Assert.That(center, Is.EqualTo(Far));
            Vector3 expected = Far + new Vector3(0f, -10f + EnemyTankSpawnUseCase.LIFT, -DISTANCE);
            Assert.That(Vector3.Distance(at, expected), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindSpot_TheFarRingOffTheMap_TakesTheNearOne()
        {
            Transform player = Player(Far, Vector3.forward);
            Ground(Far);
            float edge = DISTANCE * 0.7f;
            Vector2 min = new(Far.x - edge, Far.z - edge), max = new(Far.x + edge, Far.z + edge);

            Assert.That(EnemyTankSpawnUseCase.TryFindSpot(player, DISTANCE, false, min, max, out Vector3 at, out _), Is.True);
            Vector3 expected = Far + new Vector3(0f, -10f + EnemyTankSpawnUseCase.LIFT, -DISTANCE * 0.6f);
            Assert.That(Vector3.Distance(at, expected), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindSpot_Enemy_FromARandomSide()
        {
            Transform player = Player(Far, Vector3.forward);
            Ground(Far);
            Vector2 min = new(Far.x - 500f, Far.z - 500f), max = new(Far.x + 500f, Far.z + 500f);

            Random.InitState(11);
            float start = Random.value * Mathf.PI * 2f;
            Random.InitState(11);
            Assert.That(EnemyTankSpawnUseCase.TryFindSpot(player, DISTANCE, true, min, max, out Vector3 at, out _), Is.True);
            Vector3 expected = Far + new Vector3(Mathf.Cos(start) * DISTANCE, -10f + EnemyTankSpawnUseCase.LIFT,
                Mathf.Sin(start) * DISTANCE);
            Assert.That(Vector3.Distance(at, expected), Is.LessThan(EPS));
        }

        [Test]
        public void TryFindSpot_NoGround_NoSpot()
        {
            Transform player = Player(Far + Vector3.up * 1000f, Vector3.forward);
            Vector2 min = new(-10000f, -10000f), max = new(10000f, 10000f);
            Assert.That(EnemyTankSpawnUseCase.TryFindSpot(player, DISTANCE, false, min, max, out Vector3 at, out _), Is.False);
            Assert.That(at, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void Facing_EnemyLooksAtThePlayer_AllyAlongIt_FlatAlways()
        {
            Transform player = Player(Vector3.zero, Vector3.right);
            Quaternion enemy = EnemyTankSpawnUseCase.Facing(true, new Vector3(0f, 5f, -10f), Vector3.zero, player);
            Assert.That(Vector3.Distance(enemy * Vector3.forward, Vector3.forward), Is.LessThan(EPS));

            Quaternion ally = EnemyTankSpawnUseCase.Facing(false, new Vector3(0f, 5f, -10f), Vector3.zero, player);
            Assert.That(Vector3.Distance(ally * Vector3.forward, Vector3.right), Is.LessThan(EPS));

            Quaternion none = EnemyTankSpawnUseCase.Facing(false, Vector3.zero, Vector3.zero, null);
            Assert.That(Vector3.Distance(none * Vector3.forward, Vector3.forward), Is.LessThan(EPS));

            Quaternion onTop = EnemyTankSpawnUseCase.Facing(true, Vector3.up * 3f, Vector3.zero, player);
            Assert.That(Vector3.Distance(onTop * Vector3.forward, Vector3.forward), Is.LessThan(EPS), "degenerate: world forward");
        }

        [Test]
        public void BossSpot_IsDownOnTheGround()
        {
            Vector3 spot = EnemyTankSpawnUseCase.BossSpot(new Vector3(1f, 5f, 2f));
            Assert.That(Vector3.Distance(spot, new Vector3(1f, 5f - EnemyTankSpawnUseCase.LIFT, 2f)), Is.LessThan(EPS));
        }

        [Test]
        public void SpawnTank_Ally_Named_Placed_WithLampsAndBrain_NotPainted()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            MonoEntity prefab = Track(new GameObject("Prefab").AddComponent<MonoEntity>());
            var skin = new GameObject("Skin");
            skin.transform.SetParent(prefab.transform, false);
            skin.AddComponent(ModelType);

            Quaternion rotation = Quaternion.Euler(0f, 30f, 0f);
            AllyTankBrain brain = Track(EnemyTankSpawnUseCase.SpawnTank<AllyTankBrain>(prefab, "[AllyTank]",
                new Vector3(3f, 1f, 4f), rotation));

            Assert.That(brain.name, Is.EqualTo("[AllyTank]"));
            Assert.That(brain.transform.position, Is.EqualTo(new Vector3(3f, 1f, 4f)));
            Assert.That(Quaternion.Angle(brain.transform.rotation, rotation), Is.LessThan(0.01f));
            Assert.That(brain.GetComponent<TankLamps>(), Is.Not.Null);
            Assert.That(brain.GetComponent<MonoEntity>(), Is.Not.Null);
            Assert.That(Hue(brain.GetComponentInChildren(ModelType, true)), Is.LessThan(0f), "allies keep the steel blue-grey");
        }

        [Test]
        public void SpawnTank_Enemy_PaintedGreen()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            MonoEntity prefab = Track(new GameObject("Prefab").AddComponent<MonoEntity>());
            var skin = new GameObject("Skin");
            skin.transform.SetParent(prefab.transform, false);
            skin.AddComponent(ModelType);
            skin.SetActive(false);

            EnemyTankBrain brain = Track(EnemyTankSpawnUseCase.SpawnTank<EnemyTankBrain>(prefab, "[EnemyTank]",
                Vector3.zero, Quaternion.identity));

            Assert.That(brain.name, Is.EqualTo("[EnemyTank]"));
            Assert.That(brain.GetComponent<TankLamps>(), Is.Not.Null);
            Assert.That(Hue(brain.GetComponentInChildren(ModelType, true)), Is.EqualTo(EnemyTankSpawnUseCase.ENEMY_HUE),
                "inactive models too");
        }

        [Test]
        public void Paint_RepaintsEveryModel()
        {
            Assume.That(ModelType, Is.Not.Null, "Game.Voxels.VoxelizedModel is found by name");
            MonoEntity tank = Track(new GameObject("Tank").AddComponent<MonoEntity>());
            var hull = new GameObject("Hull");
            hull.transform.SetParent(tank.transform, false);
            Component a = hull.AddComponent(ModelType);
            var turret = new GameObject("Turret");
            turret.transform.SetParent(hull.transform, false);
            Component b = turret.AddComponent(ModelType);

            EnemyTankSpawnUseCase.Paint(tank, 0.5f);

            Assert.That(Hue(a), Is.EqualTo(0.5f));
            Assert.That(Hue(b), Is.EqualTo(0.5f));
        }
    }
}
