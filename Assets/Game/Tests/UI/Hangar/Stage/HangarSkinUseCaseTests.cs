using System.Collections.Generic;
using Game.Voxels;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Tests
{
    /// <summary>
    /// The hangar's voxel skin built from a VoxelizedModel with its default part paths (HullVisual, its TurretVisual,
    /// kept Track?_Link* renderers). The meshes are uploaded and no longer readable: only their counts, index format
    /// and bounds are checked.
    /// </summary>
    public sealed class HangarSkinUseCaseTests
    {
        private const float VOXEL = 0.25f;
        private const int UI_LAYER = 5;

        private static readonly string[] DefaultKeep = { "HullVisual/Track?_Link*", "HullVisual/Track?_Upper" };

        private readonly List<Mesh> _meshes = new();
        private GameObject _root;
        private VoxelizedModel _model;
        private Material _material;
        private Mesh _box;

        [SetUp]
        public void SetUp()
        {
            _box = Box();
            _root = new GameObject("HangarSkinTank");
            _model = _root.AddComponent<VoxelizedModel>();
            _model.Configure(DefaultKeep, VOXEL, 0f, default, null);
            _material = new Material(Shader.Find("Hidden/Internal-Colored"));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Mesh mesh in _meshes)
                if (mesh != null)
                    Object.DestroyImmediate(mesh);
            _meshes.Clear();
            Object.DestroyImmediate(_root);
            if (_material != null)
                Object.DestroyImmediate(_material);
            Object.DestroyImmediate(_box);
        }

        /// <summary>A readable 1 m box mesh round its centre (the voxelizer reads the vertices).</summary>
        private static Mesh Box()
        {
            // Just inside ±0.5: no face lies exactly on a voxel boundary.
            const float h = 0.49f;
            var mesh = new Mesh { name = "HangarSkinTestBox" };
            mesh.vertices = new[]
            {
                new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(-h, h, -h),
                new Vector3(-h, -h, h), new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h)
            };
            mesh.triangles = new[]
            {
                0, 2, 1, 0, 3, 2, // -Z
                4, 5, 6, 4, 6, 7, // +Z
                0, 1, 5, 0, 5, 4, // -Y
                3, 7, 6, 3, 6, 2, // +Y
                0, 4, 7, 0, 7, 3, // -X
                1, 2, 6, 1, 6, 5 // +X
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A 1 m box with its own renderer, under the parent.</summary>
        private Transform Cube(string name, Transform parent, Vector3 position = default, float scale = 1f)
        {
            var cube = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            cube.GetComponent<MeshFilter>().sharedMesh = _box;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = Vector3.one * scale;
            return cube.transform;
        }

        private static Transform Empty(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Skin(Transform part) => part.Find(HangarSkinUseCase.SKIN_NAME);

        [Test]
        public void Build_OnePart_OneMeshUnderThePartWithTheMaterial()
        {
            Transform hull = Cube("HullVisual", _root.transform);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(1, _meshes.Count);
            Transform skin = Skin(hull);
            Assert.IsNotNull(skin, "the skin hangs under the part root");
            Assert.AreSame(_meshes[0], skin.GetComponent<MeshFilter>().sharedMesh);
            MeshRenderer renderer = skin.GetComponent<MeshRenderer>();
            Assert.AreSame(_material, renderer.sharedMaterial);
            Assert.AreEqual(ShadowCastingMode.On, renderer.shadowCastingMode);
            Assert.IsTrue(renderer.receiveShadows);
        }

        [Test]
        public void Build_HidesTheRenderersTheVoxelsReplace()
        {
            Transform hull = Cube("HullVisual", _root.transform);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.IsFalse(hull.GetComponent<MeshRenderer>().enabled);
            Assert.IsTrue(Skin(hull).GetComponent<MeshRenderer>().enabled);
        }

        [Test]
        public void Build_SkinStaysInThePartsSpace()
        {
            Transform hull = Cube("HullVisual", _root.transform, new Vector3(3f, 1f, -2f));

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Transform skin = Skin(hull);
            Assert.AreEqual(Vector3.zero, skin.localPosition);
            Assert.AreEqual(Quaternion.identity, skin.localRotation);
            Assert.AreEqual(Vector3.one, skin.localScale);
        }

        [Test]
        public void Build_SkinTakesThePartsLayer()
        {
            Transform hull = Cube("HullVisual", _root.transform);
            hull.gameObject.layer = UI_LAYER;

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(UI_LAYER, Skin(hull).gameObject.layer);
        }

        [Test]
        public void Build_Mesh_IsWholeQuads_AroundTheCube()
        {
            Cube("HullVisual", _root.transform);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Mesh mesh = _meshes[0];
            Assert.Greater(mesh.vertexCount, 0);
            Assert.AreEqual(0, mesh.vertexCount % 4, "four corners per face");
            Assert.AreEqual(mesh.vertexCount / 4 * 6, (int)mesh.GetIndexCount(0), "two triangles per face");
            Assert.AreEqual(IndexFormat.UInt16, mesh.indexFormat);

            // The 1 m cube, give or take a voxel on each side.
            Bounds bounds = mesh.bounds;
            for (int axis = 0; axis < 3; axis++)
            {
                Assert.AreEqual(0f, bounds.center[axis], VOXEL, $"centre on axis {axis}");
                Assert.AreEqual(1f, bounds.size[axis], 2f * VOXEL, $"size on axis {axis}");
            }
        }

        [Test]
        public void Build_TwoParts_AMeshAndASkinEach()
        {
            Transform hull = Cube("HullVisual", _root.transform);
            Transform turret = Cube("TurretVisual", hull, new Vector3(0f, 1.5f, 0f));

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(2, _meshes.Count);
            Assert.AreNotSame(_meshes[0], _meshes[1]);
            Assert.IsNotNull(Skin(hull));
            Assert.IsNotNull(Skin(turret), "the turret's skin turns with the turret");
            Assert.AreNotSame(Skin(hull).GetComponent<MeshFilter>().sharedMesh, Skin(turret).GetComponent<MeshFilter>().sharedMesh);
            Assert.IsFalse(hull.GetComponent<MeshRenderer>().enabled);
            Assert.IsFalse(turret.GetComponent<MeshRenderer>().enabled);
        }

        [Test]
        public void Build_KeptRenderer_StaysAsItIs()
        {
            Transform hull = Cube("HullVisual", _root.transform);
            Transform link = Cube("TrackL_Link1", hull, new Vector3(0f, -1f, 0f), 0.5f);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(1, _meshes.Count);
            Assert.IsTrue(link.GetComponent<MeshRenderer>().enabled);
            Assert.IsNull(Skin(link));
        }

        [Test]
        public void Build_NoParts_NoMeshes()
        {
            Cube("NotAPart", _root.transform);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(0, _meshes.Count);
            Assert.IsTrue(_root.transform.Find("NotAPart").GetComponent<MeshRenderer>().enabled);
        }

        [Test]
        public void Build_PartWithoutAMesh_IsSkipped()
        {
            Transform hull = Empty("HullVisual", _root.transform);
            hull.gameObject.AddComponent<MeshFilter>();
            MeshRenderer renderer = hull.gameObject.AddComponent<MeshRenderer>();

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(0, _meshes.Count);
            Assert.IsNull(Skin(hull));
            Assert.IsTrue(renderer.enabled);
        }

        [Test]
        public void Build_AddsToTheList_KeepsWhatIsThere()
        {
            var earlier = new Mesh { name = "Earlier" };
            _meshes.Add(earlier);
            Cube("HullVisual", _root.transform);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(2, _meshes.Count);
            Assert.AreSame(earlier, _meshes[0]);
        }

        [Test]
        public void Build_NoMaterial_SkinStillBuilt()
        {
            Transform hull = Cube("HullVisual", _root.transform);

            HangarSkinUseCase.Build(_model, null, VOXEL, _meshes);

            Assert.AreEqual(1, _meshes.Count);
            Assert.IsNull(Skin(hull).GetComponent<MeshRenderer>().sharedMaterial);
        }

        [Test]
        public void Build_ManyFaces_SwitchesTo32BitIndices()
        {
            // A 3 m box under the hull at 5 cm voxels: 60³ voxels, well over 65535 face corners.
            _model.Configure(DefaultKeep, 0.05f, 0f, default, null);
            Transform hull = Empty("HullVisual", _root.transform);
            Cube("Armour", hull, default, 3f);

            HangarSkinUseCase.Build(_model, _material, 0.05f, _meshes);

            Assert.AreEqual(1, _meshes.Count);
            Assert.Greater(_meshes[0].vertexCount, 65535);
            Assert.AreEqual(IndexFormat.UInt32, _meshes[0].indexFormat);
        }

        [Test]
        public void Build_SmallPart_Uses16BitIndices()
        {
            Cube("HullVisual", _root.transform, default, 0.5f);

            HangarSkinUseCase.Build(_model, _material, VOXEL, _meshes);

            Assert.AreEqual(1, _meshes.Count);
            Assert.LessOrEqual(_meshes[0].vertexCount, 65535);
            Assert.AreEqual(IndexFormat.UInt16, _meshes[0].indexFormat);
        }
    }
}
