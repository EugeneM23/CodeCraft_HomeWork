using Atomic.Elements;
using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class BulletFlightUseCaseTests
    {
        [Test]
        public void SmokeTunnel_AShellTearsAWiderHole()
        {
            Assert.AreEqual(BulletFlightUseCase.SHELL_SMOKE_TUNNEL, BulletFlightUseCase.SmokeTunnel(true));
            Assert.AreEqual(BulletFlightUseCase.BULLET_SMOKE_TUNNEL, BulletFlightUseCase.SmokeTunnel(false));
        }

        [Test]
        public void IsPlain_OnlyTheBulletsTunnel()
        {
            Assert.IsTrue(BulletFlightUseCase.IsPlain(BulletFlightUseCase.SmokeTunnel(false)));
            Assert.IsFalse(BulletFlightUseCase.IsPlain(BulletFlightUseCase.SmokeTunnel(true)));
        }

        [Test]
        public void Splash_NoWater_DoesNothing() =>
            Assert.DoesNotThrow(() => BulletFlightUseCase.Splash(Vector3.zero, Vector3.forward, 0.5f));

        [Test]
        public void CutSmoke_NoSmoke_DoesNothing() =>
            Assert.DoesNotThrow(() =>
                BulletFlightUseCase.CutSmoke(new Entity("Bullet"), Vector3.zero, Vector3.forward, 0.5f));

        [Test]
        public void HitEnemies_NobodyOnThePath_FlyOn()
        {
            var targets = new EnemyTargets();
            var source = new FakeEnemyTargetSource();
            source.Add(new Vector3(20f, 0f, 5f));
            targets.Register(source);
            EnemyRef pierced = EnemyRef.None;

            Assert.IsFalse(BulletFlightUseCase.HitEnemies(null, new Entity("Bullet"), targets, null, null, null, null, Vector3.zero,
                new Vector3(0f, 0f, 10f), ref pierced));
            Assert.AreEqual(0f, source.Dealt[0]);
        }

        [Test]
        public void HitEnemies_TheMonsterItWentThrough_IsNotHitAgain()
        {
            var targets = new EnemyTargets();
            var source = new FakeEnemyTargetSource();
            int index = source.Add(new Vector3(0f, 0f, 5f));
            int id = targets.Register(source);
            var pierced = new EnemyRef(id, index, source.Versions[index]);

            Assert.IsFalse(BulletFlightUseCase.HitEnemies(null, new Entity("Bullet"), targets, null, null, null, null, Vector3.zero,
                new Vector3(0f, 0f, 10f), ref pierced));
            Assert.AreEqual(0f, source.Dealt[index], "went through it on an earlier step");
        }

        [Test]
        public void HitEnemies_NoStep_NoHit()
        {
            EnemyRef pierced = EnemyRef.None;
            Assert.IsFalse(BulletFlightUseCase.HitEnemies(null, new Entity("Bullet"), new EnemyTargets(), null, null, null, null, Vector3.one,
                Vector3.one, ref pierced));
        }

        [Test]
        public void SameEnemy_SameSourceSlotAndLife()
        {
            var a = new EnemyRef(1, 2, 3);
            Assert.IsTrue(BulletFlightUseCase.SameEnemy(a, new EnemyRef(1, 2, 3)));
            Assert.IsFalse(BulletFlightUseCase.SameEnemy(a, new EnemyRef(1, 2, 4)), "the slot's next life");
            Assert.IsFalse(BulletFlightUseCase.SameEnemy(a, new EnemyRef(0, 2, 3)));
            Assert.IsFalse(BulletFlightUseCase.SameEnemy(a, EnemyRef.None));
        }

        [Test]
        public void IsPastStraight_BeyondTheStraightFlight()
        {
            Assert.IsFalse(BulletFlightUseCase.IsPastStraight(new Vector3(0f, 0f, 17f), Vector3.zero));
            Assert.IsTrue(BulletFlightUseCase.IsPastStraight(new Vector3(0f, 0f, 19f), Vector3.zero));
        }

        [Test]
        public void LeavesView_OnlyAfterItHasBeenSeen()
        {
            bool seen = false;
            Assert.IsFalse(BulletFlightUseCase.LeavesView(ref seen, new Vector3(1.5f, 0.5f, 5f)),
                "fired from off screen: flies on");
            Assert.IsFalse(seen);

            Assert.IsFalse(BulletFlightUseCase.LeavesView(ref seen, new Vector3(0.5f, 0.5f, 5f)));
            Assert.IsTrue(seen);

            Assert.IsTrue(BulletFlightUseCase.LeavesView(ref seen, new Vector3(0.5f, 0.5f, -1f)), "behind the camera");
        }

        [Test]
        public void LeavesView_TheEdgeCountsALittleInside()
        {
            bool seen = true;
            Assert.IsTrue(BulletFlightUseCase.LeavesView(ref seen, new Vector3(1.05f, 0.5f, 5f)));
        }

        [Test]
        public void Fall_BendsDownAndTurnsTheNose()
        {
            var body = new GameObject("Shell");
            try
            {
                var direction = new ReactiveVariable<Vector3>(Vector3.forward);
                BulletFlightUseCase.Fall(direction, 100f, body.transform, 0.02f);
                Assert.Less(direction.Value.y, 0f);
                Assert.AreEqual(1f, direction.Value.magnitude, 1e-5f);
                Assert.Less(Vector3.Angle(direction.Value, body.transform.rotation * Vector3.forward), 0.01f);

                var fixedDirection = new Const<Vector3>(Vector3.forward);
                Assert.DoesNotThrow(() => BulletFlightUseCase.Fall(fixedDirection, 100f, body.transform, 0.02f));
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }
    }
}
