using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Voxels.Tests
{
    /// <summary>
    /// The rubble bodies (VoxelRubble): made when a standing building gets its strength, filled with chunks and box
    /// colliders over a few frames and put away; a building's piece breaking off takes one of as many chunks instead of
    /// making a new GameObject, and wears the building's material and the piece layer.
    /// </summary>
    public sealed class VoxelRubbleTests
    {
        private const int MAX_FRAMES = 240;

        private readonly List<GameObject> _spawned = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            VoxelRubble.Clear();
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            VoxelRubble.Clear();
            foreach (GameObject go in _spawned)
                if (go != null)
                    Object.Destroy(go);
            _spawned.Clear();
        }

        [UnityTest]
        public IEnumerator AStandingBuilding_FillsThePool_WithSwitchedOffBodiesThatHaveBoxes()
        {
            Spawn("Building", new int3(8, 40, 8), VoxelAnchor.Ground, strength: true);
            Assert.IsTrue(VoxelRubble.IsPreparedFor(_spawned[0].scene));
            Assert.IsNotNull(VoxelBody.RubbleFactory);

            yield return WaitLoaded();

            Assert.AreEqual(16, VoxelRubble.FreeCount(1));
            Assert.AreEqual(4, VoxelRubble.FreeCount(2));
            VoxelBody body = VoxelBody.RubbleFactory(1);
            Assert.IsNotNull(body);
            _spawned.Add(body.gameObject);
            Assert.IsFalse(body.gameObject.activeSelf, "put away switched off");
            Assert.IsTrue(body.IsRecycled);
            Assert.AreEqual("VoxelPiece", body.gameObject.name);
            Assert.That(body.GetComponentsInChildren<BoxCollider>(true).Length, Is.GreaterThanOrEqualTo(8),
                "its chunk has its box colliders already");
            Assert.IsNotNull(body.GetComponent<Rigidbody>());
            Assert.AreEqual(15, VoxelRubble.FreeCount(1));
        }

        [UnityTest]
        public IEnumerator NoFreeBodyOfThatManyChunks_GivesNone()
        {
            Spawn("Building", new int3(8, 40, 8), VoxelAnchor.Ground, strength: true);
            yield return WaitLoaded();

            Assert.IsNull(VoxelBody.RubbleFactory(40), "no pooled body has 40 chunks: the piece makes its own");
        }

        [UnityTest]
        public IEnumerator PieceOfABuilding_TakesAPooledBody_InTheBuildingsMaterial()
        {
            var brick = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "TestBrick" };
            VoxelBody pillar = Spawn("Pillar", new int3(6, 60, 6), VoxelAnchor.Ground, strength: true, brick);
            yield return WaitLoaded();
            int freeBefore = Enumerable.Range(1, 5).Sum(VoxelRubble.FreeCount);
            HashSet<VoxelBody> pooled = new(Resources.FindObjectsOfTypeAll<VoxelBody>().Where(b => b.name == VoxelRubble.POOLED_NAME));

            // The pillar cut through low down (a building takes a smaller bite: a few blasts round it): everything above
            // is a piece of over a thousand voxels.
            Bounds bounds = pillar.WorldBounds;
            Vector3 cut = new(bounds.center.x, bounds.min.y + 1f, bounds.center.z);
            VoxelBody piece = null;
            for (int i = 0; i < 20 && piece == null; i++)
            {
                if (i < 4)
                    VoxelDamage.Blast(cut + Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(0.3f, 0f, 0f), 1f, 0f);
                yield return null;
                piece = Object.FindObjectsByType<VoxelBody>(FindObjectsSortMode.None)
                    .FirstOrDefault(b => b != pillar && b.name == "VoxelPiece");
            }

            Assert.IsNotNull(piece, "the top came off as a body; pillar left " + pillar.SolidCount);
            _spawned.Add(piece.gameObject);
            Assert.IsTrue(pooled.Contains(piece), "the piece is one of the pooled bodies");
            Assert.That(Enumerable.Range(1, 5).Sum(VoxelRubble.FreeCount), Is.LessThan(freeBefore));
            Assert.AreEqual(VoxelWorld.PieceLayer, piece.gameObject.layer);
            MeshRenderer[] renderers = piece.GetComponentsInChildren<MeshRenderer>();
            Assert.That(renderers.Length, Is.GreaterThan(0));
            Assert.That(renderers.All(r => r.gameObject.layer == VoxelWorld.PieceLayer), "its chunks on the piece layer");
            Assert.That(renderers.All(r => r.sharedMaterial == brick), "its chunks in the building's material");
            Assert.That(piece.GetComponentsInChildren<BoxCollider>().Any(b => b.enabled));
            Assert.IsTrue(piece.HasStrength, "a building's piece carries its strength");
            // Where the pillar's top was, not where the pooled body was filled (y -1100): its Rigidbody moved with it.
            Assert.That(piece.GetComponent<Rigidbody>().position.y, Is.GreaterThan(-5f));
            Assert.That(piece.WorldBounds.center.y, Is.GreaterThan(1f));
        }

        private IEnumerator WaitLoaded()
        {
            for (int i = 0; i < MAX_FRAMES && !VoxelRubble.Loaded; i++)
                yield return null;
            Assert.IsTrue(VoxelRubble.Loaded, "the pool filled; " + VoxelRubble.Describe());
        }

        private VoxelBody Spawn(string name, int3 size, VoxelAnchor anchor, bool strength, Material material = null)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            var voxels = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            for (int i = 0; i < voxels.Length; i++)
                voxels[i] = 1;
            var palette = new NativeArray<Color32>(256, Allocator.Persistent);
            palette[1] = new Color32(150, 60, 40, 255);
            VoxelBodySettings settings = VoxelBodySettings.Default(0.1f);
            settings.Anchor = anchor;
            settings.Colliders = true;
            settings.Material = material;
            VoxelBody body = go.AddComponent<VoxelBody>();
            body.Init(size, voxels, palette, settings);
            if (strength)
            {
                var values = new NativeArray<float3>(256, Allocator.Persistent);
                for (int i = 0; i < values.Length; i++)
                    values[i] = new float3(100000f, 100000f, 4f); // it stands: only the blast takes it apart
                body.SetStrength(values);
            }

            return body;
        }
    }
}
