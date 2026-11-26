using Game.Horde;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The horde's big ones on the HUD (<see cref="EliteStatusUseCase"/>): the bar follows the first that comes, hears its health
    /// at most 10 times a second on a change, moves on to another big one when it dies while others live (no new
    /// Appeared), and the last one's death is the HUD's Died. The state is the behaviour's (<see cref="HordeEliteTrack"/>).
    /// Allocates nothing.
    /// </summary>
    public static class HordeEliteUseCase
    {
        /// <summary>The big one's health goes to the HUD at most this often, s.</summary>
        public const float REPORT_INTERVAL = 0.1f;

        /// <summary>A big one came into the crowd at <paramref name="slot"/> (of generation <paramref name="version"/>).</summary>
        public static void Appeared(ref HordeEliteTrack elite, int slot, int version)
        {
            elite.Count++;
            if (elite.Slot < 0)
            {
                // The bar follows the first; one that comes while it lives is not announced again.
                elite.Slot = slot;
                elite.Version = version;
                elite.Share = 1f;
                EliteStatusUseCase.ReportAppeared(elite.Hud, 1f);
            }
        }

        /// <summary>The big one's health for the HUD (<see cref="EliteStatusUseCase"/>), at most 10 times a second, on a change.</summary>
        public static void ReportHealth(ref HordeEliteTrack elite, HordeSimulation simulation, float deltaTime)
        {
            if (elite.Slot < 0)
                return;
            elite.Timer += deltaTime;
            if (elite.Timer < REPORT_INTERVAL || !simulation.IsTargetAlive(elite.Slot, elite.Version))
                return;
            elite.Timer = 0f;
            float max = simulation.GetMaxHealth(elite.Slot);
            float share = max > 0f ? Mathf.Clamp01(simulation.GetHealth(elite.Slot) / max) : 0f;
            if (Mathf.Abs(share - elite.Share) < 0.001f)
                return;
            elite.Share = share;
            EliteStatusUseCase.ReportHealth(elite.Hud, share);
        }

        /// <summary>
        /// A big one died. While others live the bar moves on to one of them (no new Appeared); the last one's death is
        /// the HUD's Died.
        /// </summary>
        public static void Died(ref HordeEliteTrack elite, HordeSimulation simulation, int slot)
        {
            if (elite.Count > 0)
                elite.Count--;
            if (slot != elite.Slot)
                return;
            elite.Slot = -1;
            if (elite.Count == 0)
            {
                EliteStatusUseCase.ReportDied(elite.Hud);
                return;
            }

            int n = simulation.HighWater;
            for (int i = 0; i < n; i++)
            {
                if (!simulation.IsSlotLive(i) || !HordeKinds.IsElite(simulation.GetKindOf(i)))
                    continue;
                elite.Slot = i;
                elite.Version = simulation.Version(i);
                elite.Share = -1f; // the next report sends its health
                return;
            }

            // Counted but not found (should not happen): the HUD still hears the end.
            elite.Count = 0;
            EliteStatusUseCase.ReportDied(elite.Hud);
        }

        /// <summary>Every big one is gone with the old arena (no deaths): the HUD drops its bar.</summary>
        public static void Forget(ref HordeEliteTrack elite)
        {
            if (elite.Slot >= 0)
            {
                elite.Slot = -1;
                EliteStatusUseCase.ReportDied(elite.Hud); // gone with the old arena: the HUD drops its bar
            }

            elite.Count = 0;
        }
    }
}
