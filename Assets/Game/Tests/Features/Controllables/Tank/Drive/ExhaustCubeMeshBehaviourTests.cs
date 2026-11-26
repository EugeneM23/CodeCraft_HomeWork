using Atomic.Entities;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class ExhaustCubeMeshBehaviourTests
    {
        private sealed class TestContext : Entity, IGameContext
        {
        }

        [Test]
        public void OneMeshPerLevel_InTheContext_GoneWithIt()
        {
            var context = new TestContext();
            var owner = new ExhaustCubeMeshBehaviour(context);

            Assert.IsTrue(context.TryGetExhaustCubeMesh(out Mesh mesh));
            Assert.That(mesh, Is.SameAs(owner.Mesh));
            Assert.That(mesh, Is.Not.Null);

            Mesh made = owner.Mesh;
            Assert.That(made, Is.Not.Null);
            owner.Dispose(context);
            Assert.IsFalse(context.HasExhaustCubeMesh(), "taken out with the level");
            Assert.IsNull(owner.Mesh);
            Assert.IsTrue(made == null, "destroyed");
        }

        [Test]
        public void ANewLevel_ReplacesTheMesh_TheOldOwnerLeavesItAlone()
        {
            var context = new TestContext();
            var first = new ExhaustCubeMeshBehaviour(context);
            var second = new ExhaustCubeMeshBehaviour(context);
            try
            {
                Assert.IsTrue(context.TryGetExhaustCubeMesh(out Mesh mesh));
                Assert.That(mesh, Is.SameAs(second.Mesh));

                first.Dispose(context);
                Assert.IsTrue(context.HasExhaustCubeMesh(), "not its mesh any more");
            }
            finally
            {
                if (first.Mesh != null)
                    Object.DestroyImmediate(first.Mesh);
                if (second.Mesh != null)
                    Object.DestroyImmediate(second.Mesh);
            }
        }
    }
}
