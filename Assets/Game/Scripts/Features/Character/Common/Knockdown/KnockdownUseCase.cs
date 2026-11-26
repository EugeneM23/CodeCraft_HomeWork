using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Game
{
    /// <summary>
    /// The rules of a knockdown (<see cref="KnockdownBehaviour"/>): when a body can be knocked down, what going down
    /// does to it (stops, lets the tank's colliders pass, pins its body, plays the fall), how long it lies and how it
    /// gets up. Stateless: the behaviour keeps the graph, the lying time and the spot and passes them in.
    /// </summary>
    public static class KnockdownUseCase
    {
        /// <summary>A body can go down when it is up and has a fall to play on an Animator.</summary>
        public static bool CanKnock(bool isDown, AnimationClip fall, Animator animator) =>
            !isDown && fall != null && animator != null;

        /// <summary>It stops walking: its move direction is zeroed.</summary>
        public static void Stop(IEntity body)
        {
            if (body.TryGetMoveDirection(out IReactiveVariable<Vector3> direction))
                direction.Value = Vector3.zero;
        }

        /// <summary>Contacts between <paramref name="own"/> and the <paramref name="vehicle"/>'s colliders off (true) or back on.</summary>
        public static void IgnoreVehicle(Collider[] own, IReadOnlyList<Collider> vehicle, bool ignore)
        {
            if (own == null || vehicle == null)
                return;
            for (int i = 0; i < own.Length; i++)
                for (int k = 0; k < vehicle.Count; k++)
                    if (own[i] != null && vehicle[k] != null)
                        Physics.IgnoreCollision(own[i], vehicle[k], ignore);
        }

        /// <summary>Nothing shoves the body along: it turns kinematic, its old setting kept in <paramref name="wasKinematic"/>.</summary>
        public static void Pin(Rigidbody body, ref bool wasKinematic)
        {
            if (body == null)
                return;
            wasKinematic = body.isKinematic;
            body.isKinematic = true;
        }

        /// <summary>The body back as it was before <see cref="Pin"/>.</summary>
        public static void Unpin(Rigidbody body, bool wasKinematic)
        {
            if (body != null)
                body.isKinematic = wasKinematic;
        }

        /// <summary>The fall plays from its start over the Animator (a clip, so the controller needs no state for it).</summary>
        public static void PlayFall(Animator animator, AnimationClip fall, ref PlayableGraph graph)
        {
            StopFall(ref graph);
            AnimationClipPlayable clip = AnimationPlayableUtilities.PlayClip(animator, fall, out graph);
            clip.SetDuration(fall.length);
        }

        /// <summary>The fall's graph gone: the Animator plays its own states again.</summary>
        public static void StopFall(ref PlayableGraph graph)
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        /// <summary>Keeps the body where it went down: the tank rolls onto it, nothing pushes it out of the hull's way.</summary>
        public static void Hold(Transform body, Vector3 at)
        {
            if (body != null && body.position != at)
                body.position = at;
        }

        /// <summary>One more frame on the ground; true once it has lain <paramref name="lie"/> seconds and gets up.</summary>
        public static bool LieOn(ref float lying, float deltaTime, float lie)
        {
            lying += deltaTime;
            return lying >= lie;
        }

        /// <summary>Dead where it lies (popped, shot): it stays down, its death takes the pose from there.</summary>
        public static bool IsDead(IEntity body) => body.TryGetHealth(out Health health) && health.IsEmpty();
    }
}
