using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The level's shared hit sparks and muzzle fire: made and destroyed with the context, handed on as parameters.</summary>
    public sealed class CombatVfxTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void Behaviour_PutsBothIntoTheContext_AndTakesThemAwayWithIt()
        {
            var context = new TestContext();
            var owner = new CombatVfxBehaviour(context);
            VoxelSparks sparks = owner.Sparks;
            VoxelMuzzleFire fire = owner.Fire;

            Assert.IsTrue(context.TryGetHitSparks(out VoxelSparks inContext));
            Assert.That(inContext, Is.SameAs(sparks));
            Assert.IsTrue(context.TryGetMuzzleFire(out VoxelMuzzleFire fireInContext));
            Assert.That(fireInContext, Is.SameAs(fire));

            owner.Dispose(context);
            Assert.IsFalse(context.HasHitSparks());
            Assert.IsFalse(context.HasMuzzleFire());
            Assert.IsTrue(sparks == null, "destroyed with the level");
            Assert.IsTrue(fire == null, "destroyed with the level");
        }

        [Test]
        public void Behaviour_ANewLevelsEffects_AreNotTakenByTheOldOwner()
        {
            var context = new TestContext();
            var first = new CombatVfxBehaviour(context);
            var second = new CombatVfxBehaviour(context);
            try
            {
                first.Dispose(context);
                Assert.IsTrue(context.TryGetHitSparks(out VoxelSparks sparks));
                Assert.That(sparks, Is.SameAs(second.Sparks));
                Assert.IsTrue(context.HasMuzzleFire());
            }
            finally
            {
                second.Dispose(context);
            }
        }

        [Test]
        public void Emit_WithSparks_Throws_WithoutNone()
        {
            VoxelSparks sparks = VoxelSparks.Create();
            try
            {
                CombatVfxUseCase.Emit(sparks, Vector3.zero, Vector3.up, Vector3.down, 12);
                Assert.That(sparks.Alive, Is.EqualTo(12));
                Assert.DoesNotThrow(() => CombatVfxUseCase.Emit(null, Vector3.zero, Vector3.up, Vector3.down));
            }
            finally
            {
                Object.DestroyImmediate(sparks.gameObject);
            }
        }

        [Test]
        public void Find_KeepsALiveCache_AndDropsADestroyedOne()
        {
            VoxelSparks sparks = VoxelSparks.Create();
            VoxelSparks cache = sparks;
            Assert.That(CombatVfxUseCase.Find(ref cache), Is.SameAs(sparks), "a live cache stays");

            Object.DestroyImmediate(sparks.gameObject);
            Assume.That(GameContext.TryGetInstance(out _), Is.False, "no level running in edit mode");
            Assert.IsTrue(CombatVfxUseCase.Find(ref cache) == null, "destroyed, and no level to take new ones from");

            VoxelMuzzleFire fire = null;
            Assert.IsTrue(CombatVfxUseCase.Find(ref fire) == null);
        }

        [Test]
        public void Create_AnEmptyPool()
        {
            VoxelSparks sparks = VoxelSparks.Create();
            VoxelMuzzleFire fire = VoxelMuzzleFire.Create();
            try
            {
                Assert.That(sparks.Alive, Is.Zero);
                Assert.That(fire.Alive, Is.Zero);
                Assert.That(fire.ActiveLights, Is.Zero);
                Assert.IsTrue(fire.Enabled);
            }
            finally
            {
                Object.DestroyImmediate(sparks.gameObject);
                Object.DestroyImmediate(fire.gameObject);
            }
        }
    }
}
