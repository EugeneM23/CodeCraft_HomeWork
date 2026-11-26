using UnityEngine;

namespace Game
{
    /// <summary>The sandbox camera's settings (VoxelSandboxOrbit's fields), passed to <see cref="SandboxOrbitUseCase"/>.</summary>
    public struct SandboxOrbitTuning
    {
        /// <summary>Degrees the camera turns per pixel of mouse movement.</summary>
        public float TurnSpeed;
        /// <summary>Degrees mouse up tilts the camera towards the horizon.</summary>
        public float TiltAhead;
        /// <summary>Metres the camera moves back at the full tilt back.</summary>
        public float BackShift;
        /// <summary>Metres the camera rises at the full tilt back.</summary>
        public float BackRise;
        /// <summary>The camera also tilts round the tank and the view turns with it.</summary>
        public bool TurnView;
        /// <summary>Mouse up and down tilts the camera and it looks ahead.</summary>
        public bool TiltWithMouse;
        /// <summary>Metres the view's middle is ahead of the tank.</summary>
        public float LookLead;
        /// <summary>Metres the mouse can push the view's middle about; 0 — the mouse only turns it.</summary>
        public float PeekRadius;
        /// <summary>Metres of peek per degree the mouse would have turned the camera.</summary>
        public float PeekPerDegree;
        /// <summary>Degrees down at the bottom of the peek's disc.</summary>
        public float NodDown;
        /// <summary>Degrees up at the top of the peek's disc.</summary>
        public float NodUp;
        /// <summary>Metres the camera moves forward while looking ahead.</summary>
        public float LookAhead;
        /// <summary>Share further out along its offset the camera stands while looking ahead.</summary>
        public float PullBack;
        /// <summary>Degrees the view turns up while looking ahead.</summary>
        public float LookTilt;
    }

    /// <summary>Where the swing and the tilt put the rig this frame (<see cref="SandboxOrbitUseCase.ComputePose"/>).</summary>
    public struct SandboxOrbitPose
    {
        /// <summary>The swing round the vertical alone.</summary>
        public Quaternion Yaw;
        /// <summary>The camera's flat right, the tilt's axis.</summary>
        public Vector3 Right;
        /// <summary>The rig turned by the swing and the tilt.</summary>
        public Quaternion Rig;
        /// <summary>The follow's offset, before the vehicle's CameraDistance and the zoom.</summary>
        public Vector3 Offset;
    }

    /// <summary>
    /// The sandbox's tank-game camera (VoxelSandboxOrbit): the swing round the tank, the tilt back with its step
    /// back and rise, the look ahead, the peek about the tank within a disc, the nod, and the circle the camera
    /// goes round under its rig.
    /// </summary>
    public static class SandboxOrbitUseCase
    {
        /// <summary>Seconds between two middle clicks that put the camera back.</summary>
        public const float DOUBLE_CLICK = 0.3f;

        /// <summary>Mouse movement to degrees: the turn speed is per ten pixels of the input's look.</summary>
        private const float LOOK_SCALE = 10f;

        /// <summary>
        /// Where the scene's view looks, flat on the ground; else from the camera towards the tank; else
        /// <paramref name="fallback"/>. Taken once: taken from the tilted rig every frame, it turned round once the
        /// rig, already 70° down, tilted past straight down.
        /// </summary>
        public static Vector3 PickBaseFacing(Quaternion baseRotation, Vector3 baseOffset, Vector3 fallback)
        {
            Vector3 facing = baseRotation * Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f)
                facing = new Vector3(-baseOffset.x, 0f, -baseOffset.z);
            return facing.sqrMagnitude > 1e-6f ? facing.normalized : fallback;
        }

        /// <summary>Furthest the mouse may tilt the camera back: <paramref name="tiltBack"/>, or less where it would pass over the top of the tank.</summary>
        public static float LimitPitch(Vector3 baseOffset, float tiltBack)
        {
            float elevation = Mathf.Atan2(baseOffset.y, new Vector2(baseOffset.x, baseOffset.z).magnitude) * Mathf.Rad2Deg;
            return Mathf.Clamp(Mathf.Min(tiltBack, 88f - elevation), 0f, tiltBack);
        }

