using System.Collections.Generic;
using UnityEngine;

namespace Game
{
    /// <summary>
    /// The sandbox's light beams - the searchlights and the headlights (SandboxAtmosphere, TankLamps) - that the house
    /// cockroaches run from (SandboxHouseRoaches). Their makers put them here and take them off again: a registry
    /// instead of a scene search. Iterate <see cref="All"/> by index; destroyed lights may linger as nulls.
    /// </summary>
    public static class SearchlightBeams
    {
        private static readonly List<Light> s_beams = new();

        public static IReadOnlyList<Light> All => s_beams;

        public static void Add(Light beam)
        {
            if (beam != null && !s_beams.Contains(beam))
                s_beams.Add(beam);
        }

        public static void Remove(Light beam)
        {
            s_beams.Remove(beam);
            // Drop the destroyed ones on the way (a Light compares equal to null once destroyed).
            for (int i = s_beams.Count - 1; i >= 0; i--)
                if (s_beams[i] == null)
                    s_beams.RemoveAt(i);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => s_beams.Clear();
    }
}
