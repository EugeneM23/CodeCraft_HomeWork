using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// Where the player last fired at, with the cannon or the machine gun (the user): the ally makes up its mind to back
    /// that up, and the searchlights swing to it when there is no monster to light. Polled; it hooks itself onto the
    /// player's guns the first time.
    /// </summary>
    public static class PlayerShots
    {
        private const float REACH = 18f;     // m: the shells fall away past this (the sandbox's shell range)
        private const float MG_REACH = 30f;

        private static IEntity s_entity;
        private static IEvent s_cannonFire;
        private static IEvent s_mgFire;
        private static Transform s_muzzle;
        private static Transform s_mgMuzzle;
        private static Transform s_root;
        private static Vector3 s_point;
        private static int s_frame = -1;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>When the player last fired (Time.time); long ago - never.</summary>
        public static float LastTime { get; private set; } = -100f;

        /// <summary>The last shot was the machine gun's.</summary>
        public static bool LastWasMg { get; private set; }

        /// <summary>The spot the player shot at within the last <paramref name="seconds"/>.</summary>
        public static bool TryRecent(float seconds, out Vector3 point)
        {
            Refresh();
            point = s_point;
            return Time.time - LastTime <= seconds;
        }

        private static void Refresh()
        {
            if (s_frame == Time.frameCount)
                return;
            s_frame = Time.frameCount;

            IEntity entity = null;
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                entity = character.Value;
            if (entity == s_entity)
                return;

            s_cannonFire?.Unsubscribe(OnCannon);
            s_mgFire?.Unsubscribe(OnMg);
            s_cannonFire = s_mgFire = null;
            s_muzzle = s_mgMuzzle = null;
            s_entity = entity;
            LastTime = -100f;
            if (entity == null)
                return;
            entity.TryGetTransform(out s_root);
            if (entity.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null)
            {
                cannon.Value.TryGetFirePoint(out s_muzzle);
                if (cannon.Value.TryGetFireEvent(out s_cannonFire))
                    s_cannonFire.Subscribe(OnCannon);
            }
            if (entity.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> mg) && mg.Value != null)
            {
                mg.Value.TryGetFirePoint(out s_mgMuzzle);
                if (mg.Value.TryGetFireEvent(out s_mgFire))
                    s_mgFire.Subscribe(OnMg);
            }
        }

        private static void OnCannon() => Shot(s_muzzle, REACH, false);

        private static void OnMg() => Shot(s_mgMuzzle, MG_REACH, true);

        private static void Shot(Transform muzzle, float reach, bool mg)
        {
            if (muzzle == null)
                return;
            Vector3 from = muzzle.position;
            Vector3 way = muzzle.forward;
            Vector3 point = from + way * reach;
            int n = Physics.RaycastNonAlloc(from, way, Hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float best = reach;
            for (int i = 0; i < n; i++)
            {
                if (s_root != null && Hits[i].transform.IsChildOf(s_root))
                    continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    point = Hits[i].point;
                }
            }
            s_point = point;
            LastTime = Time.time;
            LastWasMg = mg;
        }
    }
}
