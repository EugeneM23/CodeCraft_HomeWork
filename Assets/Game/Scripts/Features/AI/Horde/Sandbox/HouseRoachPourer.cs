using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// A cockroach pouring out of a hit house (HouseRoachPourUseCase): out of an opening, down the wall, and on the
    /// ground one of the swarm.
    /// </summary>
    public sealed class HouseRoachPourer
    {
        public RoachHouse House;
        public Vector3 Inside;     // where it comes from (behind the opening)
        public Vector3 Normal;     // the wall's outward normal there
        public float U, V;         // its spot on the band once out
        public float T;
        public bool Out;           // on the wall now, running down
        public float StartAt;
        public float Size;
        public Matrix4x4 Matrix;
        public bool Shown;         // has a matrix: started and drawn
        // Through the roof: up out of the hole at RoofHole, over the roof along Ridge (heights read once) to the eave
        // over (U, V), then down the wall as the others.
        public bool Roof;
        public Vector3 RoofHole;
        public Vector3[] Ridge;
        public float RoofLength;
        public bool OnRoof;
    }
}
