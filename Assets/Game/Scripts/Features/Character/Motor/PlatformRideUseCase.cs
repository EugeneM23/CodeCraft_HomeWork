using UnityEngine;

namespace Game
{
    /// <summary>
    /// Riding kinematic bodies. The character keeps where it stood in the body's own space and follows the body's
    /// pose between its steps. It does not use the body's velocity, so the order in which the two tick does not matter.
    /// </summary>
    public static class PlatformRideUseCase
    {
        /// <summary>Where the character stands on the ground, if that ground is a kinematic body; otherwise none.</summary>
        public static PlatformAnchor Anchor(in GroundHit ground, bool standing, Vector3 position, Vector3 carriedVelocity)
        {
            if (!standing || ground.collider == null)
                return default;

            Rigidbody body = ground.collider.attachedRigidbody;
            if (body == null || !body.isKinematic)
                return default;

            Quaternion rotation = body.rotation;
            return new PlatformAnchor(body, Quaternion.Inverse(rotation) * (position - body.position), rotation, carriedVelocity);
        }

        /// <summary>Moves the position with the body since the anchor was taken; gives the turn about the vertical and the speed.</summary>
        public static Vector3 Carry(in PlatformAnchor anchor, Vector3 position, float dt, out Quaternion turn, out Vector3 velocity)
        {
            turn = Quaternion.identity;
            velocity = Vector3.zero;
            if (!anchor.IsValid)
                return position;

            Rigidbody body = anchor.body;
            Vector3 carried = body.position + body.rotation * anchor.localPosition;
            Quaternion delta = body.rotation * Quaternion.Inverse(anchor.rotation);
            turn = Quaternion.Euler(0f, delta.eulerAngles.y, 0f);
            if (dt > 0f)
                velocity = (carried - position) / dt;
            return carried;
        }
    }
}
