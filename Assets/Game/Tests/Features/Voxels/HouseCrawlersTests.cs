using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>The cockroaches on the houses' walls this frame: looked up by id.</summary>
    public sealed class HouseCrawlersTests
    {
        [SetUp]
        public void SetUp() => HouseCrawlers.Visible.Clear();

        [TearDown]
        public void TearDown() => HouseCrawlers.Visible.Clear();

        private static HouseCrawlers.Crawler Crawler(int id, float x) => new()
        {
            Id = id,
            Position = new Vector3(x, 2f, 0f),
            House = new Vector3(x, 0f, 3f),
        };

        [Test]
        public void TryGet_FindsTheCrawlerById()
        {
            HouseCrawlers.Visible.Add(Crawler(3, 1f));
            HouseCrawlers.Visible.Add(Crawler(7, 5f));
            HouseCrawlers.Visible.Add(Crawler(9, 8f));

            Assert.IsTrue(HouseCrawlers.TryGet(7, out HouseCrawlers.Crawler found));
            Assert.AreEqual(7, found.Id);
            Assert.AreEqual(new Vector3(5f, 2f, 0f), found.Position);
            Assert.AreEqual(new Vector3(5f, 0f, 3f), found.House);
        }

        [Test]
        public void TryGet_AMissingId_IsFalse_AndGivesAnEmptyCrawler()
        {
            HouseCrawlers.Visible.Add(Crawler(3, 1f));

            Assert.IsFalse(HouseCrawlers.TryGet(4, out HouseCrawlers.Crawler found));
            Assert.AreEqual(default(HouseCrawlers.Crawler), found);
        }

        [Test]
        public void TryGet_NoCrawlersAtAll_IsFalse()
        {
            Assert.IsFalse(HouseCrawlers.TryGet(0, out _));
        }
    }
}