        /// <summary>
        /// The circle (not tilting): the camera's spot from the tank's middle, and the step ahead along the view and
        /// its right, all in the rig's frame, so turning the rig turns them round the tank. From the tank's middle,
        /// where the rig stands now: the scene's pose stays where the user put it.
        /// </summary>
        public static void FrameChild(Quaternion baseRotation, Vector3 baseOffset, Vector3 toTankMiddle, Vector3 childRest,
            Vector3 baseFacing, out Vector3 orbit, out Vector3 lead, out Vector3 right)
        {
            Quaternion toRig = Quaternion.Inverse(baseRotation);
            orbit = toRig * (baseOffset - toTankMiddle) + childRest;
            lead = toRig * baseFacing;
            right = toRig * Vector3.Cross(Vector3.up, baseFacing);
        }

        /// <summary>
        /// The mouse this frame: only a held cursor turns the camera (a free one is aiming, or off in another window).
        /// Not tilting (the user), the scene's angle stays and only the swing round the tank is the mouse's; with the
        /// peek, the mouse moves the view's middle about the tank within the disc and, pushed on past its edge
        /// sideways, turns the camera round the tank. Mouse up tilts the camera towards the horizon; mouse down, up
        /// over the tank; with the view not turning, up has nothing to do past the start.
        /// </summary>
        public static void Steer(in SandboxOrbitTuning tuning, bool held, Vector2 look, float maxPitch, ref float yaw,
            ref float pitch, ref Vector2 peek)
        {
            if (!tuning.TiltWithMouse)
                pitch = 0f;
            if (!held)
                return;

            float degrees = tuning.TurnSpeed * LOOK_SCALE;
            if (tuning.TiltWithMouse || tuning.PeekRadius <= 0f)
                yaw += look.x * tuning.TurnSpeed * LOOK_SCALE;
            else
            {
                Vector2 pushed = peek + look * (degrees * tuning.PeekPerDegree);
                if (pushed.magnitude > tuning.PeekRadius)
                {
                    Vector2 inside = pushed.normalized * tuning.PeekRadius;
                    float overX = pushed.x - inside.x;
                    yaw += overX / tuning.PeekPerDegree;
                    pushed = inside;
                }
                peek = pushed;
            }

            float lowest = tuning.TurnView ? -tuning.TiltAhead : 0f;
            if (tuning.TiltWithMouse)
                pitch = Mathf.Clamp(pitch - look.y * tuning.TurnSpeed * LOOK_SCALE, lowest, maxPitch);
        }

        /// <summary>
        /// Swing round the vertical, then tilt about the camera's own right axis: the offset and the rig turn
        /// together, so the view stays on the target. Not turning the view, the camera does not swing up round the
        /// tank either: swung up with the view kept, it looked past the tank, which slid to the bottom of the screen.
        /// Tilted back, the camera also steps back, away from the view, and up, as far as it is tilted. Looking
        /// ahead: forward along the view, flat on the ground, and a step further out.
        /// </summary>
        public static SandboxOrbitPose ComputePose(in SandboxOrbitTuning tuning, float shownYaw, float shownPitch,
            float maxPitch, float ahead, Vector3 baseFacing, Quaternion baseRotation, Vector3 baseOffset)
        {
            Quaternion yaw = Quaternion.Euler(0f, shownYaw, 0f);
            Vector3 facing = yaw * baseFacing;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            Quaternion tilt = tuning.TurnView ? Quaternion.AngleAxis(shownPitch, right) : Quaternion.identity;
            Quaternion orbit = tilt * yaw;

            float tiltedBack = maxPitch > 0f ? Mathf.Clamp01(shownPitch / maxPitch) : 0f;
            Vector3 offset = orbit * baseOffset * (1f + tuning.PullBack * ahead)
                             + facing * (tuning.LookAhead * ahead - tuning.BackShift * tiltedBack)
                             + Vector3.up * (tuning.BackRise * tiltedBack);

            return new SandboxOrbitPose { Yaw = yaw, Right = right, Rig = orbit * baseRotation, Offset = offset };
        }

