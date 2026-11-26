using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>A cockroach crawling about the outside of its house (HouseRoachCrawlUseCase moves it, HouseRoachesView draws it).</summary>
    public sealed class HouseRoachRunner
    {
        public RoachHouse House;
        public HouseRoachDoing Doing;
        public float U, V;
        public float TU, TV;
        public int Window = -1;   // the window it heads for, is in, or comes out of
        public float T;
        public float Speed;
        public float WaitUntil;
        public float Phase;
        public bool Scared;
        public bool Hidden;
        public float Size = 1f;   // each bigger or smaller (HouseRoachCrawlUseCase.SIZE_RANGE)
        public int Id;
        public float Depth;      // how far in (+) or out (-) of the band the real wall is under it, eased
        public float DeepFor;    // s the wall has read suddenly deeper than Depth (HouseRoachCrawlUseCase.EaseDepth)
        public Vector3 Face = Vector3.up;
        public Matrix4x4 Matrix;
        public float Velocity;   // m/s now (it speeds up to Speed, stops dead)
        public bool Resume;      // the stop is a freeze mid-dash: on to the same spot after it
        public float Look;       // deg the head is turned from Face while it stands
        public float LookAt;     // when the head jerks again
        public float AimUntil;   // turning to the new way before it runs
        public bool Posed;       // has a drawn pose to ease from
        public Vector3 Pos;      // the drawn place and turn, eased after the worked-out ones
        public Quaternion Rot;
    }
}
