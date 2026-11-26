using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    public sealed class BoundsUseCaseTests
    {
        [Test]
        public void Corner_WalksTheEightCorners()
        {
            var box = new Bounds(new Vector3(1f, 1f, 1f), new Vector3(2f, 4f, 6f));
            Assert.That(BoundsUseCase.Corner(box, 0), Is.EqualTo(new Vector3(0f, -1f, -2f)));
            Assert.That(BoundsUseCase.Corner(box, 1), Is.EqualTo(new Vector3(2f, -1f, -2f)));
            Assert.That(BoundsUseCase.Corner(box, 6), Is.EqualTo(new Vector3(0f, 3f, 4f)));
            Assert.That(BoundsUseCase.Corner(box, 7), Is.EqualTo(new Vector3(2f, 3f, 4f)));
        }

        [Test]
        public void ToSpace_ATurnedChildsBox_InTheRootsSpace()
        {
            var root = new GameObject("Root");
            var child = new GameObject("Child");
            try
            {
                root.transform.position = new Vector3(10f, 0f, 0f);
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = new Vector3(0f, 1f, 0f);
                child.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                Bounds local = BoundsUseCase.ToSpace(root.transform, child.transform,
                    new Bounds(Vector3.zero, new Vector3(2f, 1f, 4f)));
                Assert.AreEqual(0f, Vector3.Distance(new Vector3(0f, 1f, 0f), local.center), 1e-4f);
                Assert.AreEqual(0f, Vector3.Distance(new Vector3(4f, 1f, 2f), local.size), 1e-4f, "turned: x and z swap");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void EncapsulateInSpace_GrowsOneBoxRoundSeveral()
        {
            var root = new GameObject("Root");
            try
            {
                var box = new Bounds();
                bool any = false;
                BoundsUseCase.EncapsulateInSpace(ref box, ref any, root.transform, root.transform,
                    new Bounds(Vector3.zero, Vector3.one));
                Assert.IsTrue(any);
                BoundsUseCase.EncapsulateInSpace(ref box, ref any, root.transform, root.transform,
                    new Bounds(new Vector3(3f, 0f, 0f), Vector3.one));
                Assert.AreEqual(new Vector3(-0.5f, -0.5f, -0.5f), box.min);
                Assert.AreEqual(new Vector3(3.5f, 0.5f, 0.5f), box.max);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
