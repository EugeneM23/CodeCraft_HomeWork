using UnityEngine;

namespace Game
{
    /// <summary>
    /// A shake laid over the camera's base pose. Turns are about the camera's own axes, in Unity's sense: x nods
    /// down, y turns right, z tilts the top to the left. Moves come in two frames:
    /// - headingOffset: x to the side and z forward along the camera's flattened heading, y up the world (the
    ///   bobbing's frame, so a camera looking down still bobs straight up and down);
    /// - localOffset: along the camera's own axes (the handheld's frame).
    /// Metres and degrees.
    /// </summary>
    public readonly struct CameraShakePose
    {
        public readonly Vector3 euler;
        public readonly Vector3 headingOffset;
        public readonly Vector3 localOffset;

        public CameraShakePose(Vector3 euler, Vector3 headingOffset, Vector3 localOffset)
        {
            this.euler = euler;
            this.headingOffset = headingOffset;
            this.localOffset = localOffset;
        }

        public static CameraShakePose operator +(CameraShakePose a, CameraShakePose b) =>
            new(a.euler + b.euler, a.headingOffset + b.headingOffset, a.localOffset + b.localOffset);
    }
}
