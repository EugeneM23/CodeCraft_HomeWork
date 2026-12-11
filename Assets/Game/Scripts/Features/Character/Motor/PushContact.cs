using UnityEngine;

namespace Game
{
    /// <summary>A dynamic body the capsule ran into this step: where, which way and how fast it was going into it.</summary>
    public readonly struct PushContact
    {
        public readonly Rigidbody body;
        public readonly Vector3 point;
        public readonly Vector3 direction;
        public readonly float speed;

        public PushContact(Rigidbody body, Vector3 point, Vector3 direction, float speed)
        {
            this.body = body;
            this.point = point;
            this.direction = direction;
            this.speed = speed;
        }
    }
}
