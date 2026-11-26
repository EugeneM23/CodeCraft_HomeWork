using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class PlayerShotsUseCaseTests
    {
        [Test]
        public void Of_NoContext_None() => Assert.IsNull(PlayerShotsUseCase.Of(null));

        [Test]
        public void TryRecent_OnlyWithinTheSeconds()
        {
            var shot = new PlayerShot();
            Assert.IsFalse(PlayerShotsUseCase.TryRecent(shot, 10f, 3f, out _), "never fired");

            PlayerShotsUseCase.Record(shot, new Vector3(1f, 2f, 3f), 8f, false);
            Assert.IsTrue(PlayerShotsUseCase.TryRecent(shot, 10f, 3f, out Vector3 point));
            Assert.AreEqual(new Vector3(1f, 2f, 3f), point);
            Assert.IsFalse(PlayerShotsUseCase.TryRecent(shot, 11.5f, 3f, out _), "too long ago");
            Assert.IsFalse(PlayerShotsUseCase.TryRecent(null, 10f, 3f, out _), "no shot kept");
        }

        [Test]
        public void Record_AndForget()
        {
            var shot = new PlayerShot();
            PlayerShotsUseCase.Record(shot, Vector3.one, 4f, true);
            Assert.AreEqual(4f, shot.Time);
            Assert.IsTrue(shot.WasMg);
            PlayerShotsUseCase.Forget(shot);
            Assert.AreEqual(PlayerShot.NEVER, shot.Time);
        }

        [Test]
        public void Land_TheNearestHitNotOnTheShooter_ElseTheReach()
        {
            var shooter = new GameObject("Tank");
            var muzzle = new GameObject("Muzzle").transform;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                shooter.AddComponent<BoxCollider>(); // round the muzzle: the shooter's own hull
                muzzle.SetParent(shooter.transform, false);
                var hits = new RaycastHit[16];
                wall.transform.position = new Vector3(100f, 0f, 0f);
                Physics.SyncTransforms();

                Vector3 open = PlayerShotsUseCase.Land(muzzle, 18f, shooter.transform, hits);
                Assert.AreEqual(18f, open.z, 1e-4f, "nothing ahead: the end of the reach");

                wall.transform.position = new Vector3(0f, 0f, 10f);
                Physics.SyncTransforms();
                Vector3 hit = PlayerShotsUseCase.Land(muzzle, 18f, shooter.transform, hits);
                Assert.AreEqual(9.5f, hit.z, 1e-3f, "the wall's near face");
            }
            finally
            {
                Object.DestroyImmediate(wall);
                Object.DestroyImmediate(shooter);
            }
        }
    }
}
