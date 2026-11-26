using System.Collections;
using UnityEngine;

namespace Game.Voxels.Tests
{
    /// <summary>
    /// A new voxel world for a test that counts the shared debris store (VoxelWorld.Debris). In a whole run the tests before
    /// it fill the lying store to its LYING_DEFAULT cubes: new ones then overwrite old slots and eviction sinks the old ones,
    /// so LyingCount stops growing or falls while a test waits for it to grow (VoxelBodySettleTests.KeepDebris,
    /// VoxelCarcassTests.Drip - they passed alone and failed in the whole run, 2026-11-26).
    /// </summary>
    public static class FreshVoxelWorld
    {
        /// <summary>Destroys the world the tests before left (its store disposed with it); the next VoxelWorld.Instance makes a new one.</summary>
        public static IEnumerator Make()
        {
            // The last test's TearDown Destroy()s its bodies at the end of this frame: let them go under the old world.
            yield return null;
            VoxelWorld old = Object.FindAnyObjectByType<VoxelWorld>();
            if (old != null)
            {
                Debug.Log($"[FreshVoxelWorld] the old store: {old.Debris?.LyingCount} lying of {VoxelDebris.LYING_DEFAULT}, {old.Debris?.Count} flying");
                Object.Destroy(old.gameObject);
                yield return null;
            }

            NUnit.Framework.Assert.AreEqual(0, VoxelWorld.Instance.Debris.LyingCount, "a new world with an empty debris store");
        }
    }
}
