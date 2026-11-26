using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>A foot that steps when its spot drifts off (the centipede's): <see cref="LegGaitUseCase.Step"/> moves it.</summary>
    public sealed class SteppingFoot
    {
        public Vector3 Foot;
        public Vector3 From;
        public Vector3 To;
        public Vector3 Up = Vector3.up;
        public float T;
        public bool Stepping;
        public bool Planted;
        public bool Started;
    }

    /// <summary>The numbers of a stepping-foot gait (<see cref="LegGaitUseCase.Step"/>), in the body's own units times <see cref="size"/>.</summary>
    public struct LegStride
    {
        public float stepTime;       // s a foot is in the air
        public float stepDistance;   // m (× size) a planted foot may lag before it steps
        public float stepHeight;     // m (× size), the arc
        public float spread;         // the foot's rest spot out from the middle (body-part space)
        public float height;         // m (× size), the body over the surface
        public float hipOut;         // the hip out from the middle (body-part space)
        public float kneeRise;       // m (× size) the knee is raised over the middle of hip and foot
        public float kneeOut;        // m (× size) it is pushed out
        public float size;           // the beast's scale
    }
}
