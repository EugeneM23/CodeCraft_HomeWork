using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The player is under attack (the user): their tank lost health in the last few seconds. The sandbox's eerie sounds
    /// (the whispers from the houses, the crows) keep quiet meanwhile. Polled; it watches the player's health itself.
    /// </summary>
    public static class SandboxAlarm
    {
        private const float HOLD = 6f;      // s after the last hit it still counts as a fight

        private static IEntity _entity;
        private static Health _health;
        private static int _last;
        private static float _until;
        private static int _frame = -1;

        public static bool Attacked
        {
            get
            {
                Refresh();
                return Time.time < _until;
            }
        }

        private static void Refresh()
        {
            if (_frame == Time.frameCount)
                return;
            _frame = Time.frameCount;

            IEntity entity = null;
            GameContext.TryGetInstance(out GameContext game);
            if (game != null && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                entity = character.Value;

            if (entity != _entity)
            {
                _entity = entity;
                _health = null;
                _until = 0f;
                if (entity != null && entity.TryGetHealth(out Health health))
                {
                    _health = health;
                    _last = health.GetCurrent();
                }
                return;
            }
            if (_health != null)
            {
                int now = _health.GetCurrent();
                if (now < _last)
                    _until = Time.time + HOLD;
                _last = now;
            }

            // Monsters on us, before they even bite (the user): a zombie close to one of our tanks.
            if (Time.time >= _nearAt && entity != null && entity.TryGetTransform(out Transform tank) && tank != null)
            {
                _nearAt = Time.time + 0.25f;
                if (MonstersNear(game, tank.position))
                    _until = Time.time + HOLD;
                else
                    foreach (Transform ear in SearchlightCues.Ears)
                        if (ear != null && MonstersNear(game, ear.position))
                        {
                            _until = Time.time + HOLD;
                            break;
                        }
            }
        }

        private const float ZOMBIE_NEAR = 10f;  // m
        private static float _nearAt;

        private static bool MonstersNear(GameContext game, Vector3 at)
        {
            if (game != null && game.TryGetEnemyTargets(out IEnemyTargets targets)
                && targets.TryFindNearest(at, ZOMBIE_NEAR, out EnemyRef _, out Vector3 _))
                return true;
            // Bosses (the spider, the worm) do not attack yet: their being near is no fight (the user).
            return false;
        }
    }
}
