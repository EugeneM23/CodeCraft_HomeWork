using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>A spot on a cockroach house's roof the pour breaks out through (HouseRoachPourUseCase.RoofHoles).</summary>
    public sealed class RoachHouseRoofBreak
    {
        public Vector3 At;
        public float When;
        public int Left;           // bites left (the first opens it, more widen it as they push out)
    }
}
