using UnityEngine;

namespace Game
{
    /// <summary>
    /// The rules of the 3D hangar behind the menu (<see cref="HangarStage"/>): the camera's eased flight between two
    /// framings, when the mouse drags the turntable, how far a drag or the idle spin turns it, and how a tank visual
    /// sits on its mount.
    /// </summary>
    public static class HangarStageUseCase
    {
        /// <summary>Where the camera starts: the pose asked for before Start, else the hangar's or the menu's.</summary>
        public static Transform StartPose(Transform requested, bool hangar, Transform hangarPose, Transform menuPose) =>
            requested != null ? requested : hangar ? hangarPose : menuPose;

        /// <summary>Share of the flight done, 0..1; a zero move time arrives at once.</summary>
        public static float MoveProgress(float elapsed, float moveTime) =>
            moveTime > 0f ? Mathf.Clamp01(elapsed / moveTime) : 1f;

        /// <summary>Smoothstep: the camera starts and stops gently.</summary>
        public static float Ease(float t) => t * t * (3f - 2f * t);

        /// <summary>
        /// Whether the turntable is being dragged: only on the hangar screen with a mouse, from a press that is not
        /// on the UI (<paramref name="pressedOffUi"/>) until the button is let go.
        /// </summary>
        public static bool IsDragging(bool dragging, bool hangar, bool hasMouse, bool pressedOffUi, bool isPressed)
        {
            if (!hangar || !hasMouse)
                return false;
            if (pressedOffUi)
                return true;
            return isPressed && dragging;
        }

        /// <summary>Degrees a drag turns the turntable: against the mouse, so the tank follows it.</summary>
        public static float DragDegrees(float mouseDeltaX, float degreesPerPixel) => -mouseDeltaX * degreesPerPixel;

        /// <summary>Degrees the idle spin turns: none during the delay after a drag, then back to full over a second.</summary>
        public static float SpinDegrees(float sinceDrag, float resumeDelay, float spinSpeed, float deltaTime) =>
            spinSpeed * Mathf.Clamp01(sinceDrag - resumeDelay) * deltaTime;

        /// <summary>Local position that centres the renderers' bounds on the mount's axis with their bottom on its origin.</summary>
        public static Vector3 SeatOffset(Bounds bounds, bool hasRenderers) =>
            hasRenderers ? new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z) : Vector3.zero;

        /// <summary>
        /// Parents the visual to the mount with its renderers' bounds centred on the mount's axis and their
        /// bottom on the mount's origin.
        /// </summary>
        public static void Seat(Transform visual, Transform mount)
        {
            visual.SetParent(null, false);
            visual.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            bool any = false;
            Bounds bounds = default;
            foreach (MeshRenderer renderer in visual.GetComponentsInChildren<MeshRenderer>())
            {
                if (!any) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                any = true;
            }

            visual.SetParent(mount, false);
            visual.localRotation = Quaternion.identity;
            visual.localPosition = SeatOffset(bounds, any);
        }
    }
}
