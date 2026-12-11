using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The character pushing dynamic bodies. The body's speed along the push is pulled up to the character's, with a
    /// capped force: a light crate goes along, a heavy one creeps, one too heavy for its friction stays put.
    /// </summary>
    public static class PushUseCase
    {
        private const float MIN_DIRECTION = 0.000001f;

        public static void PushAll(List<PushContact> pushes, float maxForce, float dt)
        {
            for (int i = 0; i < pushes.Count; i++)
                Push(pushes[i], maxForce, dt);
        }

        public static void Push(in PushContact contact, float maxForce, float dt)
        {
            Vector3 direction = new(contact.direction.x, 0f, contact.direction.z);
            if (direction.sqrMagnitude < MIN_DIRECTION || contact.speed <= 0f)
                return;
            direction.Normalize();

            Rigidbody body = contact.body;
            float missing = contact.speed - Vector3.Dot(body.linearVelocity, direction);
            if (missing <= 0f)
                return;

            float impulse = Mathf.Min(missing * body.mass, maxForce * dt);
            Vector3 point = new(contact.point.x, body.worldCenterOfMass.y, contact.point.z);
            body.AddForceAtPosition(direction * impulse, point, ForceMode.Impulse);
        }
    }
}
