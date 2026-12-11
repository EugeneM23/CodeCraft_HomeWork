using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where the character stood on a kinematic body at the end of the last step, in that body's own space, and how
    /// fast the body carried it. Default (no body) means it stands on nothing that moves.
    /// </summary>
    public readonly struct PlatformAnchor
    {
        public readonly Rigidbody body;
        public readonly Vector3 localPosition;
        public readonly Quaternion rotation;
        public readonly Vector3 velocity;

        public bool IsValid => body != null;

        public PlatformAnchor(Rigidbody body, Vector3 localPosition, Quaternion rotation, Vector3 velocity)
        {
            this.body = body;
            this.localPosition = localPosition;
            this.rotation = rotation;
            this.velocity = velocity;
        }
    }
}
