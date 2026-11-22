using System.Collections.Generic;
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

        private static IEntity s_entity;
        private static Health s_health;
        private static int s_last;
        private static float s_until;
        private static int s_frame = -1;

        public static bool Attacked
        {
            get
            {
                Refresh();
                return Time.time < s_until;
            }
        }

        private static void Refresh()
        {
            if (s_frame == Time.frameCount)
                return;
            s_frame = Time.frameCount;

            IEntity entity = null;
            GameContext.TryGetInstance(out GameContext game);
            if (game != null && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                entity = character.Value;

            if (entity != s_entity)
            {
                s_entity = entity;
                s_health = null;
                s_until = 0f;
                if (entity != null && entity.TryGetHealth(out Health health))
                {
                    s_health = health;
                    s_last = health.GetCurrent();
                }
                return;
            }
            if (s_health != null)
            {
                int now = s_health.GetCurrent();
                if (now < s_last)
                    s_until = Time.time + HOLD;
                s_last = now;
            }

            // Monsters on us, before they even bite (the user): a zombie close to one of our tanks.
            if (Time.time >= s_nearAt && entity != null && entity.TryGetTransform(out Transform tank) && tank != null)
            {
                s_nearAt = Time.time + 0.25f;
                if (MonstersNear(game, tank.position))
                    s_until = Time.time + HOLD;
                else
                {
                    // By index: foreach over an IReadOnlyList boxes its enumerator
                    IReadOnlyList<Transform> ears = SearchlightCues.Ears;
                    for (int i = 0; i < ears.Count; i++)
                    {
                        Transform ear = ears[i];
                        if (ear != null && MonstersNear(game, ear.position))
                        {
                            s_until = Time.time + HOLD;
                            break;
                        }
                    }
                }
            }
        }

        private const float ZOMBIE_NEAR = 10f;  // m
        private static float s_nearAt;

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
