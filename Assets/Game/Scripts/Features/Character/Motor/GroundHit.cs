using UnityEngine;

namespace Game
{
    /// <summary>What is under the capsule: walkable or not, its surface normal, the contact and the collider.</summary>
    public struct GroundHit
    {
        public bool isGrounded;
        public Vector3 normal;
        public Vector3 point;
        public Collider collider;

        public static GroundHit None => new() { normal = Vector3.up };
    }
}
