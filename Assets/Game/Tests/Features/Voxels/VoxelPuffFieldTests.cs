using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// The small smoke clouds' wall check (VoxelPuffField.Apply): one batch of raycasts a call (RaycastCommand), each hit
    /// handed back to its own cube — a cube heading into a static wall stops at it and slides along it, the cubes not
    /// checked this frame and the ones heading at a moving body fly on.
    /// </summary>
    public sealed class VoxelPuffFieldTests
    {
        private const float SPEED = 10f;
        private const float DT = 0.05f;
        private const float SIZE = 0.2f;

        private GameObject _wall;

        [SetUp]
        public void SetUp()
        {
            _wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _wall.layer = 0;
            _wall.transform.position = new Vector3(0f, 0f, 2f); // its near face at z 1.5
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            if (_wall != null)
                Object.DestroyImmediate(_wall);
        }

        [Test]
        public void CubeHeadingIntoAWall_StopsAtIt_TheOthersFlyOn()
        {
            const int count = 3; // one of them is checked this frame (a cube every 3 frames)
            Vector3[] position = new Vector3[count];
            Vector3[] velocity = new Vector3[count];
            float[] size = new float[count];
            for (int i = 0; i < count; i++)
            {
                position[i] = new Vector3(0f, 0f, 1f);
                velocity[i] = new Vector3(0f, 0f, SPEED);
                size[i] = SIZE;
            }

            VoxelPuffField.Apply(position, velocity, size, count, DT, true, false);

            int stopped = 0;
            for (int i = 0; i < count; i++)
            {
                if (velocity[i].z < SPEED)
                {
                    stopped++;
                    Assert.That(velocity[i].z, Is.EqualTo(0f).Within(1e-3f), "slides along the wall, not into it");
                    Assert.That(position[i].z, Is.LessThan(1.5f), "kept outside the wall");
                }
                else
                {
                    Assert.That(position[i], Is.EqualTo(new Vector3(0f, 0f, 1f)), "a cube not checked is left as it was");
                }
            }

            Assert.That(stopped, Is.EqualTo(1));
        }

        [Test]
        public void CubeHeadingAtAMovingBody_FliesOn()
        {
            _wall.AddComponent<Rigidbody>().isKinematic = true;
            Physics.SyncTransforms();
            const int count = 3;
            Vector3[] position = { new(0f, 0f, 1f), new(0f, 0f, 1f), new(0f, 0f, 1f) };
            Vector3[] velocity = { new(0f, 0f, SPEED), new(0f, 0f, SPEED), new(0f, 0f, SPEED) };
            float[] size = { SIZE, SIZE, SIZE };

            VoxelPuffField.Apply(position, velocity, size, count, DT, true, false);

            for (int i = 0; i < count; i++)
                Assert.That(velocity[i].z, Is.EqualTo(SPEED));
        }

        [Test]
        public void WithoutWallChecks_NothingIsCast()
        {
            Vector3[] position = { new(0f, 0f, 1f), new(0f, 0f, 1f), new(0f, 0f, 1f) };
            Vector3[] velocity = { new(0f, 0f, SPEED), new(0f, 0f, SPEED), new(0f, 0f, SPEED) };

            VoxelPuffField.Apply(position, velocity, null, 3, DT, false, false);

            for (int i = 0; i < 3; i++)
                Assert.That(velocity[i].z, Is.EqualTo(SPEED));
        }
    }
}
