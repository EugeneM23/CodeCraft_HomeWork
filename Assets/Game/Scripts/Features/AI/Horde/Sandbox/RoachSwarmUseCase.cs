using System.Collections.Generic;
using Game.Horde;
using Unity.Mathematics;
using UnityEngine;

namespace Game.AIKit.Adapters
{
    /// <summary>
    /// The sandbox's cockroaches (<see cref="SandboxRoaches"/>, the user: the same zombies, another look): their horde's options
    /// (low, quick, many, a weaker bite, climbing over houses and onto the tank) and a swarm let out round the zombies' spawn
    /// point. No state.
    /// </summary>
    public static class RoachSwarmUseCase
    {
        /// <summary>Roaches in a swarm let out at once.</summary>
        public const int SWARM = 80;
        /// <summary>The swarm comes out within this of the spawn point, m.</summary>
        public const float RADIUS = 8f;
        /// <summary>Spots tried for each roach before it is skipped.</summary>
        public const int TRIES = 6;
        /// <summary>A spot higher than the ground round the spawn point by this is a roof, m.</summary>
        public const float MAX_RISE = 1.5f;

        /// <summary>
        /// The roach horde's options: a copy of the sandbox's horde options (<paramref name="source"/>, the default when null) with the
        /// roach's body, its climbing and riding, and its goo.
        /// </summary>
        public static HordeOptions OptionsOf(HordeOptions source)
        {
            var options = JsonUtility.FromJson<HordeOptions>(JsonUtility.ToJson(source ?? new HordeOptions()));
            // A roach: about a metre long at render scale 1, shown at 0.7, fast, a little weaker than a zombie, a smaller bite.
            options.crawler.renderScale = 0.7f; // the user: 30 % smaller
            options.crawler.speed = 6f;
            options.crawler.radius = 0.28f;
            options.crawler.health = 12f;
            options.crawler.biteDps = 3f;
            options.crawler.jerk = 0f; // a smooth, steady run (the user: they ran in jerks, take it out; was 1: dash, freeze, dash)
            // They climb (the user): those with no place at the tank run straight over the houses in the way - up the wall,
            // over the roof, down the other side - instead of round them; the swarm pours over the town.
            options.crawler.climbSpeed = 4.5f;
            options.crawler.overrun = 0.85f;
            options.crawler.weave = 0.4f; // the user: some snake along in wide swings, breaking up the swarm's outline
            options.crawlShare = 0f;
            // What spills from a crushed or shot one: a pale yellowish goo, not blood (the user: more repulsive).
            // A yellowish slime as dark as the zombies' blood, so it does not stand out (the user; was a pale cream).
            options.bloodPalette = new[] { new Color(0.42f, 0.37f, 0.09f), new Color(0.31f, 0.27f, 0.06f), new Color(0.52f, 0.46f, 0.14f) };
            options.capacity = 4096;
            // They climb onto the tank (the user), the zombies do not: this horde leaps whatever the game's switch says.
            options.riders.enabled = true;
            options.riders.alwaysLeap = true;
            HordeRidingSettings ride = options.riders.Settings;
            ride.MaxRiders = 48;          // the user: they cover the whole tank
            ride.LeapGap = 0.06f;         // one after another, quickly
            ride.LeapRange = 3f;
            ride.LeapChance = 1f;
            ride.MaxLeapTankSpeed = 12f;
            // Onto a tank pivoting on the spot too, and they hold on while it turns (the user: they could not get on).
            ride.MaxLeapYawRate = 6f;     // rad/s: about any turn
            ride.TurnThreshold = 3f;      // rad/s before a turn starts to shake them off (the zombies': 0.8)
            ride.Scurriers = 14;          // the user: those with no place run about over the others, a few, not the swarm
            options.riders.settings = ride;
            return options;
        }

        /// <summary>
        /// A swarm out now (<see cref="SWARM"/> of them within <see cref="RADIUS"/>) round <paramref name="centre"/> on the ground of
        /// <paramref name="grid"/> (its level read within <paramref name="groundRadius"/>, the zombies' spawn radius) into
        /// <paramref name="horde"/>; returns how many came out. <paramref name="heights"/> is the caller's buffer.
        /// </summary>
        public static int Release(IArenaHorde horde, HordeNavGrid grid, float3 centre, float groundRadius, List<float> heights,
            ref Unity.Mathematics.Random random)
        {
            float baseHeight = HordeGroupUseCase.GroundHeight(grid, centre, groundRadius, heights);
            return HordeGroupUseCase.SpawnGroup(horde, grid, null, centre, baseHeight, RADIUS, MAX_RISE, TRIES, SWARM, ref random);
        }
    }
}
