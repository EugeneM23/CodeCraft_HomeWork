using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Voxels.Tests
{
    /// <summary>
    /// Mud stuck on a body (VoxelBody.Deposit) is drawn, but the body's box colliders stay as they were: speckled mud on a
    /// smooth plate broke a tank skin's chunk of 5 boxes into 76 (dozens of AddComponent in one frame).
    /// </summary>
    public sealed class VoxelDepositCollidersTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
                Object.Destroy(_go);
        }

        [UnityTest]
        public IEnumerator Mud_IsDrawn_TheBoxesAreKept()
        {
            var size = new int3(16, 8, 16);
            var voxels = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            // A plate in the lower half of the grid: room above it for mud.
            for (int z = 0; z < size.z; z++)
            for (int y = 0; y < size.y / 2; y++)
            for (int x = 0; x < size.x; x++)
                voxels[x + size.x * (y + size.y * z)] = 1;
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            palette[1] = new Color32(90, 100, 110, 255);
            _go = new GameObject("Plate");
            VoxelBodySettings settings = VoxelBodySettings.Default(0.1f);
            settings.Colliders = true;
            VoxelBody body = _go.AddComponent<VoxelBody>();
            body.Init(size, voxels, palette, settings);
            yield return null;

            BoxCollider[] before = body.GetComponentsInChildren<BoxCollider>(true);
            Vector3[] centers = before.Where(b => b.enabled).Select(b => b.center).ToArray();
            Mesh mesh = body.GetComponentInChildren<MeshFilter>().sharedMesh;
            int vertices = mesh.vertexCount;

            // On the top face: mud piles up over it in speckles.
            Vector3 top = body.transform.TransformPoint(new Vector3(0.8f, 0.45f, 0.8f));
            int added = body.Deposit(top, 0.5f, new Color32(70, 55, 40, 255), 0.6f);
            yield return null;

            Assert.That(added, Is.GreaterThan(0), "mud went on");
            Assert.That(mesh.vertexCount, Is.Not.EqualTo(vertices), "the mud is drawn");
            BoxCollider[] after = body.GetComponentsInChildren<BoxCollider>(true);
            Assert.AreEqual(before.Length, after.Length, "no box collider made for the mud");
            CollectionAssert.AreEquivalent(centers, after.Where(b => b.enabled).Select(b => b.center).ToArray(),
                "the plate's boxes as they were");
        }
    }
}
