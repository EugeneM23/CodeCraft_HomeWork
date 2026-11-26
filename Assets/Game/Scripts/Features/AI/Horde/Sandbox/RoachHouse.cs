using System.Collections.Generic;
using Game.Voxels;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>A house full of cockroaches (HouseZombies.RoachHouses) as SandboxHouseRoaches knows it: measured once.</summary>
    public sealed class RoachHouse
    {
        public Transform Root;
        public Vector3 Middle;   // its body's middle (the searchlight knows the houses by it)
        public VoxelBody Body;
        public RoachHouseSurface Surface;
        public List<RoachHouseWindow> Windows;
    }
}
