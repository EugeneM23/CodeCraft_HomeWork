using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary>
    /// The pieces of ground the worm breaks off (<see cref="VoxelChunkUseCase"/>): their voxel counts, a slab's broken
    /// outline with its corners always chopped, a lump's ball, their colours, the shared palette entries and the open
    /// faces of a voxel mesh.
    /// </summary>
    public sealed class VoxelChunkUseCaseTests
    {
        private Random.State _random;

        [SetUp]
        public void SetUp() => _random = Random.state;

        [TearDown]
        public void TearDown() => Random.state = _random;

        // ---- Sizes ----

        [Test]
        public void SlabCells_RoundsToVoxels_TwoByOneByTwoAtLeast()
        {
            Assert.AreEqual(new Vector3Int(10, 3, 20), VoxelChunkUseCase.SlabCells(new Vector3(1f, 0.3f, 2f), 0.1f));
            Assert.AreEqual(new Vector3Int(2, 1, 2), VoxelChunkUseCase.SlabCells(new Vector3(0.01f, 0.01f, 0.01f), 0.1f));
        }

        [Test]
        public void LumpCells_RoundsToVoxels_ThreeAtLeast()
        {
            Assert.AreEqual(6, VoxelChunkUseCase.LumpCells(0.6f, 0.1f));
            Assert.AreEqual(3, VoxelChunkUseCase.LumpCells(0.05f, 0.1f));
        }

        [Test]
        public void ColumnCentre_AboutTheSlabsMiddle()
        {
            Assert.AreEqual(new Vector3(-0.5f, 0f, -1.5f), VoxelChunkUseCase.ColumnCentre(0, 0, 2, 4, 1f));
            Assert.AreEqual(new Vector3(0.5f, 0f, 1.5f), VoxelChunkUseCase.ColumnCentre(1, 3, 2, 4, 1f));
        }

        // ---- Shapes ----

        [Test]
        public void Outline_CornersChopped_MiddleWhole()
        {
            Random.InitState(3);
            for (int i = 0; i < 20; i++)
            {
                bool[,] column = VoxelChunkUseCase.Outline(12, 20);

                Assert.AreEqual(12, column.GetLength(0));
                Assert.AreEqual(20, column.GetLength(1));
                Assert.IsFalse(column[0, 0]);
                Assert.IsFalse(column[11, 0]);
                Assert.IsFalse(column[0, 19]);
                Assert.IsFalse(column[11, 19]);
                Assert.IsTrue(column[6, 10]);
            }
        }

        [Test]
        public void Outline_DrawsAsTheSlabAlwaysDid()
        {
            const int nx = 9, nz = 14;
            Random.InitState(12);
            bool[,] expected = new bool[nx, nz];
            float cut0 = Random.Range(0.1f, 0.35f), cut1 = Random.Range(0.1f, 0.35f);
            float cut2 = Random.Range(0.1f, 0.35f), cut3 = Random.Range(0.1f, 0.35f);
            for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                float u = x / (float)(nx - 1), v = z / (float)(nz - 1);
                bool corner = u + v < cut0 || (1f - u) + v < cut1 || u + (1f - v) < cut2 || (1f - u) + (1f - v) < cut3;
                bool edge = (x == 0 || z == 0 || x == nx - 1 || z == nz - 1) && Random.value < 0.35f;
                expected[x, z] = !corner && !edge;
            }
            float next = Random.value;

            Random.InitState(12);
            bool[,] column = VoxelChunkUseCase.Outline(nx, nz);

            CollectionAssert.AreEqual(expected, column);
            Assert.AreEqual(next, Random.value);
        }

        [Test]
        public void IsOpen_OutsideOrChopped()
        {
            bool[,] column = { { true, false }, { true, true } };

            Assert.IsTrue(VoxelChunkUseCase.IsOpen(column, -1, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsOpen(column, 2, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsOpen(column, 0, 2));
            Assert.IsTrue(VoxelChunkUseCase.IsOpen(column, 0, 1));
            Assert.IsFalse(VoxelChunkUseCase.IsOpen(column, 1, 1));
        }

        [Test]
        public void RollStretch_SquatAndUneven()
        {
            Random.InitState(4);
            for (int i = 0; i < 50; i++)
            {
                Vector3 s = VoxelChunkUseCase.RollStretch();

                Assert.That(s.x, Is.InRange(0.8f, 1.2f));
                Assert.That(s.y, Is.InRange(0.6f, 1f));
                Assert.That(s.z, Is.InRange(0.8f, 1.3f));
            }
        }

        [Test]
        public void IsInLump_MiddleSolid_CornersEmpty()
        {
            Random.InitState(5);
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(VoxelChunkUseCase.IsInLump(2, 2, 2, 2.5f, Vector3.one));
                Assert.IsFalse(VoxelChunkUseCase.IsInLump(0, 0, 0, 2.5f, Vector3.one));
            }
        }

        [Test]
        public void IsEmpty_SolidGrid_OutsideOrEmpty()
        {
            bool[,,] solid = new bool[2, 2, 2];
            solid[0, 0, 0] = true;

            Assert.IsFalse(VoxelChunkUseCase.IsEmpty(solid, 0, 0, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(solid, 1, 0, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(solid, -1, 0, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(solid, 0, 2, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(solid, 0, 0, 2));
        }

        [Test]
        public void IsEmpty_ColourGrid_OutsideOrClear()
        {
            Color32[,,] grid = new Color32[2, 1, 1];
            grid[0, 0, 0] = new Color32(10, 20, 30, 200); // wet, still there

            Assert.IsFalse(VoxelChunkUseCase.IsEmpty(grid, 0, 0, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(grid, 1, 0, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(grid, 0, 1, 0));
            Assert.IsTrue(VoxelChunkUseCase.IsEmpty(grid, 0, 0, -1));
        }

        // ---- Colours ----

        [Test]
        public void Darker_SeventyPercent()
        {
            Assert.AreEqual(new Color32(70, 142, 38, 255), VoxelChunkUseCase.Darker(new Color32(101, 203, 55, 10)));
        }

        [Test]
        public void Vary_AShadeOff_NeverOverWhite()
        {
            Random.InitState(6);
            for (int i = 0; i < 50; i++)
            {
                Color32 c = VoxelChunkUseCase.Vary(new Color32(100, 250, 0, 7));

                Assert.That((int)c.r, Is.InRange(84, 110));
                Assert.That((int)c.g, Is.InRange(212, 255));
                Assert.AreEqual(0, c.b);
                Assert.AreEqual(255, c.a);
            }
        }

        [Test]
        public void LumpColour_TurfOnlyOnTop()
        {
            Color32 top = new(20, 200, 20, 255), soil = new(120, 80, 40, 255);
            Random.InitState(7);
            int turf = 0;
            for (int i = 0; i < 200; i++)
            {
                Assert.AreNotEqual(top, VoxelChunkUseCase.LumpColour(0, 6, top, soil), "no turf low down");
                if (VoxelChunkUseCase.LumpColour(5, 6, top, soil).g == 200)
                    turf++;
            }

            Assert.That(turf, Is.InRange(60, 140), "about half the top voxels");
        }

        [Test]
        public void PaletteEntry_ShadesApartShare_NewOnesFollow_FullGivesTheFirst()
        {
            var palette = new NativeArray<Color32>(256, Allocator.Temp);
            var index = new Dictionary<int, byte>();
            try
            {
                Color32 a = new(100, 100, 100, 255), b = new(240, 10, 10, 255);

                Assert.AreEqual(1, VoxelChunkUseCase.PaletteEntry(palette, index, a));
                Assert.AreEqual(1, VoxelChunkUseCase.PaletteEntry(palette, index, new Color32(101, 102, 103, 255)));
                Assert.AreEqual(2, VoxelChunkUseCase.PaletteEntry(palette, index, b));
                Assert.AreEqual(a, palette[1]);
                Assert.AreEqual(b, palette[2]);

                for (int i = 0; i < 300; i++)
                    VoxelChunkUseCase.PaletteEntry(palette, index, new Color32((byte)(i * 4 % 256), (byte)(i / 64 * 4), 0, 255));
                Assert.AreEqual(255, index.Count);
                Assert.AreEqual(1, VoxelChunkUseCase.PaletteEntry(palette, index, new Color32(0, 252, 252, 255)));
            }
            finally
            {
                palette.Dispose();
            }
        }

        // ---- The mesh ----

        [Test]
        public void AddCube_AllOpen_SixFaces_TopInItsOwnColour()
        {
            var mesh = new VoxelMeshBuffers();
            Color32 c = new(10, 200, 10, 255), side = new(90, 60, 30, 255);

            VoxelChunkUseCase.AddCube(mesh, Vector3.zero, 0.5f, c, true, true, true, true, true, true, side);

            Assert.AreEqual(24, mesh.Vertices.Count);
            Assert.AreEqual(24, mesh.Normals.Count);
            Assert.AreEqual(24, mesh.Colors.Count);
            Assert.AreEqual(36, mesh.Triangles.Count);
            Assert.AreEqual(Vector3.up, mesh.Normals[0]);
            Assert.AreEqual(c, mesh.Colors[0]);
            Assert.AreEqual(side, mesh.Colors[4]);
            foreach (Vector3 v in mesh.Vertices)
            {
                Assert.That(v.x, Is.EqualTo(0f).Or.EqualTo(0.5f));
                Assert.That(v.y, Is.EqualTo(0f).Or.EqualTo(0.5f));
                Assert.That(v.z, Is.EqualTo(0f).Or.EqualTo(0.5f));
            }
        }

        [Test]
        public void AddCube_NoneOpen_Nothing_OneOpen_OneQuad()
        {
            var mesh = new VoxelMeshBuffers();
            Color32 c = new(10, 200, 10, 255);

            VoxelChunkUseCase.AddCube(mesh, Vector3.zero, 1f, c, false, false, false, false, false, false, c);
            Assert.AreEqual(0, mesh.Vertices.Count);

            VoxelChunkUseCase.AddCube(mesh, Vector3.one, 1f, c, false, false, false, false, false, true, c);
            Assert.AreEqual(4, mesh.Vertices.Count);
            Assert.AreEqual(Vector3.forward, mesh.Normals[3]);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 0, 2, 3 }, mesh.Triangles);
            foreach (Vector3 v in mesh.Vertices)
                Assert.AreEqual(2f, v.z, "the front face");
        }
    }
}
