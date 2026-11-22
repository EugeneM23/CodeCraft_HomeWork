using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The cockroaches crawling on the houses' walls this frame (SandboxHouseRoaches fills it): the searchlight may pick
    /// one out and follow it while nothing more important wants the light (the user).
    /// </summary>
    public static class HouseCrawlers
    {
        public struct Crawler
        {
            public int Id;
            public Vector3 Position;
            /// <summary>The middle of the house it crawls on.</summary>
            public Vector3 House;
        }

        public static readonly List<Crawler> Visible = new();

        public static bool TryGet(int id, out Crawler crawler)
        {
            foreach (Crawler c in Visible)
                if (c.Id == id)
                {
                    crawler = c;
                    return true;
                }
            crawler = default;
            return false;
        }
    }
}
