using NUnit.Framework;
using UnityEngine;

namespace Game.AIKit.Adapters.Tests
{
    /// <summary><see cref="SpiderLookUseCase"/> and <see cref="SpiderCrumbsUseCase"/>: the spider's voxel shapes and its footfalls' dust.</summary>
    public sealed class SpiderLookUseCaseTests
    {
        private static int Count(Color32[,,] grid, System.Func<Color32, bool> which)
        {
            int n = 0;
            foreach (Color32 c in grid)
                if (which(c))
                    n++;
            return n;
        }

        [Test]
        public void Ellipsoid_FillsItsInside_DullerUnderneath()
        {
            Color32[,,] grid = SpiderLookUseCase.Ellipsoid(new Vector3(0.5f, 0.3f, 0.6f), out Vector3 origin);
            Assert.AreEqual((10, 6, 12), (grid.GetLength(0), grid.GetLength(1), grid.GetLength(2)));
            Assert.That(Vector3.Distance(new Vector3(-0.5f, -0.3f, -0.6f), origin), Is.LessThan(1e-5f));
            Assert.AreEqual(SpiderLookUseCase.BLACK, grid[5, 4, 6]);
            Assert.AreEqual(SpiderLookUseCase.BLACK_DULL, grid[5, 1, 6]);
            Assert.AreEqual(0, grid[0, 0, 0].a, "the corner is outside");
        }

        [Test]
        public void Abdomen_HasRedSpots_OnTopOnly()
        {
            Color32[,,] grid = SpiderLookUseCase.Abdomen(out _);
            Assert.That(Count(grid, c => c.Equals(SpiderLookUseCase.RED)), Is.GreaterThan(13));
            int ny = grid.GetLength(1);
            for (int x = 0; x < grid.GetLength(0); x++)
            for (int z = 0; z < grid.GetLength(2); z++)
                Assert.AreNotEqual(SpiderLookUseCase.RED, grid[x, 0, z], "no spots underneath");
            Assert.That(ny, Is.GreaterThan(0));
        }

        [Test]
        public void Fang_MirroredBySide_TipInside()
        {
            Color32[,,] left = SpiderLookUseCase.Fang(-1), right = SpiderLookUseCase.Fang(1);
            Assert.AreEqual(SpiderLookUseCase.FANG_TIP, left[SpiderLookUseCase.FANG_W - 1, 2, 4]);
            Assert.AreEqual(SpiderLookUseCase.FANG_TIP, right[0, 2, 4]);
            Assert.AreEqual(Count(left, c => c.a > 0), Count(right, c => c.a > 0));
        }

        [Test]
        public void FangTurns_OpenAndShutWithinTheirAngle()
        {
            for (float t = 0f; t < 5f; t += 0.37f)
            {
                SpiderLookUseCase.FangTurns(t, out Quaternion l, out Quaternion r);
                Assert.That(Quaternion.Angle(Quaternion.identity, l), Is.LessThanOrEqualTo(SpiderLookUseCase.FANG_OPEN * 1.1f));
                Assert.That(Quaternion.Angle(Quaternion.identity, r), Is.LessThanOrEqualTo(SpiderLookUseCase.FANG_OPEN * 1.1f));
            }
        }

        [Test]
        public void Fill_SetsEveryVoxel()
        {
            var grid = new Color32[2, 2, 3];
            SpiderLookUseCase.Fill(grid, SpiderLookUseCase.RED);
            Assert.AreEqual(12, Count(grid, c => c.Equals(SpiderLookUseCase.RED)));
        }

        [Test]
        public void Crumbs_DustIsLighter_NoWorld_NoCrumbs()
        {
            Color32 dust = SpiderCrumbsUseCase.DustOf(new Color32(0, 0, 0, 255));
            Assert.That(dust.r, Is.GreaterThan(100));
            Assert.DoesNotThrow(() => SpiderCrumbsUseCase.Shed(new Vector3(4000f, 0f, 4000f), Vector3.up));
        }
    }
}