        /// <summary>
        /// On a circle round the tank (the user): the camera under the rig holds the whole distance, scaled by the
        /// zoom; the view's middle is ahead of the tank by the lead plus the peek, the way the camera faces.
        /// </summary>
        public static Vector3 PlaceChild(in SandboxOrbitTuning tuning, Vector3 childOrbit, Vector3 childLead,
            Vector3 childRight, float shownZoom, Vector2 shownPeek) =>
            childOrbit * shownZoom + childLead * (tuning.LookLead + shownPeek.y) + childRight * shownPeek.x;

        /// <summary>The rig's turn with the look ahead's view turned up about its own right axis (only when the view turns).</summary>
        public static Quaternion TiltRig(in SandboxOrbitTuning tuning, in SandboxOrbitPose pose, float ahead)
        {
            float lookTilt = tuning.TurnView ? tuning.LookTilt : 0f;
            return Quaternion.AngleAxis(-lookTilt * ahead, pose.Right) * pose.Rig;
        }

        /// <summary>
        /// The peek's nod (the user): pushed towards the bottom of the screen the camera turns down to it, up to
        /// NodDown degrees at the disc's edge; towards the top, up by as much as NodUp; a gradient between, none in
        /// the middle.
        /// </summary>
        public static float ComputeNod(in SandboxOrbitTuning tuning, Vector2 shownPeek)
        {
            float t = Mathf.Clamp(shownPeek.y / tuning.PeekRadius, -1f, 1f);
            return t < 0f ? -t * tuning.NodDown : -t * tuning.NodUp;
        }

        /// <summary>
        /// From the tank's camera point (which the follow keeps the rig on) to the middle of its hull, flat; moved
        /// back along the hull by <paramref name="rearShift"/> (the user): the circle and the peek's disc go round there.
        /// </summary>
        public static Vector3 MeasureToMiddle(Vector3 cameraPoint, Vector3 middle, Vector3 bodyForward, float rearShift)
        {
            Vector3 back = bodyForward;
            back.y = 0f;
            if (back.sqrMagnitude > 1e-6f)
                middle -= back.normalized * rearShift;
            Vector3 to = middle - cameraPoint;
            to.y = 0f;
            return to;
        }

        /// <summary>The vehicle's CameraDistance the follow scales the offset by; 1 without one.</summary>
        public static float PickCameraDistance(bool found, float distance) => found && distance > 0.01f ? distance : 1f;

        #region Generic

        /// <summary>Share (0..1) to move towards a target this frame for a frame-rate independent exponential ease at <paramref name="rate"/> per second.</summary>
        public static float ComputeEase(float rate, float deltaTime) => 1f - Mathf.Exp(-rate * deltaTime);

        /// <summary>Whether a click at <paramref name="now"/> is the second of a double click after one at <paramref name="last"/>.</summary>
        public static bool IsDoubleClick(float now, float last, float window) => now - last < window;

        /// <summary>
        /// One mouse wheel step of a zoom factor: in by <paramref name="perNotch"/> for a positive wheel, out by as
        /// much for a negative one, by the sign only (the Input System gives ±1 or ±120 a notch depending on the
        /// platform and version); clamped to min..max. A wheel under 0.01 leaves it.
        /// </summary>
        public static float StepZoom(float zoom, float wheel, float perNotch, float min, float max)
        {
            if (Mathf.Abs(wheel) <= 0.01f)
                return zoom;
            return Mathf.Clamp(zoom * (wheel > 0f ? 1f - perNotch : 1f / (1f - perNotch)), min, max);
        }

        /// <summary>Point <paramref name="index"/> of <paramref name="count"/> on a flat circle round <paramref name="centre"/> at height <paramref name="y"/>.</summary>
        public static Vector3 PointOnCircle(Vector3 centre, float radius, float y, int index, int count)
        {
            float a = index * Mathf.PI * 2f / count;
            return new Vector3(centre.x + Mathf.Cos(a) * radius, y, centre.z + Mathf.Sin(a) * radius);
        }

        #endregion
    }
}
