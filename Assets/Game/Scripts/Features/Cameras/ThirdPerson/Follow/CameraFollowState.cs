using UnityEngine;

namespace Game
{
    /// <summary>The camera's look point that trails the character, and its spring's velocity.</summary>
    public readonly struct CameraFollowState
    {
        public readonly Vector3 point;
        public readonly Vector3 velocity;

        public CameraFollowState(Vector3 point, Vector3 velocity)
        {
            this.point = point;
            this.velocity = velocity;
        }
    }
}
