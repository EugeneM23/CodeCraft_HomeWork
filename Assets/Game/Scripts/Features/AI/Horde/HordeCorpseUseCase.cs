using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// Rules of the horde's corpses (<see cref="HordeCorpseView"/> draws them): which deaths leave a whole body, how deep a
    /// body sinks, when and where the moving tank's tracks run the bodies over. Allocates nothing.
    /// </summary>
    public static class HordeCorpseUseCase
    {
        /// <summary>The tracks run corpses over above this tank speed (m/s), in a band this high (m) round the hull's bottom.</summary>
        public const float SQUASH_SPEED = 0.4f;
        public const float SQUASH_BAND = 0.9f;

        /// <summary>A corpse this close (m) outside the band still goes under the tracks.</summary>
        public const float SQUASH_MARGIN = 0.4f;

        /// <summary>
        /// A death leaves a whole corpse unless the hull popped it (<see cref="HordeDeathCause.Crushed"/>: blood from under
        /// the tracks, no body) or a shell tore the body apart and its chunks fly instead. With the chunks off
        /// (<paramref name="tornChunks"/>, VoxelSpray.TornChunks) a torn body leaves its corpse too, or nothing of it would
        /// be left (the user, 2026-11-25: «оставь труп зомби после смерти»).
        /// </summary>
        public static bool LeavesCorpse(bool torn, HordeDeathCause cause, bool tornChunks) =>
            cause != HordeDeathCause.Crushed && (!torn || !tornChunks);

        /// <summary>How deep (m) a corpse of a kind drawn at <paramref name="scale"/> sinks, the art's model at <paramref name="bodyScale"/>.</summary>
        public static float SinkDepth(float scale, float bodyScale) => 1.2f * scale * bodyScale;

        /// <summary>
        /// Corpses under the moving tank's hull burst from under its tracks: false while there is no tank with a body or it
        /// is slower than <see cref="SQUASH_SPEED"/>; otherwise <paramref name="squash"/> is the band round the hull's bottom.
        /// </summary>
        public static bool TryGetSquash(in HordeTankHull hull, out HordeSquash squash)
        {
            squash = default;
            if (hull.Root == null || hull.Body == null)
                return false;
            Vector3 velocity = hull.Body.linearVelocity;
            if (velocity.sqrMagnitude < SQUASH_SPEED * SQUASH_SPEED)
                return false;

            Quaternion rotation = hull.Root.rotation;
            Vector3 centre = hull.Root.TransformPoint(hull.Center);
            Vector3 bottom = centre - rotation * new Vector3(0f, hull.Half.y, 0f);
            var band = new float3(hull.Half.x, SQUASH_BAND, hull.Half.z + 0.3f);
            Vector3 right = rotation * Vector3.right;
            squash = new HordeSquash(centre, bottom, rotation, band, right, velocity);
            return true;
        }
    }
}
