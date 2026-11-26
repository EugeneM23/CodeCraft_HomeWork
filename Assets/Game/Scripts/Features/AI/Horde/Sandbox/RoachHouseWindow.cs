using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>A window of a cockroach house: its glass gathered into one (RoachHouseUseCase.FindWindows).</summary>
    public sealed class RoachHouseWindow
    {
        public Vector3 Glass;    // the middle of its glass
        public Vector3 Out;      // the way out of the house through it
        public Vector2 Spot;     // its (u, v) on the band
    }
}
