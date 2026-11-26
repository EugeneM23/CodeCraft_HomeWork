using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The crush's rules (TankCrushUseCase). Where the blood of a crushed enemy sticks to the tank
    /// (TryGetStainChance) is checked without the dice: the splashes themselves are random, the chance of
    /// each spot is not. There the tank faces +Z, its nose at z = 2.2, its tracks at x = ±0.9, the ground at y = 0.
    /// </summary>
    public sealed class TankCrushUseCaseTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        private const float REACH = 2.5f;
        private const float THICK_BELOW = 1.2f;
        private const float GROUND = 0f;

        // Far from anything a scene open in the editor might hold.
        private static readonly Vector3 Origin = new(-4700f, 300f, 4700f);

        private static readonly Vector3 Front = Vector3.forward;

        private readonly List<GameObject> _objects = new();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject gameObject in _objects)
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            _objects.Clear();
        }

        private GameObject Make(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        private static float Chance(Vector3 at, Vector3 normal, Vector3 burst)
        {
            Assert.IsTrue(TankCrushUseCase.TryGetStainChance(at, normal, burst, GROUND, REACH, THICK_BELOW,
                out float chance), "within reach");
            return chance;
        }

        private static IEntity Enemy(int health = 10, int max = 10)
        {
            var entity = new Entity();
            entity.AddEnemyTag();
            entity.AddDamageableTag();
            entity.AddHealth(new Health(health, max));
            return entity;
        }

        // TryGetStainChance

        [Test]
        public void BurstOffToTheRight_TheRightFrontTakesClearlyMoreThanTheLeft()
        {
            var burst = new Vector3(0.8f, 0.3f, 2.6f);

            float right = Chance(new Vector3(0.9f, 0.5f, 2.2f), Front, burst);
            float left = Chance(new Vector3(-0.9f, 0.5f, 2.2f), Front, burst);

            Assert.That(left, Is.GreaterThan(0f), "the left front is in reach too");
            Assert.That(right, Is.GreaterThan(left * 1.3f));
        }

        [Test]
        public void BurstHeadOn_BothFrontsAlike()
        {
            var burst = new Vector3(0f, 0.3f, 2.6f);

            float right = Chance(new Vector3(0.9f, 0.5f, 2.2f), Front, burst);
            float left = Chance(new Vector3(-0.9f, 0.5f, 2.2f), Front, burst);

            Assert.That(right, Is.EqualTo(left).Within(1e-5f));
        }

        [Test]
        public void TheBack_IsOutOfReach()
        {
            var burst = new Vector3(0f, 0.3f, 2.6f);

            Assert.IsFalse(TankCrushUseCase.TryGetStainChance(new Vector3(0f, 0.5f, -2.2f), Vector3.back, burst,
                GROUND, REACH, THICK_BELOW, out _));
        }

        [Test]
        public void AFaceTurnedAway_TakesNone()
        {
            var burst = new Vector3(0f, 0.3f, 2.6f);

            Assert.That(Chance(new Vector3(0f, 0.5f, 1.6f), Vector3.back, burst), Is.LessThanOrEqualTo(0f));
        }

        [Test]
        public void HigherUp_TakesLess()
        {
            var burst = new Vector3(0f, 0.3f, 3.4f);

            float low = Chance(new Vector3(0f, 1.0f, 2.2f), Front, burst);
            float high = Chance(new Vector3(0f, 1.8f, 2.2f), Front, burst);

            Assert.That(high, Is.LessThan(low));
        }

        [Test]
        public void APartOneVoxelThin_TakesItFromEitherSide()
        {
            var burst = new Vector3(0f, 0.3f, 2.6f);

            Assert.That(Chance(new Vector3(0f, 0.5f, 1.6f), Vector3.zero, burst), Is.GreaterThan(0f));
        }

        // Thin, PickIndex

        [Test]
        public void Thin_AllBelowTheThickHeight_SquareFalloffAbove()
        {
            Assert.That(TankCrushUseCase.Thin(1f, 1.2f), Is.EqualTo(1f));
            Assert.That(TankCrushUseCase.Thin(2.4f, 1.2f), Is.EqualTo(0.25f).Within(1e-6f));
        }

        [Test]
        public void PickIndex_FindsTheStretchHoldingTheValue_LastPastTheEnd()
        {
            var sizes = new List<float> { 1f, 3f, 6f };

            Assert.That(TankCrushUseCase.PickIndex(sizes, 0.5f), Is.EqualTo(0));
            Assert.That(TankCrushUseCase.PickIndex(sizes, 1f), Is.EqualTo(1));
            Assert.That(TankCrushUseCase.PickIndex(sizes, 5.9f), Is.EqualTo(2));
            Assert.That(TankCrushUseCase.PickIndex(sizes, 7f), Is.EqualTo(2));
        }

        // SweepAhead

        [Test]
        public void SweepAhead_StretchesTheBoxForwardOverTheStepAndDown()
        {
            TankCrushUseCase.SweepAhead(Vector3.zero, new Vector3(1f, 0.5f, 2f), Vector3.forward, Vector3.up, 10f, 0.02f, 1.5f,
                out Vector3 centre, out Vector3 half, out Vector3 nose);

            // lead = 10 * 0.02 + 0.5 = 0.7
            Assert.That(centre.z, Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(centre.y, Is.EqualTo(-0.2f).Within(1e-5f));
            Assert.That(half.x, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(half.y, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.That(half.z, Is.EqualTo(2.35f).Within(1e-5f));
            Assert.That(nose.z, Is.EqualTo(2.35f).Within(1e-5f));
        }

        [Test]
        public void SweepAhead_Reversing_StretchesItBack()
        {
            TankCrushUseCase.SweepAhead(Vector3.zero, Vector3.one, Vector3.forward, Vector3.up, -5f, 0.02f, 1f,
                out Vector3 centre, out _, out Vector3 nose);

            Assert.That(centre.z, Is.LessThan(0f));
            Assert.That(nose.z, Is.LessThan(-1f));
        }

        // ClosingSpeed, TryGetPressingSpeed, DownSpeed

        [Test]
        public void ClosingSpeed_IsAgainstTheContactNormal()
        {
            // The normal points back at the tank (-Z); the tank goes +Z at 6, the enemy comes at it at 2.
            float closing = TankCrushUseCase.ClosingSpeed(new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, -2f), Vector3.back);

            Assert.That(closing, Is.EqualTo(8f).Within(1e-5f));
        }

        [Test]
        public void PressingSpeed_IsTheThrottlesShareOfTopSpeed_WhileTheEnemyIsAhead()
        {
            Assert.IsTrue(TankCrushUseCase.TryGetPressingSpeed(0.5f, 8f, Vector3.forward, Vector3.back, out float speed));
            Assert.That(speed, Is.EqualTo(4f).Within(1e-5f));
        }

        [Test]
        public void PressingSpeed_NoneWithTheStickCentredOrTheEnemyBehind()
        {
            Assert.IsFalse(TankCrushUseCase.TryGetPressingSpeed(0.05f, 8f, Vector3.forward, Vector3.back, out _));
            Assert.IsFalse(TankCrushUseCase.TryGetPressingSpeed(1f, 8f, Vector3.forward, Vector3.forward, out _));
            Assert.IsTrue(TankCrushUseCase.TryGetPressingSpeed(-1f, 8f, Vector3.forward, Vector3.forward, out _),
                "reversing into one behind");
        }

        [Test]
        public void DownSpeed_IsTheSpeedAlongTheGround_AtLeastTheCrushSpeed()
        {
            Assert.That(TankCrushUseCase.DownSpeed(new Vector3(3f, 10f, 4f), 1.5f), Is.EqualTo(5f).Within(1e-5f));
            Assert.That(TankCrushUseCase.DownSpeed(new Vector3(0f, -3f, 0.1f), 1.5f), Is.EqualTo(1.5f));
        }

        // SprayFans

        [Test]
        public void SprayFans_FollowTheTravel_FasterTheFasterTheTank()
        {
            TankCrushUseCase.SprayFans(new Vector3(0f, 2f, 5f), Vector3.right, 5f, 3f, 9f,
                out Vector3 travel, out Vector3 side, out float slow, out float fast);

            Assert.That(Vector3.Distance(travel, Vector3.forward), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(side, Vector3.right), Is.LessThan(1e-5f));
            Assert.That(fast, Is.EqualTo(6f).Within(1e-5f));
            Assert.That(slow, Is.EqualTo(3.6f).Within(1e-5f));
        }

        [Test]
        public void SprayFans_StandingStill_GoAlongTheHull()
        {
            TankCrushUseCase.SprayFans(Vector3.zero, Vector3.right, 0f, 3f, 9f,
                out Vector3 travel, out _, out _, out float fast);

            Assert.That(Vector3.Distance(travel, Vector3.right), Is.LessThan(1e-5f));
            Assert.That(fast, Is.EqualTo(3f).Within(1e-5f));
        }

        // IsVictim, TryGetVictim, TryKnockDown

        [Test]
        public void IsVictim_ALivingDamageableEnemy()
        {
            Assert.IsTrue(TankCrushUseCase.IsVictim(Enemy()));
        }

        [Test]
        public void IsVictim_NotAVehicleOrTheDeadOrAFriend()
        {
            IEntity vehicle = Enemy();
            vehicle.AddVehicleTag();
            var friend = new Entity();
            friend.AddDamageableTag();
            friend.AddHealth(new Health(10, 10));

            Assert.IsFalse(TankCrushUseCase.IsVictim(vehicle));
            Assert.IsFalse(TankCrushUseCase.IsVictim(Enemy(0)));
            Assert.IsFalse(TankCrushUseCase.IsVictim(friend));
        }

        [Test]
        public void IsVictim_AnEliteOnlyDownToItsMark()
        {
            IEntity healthy = Enemy(10);
            healthy.AddCrushBelowHealth(new ReactiveFloat(0.25f));
            IEntity worn = Enemy(2);
            worn.AddCrushBelowHealth(new ReactiveFloat(0.25f));

            Assert.IsFalse(TankCrushUseCase.IsVictim(healthy));
            Assert.IsTrue(TankCrushUseCase.IsVictim(worn));
        }

        [Test]
        public void TryGetVictim_AnObjectWithNoEntity_IsNone()
        {
            Assert.IsFalse(TankCrushUseCase.TryGetVictim(Make("Rock"), out _));
        }

        [Test]
        public void TryKnockDown_ABodyThatCannotFall_IsLeftToTheKill()
        {
            Assert.IsFalse(TankCrushUseCase.TryKnockDown(Enemy(), new Collider[0]));
        }

        // IsThrottled, Kill, KillUnderHull, CrushTheDown, CanStain, Spray

        private static TakeDamageArgs Crusher()
        {
            var crusher = new Entity();
            crusher.AddDamage(new ReactiveInt(TankCrushUseCase.CRUSH_DAMAGE));
            return new TakeDamageArgs(crusher);
        }

        private static IEntity Mortal()
        {
            IEntity entity = Enemy();
            entity.AddDamageTakenEvent(new Event<TakeDamageArgs>());
            return entity;
        }

        private Rigidbody Tank()
        {
            var body = Make("Tank").AddComponent<Rigidbody>();
            body.useGravity = false;
            body.transform.position = Origin;
            return body;
        }

        [Test]
        public void IsThrottled_OnlyWithTheStickOffCentre()
        {
            Assert.IsTrue(TankCrushUseCase.IsThrottled(0.5f));
            Assert.IsTrue(TankCrushUseCase.IsThrottled(-0.1f));
            Assert.IsFalse(TankCrushUseCase.IsThrottled(0.05f));
        }

        [Test]
        public void Kill_TheBodyDies_TheCrushIsAnnounced_NoStainWithoutASkin()
        {
            IEntity victim = Mortal();
            var pending = new TankCrushUseCase.PendingStain[TankCrushUseCase.PENDING_STAINS];
            int count = 0;
            int crushed = 0;
            System.Action<Vector3, float> onCrushed = (_, _) => crushed++;
            var context = new TestContext();
            using Subscription<Vector3, float> listener = GameSignalsUseCase.Crushed(context).Subscribe(onCrushed);
            {
                Assert.IsTrue(TankCrushUseCase.Kill(context, victim, Crusher(), Origin, 5f, Tank(), null, new TankCrushConfig(),
                    new Color32[] { Color.red }, pending, ref count));
            }

            Assert.IsFalse(HealthUseCase.IsAlive(victim));
            Assert.That(crushed, Is.EqualTo(1));
            Assert.That(count, Is.EqualTo(0));
        }

        [Test]
        public void Kill_ABodyThatTakesNoHit_Survives()
        {
            IEntity victim = Enemy();
            int count = 0;

            Assert.IsFalse(TankCrushUseCase.Kill(null, victim, Crusher(), Origin, 5f, Tank(), null, new TankCrushConfig(),
                new Color32[] { Color.red }, new TankCrushUseCase.PendingStain[TankCrushUseCase.PENDING_STAINS], ref count));
            Assert.IsTrue(HealthUseCase.IsAlive(victim));
        }

        [Test]
        public void KillUnderHull_TheBodyDies_ASurvivorDoesNot()
        {
            IEntity victim = Mortal();
            var blood = new Color32[] { Color.red };

            Assert.IsTrue(TankCrushUseCase.KillUnderHull(null, victim, Crusher(), Origin, 5f, Origin, Quaternion.identity, Vector3.one,
                Vector3.zero, blood));
            Assert.IsFalse(HealthUseCase.IsAlive(victim));
            Assert.IsFalse(TankCrushUseCase.KillUnderHull(null, Enemy(), Crusher(), Origin, 5f, Origin, Quaternion.identity,
                Vector3.one, Vector3.zero, blood));
        }

        [Test]
        public void CrushTheDown_NobodyDown_PopsNothing()
        {
            Rigidbody tank = Tank();
            var hull = tank.gameObject.AddComponent<BoxCollider>();

            Assert.That(TankCrushUseCase.CrushTheDown(null, new List<KnockdownBehaviour>(), hull, tank, 1.5f, Crusher(),
                new Color32[] { Color.red }), Is.EqualTo(0));
        }

        [Test]
        public void CanStain_OnlyWithASkinBloodAndSplashes()
        {
            var blood = new Color32[] { Color.red };
            var skin = Make("Skin").AddComponent<VoxelizedModel>();

            Assert.IsFalse(TankCrushUseCase.CanStain(null, blood, new TankCrushConfig()));
            Assert.IsFalse(TankCrushUseCase.CanStain(skin, blood, new TankCrushConfig()), "the skin is not built yet");
        }

        [Test]
        public void Spray_WithNoVoxelWorld_ThrowsNothing()
        {
            Assert.DoesNotThrow(() => TankCrushUseCase.Spray(Origin, 5f, Vector3.forward, Vector3.forward, new TankCrushConfig(),
                new Color32[] { Color.red }));
        }

        // Owner, IsUnderHull

        [Test]
        public void Owner_IsTheRigidbodysObject_ElseTheCollidersOwn()
        {
            GameObject enemy = Make("Enemy");
            enemy.AddComponent<Rigidbody>();
            GameObject limb = Make("Limb");
            limb.transform.SetParent(enemy.transform, false);
            var limbCollider = limb.AddComponent<SphereCollider>();
            var rock = Make("Rock").AddComponent<SphereCollider>();

            Assert.AreSame(enemy, TankCrushUseCase.Owner(limbCollider));
            Assert.AreSame(rock.gameObject, TankCrushUseCase.Owner(rock));
        }

        [Test]
        public void IsUnderHull_InsideTheFootprint_NotAtItsEdgeOrAbove()
        {
            Transform frame = Make("Hull").transform;
            frame.position = Origin;
            var half = new Vector3(1f, 0.5f, 2f);

            Assert.IsTrue(TankCrushUseCase.IsUnderHull(frame, Vector3.zero, half, Origin + new Vector3(0.5f, -0.8f, 1f)));
            Assert.IsFalse(TankCrushUseCase.IsUnderHull(frame, Vector3.zero, half, Origin + new Vector3(0.9f, -0.8f, 0f)),
                "at the edge of the footprint");
            Assert.IsFalse(TankCrushUseCase.IsUnderHull(frame, Vector3.zero, half, Origin + new Vector3(0f, 0.6f, 0f)),
                "above the hull");
            Assert.IsFalse(TankCrushUseCase.IsUnderHull(frame, Vector3.zero, half, Origin + new Vector3(0f, -2.5f, 0f)),
                "far below it");
        }

        // GroundUnder, OverlapEnemies

        [Test]
        public void GroundUnder_JustAboveTheGround_TheContactWithoutIt()
        {
            GameObject floor = Make("Floor");
            floor.layer = PhysicsLayers.Ground;
            floor.transform.position = Origin;
            floor.AddComponent<BoxCollider>().size = new Vector3(10f, 1f, 10f);
            Physics.SyncTransforms();

            Vector3 under = TankCrushUseCase.GroundUnder(Origin + new Vector3(0f, 1.5f, 0f));
            Vector3 nowhere = Origin + new Vector3(100f, 1.5f, 0f);

            Assert.That(under.y, Is.EqualTo(Origin.y + 0.6f).Within(1e-3f));
            Assert.That(TankCrushUseCase.GroundUnder(nowhere), Is.EqualTo(nowhere));
        }

        [Test]
        public void OverlapEnemies_FindsOnlyEnemies()
        {
            GameObject enemy = Make("Enemy");
            enemy.layer = PhysicsLayers.Enemy;
            enemy.transform.position = Origin;
            enemy.AddComponent<SphereCollider>();
            GameObject rock = Make("Rock");
            rock.transform.position = Origin;
            rock.AddComponent<SphereCollider>();
            Physics.SyncTransforms();

            var hits = new Collider[8];
            int count = TankCrushUseCase.OverlapEnemies(Origin, Vector3.one, Quaternion.identity, hits);

            Assert.That(count, Is.EqualTo(1));
            Assert.AreSame(enemy, hits[0].gameObject);
        }

        // Stains: EnqueueStain, StainStep, Splash, CollectParts, ReserveStains

        [Test]
        public void EnqueueStain_APileUp_DropsTheOldest()
        {
            var pending = new TankCrushUseCase.PendingStain[TankCrushUseCase.PENDING_STAINS];
            int count = 0;
            for (int i = 0; i <= TankCrushUseCase.PENDING_STAINS; i++)
                TankCrushUseCase.EnqueueStain(pending, ref count, new Vector3(i, 0f, 0f), 0.5f);

            Assert.That(count, Is.EqualTo(TankCrushUseCase.PENDING_STAINS));
            Assert.That(pending[0].LocalBurst.x, Is.EqualTo(1f), "the first one gave way");
            Assert.That(pending[count - 1].LocalBurst.x, Is.EqualTo(TankCrushUseCase.PENDING_STAINS));
            Assert.That(pending[count - 1].Height, Is.EqualTo(0.5f));
            Assert.That(pending[count - 1].Next, Is.EqualTo(0));
        }

        [Test]
        public void StainStep_LaysAStepsBudget_ThenDropsTheFinishedStain()
        {
            var config = new TankCrushConfig { splashes = 20 };
            var pending = new TankCrushUseCase.PendingStain[TankCrushUseCase.PENDING_STAINS];
            int count = 0;
            TankCrushUseCase.EnqueueStain(pending, ref count, Vector3.zero, 0.3f);
            Transform tank = Make("Tank").transform;
            var skin = new List<VoxelBody>();
            var blood = new Color32[] { Color.red };

            TankCrushUseCase.StainStep(pending, ref count, tank, skin, config, blood, new List<VoxelBody>(), new List<float>());
            Assert.That(count, Is.EqualTo(1));
            Assert.That(pending[0].Next, Is.EqualTo(TankCrushUseCase.STAINS_PER_STEP));

            TankCrushUseCase.StainStep(pending, ref count, tank, skin, config, blood, new List<VoxelBody>(), new List<float>());
            Assert.That(count, Is.EqualTo(0));
        }

        [Test]
        public void Splash_NoSkinInReach_LaysNothingAndLeavesTheBuffersEmpty()
        {
            var parts = new List<VoxelBody> { null };
            var sizes = new List<float> { 1f };

            TankCrushUseCase.Splash(new List<VoxelBody> { null }, Vector3.zero, 0f, 0, 5, new TankCrushConfig(),
                new Color32[] { Color.red }, parts, sizes);

            Assert.That(parts, Is.Empty);
            Assert.That(sizes, Is.Empty);
        }

        [Test]
        public void CollectParts_SkipsMissingParts()
        {
            var parts = new List<VoxelBody>();
            var sizes = new List<float>();

            float total = TankCrushUseCase.CollectParts(new List<VoxelBody> { null, null }, Vector3.zero, 2f, parts, sizes);

            Assert.That(total, Is.EqualTo(0f));
            Assert.That(parts, Is.Empty);
        }

        [Test]
        public void ReserveStains_SkipsMissingParts()
        {
            Assert.DoesNotThrow(() => TankCrushUseCase.ReserveStains(new List<VoxelBody> { null }));
        }
    }
}
