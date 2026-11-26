using System.Collections.Generic;
using Atomic.Elements;
using Atomic.Entities;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The player is under attack (the user): their tank lost health in the last few seconds. The sandbox's eerie sounds
    /// (the whispers from the houses, the crows) keep quiet meanwhile. Polled; it watches the player's health itself, in a
    /// <see cref="SandboxAlarmState"/> the GameContext keeps (SandboxContextAPI.SandboxAlarm); the context is given by whoever
    /// asks (the sandbox hands it to its sounds, music, crows and atmosphere). No GameContext: no alarm.
    /// </summary>
    public static class SandboxAlarm
    {
        private const float HOLD = 6f;      // s after the last hit it still counts as a fight
        private const float ZOMBIE_NEAR = 10f;  // m

        /// <summary>The player is under attack in <paramref name="game"/>'s level (null: no alarm).</summary>
        public static bool Attacked(GameContext game)
        {
            if (game == null)
                return false;
            if (!game.TryGetSandboxAlarm(out SandboxAlarmState state))
                game.AddSandboxAlarm(state = new SandboxAlarmState());
            Refresh(state, game, Time.time, Time.frameCount);
            return Time.time < state.Until;
        }

        /// <summary>Once a frame: a hit on the player's tank, or monsters near it or near an ear, holds the alarm on.</summary>
        public static void Refresh(SandboxAlarmState state, GameContext game, float time, int frame)
        {
            if (state.Frame == frame)
                return;
            state.Frame = frame;

            IEntity entity = null;
            if (game != null && game.TryGetPlayerContext(out PlayerContext player)
                && player.TryGetCharacter(out IReactiveVariable<IEntity> character))
                entity = character.Value;

            if (entity != state.Entity)
            {
                state.Entity = entity;
                state.Health = null;
                state.Until = 0f;
                if (entity != null && entity.TryGetHealth(out Health health))
                {
                    state.Health = health;
                    state.Last = health.GetCurrent();
                }
                return;
            }
            if (state.Health != null)
            {
                int now = state.Health.GetCurrent();
                if (now < state.Last)
                    state.Until = time + HOLD;
                state.Last = now;
            }

            // Monsters on us, before they even bite (the user): a zombie close to one of our tanks.
            if (time >= state.NearAt && entity != null && entity.TryGetTransform(out Transform tank) && tank != null)
            {
                state.NearAt = time + 0.25f;
                if (MonstersNear(game, tank.position))
                    state.Until = time + HOLD;
                else
                {
                    // By index: foreach over an IReadOnlyList boxes its enumerator
                    IReadOnlyList<Transform> ears = SearchlightCues.Ears;
                    for (int i = 0; i < ears.Count; i++)
                    {
                        Transform ear = ears[i];
                        if (ear != null && MonstersNear(game, ear.position))
                        {
                            state.Until = time + HOLD;
                            break;
                        }
                    }
                }
            }
        }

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
