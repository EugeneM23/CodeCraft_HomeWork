using UnityEngine;

namespace Game
{
    /// <summary>
    /// The framing's smoothed inputs: how much of a sprint (0 at walk, 1 at sprint), how much of a crouch, and how
    /// far ahead of the character the camera looks; each with its spring's velocity.
    /// </summary>
    public readonly struct CameraFramingState
    {
        public readonly float sprint;
        public readonly float sprintVelocity;
        public readonly float crouch;
        public readonly float crouchVelocity;
        public readonly Vector3 lookAhead;
        public readonly Vector3 lookAheadVelocity;

        public CameraFramingState(float sprint, float sprintVelocity, float crouch, float crouchVelocity, Vector3 lookAhead,
            Vector3 lookAheadVelocity)
        {
            this.sprint = sprint;
            this.sprintVelocity = sprintVelocity;
            this.crouch = crouch;
            this.crouchVelocity = crouchVelocity;
            this.lookAhead = lookAhead;
            this.lookAheadVelocity = lookAheadVelocity;
        }
    }
}
