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

        private static IEntity _entity;
        private static IEvent _cannonFire;
        private static IEvent _mgFire;
        private static Transform _muzzle;
        private static Transform _mgMuzzle;
        private static Transform _root;
        private static Vector3 _point;
        private static int _frame = -1;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>When the player last fired (Time.time); long ago - never.</summary>
        public static float LastTime { get; private set; } = -100f;

        /// <summary>The last shot was the machine gun's.</summary>
        public static bool LastWasMg { get; private set; }

        /// <summary>The spot the player shot at within the last <paramref name="seconds"/>.</summary>
        public static bool TryRecent(float seconds, out Vector3 point)
        {
            Refresh();
            point = _point;
            return Time.time - LastTime <= seconds;
        }

        private static void Refresh()
        {
            if (_frame == Time.frameCount)
                return;
            _frame = Time.frameCount;

            IEntity entity = null;
            if (GameContext.TryGetInstance(out GameContext game) && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                entity = character.Value;
            if (entity == _entity)
                return;

            _cannonFire?.Unsubscribe(OnCannon);
            _mgFire?.Unsubscribe(OnMg);
            _cannonFire = _mgFire = null;
            _muzzle = _mgMuzzle = null;
            _entity = entity;
            LastTime = -100f;
            if (entity == null)
                return;
            entity.TryGetTransform(out _root);
            if (entity.TryGetWeapon(out IReactiveVariable<IEntity> cannon) && cannon.Value != null)
            {
                cannon.Value.TryGetFirePoint(out _muzzle);
                if (cannon.Value.TryGetFireEvent(out _cannonFire))
                    _cannonFire.Subscribe(OnCannon);
            }
            if (entity.TryGetSecondaryWeapon(out IReactiveVariable<IEntity> mg) && mg.Value != null)
            {
                mg.Value.TryGetFirePoint(out _mgMuzzle);
                if (mg.Value.TryGetFireEvent(out _mgFire))
                    _mgFire.Subscribe(OnMg);
            }
        }

        private static void OnCannon() => Shot(_muzzle, REACH, false);

        private static void OnMg() => Shot(_mgMuzzle, MG_REACH, true);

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
                if (_root != null && Hits[i].transform.IsChildOf(_root))
                    continue;
                if (Hits[i].distance < best)
                {
                    best = Hits[i].distance;
                    point = Hits[i].point;
                }
            }
            _point = point;
            LastTime = Time.time;
            LastWasMg = mg;
        }
    }
}
