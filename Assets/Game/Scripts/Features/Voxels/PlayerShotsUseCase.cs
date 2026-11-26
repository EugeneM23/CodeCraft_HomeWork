using UnityEngine;

namespace Game
{
    /// <summary>
    /// The player's last shot (<see cref="PlayerShot"/>): where a shot from a muzzle lands, recording it, and reading
    /// whether it is recent. Stateless; the shot lives in the player's context and the hits buffer in the behaviour.
    /// </summary>
    public static class PlayerShotsUseCase
    {
        /// <summary>m: the shells fall away past this (the sandbox's shell range).</summary>
        public const float REACH = 18f;

        /// <summary>m: the machine gun's reach.</summary>
        public const float MG_REACH = 30f;

        /// <summary>The level's last shot: the player's context's LastShot; null without one.</summary>
        public static PlayerShot Of(IGameContext game) =>
            game != null && game.TryGetPlayerContext(out PlayerContext player) && player != null &&
            player.TryGetLastShot(out PlayerShot shot)
                ? shot
                : null;

        /// <summary>The spot <paramref name="shot"/> went to within the last <paramref name="seconds"/> before <paramref name="now"/>.</summary>
        public static bool TryRecent(PlayerShot shot, float now, float seconds, out Vector3 point)
        {
            if (shot == null)
            {
                point = default;
                return false;
            }

            point = shot.Point;
            return now - shot.Time <= seconds;
        }

        /// <summary>
        /// Where a shot from <paramref name="muzzle"/> lands: the nearest hit along it within <paramref name="reach"/>,
        /// not on the shooter (<paramref name="root"/>), else the end of the reach. <paramref name="hits"/> is the caller's buffer.
        /// </summary>
        public static Vector3 Land(Transform muzzle, float reach, Transform root, RaycastHit[] hits)
        {
            Vector3 from = muzzle.position;
            Vector3 way = muzzle.forward;
            Vector3 point = from + way * reach;
            int n = Physics.RaycastNonAlloc(from, way, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = reach;
            for (int i = 0; i < n; i++)
            {
                if (root != null && hits[i].transform.IsChildOf(root))
                    continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    point = hits[i].point;
                }
            }

            return point;
        }

        /// <summary>The shot at <paramref name="point"/>, fired at <paramref name="time"/>.</summary>
        public static void Record(PlayerShot shot, Vector3 point, float time, bool mg)
        {
            shot.Point = point;
            shot.Time = time;
            shot.WasMg = mg;
        }

        /// <summary>No shot yet: a new tank's shots start afresh.</summary>
        public static void Forget(PlayerShot shot) => shot.Time = PlayerShot.NEVER;
    }
}
