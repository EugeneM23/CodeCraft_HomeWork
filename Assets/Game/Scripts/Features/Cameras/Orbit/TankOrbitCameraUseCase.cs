using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the third-person tank camera (TankOrbitCamera): the start pose read off the scene camera, the wheel's
    /// zoom and the mouse's swing within limits, where the orbit's centre is, what pulls the camera in, what the reticle
    /// and the barrel are on, and how the gun is laid. Stateless: the camera keeps its angles and passes them in, and the
    /// raycast buffer is its own.
    /// </summary>
    public static class TankOrbitCameraUseCase
    {
        /// <summary>The camera's pose against the tank, read once off the scene camera.</summary>
        public struct StartPose
        {
            public float Distance;
            public float Pitch;
            public float Yaw;                // against the tank's heading
            public Quaternion Framing;       // the camera's turn off looking straight at the centre
        }

        /// <summary>The heading (degrees about up) a direction looks along.</summary>
        public static float Heading(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>
        /// The scene camera's pose: its distance, angle and side from the orbit's centre, and how it frames that centre.
        /// </summary>
        public static StartPose ReadPose(Vector3 eye, Quaternion eyeRotation, Vector3 pivot, Vector3 tankForward)
        {
            Vector3 offset = eye - pivot;
            float distance = Mathf.Max(offset.magnitude, 1f);
            float pitch = Mathf.Asin(Mathf.Clamp(offset.y / distance, -1f, 1f)) * Mathf.Rad2Deg;
            float lookYaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            Quaternion straight = Quaternion.Euler(pitch, lookYaw, 0f);
            return new StartPose
            {
                Distance = distance, Pitch = pitch, Yaw = Mathf.DeltaAngle(Heading(tankForward), lookYaw),
                Framing = Quaternion.Inverse(straight) * eyeRotation
            };
        }

        /// <summary>
        /// One wheel's turn: by its sign only (the Input System gives ±1 or ±120 a notch), a share of the distance in or
        /// out; a scene camera set nearer than the limit still zooms in, to 60 % of its distance.
        /// </summary>
        public static float Zoom(float distance, float wheel, float zoomPerNotch, float minDistance, float maxDistance,
            float startDistance)
        {
            if (Mathf.Abs(wheel) <= 0.01f)
                return distance;
            return Mathf.Clamp(distance * (wheel > 0f ? 1f - zoomPerNotch : 1f / (1f - zoomPerNotch)),
                Mathf.Min(minDistance, startDistance * 0.6f), Mathf.Max(maxDistance, startDistance));
        }

        /// <summary>The mouse swings the camera: yaw freely, pitch within its limits.</summary>
        public static void Swing(ref float yaw, ref float pitch, Vector2 delta, float sensitivity, float minPitch, float maxPitch)
        {
            yaw += delta.x * sensitivity;
            pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
        }

        /// <summary>
        /// The turret's middle the camera orbits: it turns with the hull's heading but not its rocking, which would shake
        /// the view.
        /// </summary>
        public static Vector3 OrbitCentre(Vector3 bodyPosition, Vector3 bodyForward, Vector3 pivotLocal, Vector3 lossyScale)
        {
            Vector3 flatForward = bodyForward;
            flatForward.y = 0f;
            Quaternion heading = flatForward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flatForward) : Quaternion.identity;
            return bodyPosition + heading * Vector3.Scale(pivotLocal, lossyScale);
        }

        /// <summary>
        /// How near walls and ground pull the camera in along its cast (the tank's own colliders and loose bodies do not).
        /// </summary>
        public static float PullIn(RaycastHit[] hits, int count, Transform body, float distance)
        {
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.transform.IsChildOf(body) || (hit.rigidbody != null && !hit.rigidbody.isKinematic))
                    continue;
                if (hit.distance > 0.01f && hit.distance < distance)
                    distance = hit.distance;
            }

            return distance;
        }

        /// <summary>Where the camera sits: back from the centre, a metre at least.</summary>
        public static Vector3 CameraPosition(Vector3 centre, Vector3 back, float distance) => centre + back * Mathf.Max(distance, 1f);

        /// <summary>
        /// The first thing a ray hits past the tank, nearer than <paramref name="far"/>; <paramref name="point"/> stays as
        /// given when nothing is. Loose debris is skipped when <paramref name="skipDebris"/> (the barrel's line).
        /// </summary>
        public static void FirstHit(RaycastHit[] hits, int count, Transform body, float far, bool skipDebris, ref Vector3 point)
        {
            float best = far;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.transform.IsChildOf(body) || hit.distance >= best)
                    continue;
                if (skipDebris && hit.rigidbody != null && !hit.rigidbody.isKinematic &&
                    hit.rigidbody.GetComponentInParent<TankInstaller>() == null)
                    continue;
                best = hit.distance;
                point = hit.point;
            }
        }

        /// <summary>The turret's aim toward a point, or false when the point is on the pivot.</summary>
        public static bool TryAimAt(Vector3 point, Vector3 pivot, out Vector3 direction)
        {
            Vector3 to = point - pivot;
            direction = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero;
            return to.sqrMagnitude > 0.01f;
        }

        /// <summary>
        /// The gun's wanted laying (degrees up) onto a point given in the turret pivot's frame, within its limits: the
        /// pivot only yaws, level with the world, so the angle up is the laying whatever the hull does.
        /// </summary>
        public static float WantedElevation(Vector3 local, float depression, float elevation)
        {
            float wanted = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            return Mathf.Clamp(wanted, -depression, elevation);
        }

        /// <summary>The gun laid toward the wanted angle at its own speed.</summary>
        public static float Lay(float elevation, float wanted, float speed, float deltaTime) =>
            Mathf.MoveTowards(elevation, wanted, speed * deltaTime);

        /// <summary>
        /// On target: the barrel's line passes within <paramref name="angle"/> degrees of the camera's point across, and
        /// is laid as near as its limits let it.
        /// </summary>
        public static bool OnTarget(Vector3 along, Vector3 want, float elevation, float wanted, float angle) =>
            Vector3.Angle(new Vector3(along.x, 0f, along.z), new Vector3(want.x, 0f, want.z)) < angle
            && Mathf.Abs(elevation - wanted) < angle;
    }
}
