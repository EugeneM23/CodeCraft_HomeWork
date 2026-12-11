using UnityEngine;

namespace Game
{
    /// <summary>The motor's state through one physics step: read from the entity, stepped, written back.</summary>
    public struct MotorState
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 velocity;
        public bool isGrounded;
        public Vector3 groundNormal;
        public float timeSinceGrounded;
        public float jumpBuffer;
        public PlatformAnchor platform;

        // What happened this step.
        public bool jumped;
        public bool landed;
        public float landingSpeed;
    }
}
