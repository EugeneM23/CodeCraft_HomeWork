using Game.Voxels;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace Game.Tests
{
    /// <summary>The picket fence's voxel layout as pure functions: size, ground steps, posts, rails and pickets.</summary>
    public sealed class ArenaFenceUseCaseTests
    {
        private const int EMPTY = -1;

        [Test]
        public void VoxelLength_TenthsOfAMetre_AtLeastFour()
        {
            Assert.AreEqual(20, ArenaFenceUseCase.VoxelLength(2f));
            Assert.AreEqual(18, ArenaFenceUseCase.VoxelLength(1.84f));
            Assert.AreEqual(4, ArenaFenceUseCase.VoxelLength(0.1f));
        }

        [Test]
        public void FollowGround_ColumnsLiftedOverTheLowestGround()
        {
            var lift = new int[10];
            int maxLift = ArenaFenceUseCase.FollowGround(d => d < 0.5f ? 1f : 1.3f, lift, out float minGround);
            Assert.AreEqual(1f, minGround);
            Assert.AreEqual(3, maxLift);
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 3, 3, 3, 3, 3 }, lift);
        }

        [Test]
        public void BaseY_PostsSunkHalfAVoxel()
        {
            Assert.AreEqual(0.95f, ArenaFenceUseCase.BaseY(1f), 1e-6f);
        }

        [Test]
        public void GridSize_RunAlongXOrZ()
        {
            Assert.AreEqual(new int3(20, 13, ArenaFenceUseCase.DEPTH), ArenaFenceUseCase.GridSize(20, 13, false));
            Assert.AreEqual(new int3(ArenaFenceUseCase.DEPTH, 13, 20), ArenaFenceUseCase.GridSize(20, 13, true));
        }

        [Test]
        public void Origin_CentredAcrossTheRun()
        {
            float half = ArenaFenceUseCase.DEPTH * 0.5f * ArenaFenceUseCase.VOXEL_SIZE;
            float3 alongX = ArenaFenceUseCase.Origin(false);
            float3 alongZ = ArenaFenceUseCase.Origin(true);
            Assert.AreEqual(-half, alongX.z, 1e-6f);
            Assert.AreEqual(0f, alongX.x);
            Assert.AreEqual(-half, alongZ.x, 1e-6f);
            Assert.AreEqual(0f, alongZ.z);
        }

        [Test]
        public void Fill_PostsAtTheEnds_RailsBetween_PicketsOnOddColumns()
        {
            const int length = 40;
            var lift = new int[length];
            int3 size = ArenaFenceUseCase.GridSize(length, ArenaFenceUseCase.HEIGHT, false);
            var voxels = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            try
            {
                ArenaFenceUseCase.Fill(voxels, size, lift, false, 5u);

                // Posts at both ends, from the anchor layer up, behind the pickets.
                foreach (int u in new[] { 0, 1, length - 2, length - 1 })
                {
                    for (int y = 0; y < ArenaFenceUseCase.HEIGHT; y++)
                    {
                        Assert.AreEqual(ArenaFenceUseCase.POST, Material(voxels, size, u, y, ArenaFenceUseCase.RAIL_W), $"post at u {u}, y {y}");
                        Assert.AreEqual(ArenaFenceUseCase.POST, Material(voxels, size, u, y, 2), $"post at u {u}, y {y}");
                    }

                    Assert.AreEqual(EMPTY, Material(voxels, size, u, 5, ArenaFenceUseCase.PICKET_W), "nothing in front of a post");
                }

                int pickets = 0;
                for (int u = 2; u < length - 2; u++)
                {
                    if (Material(voxels, size, u, 0, ArenaFenceUseCase.RAIL_W) == ArenaFenceUseCase.POST)
                        continue; // a post between
                    foreach (int y in new[] { 3, 4, 9, 10 })
                        Assert.AreEqual(ArenaFenceUseCase.RAIL, Material(voxels, size, u, y, ArenaFenceUseCase.RAIL_W), $"rail at u {u}, y {y}");
                    Assert.AreEqual(EMPTY, Material(voxels, size, u, 6, ArenaFenceUseCase.RAIL_W), $"between the rails at u {u}");

                    int picket = Material(voxels, size, u, ArenaFenceUseCase.PICKET_BOTTOM, ArenaFenceUseCase.PICKET_W);
                    if ((u & 1) == 0)
                        Assert.AreEqual(EMPTY, picket, $"a gap at even u {u}");
                    else if (picket == ArenaFenceUseCase.PICKET)
                        pickets++;
                    Assert.AreEqual(EMPTY, Material(voxels, size, u, 0, ArenaFenceUseCase.PICKET_W), "pickets stand over the ground");
                }

                Assert.Greater(pickets, 8, "most of the 17 odd columns have a picket");
            }
            finally
            {
                voxels.Dispose();
            }
        }

        [Test]
        public void Fill_OnAStep_TheRailSpansBothHeights_AndSameSeedSameFence()
        {
            const int length = 40;
            var lift = new int[length];
            for (int u = 11; u < length; u++)
                lift[u] = 2;
            int3 size = ArenaFenceUseCase.GridSize(length, ArenaFenceUseCase.HEIGHT + 2, true);
            var a = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            var b = new NativeArray<byte>(size.x * size.y * size.z, Allocator.Persistent);
            try
            {
                ArenaFenceUseCase.Fill(a, size, lift, true, 9u);
                ArenaFenceUseCase.Fill(b, size, lift, true, 9u);
                CollectionAssert.AreEqual(a.ToArray(), b.ToArray(), "same seed, same fence");

                // Column 10 (posts stand at 0-1, 19-20, 38-39) is on the low side next to a lifted one: its rails
                // reach up to the lifted rails, so the two share a face.
                for (int y = 3; y < 3 + 2 + 2; y++)
                    Assert.AreEqual(ArenaFenceUseCase.RAIL, Material(a, size, 10, y, ArenaFenceUseCase.RAIL_W, true), $"low rail at y {y}");
                for (int y = 9; y < 9 + 2 + 2; y++)
                    Assert.AreEqual(ArenaFenceUseCase.RAIL, Material(a, size, 10, y, ArenaFenceUseCase.RAIL_W, true), $"high rail at y {y}");
                Assert.AreEqual(ArenaFenceUseCase.POST, Material(a, size, 20, 14, ArenaFenceUseCase.RAIL_W, true), "a lifted post is taller");
            }
            finally
            {
                a.Dispose();
                b.Dispose();
            }
        }

        [Test]
        public void Hash_SameCellSameValue_NeighboursDiffer()
        {
            Assert.AreEqual(ArenaFenceUseCase.Hash(7u, 1, 2, 3), ArenaFenceUseCase.Hash(7u, 1, 2, 3));
            Assert.AreNotEqual(ArenaFenceUseCase.Hash(7u, 1, 2, 3), ArenaFenceUseCase.Hash(7u, 1, 2, 4));
            Assert.AreNotEqual(ArenaFenceUseCase.Hash(7u, 1, 2, 3), ArenaFenceUseCase.Hash(8u, 1, 2, 3));
        }

        /// <summary>The material at run u, height y, depth w; <see cref="EMPTY"/> for air.</summary>
        private static int Material(NativeArray<byte> voxels, int3 size, int u, int y, int w, bool alongZ = false)
        {
            int x = alongZ ? w : u;
            int z = alongZ ? u : w;
            byte v = voxels[x + size.x * (y + size.y * z)];
            return v == 0 ? EMPTY : (v - 1) / MeshVoxelizer.VARIANTS;
        }
    }
}
